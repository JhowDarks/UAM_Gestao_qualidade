using System.Data;
using Uam.Api.Contracts;
using Uam.Api.Domain;
using Uam.Api.Repositories;
using Uam.Api.Domain.Repository;
using Uam.Api.Domain.Service;

namespace Uam.Api.Services;

/// <summary>
/// RF11–RF17 e RF34. Quem grava trava, sempre nesta ordem: o professor, as inscrições dele, a linha da sala e a linha da reserva.
/// Isso serializa os pedidos concorrentes; as exclusion constraints do banco garantem que não haja sobreposição.
/// </summary>
public sealed class ReservaService(
    IReservaRepository reservas, ISalaRepository salas, IUsuarioRepository usuarios, IInscricaoRepository inscricoes,
    INotificacaoRepository notificacoes, IUnidadeDeTrabalho unidade, Relogio relogio)
    : IReservaService
{
    private const string SemPerfil = "Você não é mais um professor ativo.";

    /// <summary>RF12: antecedência mínima para criar uma reserva que começa no próprio dia (não vale na alteração).</summary>
    private static readonly TimeSpan AntecedenciaMesmoDia = TimeSpan.FromHours(6);

    public async Task<Resultado<ReservaResponse>> CriarAsync(ReservaRequest request, int professorId)
    {
        await using var transacao = await unidade.IniciarTransacaoAsync(IsolationLevel.ReadCommitted);
        await reservas.TravarAgendaProfessorAsync(professorId);
        await inscricoes.TravarDoUsuarioAsync(professorId);
        // O token foi validado antes da trava: o professor pode ter sido inativado ou rebaixado enquanto esperava.
        if (!await usuarios.EhProfessorAtivoAsync(professorId))
            return Erro.Proibido(SemPerfil);
        var sala = await salas.TravarEObterAsync(request.SalaId!.Value);

        var agora = relogio.AgoraUtc;
        var reserva = new Reserva { Nome = "", Descricao = "", ProfessorId = professorId, CriadoEm = agora };
        var erro = await Preencher(reserva, request, sala, emAndamento: false);
        if (erro is not null)
            return erro;
        erro = await ConflitoComInscricao(professorId, reserva);
        if (erro is not null)
            return erro;

        reservas.Adicionar(reserva);
        erro = await Salvar();
        if (erro is not null)
            return erro;
        await transacao.CommitAsync();

        return await Resposta(reserva.Id);
    }

    /// <summary>
    /// RF15. Reserva em andamento pode ser alterada mantendo a data e o início, mas não se a sala dela estiver
    /// desativada: nesse caso, só cancelada.
    /// </summary>
    public async Task<Resultado<ReservaResponse>> AlterarAsync(int id, ReservaRequest request, int professorId)
    {
        await using var transacao = await unidade.IniciarTransacaoAsync(IsolationLevel.ReadCommitted);
        await reservas.TravarAgendaProfessorAsync(professorId);
        await inscricoes.TravarDoUsuarioAsync(professorId);
        if (!await usuarios.EhProfessorAtivoAsync(professorId))
            return Erro.Proibido(SemPerfil);
        var sala = await salas.TravarEObterAsync(request.SalaId!.Value);

        var reserva = await reservas.TravarAsync(id);
        if (reserva is null)
            return NaoEncontrada;
        if (reserva.ProfessorId != professorId)
            return Erro.Proibido("Você só pode alterar as suas reservas.");
        if (reserva.Status == StatusReserva.CANCELADA)
            return Erro.Conflito("A reserva está cancelada e não pode ser alterada.");
        var agoraLocal = relogio.AgoraLocal;
        if (reserva.Encerrada(agoraLocal))
            return Erro.Conflito("A reserva já foi encerrada e não pode ser alterada.");
        if (reserva.Iniciada(agoraLocal) && !await salas.EstaAtivaAsync(reserva.SalaId))
            return Erro.Conflito("A sala desta reserva está desativada: uma reserva em andamento não pode ser alterada, somente cancelada.");
        if (request.AtualizadoEm is { } lido && Microssegundos(lido) != Microssegundos(reserva.AtualizadoEm))
            return Erro.Conflito("A reserva foi alterada por outra pessoa. Recarregue os dados e tente novamente.");

        var salaAnteriorId = reserva.SalaId;
        var erro = await ValidarInscricoes(reserva, request);
        if (erro is not null)
            return erro;
        erro = await Preencher(reserva, request, sala, reserva.Iniciada(agoraLocal));
        if (erro is not null)
            return erro;
        erro = await ConflitoComInscricao(professorId, reserva);
        if (erro is not null)
            return erro;
        // A trava da reserva barra novas inscrições: quem está inscrito agora é quem será avisado.
        if (salaAnteriorId != reserva.SalaId)
            await AvisarMudancaDeSala(reserva, salaAnteriorId, sala!);

        erro = await Salvar();
        if (erro is not null)
            return erro;
        await transacao.CommitAsync();

        return await Resposta(reserva.Id);
    }

    private async Task AvisarMudancaDeSala(Reserva reserva, int salaAnteriorId, Sala nova)
    {
        var inscritos = await inscricoes.ListarAtivasDaReservaAsync(reserva.Id);
        if (inscritos.Count == 0)
            return;

        var antiga = await salas.ObterSemRastreioAsync(salaAnteriorId);
        foreach (var aviso in Avisos.MudancaDeSalaAosInscritos(inscritos, reserva, antiga?.Nome ?? "sala anterior", nova.Nome, relogio.AgoraUtc))
            notificacoes.Adicionar(aviso);
    }

    /// <summary>RF16: o professor cancela as próprias e o administrador qualquer uma. Repetir não muda nada.</summary>
    public async Task<Resultado<ReservaResponse>> CancelarAsync(int id, int usuarioId, bool admin, string? motivo = null)
    {
        // O motivo é do administrador; se o professor mandar, é ignorado.
        string? motivoLimpo = null;
        if (admin && Avisos.ValidarMotivo(motivo, out motivoLimpo) is { } invalido)
            return invalido;

        await using var transacao = await unidade.IniciarTransacaoAsync(IsolationLevel.ReadCommitted);
        var reserva = await reservas.TravarAsync(id);
        if (reserva is null)
            return NaoEncontrada;
        if (!admin && reserva.ProfessorId != usuarioId)
            return Erro.Proibido("Você só pode cancelar as suas reservas.");

        if (reserva.Status == StatusReserva.CONFIRMADA)
        {
            if (reserva.Encerrada(relogio.AgoraLocal))
                return Erro.Conflito("A reserva já foi encerrada e não pode ser cancelada.");

            var agora = relogio.AgoraUtc;
            reserva.Status = StatusReserva.CANCELADA;
            reserva.CanceladaEm = agora;
            reserva.AtualizadoEm = agora;
            await unidade.SalvarAsync();
            // A linha da reserva está travada: ninguém se inscreve entre o cancelamento e este UPDATE.
            var canceladas = await inscricoes.CancelarAtivasDaReservaAsync(id, agora);
            await notificacoes.RemoverLembretesPendentesAsync(canceladas.Select(c => c.InscricaoId).ToList());
            foreach (var aviso in Avisos.CancelamentoAosInscritos(canceladas, motivoLimpo, agora))
                notificacoes.Adicionar(aviso);
            // O professor só é avisado quando a causa é do administrador.
            if (admin && reserva.ProfessorId != usuarioId)
            {
                var sala = await salas.ObterSemRastreioAsync(reserva.SalaId);
                notificacoes.Adicionar(Avisos.CancelamentoAosProfessores(
                    [new ReservaCancelada(reserva.Id, reserva.Nome, reserva.Data, reserva.HoraInicio, sala?.Nome ?? "", reserva.ProfessorId)],
                    motivoLimpo, agora).Single());
            }
            await unidade.SalvarAsync();
            await transacao.CommitAsync();
        }

        return await Resposta(id);
    }

    public async Task<Resultado<ReservaResponse>> ObterAsync(int id)
    {
        var reserva = await reservas.ObterComDetalhesAsync(id);
        return reserva is null
            ? NaoEncontrada
            : ReservaResponse.De(reserva, relogio.AgoraLocal, await inscricoes.ContarAtivasAsync(id));
    }

    /// <summary>RF17 e RF34. O período é inclusivo e cada limite é opcional.</summary>
    public async Task<Resultado<List<ReservaResponse>>> MinhasAsync(
        int professorId, DateOnly? de, DateOnly? ate, StatusReserva? status, int? salaId)
    {
        if (de > ate)
            return Erro.Invalido("A data final do período não pode ser anterior à inicial.");

        var lista = await reservas.ListarDoProfessorAsync(professorId, de, ate, status, salaId);
        var agora = relogio.AgoraLocal;
        var inscritos = await inscricoes.ContarAtivasPorReservaAsync(lista.Select(r => r.Id).ToList());
        return lista.Select(r => ReservaResponse.De(r, agora, inscritos.GetValueOrDefault(r.Id))).ToList();
    }

    public Task<List<TipoAtividadeResponse>> ListarTiposAtividadeAsync() => reservas.ListarTiposAtividadeAsync();

    private async Task<Erro?> Preencher(Reserva reserva, ReservaRequest request, Sala? sala, bool emAndamento)
    {
        var data = request.Data!.Value;
        var inicio = request.HoraInicio!.Value;
        var fim = request.HoraFim!.Value;
        var limite = request.LimiteParticipantes!.Value;
        var agora = relogio.AgoraLocal;

        if (sala is null || !sala.Ativa)
            return Erro.Invalido("Sala inválida ou desativada.");
        if (!await reservas.ExisteTipoAtividadeAsync(request.TipoAtividadeId))
            return Erro.Invalido("Tipo de atividade inválido.");
        if (inicio.Ticks % TimeSpan.TicksPerMinute != 0 || fim.Ticks % TimeSpan.TicksPerMinute != 0)
            return Erro.Invalido("Informe os horários em horas e minutos.");
        if (fim <= inicio)
            return Erro.Invalido("O horário de fim deve ser depois do início.");
        if (emAndamento)
        {
            if (data != reserva.Data || inicio != reserva.HoraInicio)
                return Erro.Invalido("A reserva está em andamento: a data e o início não podem mudar.");
            if (data.ToDateTime(fim) <= agora)
                return Erro.Invalido("O horário de fim deve ser no futuro.");
        }
        // Sem mudar data e início, uma reserva que ainda não começou continua editável.
        else if (reserva.Id == 0 || data != reserva.Data || inicio != reserva.HoraInicio)
        {
            if (data.ToDateTime(inicio) <= agora)
                return Erro.Invalido("A reserva deve começar em uma data e horário futuros.");
            if (reserva.Id == 0 && data == DateOnly.FromDateTime(agora) && data.ToDateTime(inicio) < agora + AntecedenciaMesmoDia)
                return Erro.Invalido("Para o mesmo dia, o início deve ser pelo menos 6 horas depois de agora.");
        }
        if (limite < 1 || limite > sala.Capacidade)
            return Erro.Invalido($"O limite de participantes deve estar entre 1 e {sala.Capacidade} (capacidade da sala).");

        reserva.SalaId = sala.Id;
        reserva.TipoAtividadeId = request.TipoAtividadeId!.Value;
        reserva.Nome = request.Nome.Trim();
        reserva.Descricao = request.Descricao.Trim();
        reserva.Data = data;
        reserva.HoraInicio = inicio;
        reserva.HoraFim = fim;
        reserva.LimiteParticipantes = limite;
        reserva.AtualizadoEm = relogio.AgoraUtc;
        return null;
    }

    /// <summary>Regra 8: com inscrições ativas, data e horários ficam fixos e o limite não cai abaixo delas.</summary>
    private async Task<Erro?> ValidarInscricoes(Reserva reserva, ReservaRequest request)
    {
        var ativas = await inscricoes.ContarAtivasAsync(reserva.Id);
        if (ativas == 0)
            return null;
        if (request.Data != reserva.Data || request.HoraInicio != reserva.HoraInicio || request.HoraFim != reserva.HoraFim)
            return Erro.Conflito($"A reserva tem {ativas} inscrição(ões) ativa(s): a data e os horários não podem ser alterados.");
        if (request.LimiteParticipantes < ativas)
            return Erro.Conflito($"O limite de participantes não pode ser menor que o número de inscrições ativas ({ativas}).");
        return null;
    }

    /// <summary>Regra 5: o professor não pode ter uma reserva sobre um horário em que está inscrito.</summary>
    private async Task<Erro?> ConflitoComInscricao(int professorId, Reserva reserva) =>
        await inscricoes.ObterConflitoComoInscritoAsync(professorId, reserva.Data, reserva.HoraInicio, reserva.HoraFim) is { } c
            ? Erro.Conflito(InscricaoService.MensagemConflito(c))
            : null;

    private async Task<Erro?> Salvar() =>
        // Deadlock, ex.: duas reservas trocando de sala entre si; a exclusion constraint faz uma esperar a outra.
        await unidade.SalvarAsync(FalhaGravacao.ConflitoSala, FalhaGravacao.ConflitoProfessor, FalhaGravacao.Deadlock) switch
        {
            FalhaGravacao.ConflitoSala => Erro.Conflito("A sala já está reservada nesse horário."),
            FalhaGravacao.ConflitoProfessor => Erro.Conflito("Você já é responsável por outra reserva nesse horário."),
            FalhaGravacao.Deadlock => Erro.Conflito("Outra alteração simultânea impediu a gravação. Tente novamente."),
            _ => null,
        };

    private async Task<ReservaResponse> Resposta(int id) =>
        ReservaResponse.De(
            await reservas.ObterComDetalhesAsync(id) ?? throw new InvalidOperationException("Reserva não encontrada."),
            relogio.AgoraLocal, await inscricoes.ContarAtivasAsync(id));

    // Precisão do timestamp no PostgreSQL.
    private static long Microssegundos(DateTime data) => data.ToUniversalTime().Ticks / TimeSpan.TicksPerMicrosecond;

    private static readonly Erro NaoEncontrada = Erro.NaoEncontrado("Reserva não encontrada.");
}
