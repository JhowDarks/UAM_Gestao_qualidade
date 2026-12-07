using System.Data;
using System.Globalization;
using Uam.Api.Contracts;
using Uam.Api.Domain;
using Uam.Api.Repositories;
using Uam.Api.Domain.Repository;
using Uam.Api.Domain.Service;

namespace Uam.Api.Services;

/// <summary>RF06–RF10, RF18 e RF32: salas.</summary>
public sealed class SalaService(
    ISalaRepository salas, IReservaRepository reservas, IInscricaoRepository inscricoes,
    INotificacaoRepository notificacoes, IUnidadeDeTrabalho unidade, Relogio relogio) : ISalaService
{
    /// <summary>Quem não é administrador vê somente salas ativas; o filtro <c>ativa</c> é ignorado.</summary>
    public async Task<List<SalaResponse>> ListarAsync(string? nome, int? tipoSalaId, int? capacidadeMinima, bool? ativa, bool admin) =>
        (await salas.ListarAsync(nome, tipoSalaId, capacidadeMinima, ativa, somenteAtivas: !admin))
            .Select(SalaResponse.De).ToList();

    public async Task<Resultado<SalaResponse>> ObterAsync(int id, bool admin)
    {
        var sala = await salas.ObterSemRastreioAsync(id);
        return sala is null || (!sala.Ativa && !admin) ? NaoEncontrada : SalaResponse.De(sala);
    }

    /// <summary>RF10: salas ativas sem reserva confirmada no período.</summary>
    public async Task<Resultado<List<SalaResponse>>> DisponibilidadeAsync(
        DateOnly dia, TimeOnly inicio, TimeOnly fim, int? tipoSalaId, int? capacidadeMinima, int? ignorarReservaId)
    {
        if (fim <= inicio)
            return Erro.Invalido("O horário de fim deve ser depois do início.");

        var lista = await salas.ListarDisponiveisAsync(dia, inicio, fim, tipoSalaId, capacidadeMinima, ignorarReservaId);
        return lista.Select(SalaResponse.De).ToList();
    }

    /// <summary>RF18: reservas confirmadas da sala na data.</summary>
    public async Task<Resultado<List<ReservaResponse>>> AgendaAsync(int id, DateOnly? data, bool admin)
    {
        if (!await salas.ExisteVisivelAsync(id, admin))
            return NaoEncontrada;

        var lista = await reservas.ListarConfirmadasDaSalaAsync(id, data);
        var agora = relogio.AgoraLocal;
        var inscritos = await inscricoes.ContarAtivasPorReservaAsync(lista.Select(r => r.Id).ToList());
        return lista.Select(r => ReservaResponse.De(r, agora, inscritos.GetValueOrDefault(r.Id))).ToList();
    }

    /// <summary>Quantas reservas a desativação cancelaria agora (para a confirmação na tela).</summary>
    public async Task<Resultado<DesativacaoResponse>> PreverDesativacaoAsync(int id)
    {
        if (!await salas.ExisteAsync(id))
            return NaoEncontrada;

        var agora = relogio.AgoraLocal;
        return new DesativacaoResponse(
            await reservas.ContarFuturasDaSalaAsync(id, agora),
            await inscricoes.ContarAtivasDeReservasFuturasDaSalaAsync(id, agora),
            await reservas.ContarProfessoresDeFuturasDaSalaAsync(id, agora));
    }

    public async Task<Resultado<SalaResponse>> CadastrarAsync(SalaRequest request)
    {
        var agora = DateTime.UtcNow;
        var sala = new Sala { Nome = "", Localizacao = "", CriadoEm = agora };
        var erro = await Preencher(sala, request, agora);
        if (erro is not null)
            return erro;

        salas.Adicionar(sala);
        erro = await Salvar();
        return erro is not null ? erro : SalaResponse.De(sala);
    }

    /// <summary>
    /// RF07. Não muda a situação da sala (ver desativar e reativar). A capacidade não pode ficar abaixo do limite
    /// de uma reserva futura; a trava na linha da sala impede que outra reserva nasça durante a verificação.
    /// </summary>
    public async Task<Resultado<SalaResponse>> AlterarAsync(int id, SalaRequest request)
    {
        await using var transacao = await unidade.IniciarTransacaoAsync(IsolationLevel.ReadCommitted);
        await salas.TravarAsync(id);

        var sala = await salas.ObterRastreadaAsync(id);
        if (sala is null)
            return NaoEncontrada;
        if (request.AtualizadoEm is { } lido && Microssegundos(lido) != Microssegundos(sala.AtualizadoEm))
            return Desatualizada;

        var capacidadeAnterior = sala.Capacidade;
        var erro = await Preencher(sala, request, DateTime.UtcNow);
        if (erro is null && sala.Capacidade < capacidadeAnterior)
            erro = await ReservasAcimaDe(id, sala.Capacidade);
        if (erro is not null)
            return erro;

        erro = await Salvar();
        if (erro is not null)
            return erro;
        await transacao.CommitAsync();
        return SalaResponse.De(sala);
    }

    /// <summary>
    /// RF08. Na mesma transação, cancela as reservas futuras da sala (a em andamento e as passadas ficam).
    /// O UPDATE da sala trava a linha, então nenhuma reserva nasce nela enquanto isso.
    /// </summary>
    public async Task<Resultado<SalaDesativadaResponse>> DesativarAsync(int id, string? motivo = null)
    {
        if (Avisos.ValidarMotivo(motivo, out var motivoLimpo) is { } invalido)
            return invalido;

        await using var transacao = await unidade.IniciarTransacaoAsync(IsolationLevel.ReadCommitted);
        var canceladas = 0;
        var inscricoesCanceladas = 0;
        if (await DefinirSituacao(id, ativa: false))
        {
            // Lido depois da trava: o pedido pode ter esperado outra transação.
            var agoraUtc = relogio.AgoraUtc;
            var reservasCanceladas = await reservas.CancelarFuturasDaSalaAsync(id, relogio.AgoraLocal, agoraUtc);
            // Depois das reservas: pega também a inscrição gravada enquanto o cancelamento esperava a trava.
            var inscricoesDaSala = await inscricoes.CancelarAtivasDeReservasCanceladasDaSalaAsync(id, agoraUtc);
            canceladas = reservasCanceladas.Count;
            inscricoesCanceladas = inscricoesDaSala.Count;

            await notificacoes.RemoverLembretesPendentesAsync(inscricoesDaSala.Select(c => c.InscricaoId).ToList());
            foreach (var aviso in Avisos.CancelamentoAosInscritos(inscricoesDaSala, motivoLimpo, agoraUtc)
                         .Concat(Avisos.CancelamentoAosProfessores(reservasCanceladas, motivoLimpo, agoraUtc)))
                notificacoes.Adicionar(aviso);
            await unidade.SalvarAsync();
        }
        await transacao.CommitAsync();

        var sala = await salas.ObterSemRastreioAsync(id);
        return sala is null
            ? NaoEncontrada
            : new SalaDesativadaResponse(sala.Id, sala.Nome, sala.TipoSalaId, sala.TipoSala.Nome, sala.Capacidade,
                sala.Localizacao, sala.Ativa, sala.CriadoEm, sala.AtualizadoEm, canceladas, inscricoesCanceladas);
    }

    /// <summary>Reativar não restaura as reservas canceladas.</summary>
    public async Task<Resultado<SalaResponse>> ReativarAsync(int id)
    {
        await DefinirSituacao(id, ativa: true);
        return await ObterAsync(id, admin: true);
    }

    public Task<List<TipoSalaResponse>> ListarTiposAsync() => salas.ListarTiposAsync();

    /// <summary>
    /// UPDATE condicional: pedidos simultâneos continuam idempotentes (só um grava) e, ao mudar
    /// atualizado_em, invalidam as edições em andamento. Devolve se a situação mudou.
    /// </summary>
    private Task<bool> DefinirSituacao(int id, bool ativa) => salas.DefinirSituacaoAsync(id, ativa, DateTime.UtcNow);

    private async Task<Erro?> Preencher(Sala sala, SalaRequest request, DateTime agora)
    {
        var tipo = await salas.ObterTipoAsync(request.TipoSalaId);
        if (tipo is null)
            return Erro.Invalido("Tipo de sala inválido.");

        var nome = request.Nome.Trim();
        if (await salas.ExisteNomeAsync(nome.ToLower(), sala.Id))
            return NomeEmUso;

        sala.Nome = nome;
        sala.TipoSala = tipo;
        sala.TipoSalaId = tipo.Id;
        sala.Capacidade = request.Capacidade!.Value;
        sala.Localizacao = request.Localizacao.Trim();
        sala.AtualizadoEm = agora;
        return null;
    }

    private async Task<Erro?> ReservasAcimaDe(int salaId, int capacidade)
    {
        var lista = await reservas.ListarAcimaDaCapacidadeAsync(salaId, capacidade, relogio.AgoraLocal);
        if (lista.Count == 0)
            return null;

        var texto = string.Join("; ", lista.Take(5).Select(r => string.Create(CultureInfo.InvariantCulture,
            $"“{r.Nome}” em {r.Data:dd'/'MM'/'yyyy} às {r.HoraInicio:HH':'mm} (limite {r.LimiteParticipantes})")));
        if (lista.Count > 5)
            texto += $"; e mais {lista.Count - 5}";

        return new Erro(TipoErro.Conflito,
            $"Não é possível reduzir a capacidade para {capacidade}. Reservas futuras com limite maior: {texto}.",
            new Dictionary<string, object?> { ["reservas"] = lista });
    }

    private async Task<Erro?> Salvar() =>
        await unidade.SalvarAsync(FalhaGravacao.Concorrencia, FalhaGravacao.NomeSalaDuplicado) switch
        {
            FalhaGravacao.Concorrencia => Desatualizada,
            FalhaGravacao.NomeSalaDuplicado => NomeEmUso,
            _ => null,
        };

    // Precisão do timestamp no PostgreSQL.
    private static long Microssegundos(DateTime data) => data.ToUniversalTime().Ticks / TimeSpan.TicksPerMicrosecond;

    private static readonly Erro NaoEncontrada = Erro.NaoEncontrado("Sala não encontrada.");
    private static readonly Erro NomeEmUso = Erro.Conflito("Já existe uma sala com esse nome.");
    private static readonly Erro Desatualizada =
        Erro.Conflito("A sala foi alterada por outra pessoa. Recarregue os dados e tente novamente.");
}
