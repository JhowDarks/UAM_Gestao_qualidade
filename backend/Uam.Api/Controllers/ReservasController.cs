using System.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Uam.Api.Auth;
using Uam.Api.Contracts;
using Uam.Api.Data;
using Uam.Api.Domain;

namespace Uam.Api.Controllers;

/// <summary>
/// RF11–RF17 e RF34. Quem grava trava, sempre nesta ordem: o professor, a linha da sala e a linha da reserva.
/// Isso serializa os pedidos concorrentes; as exclusion constraints do banco garantem que não haja sobreposição.
/// </summary>
[ApiController]
[Route("api/reservas")]
[Authorize]
public class ReservasController(AppDbContext db, Relogio relogio) : ControllerBase
{
    private const string SemPerfil = "Você não é mais um professor ativo.";

    /// <summary>RF12: antecedência mínima para criar uma reserva que começa no próprio dia (não vale na alteração).</summary>
    private static readonly TimeSpan AntecedenciaMesmoDia = TimeSpan.FromHours(6);

    [HttpPost]
    [Authorize(Roles = Perfis.Professor)]
    public async Task<ActionResult<ReservaResponse>> Criar(ReservaRequest request)
    {
        await using var transacao = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);
        var professorId = User.UsuarioId();
        await TravarProfessor(professorId);
        if (!await AindaProfessor(professorId))
            return Proibido(SemPerfil);
        var sala = await TravarSala(request.SalaId!.Value);

        var agora = relogio.AgoraUtc;
        var reserva = new Reserva { Nome = "", Descricao = "", ProfessorId = professorId, CriadoEm = agora };
        var erro = await Preencher(reserva, request, sala, emAndamento: false);
        if (erro is not null)
            return erro;

        db.Reservas.Add(reserva);
        erro = await Salvar();
        if (erro is not null)
            return erro;
        await transacao.CommitAsync();

