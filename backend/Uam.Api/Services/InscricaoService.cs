using System.Data;
using Uam.Api.Contracts;
using Uam.Api.Domain;
using Uam.Api.Domain.Repository;
using Uam.Api.Domain.Service;

namespace Uam.Api.Services;

/// <summary>
/// RF19–RF25 e RF33. Quem se inscreve trava, nesta ordem: as inscrições do usuário e a linha da reserva
/// (a reserva por último, como em <see cref="ReservaService"/>). A trava da reserva serializa a lotação e a
/// alteração da reserva; a do usuário serializa o conflito de horário, inclusive com as reservas dele como professor.
/// </summary>
public sealed class InscricaoService(
    IInscricaoRepository inscricoes, IReservaRepository reservas, IUsuarioRepository usuarios, ISalaRepository salas,
    INotificacaoRepository notificacoes, IUnidadeDeTrabalho unidade, Relogio relogio) : IInscricaoService
{
    public async Task<Resultado<InscricaoResponse>> InscreverAsync(int reservaId, int usuarioId)
    {
        await using var transacao = await unidade.IniciarTransacaoAsync(IsolationLevel.ReadCommitted);
        await inscricoes.TravarDoUsuarioAsync(usuarioId);
        // O token foi validado antes da trava: a conta pode ter sido inativada ou mudado de perfil enquanto esperava.
        if (!await usuarios.PodeInscreverAsync(usuarioId))
            return Erro.Proibido("Somente alunos e professores ativos podem se inscrever em reservas.");

        var reserva = await reservas.TravarAsync(reservaId);
        if (reserva is null)
            return Erro.NaoEncontrado("Reserva não encontrada.");
        if (reserva.Status == StatusReserva.CANCELADA)
            return Erro.Conflito("A reserva foi cancelada e não aceita inscrições.");
        if (reserva.Iniciada(relogio.AgoraLocal))
            return Erro.Conflito("A reserva já começou e não aceita novas inscrições.");
        if (reserva.ProfessorId == usuarioId)
            return Erro.Conflito("O professor responsável não pode se inscrever na própria reserva.");
        if (await inscricoes.ExisteAtivaAsync(reservaId, usuarioId))
            return Erro.Conflito("Você já está inscrito nesta reserva.");
        if (await inscricoes.ContarAtivasAsync(reservaId) >= reserva.LimiteParticipantes)
            return Erro.Conflito("A reserva está lotada.");
        if (await inscricoes.ObterConflitoAsync(usuarioId, reserva.Data, reserva.HoraInicio, reserva.HoraFim, reservaId) is { } conflito)
            return Erro.Conflito(MensagemConflito(conflito));

        var inscricao = new Inscricao { ReservaId = reservaId, UsuarioId = usuarioId, InscritoEm = relogio.AgoraUtc };
        inscricoes.Adicionar(inscricao);
        // RF30 e RF31, na mesma transação: confirmação já enviada e lembretes (24h e 1h) ainda por vencer.
        var sala = await salas.ObterSemRastreioAsync(reserva.SalaId);
        foreach (var aviso in Avisos.AoInscrever(inscricao, reserva, sala?.Nome ?? "", relogio.AgoraUtc))
            notificacoes.Adicionar(aviso);
        var falha = await unidade.SalvarAsync(FalhaGravacao.InscricaoDuplicada, FalhaGravacao.Deadlock);
        if (falha == FalhaGravacao.InscricaoDuplicada)
            return Erro.Conflito("Você já está inscrito nesta reserva.");
        if (falha == FalhaGravacao.Deadlock)
            return Erro.Conflito("Outra alteração simultânea impediu a gravação. Tente novamente.");
        await transacao.CommitAsync();

        return await Resposta(inscricao.Id);
    }

    /// <summary>RF23. Repetir não muda nada.</summary>
    public async Task<Resultado<InscricaoResponse>> CancelarAsync(int id, int usuarioId)
    {
        var inscricao = await inscricoes.ObterRastreadaAsync(id);
        if (inscricao is null)
            return Erro.NaoEncontrado("Inscrição não encontrada.");
        if (inscricao.UsuarioId != usuarioId)
            return Erro.Proibido("Você só pode cancelar as suas inscrições.");

        if (inscricao.Status == StatusInscricao.ATIVA)
        {
            await using var transacao = await unidade.IniciarTransacaoAsync(IsolationLevel.ReadCommitted);
            var reserva = inscricao.Reserva;
            if (relogio.AgoraLocal > reserva.Data.ToDateTime(reserva.HoraInicio) - Inscricao.PrazoCancelamento)
                return Erro.Conflito("O prazo para cancelar terminou: o cancelamento só é permitido até 2 horas antes do início.");

            inscricao.Status = StatusInscricao.CANCELADA;
            inscricao.CanceladaEm = relogio.AgoraUtc;
            await unidade.SalvarAsync();
            await notificacoes.RemoverLembretesPendentesAsync([inscricao.Id]);
            await transacao.CommitAsync();
        }

        return await Resposta(id);
    }

    public async Task<Resultado<List<InscricaoResponse>>> MinhasAsync(
        int usuarioId, DateOnly? de, DateOnly? ate, StatusInscricao? status)
    {
        if (de > ate)
            return Erro.Invalido("A data final do período não pode ser anterior à inicial.");

        var agora = relogio.AgoraLocal;
        return (await inscricoes.ListarDoUsuarioAsync(usuarioId, de, ate, status))
            .Select(i => InscricaoResponse.De(i, agora)).ToList();
    }

    /// <summary>Com tamanho 100, o Skip fica em 10 milhões, longe de estourar o int.</summary>
    private const int PaginaMaxima = 100_000;

    public async Task<Resultado<PaginaResponse<ReservaDisponivelResponse>>> DisponiveisAsync(
        int usuarioId, DateOnly? de, DateOnly? ate, int? tipoAtividadeId, int? professorId, bool somenteComVagas,
        int pagina, int tamanho)
    {
        if (de > ate)
            return Erro.Invalido("A data final do período não pode ser anterior à inicial.");
        if (pagina < 1)
            return Erro.Invalido("A página deve ser maior que zero.");
        if (pagina > PaginaMaxima)
            return Erro.Invalido($"A página deve ser no máximo {PaginaMaxima}.");
        if (tamanho is < 1 or > 100)
            return Erro.Invalido("O tamanho da página deve estar entre 1 e 100.");

        var (itens, total) = await inscricoes.ListarDisponiveisAsync(
            usuarioId, de, ate, tipoAtividadeId, professorId, somenteComVagas, pagina, tamanho, relogio.AgoraLocal);
        return new PaginaResponse<ReservaDisponivelResponse>(itens, total, pagina, tamanho);
    }

    /// <summary>RF25: o professor responsável e o administrador.</summary>
    public async Task<Resultado<ParticipantesResponse>> ParticipantesAsync(int reservaId, int usuarioId, bool admin)
    {
        var reserva = await reservas.ObterComDetalhesAsync(reservaId);
        if (reserva is null)
            return Erro.NaoEncontrado("Reserva não encontrada.");
        if (!admin && reserva.ProfessorId != usuarioId)
            return Erro.Proibido("Você só pode ver os participantes das suas reservas.");

        var lista = await inscricoes.ListarAtivasDaReservaAsync(reservaId);
        return new ParticipantesResponse(
            reserva.Id, reserva.LimiteParticipantes, lista.Count, Math.Max(0, reserva.LimiteParticipantes - lista.Count),
            lista.Select(i => new ParticipanteResponse(i.Id, i.UsuarioId, i.Usuario.Nome, i.Usuario.Email, i.Usuario.Perfil, i.InscritoEm)).ToList());
    }

    /// <summary>Também usada pelo <see cref="ReservaService"/> (conflito simétrico do professor).</summary>
    public static string MensagemConflito(ConflitoHorario c) =>
        $"Conflito de horário: você {(c.ComoProfessor ? "é o professor responsável por" : "já está inscrito em")} " +
        $"\"{c.Nome}\" ({c.Data:dd/MM/yyyy}, {c.HoraInicio:HH:mm} às {c.HoraFim:HH:mm}).";

    private async Task<InscricaoResponse> Resposta(int id) =>
        InscricaoResponse.De(
            await inscricoes.ObterComDetalhesAsync(id) ?? throw new InvalidOperationException("Inscrição não encontrada."),
            relogio.AgoraLocal);
}
