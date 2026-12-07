using System.ComponentModel.DataAnnotations;
using System.Data;
using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Uam.Api.Contracts;
using Uam.Api.Data;
using Uam.Api.Domain;

namespace Uam.Api.Controllers;

/// <summary>RF06–RF10, RF18 e RF32: salas. Consulta para qualquer usuário logado; alterações só para o administrador.</summary>
[ApiController]
[Route("api/salas")]
[Authorize]
public class SalasController(AppDbContext db, Relogio relogio) : ControllerBase
{
    /// <summary>Quem não é administrador vê somente salas ativas; o filtro <c>ativa</c> é ignorado.</summary>
    [HttpGet]
    public async Task<List<SalaResponse>> Listar(
        [FromQuery, SemCaractereNulo] string? nome, [FromQuery] int? tipoSalaId,
        [FromQuery] int? capacidadeMinima, [FromQuery] bool? ativa)
    {
        var query = db.Salas.AsNoTracking().Include(s => s.TipoSala).AsQueryable();
        if (!User.IsInRole(Perfis.Admin))
            query = query.Where(s => s.Ativa);
        else if (ativa is not null)
            query = query.Where(s => s.Ativa == ativa);

        if (!string.IsNullOrWhiteSpace(nome))
        {
            var termo = nome.Trim().ToLower();
            query = query.Where(s => s.Nome.ToLower().Contains(termo));
        }
        if (tipoSalaId is not null)
            query = query.Where(s => s.TipoSalaId == tipoSalaId);
        if (capacidadeMinima is not null)
            query = query.Where(s => s.Capacidade >= capacidadeMinima);

        var salas = await query.OrderBy(s => s.Nome).ThenBy(s => s.Id).ToListAsync();
        return salas.Select(SalaResponse.De).ToList();
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<SalaResponse>> Obter(int id)
    {
        var sala = await db.Salas.AsNoTracking().Include(s => s.TipoSala).SingleOrDefaultAsync(s => s.Id == id);
        return sala is null || (!sala.Ativa && !User.IsInRole(Perfis.Admin)) ? NaoEncontrada() : SalaResponse.De(sala);
    }

    /// <summary>RF10: salas ativas sem reserva confirmada no período.</summary>
    [HttpGet("disponibilidade")]
    [Authorize(Roles = $"{Perfis.Professor},{Perfis.Admin}")]
    public async Task<ActionResult<List<SalaResponse>>> Disponibilidade(
        [FromQuery, Required] DateOnly? data, [FromQuery, Required] TimeOnly? horaInicio,
        [FromQuery, Required] TimeOnly? horaFim, [FromQuery] int? tipoSalaId,
        [FromQuery] int? capacidadeMinima, [FromQuery] int? ignorarReservaId)
    {
        var (dia, inicio, fim) = (data!.Value, horaInicio!.Value, horaFim!.Value);
        if (fim <= inicio)
            return Problem("O horário de fim deve ser depois do início.", statusCode: StatusCodes.Status400BadRequest);

        // ignorarReservaId: na alteração, a própria reserva não ocupa a sala.
        var ocupadas = db.Reservas.Ocupando(dia, inicio, fim).Where(r => r.Id != ignorarReservaId);
        var query = db.Salas.AsNoTracking().Include(s => s.TipoSala)
            .Where(s => s.Ativa && !ocupadas.Any(r => r.SalaId == s.Id));
        if (tipoSalaId is not null)
            query = query.Where(s => s.TipoSalaId == tipoSalaId);
        if (capacidadeMinima is not null)
            query = query.Where(s => s.Capacidade >= capacidadeMinima);

        var salas = await query.OrderBy(s => s.Nome).ThenBy(s => s.Id).ToListAsync();
        return salas.Select(SalaResponse.De).ToList();
    }

    /// <summary>RF18: reservas confirmadas da sala na data.</summary>
    [HttpGet("{id:int}/agenda")]
    [Authorize(Roles = $"{Perfis.Professor},{Perfis.Admin}")]
    public async Task<ActionResult<List<ReservaResponse>>> Agenda(int id, [FromQuery, Required] DateOnly? data)
    {
        if (!await db.Salas.AnyAsync(s => s.Id == id && (s.Ativa || User.IsInRole(Perfis.Admin))))
            return NaoEncontrada();

        var reservas = await db.Reservas.ComDetalhes()
            .Where(r => r.SalaId == id && r.Data == data && r.Status == StatusReserva.CONFIRMADA)
            .OrderBy(r => r.HoraInicio)
            .ToListAsync();
        var agora = relogio.AgoraLocal;
        return reservas.Select(r => ReservaResponse.De(r, agora)).ToList();
    }

    /// <summary>Quantas reservas a desativação cancelaria agora (para a confirmação na tela).</summary>
    [HttpGet("{id:int}/desativacao")]
    [Authorize(Roles = Perfis.Admin)]
    public async Task<ActionResult<DesativacaoResponse>> PreverDesativacao(int id)
    {
        if (!await db.Salas.AnyAsync(s => s.Id == id))
            return NaoEncontrada();

        return new DesativacaoResponse(await db.Reservas.Futuras(relogio.AgoraLocal).CountAsync(r => r.SalaId == id));
    }

    [HttpPost]
    [Authorize(Roles = Perfis.Admin)]
    public async Task<ActionResult<SalaResponse>> Cadastrar(SalaRequest request)
    {
        var agora = DateTime.UtcNow;
        var sala = new Sala { Nome = "", Localizacao = "", CriadoEm = agora };
        var erro = await Preencher(sala, request, agora);
        if (erro is not null)
            return erro;

        db.Salas.Add(sala);
        erro = await Salvar();
        return erro is not null ? erro : CreatedAtAction(nameof(Obter), new { id = sala.Id }, SalaResponse.De(sala));
    }

    /// <summary>
    /// RF07. Não muda a situação da sala (ver desativar e reativar). A capacidade não pode ficar abaixo do limite
    /// de uma reserva futura; a trava na linha da sala impede que outra reserva nasça durante a verificação.
    /// </summary>
    [HttpPut("{id:int}")]
    [Authorize(Roles = Perfis.Admin)]
    public async Task<ActionResult<SalaResponse>> Alterar(int id, SalaRequest request)
    {
        await using var transacao = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);
        await db.Database.ExecuteSqlAsync($"SELECT 1 FROM sala WHERE id = {id} FOR NO KEY UPDATE");

        var sala = await db.Salas.Include(s => s.TipoSala).SingleOrDefaultAsync(s => s.Id == id);
        if (sala is null)
            return NaoEncontrada();
        if (request.AtualizadoEm is { } lido && Microssegundos(lido) != Microssegundos(sala.AtualizadoEm))
            return Desatualizada();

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
    [HttpPost("{id:int}/desativar")]
    [Authorize(Roles = Perfis.Admin)]
    public async Task<ActionResult<SalaDesativadaResponse>> Desativar(int id)
    {
        await using var transacao = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);
        var canceladas = 0;
        if (await DefinirSituacao(id, ativa: false))
        {
            // Lido depois da trava: o pedido pode ter esperado outra transação.
            canceladas = await db.Reservas.Futuras(relogio.AgoraLocal).Where(r => r.SalaId == id)
                .CancelarTodas(relogio.AgoraUtc);
        }
        await transacao.CommitAsync();

        var sala = await db.Salas.AsNoTracking().Include(s => s.TipoSala).SingleOrDefaultAsync(s => s.Id == id);
        return sala is null
            ? NaoEncontrada()
            : new SalaDesativadaResponse(sala.Id, sala.Nome, sala.TipoSalaId, sala.TipoSala.Nome, sala.Capacidade,
                sala.Localizacao, sala.Ativa, sala.CriadoEm, sala.AtualizadoEm, canceladas);
    }