        return CreatedAtAction(nameof(Obter), new { id = reserva.Id }, await Resposta(reserva.Id));
    }

    /// <summary>
    /// RF15. Reserva em andamento pode ser alterada mantendo a data e o início, mas não se a sala dela estiver
    /// desativada: nesse caso, só cancelada.
    /// </summary>
    [HttpPut("{id:int}")]
    [Authorize(Roles = Perfis.Professor)]
    public async Task<ActionResult<ReservaResponse>> Alterar(int id, ReservaRequest request)
    {
        await using var transacao = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);
        var professorId = User.UsuarioId();
        await TravarProfessor(professorId);
        if (!await AindaProfessor(professorId))
            return Proibido(SemPerfil);
        var sala = await TravarSala(request.SalaId!.Value);

        var reserva = await TravarReserva(id);
        if (reserva is null)
            return NaoEncontrada();
        if (reserva.ProfessorId != professorId)
            return Proibido("Você só pode alterar as suas reservas.");
        if (reserva.Status == StatusReserva.CANCELADA)
            return Conflito("A reserva está cancelada e não pode ser alterada.");
        var agoraLocal = relogio.AgoraLocal;
        if (reserva.Encerrada(agoraLocal))
            return Conflito("A reserva já foi encerrada e não pode ser alterada.");
        if (reserva.Iniciada(agoraLocal) && !await db.Salas.AnyAsync(s => s.Id == reserva.SalaId && s.Ativa))
            return Conflito("A sala desta reserva está desativada: uma reserva em andamento não pode ser alterada, somente cancelada.");
        if (request.AtualizadoEm is { } lido && Microssegundos(lido) != Microssegundos(reserva.AtualizadoEm))
            return Conflito("A reserva foi alterada por outra pessoa. Recarregue os dados e tente novamente.");

        var erro = await Preencher(reserva, request, sala, reserva.Iniciada(agoraLocal));
        if (erro is not null)
            return erro;

        erro = await Salvar();
        if (erro is not null)
            return erro;
        await transacao.CommitAsync();

        return await Resposta(reserva.Id);
    }

    /// <summary>RF16: o professor cancela as próprias e o administrador qualquer uma. Repetir não muda nada.</summary>
    [HttpPost("{id:int}/cancelar")]
    [Authorize(Roles = $"{Perfis.Professor},{Perfis.Admin}")]
    public async Task<ActionResult<ReservaResponse>> Cancelar(int id)
    {
        await using var transacao = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);
        var reserva = await TravarReserva(id);
        if (reserva is null)
            return NaoEncontrada();
        if (!User.IsInRole(Perfis.Admin) && reserva.ProfessorId != User.UsuarioId())
            return Proibido("Você só pode cancelar as suas reservas.");

        if (reserva.Status == StatusReserva.CONFIRMADA)
        {
            if (reserva.Encerrada(relogio.AgoraLocal))
                return Conflito("A reserva já foi encerrada e não pode ser cancelada.");

            var agora = relogio.AgoraUtc;
            reserva.Status = StatusReserva.CANCELADA;
            reserva.CanceladaEm = agora;
            reserva.AtualizadoEm = agora;
            await db.SaveChangesAsync();
            await transacao.CommitAsync();
        }

        return await Resposta(id);
    }

    [HttpGet("{id:int}")]
    [Authorize(Roles = $"{Perfis.Professor},{Perfis.Admin}")]
    public async Task<ActionResult<ReservaResponse>> Obter(int id)
    {
        var reserva = await db.Reservas.ComDetalhes().SingleOrDefaultAsync(r => r.Id == id);
        return reserva is null ? NaoEncontrada() : ReservaResponse.De(reserva, relogio.AgoraLocal);
    }

    /// <summary>RF17 e RF34. O período é inclusivo e cada limite é opcional.</summary>
    [HttpGet("minhas")]
    [Authorize(Roles = Perfis.Professor)]
    public async Task<ActionResult<List<ReservaResponse>>> Minhas(
        [FromQuery] DateOnly? de, [FromQuery] DateOnly? ate,
        [FromQuery] StatusReserva? status, [FromQuery] int? salaId)
    {
        if (de > ate)
            return Invalido("A data final do período não pode ser anterior à inicial.");

        var professorId = User.UsuarioId();
        var query = db.Reservas.ComDetalhes().Where(r => r.ProfessorId == professorId);
        if (de is not null)
            query = query.Where(r => r.Data >= de);
        if (ate is not null)
            query = query.Where(r => r.Data <= ate);
        if (status is not null)
            query = query.Where(r => r.Status == status);
        if (salaId is not null)
            query = query.Where(r => r.SalaId == salaId);

        var reservas = await query.OrderBy(r => r.Data).ThenBy(r => r.HoraInicio).ThenBy(r => r.Id).ToListAsync();
        var agora = relogio.AgoraLocal;
        return reservas.Select(r => ReservaResponse.De(r, agora)).ToList();
    }

    private Task TravarProfessor(int professorId) => db.TravarAgendaProfessor(professorId);

    // O token foi validado antes da trava: o professor pode ter sido inativado ou rebaixado enquanto esperava.
    private Task<bool> AindaProfessor(int id) =>
        db.Usuarios.AnyAsync(u => u.Id == id && u.Perfil == Perfil.PROFESSOR && u.Status == StatusUsuario.ATIVO);

    // A mesma linha é atualizada na desativação e na mudança de capacidade, que assim esperam esta transação.
    private async Task<Sala?> TravarSala(int id) =>
        (await db.Salas.FromSql($"SELECT * FROM sala WHERE id = {id} FOR NO KEY UPDATE").ToListAsync()).SingleOrDefault();

    private async Task<Reserva?> TravarReserva(int id) =>
        (await db.Reservas.FromSql($"SELECT * FROM reserva WHERE id = {id} FOR UPDATE").ToListAsync()).SingleOrDefault();

    private async Task<ObjectResult?> Preencher(Reserva reserva, ReservaRequest request, Sala? sala, bool emAndamento)
    {
        var data = request.Data!.Value;
        var inicio = request.HoraInicio!.Value;
        var fim = request.HoraFim!.Value;
        var limite = request.LimiteParticipantes!.Value;
        var agora = relogio.AgoraLocal;

        if (sala is null || !sala.Ativa)
            return Invalido("Sala inválida ou desativada.");
        if (!await db.TiposAtividade.AnyAsync(t => t.Id == request.TipoAtividadeId))
            return Invalido("Tipo de atividade inválido.");
        if (inicio.Ticks % TimeSpan.TicksPerMinute != 0 || fim.Ticks % TimeSpan.TicksPerMinute != 0)
            return Invalido("Informe os horários em horas e minutos.");
        if (fim <= inicio)
            return Invalido("O horário de fim deve ser depois do início.");
        if (emAndamento)
        {
            if (data != reserva.Data || inicio != reserva.HoraInicio)
                return Invalido("A reserva está em andamento: a data e o início não podem mudar.");
            if (data.ToDateTime(fim) <= agora)
                return Invalido("O horário de fim deve ser no futuro.");
        }
        // Sem mudar data e início, uma reserva que ainda não começou continua editável.
        else if (reserva.Id == 0 || data != reserva.Data || inicio != reserva.HoraInicio)
        {
            if (data.ToDateTime(inicio) <= agora)
                return Invalido("A reserva deve começar em uma data e horário futuros.");
            if (reserva.Id == 0 && data == DateOnly.FromDateTime(agora) && data.ToDateTime(inicio) < agora + AntecedenciaMesmoDia)
                return Invalido("Para o mesmo dia, o início deve ser pelo menos 6 horas depois de agora.");
        }
        if (limite < 1 || limite > sala.Capacidade)
            return Invalido($"O limite de participantes deve estar entre 1 e {sala.Capacidade} (capacidade da sala).");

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

    private async Task<ObjectResult?> Salvar()
    {
        try
        {
            await db.SaveChangesAsync();
            return null;
        }
        catch (DbUpdateException ex) when (ex.IsConflitoDeSala())
        {
            return Conflito("A sala já está reservada nesse horário.");
        }
        catch (DbUpdateException ex) when (ex.IsConflitoDeProfessor())
        {
            return Conflito("Você já é responsável por outra reserva nesse horário.");
        }
        // Ex.: duas reservas trocando de sala entre si; a exclusion constraint faz uma esperar a outra.
        catch (Exception ex) when (ex.IsDeadlock())
        {
            return Conflito("Outra alteração simultânea impediu a gravação. Tente novamente.");
        }
    }

    private async Task<ReservaResponse> Resposta(int id) =>
        ReservaResponse.De(await db.Reservas.ComDetalhes().SingleAsync(r => r.Id == id), relogio.AgoraLocal);

    // Precisão do timestamp no PostgreSQL.
    private static long Microssegundos(DateTime data) => data.ToUniversalTime().Ticks / TimeSpan.TicksPerMicrosecond;

    private ObjectResult NaoEncontrada() => Problem("Reserva não encontrada.", statusCode: StatusCodes.Status404NotFound);
    private ObjectResult Proibido(string detalhe) => Problem(detalhe, statusCode: StatusCodes.Status403Forbidden);
    private ObjectResult Conflito(string detalhe) => Problem(detalhe, statusCode: StatusCodes.Status409Conflict);
    private ObjectResult Invalido(string detalhe) => Problem(detalhe, statusCode: StatusCodes.Status400BadRequest);
}

/// <summary>Lista fixa de tipos de atividade.</summary>
[ApiController]
[Route("api/tipos-atividade")]
[Authorize]
public class TiposAtividadeController(AppDbContext db) : ControllerBase
{
    [HttpGet]
    public Task<List<TipoAtividadeResponse>> Listar() =>
        db.TiposAtividade.OrderBy(t => t.Nome).Select(t => new TipoAtividadeResponse(t.Id, t.Nome)).ToListAsync();
}
