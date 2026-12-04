using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Uam.Api.Contracts;
using Uam.Api.Data;
using Uam.Api.Domain;

namespace Uam.Api.Controllers;

/// <summary>RF06–RF09 e RF32: salas. Consulta para qualquer usuário logado; alterações só para o administrador.</summary>
[ApiController]
[Route("api/salas")]
[Authorize]
public class SalasController(AppDbContext db) : ControllerBase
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

    /// <summary>RF07. Não muda a situação da sala (ver desativar e reativar).</summary>
    [HttpPut("{id:int}")]
    [Authorize(Roles = Perfis.Admin)]
    public async Task<ActionResult<SalaResponse>> Alterar(int id, SalaRequest request)
    {
        var sala = await db.Salas.Include(s => s.TipoSala).SingleOrDefaultAsync(s => s.Id == id);
        if (sala is null)
            return NaoEncontrada();
        if (request.AtualizadoEm is { } lido && Microssegundos(lido) != Microssegundos(sala.AtualizadoEm))
            return Desatualizada();

        var erro = await Preencher(sala, request, DateTime.UtcNow);
        if (erro is not null)
            return erro;

        erro = await Salvar();
        return erro is not null ? erro : SalaResponse.De(sala);
    }

    [HttpPost("{id:int}/desativar")]
    [Authorize(Roles = Perfis.Admin)]
    public Task<ActionResult<SalaResponse>> Desativar(int id) => DefinirSituacao(id, ativa: false);

    [HttpPost("{id:int}/reativar")]
    [Authorize(Roles = Perfis.Admin)]
    public Task<ActionResult<SalaResponse>> Reativar(int id) => DefinirSituacao(id, ativa: true);

    /// <summary>
    /// UPDATE condicional: pedidos simultâneos continuam idempotentes (só um grava) e, ao mudar
    /// atualizado_em, invalidam as edições em andamento.
    /// </summary>
    private async Task<ActionResult<SalaResponse>> DefinirSituacao(int id, bool ativa)
    {
        var agora = DateTime.UtcNow;
        await db.Salas.Where(s => s.Id == id && s.Ativa != ativa)
            .ExecuteUpdateAsync(u => u.SetProperty(s => s.Ativa, ativa).SetProperty(s => s.AtualizadoEm, agora));

        return await Obter(id);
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