    /// <summary>Reativar não restaura as reservas canceladas.</summary>
    [HttpPost("{id:int}/reativar")]
    [Authorize(Roles = Perfis.Admin)]
    public async Task<ActionResult<SalaResponse>> Reativar(int id)
    {
        await DefinirSituacao(id, ativa: true);
        return await Obter(id);
    }

    /// <summary>
    /// UPDATE condicional: pedidos simultâneos continuam idempotentes (só um grava) e, ao mudar
    /// atualizado_em, invalidam as edições em andamento. Devolve se a situação mudou.
    /// </summary>
    private async Task<bool> DefinirSituacao(int id, bool ativa)
    {
        var agora = DateTime.UtcNow;
        return await db.Salas.Where(s => s.Id == id && s.Ativa != ativa)
            .ExecuteUpdateAsync(u => u.SetProperty(s => s.Ativa, ativa).SetProperty(s => s.AtualizadoEm, agora)) > 0;
    }

    private async Task<ObjectResult?> Preencher(Sala sala, SalaRequest request, DateTime agora)
    {
        var tipo = await db.TiposSala.SingleOrDefaultAsync(t => t.Id == request.TipoSalaId);
        if (tipo is null)
            return Problem("Tipo de sala inválido.", statusCode: StatusCodes.Status400BadRequest);

        var nome = request.Nome.Trim();
        var nomeMinusculo = nome.ToLower();
        if (await db.Salas.AnyAsync(s => s.Id != sala.Id && s.Nome.ToLower() == nomeMinusculo))
            return NomeEmUso();

        sala.Nome = nome;
        sala.TipoSala = tipo;
        sala.TipoSalaId = tipo.Id;
        sala.Capacidade = request.Capacidade!.Value;
        sala.Localizacao = request.Localizacao.Trim();
        sala.AtualizadoEm = agora;
        return null;
    }

    private async Task<ObjectResult?> ReservasAcimaDe(int salaId, int capacidade)
    {
        var reservas = await db.Reservas.Futuras(relogio.AgoraLocal)
            .Where(r => r.SalaId == salaId && r.LimiteParticipantes > capacidade)
            .OrderBy(r => r.Data).ThenBy(r => r.HoraInicio)
            .Select(r => new ReservaImpeditiva(r.Id, r.Nome, r.Data, r.HoraInicio, r.LimiteParticipantes))
            .ToListAsync();
        if (reservas.Count == 0)
            return null;

        var lista = string.Join("; ", reservas.Take(5).Select(r => string.Create(CultureInfo.InvariantCulture,
            $"“{r.Nome}” em {r.Data:dd'/'MM'/'yyyy} às {r.HoraInicio:HH':'mm} (limite {r.LimiteParticipantes})")));
        if (reservas.Count > 5)
            lista += $"; e mais {reservas.Count - 5}";

        var erro = Problem($"Não é possível reduzir a capacidade para {capacidade}. Reservas futuras com limite maior: {lista}.",
            statusCode: StatusCodes.Status409Conflict);
        ((ProblemDetails)erro.Value!).Extensions["reservas"] = reservas;
        return erro;
    }

    private async Task<ObjectResult?> Salvar()
    {
        try
        {
            await db.SaveChangesAsync();
            return null;
        }
        catch (DbUpdateConcurrencyException)
        {
            return Desatualizada();
        }
        catch (DbUpdateException ex) when (ex.IsNomeSalaDuplicado())
        {
            return NomeEmUso();
        }
    }

    // Precisão do timestamp no PostgreSQL.
    private static long Microssegundos(DateTime data) => data.ToUniversalTime().Ticks / TimeSpan.TicksPerMicrosecond;

    private ObjectResult NaoEncontrada() => Problem("Sala não encontrada.", statusCode: StatusCodes.Status404NotFound);
    private ObjectResult NomeEmUso() => Problem("Já existe uma sala com esse nome.", statusCode: StatusCodes.Status409Conflict);
    private ObjectResult Desatualizada() => Problem(
        "A sala foi alterada por outra pessoa. Recarregue os dados e tente novamente.",
        statusCode: StatusCodes.Status409Conflict);
}

/// <summary>Lista fixa de tipos de sala.</summary>
[ApiController]
[Route("api/tipos-sala")]
[Authorize]
public class TiposSalaController(AppDbContext db) : ControllerBase
{
    [HttpGet]
    public Task<List<TipoSalaResponse>> Listar() =>
        db.TiposSala.OrderBy(t => t.Nome).Select(t => new TipoSalaResponse(t.Id, t.Nome)).ToListAsync();
}
