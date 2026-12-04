using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.EntityFrameworkCore;
using Uam.Api.Auth;
using Uam.Api.Contracts;
using Uam.Api.Data;
using Uam.Api.Domain;

namespace Uam.Api.Controllers;

/// <summary>RF02: análise das solicitações de perfil.</summary>
[ApiController]
[Route("api/solicitacoes")]
[Authorize(Roles = Perfis.Admin)]
public class SolicitacoesController(AppDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<List<SolicitacaoResponse>> Listar([FromQuery] StatusSolicitacao? status)
    {
        var query = db.Solicitacoes.AsNoTracking();
        if (status is not null)
            query = query.Where(s => s.Status == status);

        return await query
            .OrderByDescending(s => s.SolicitadoEm)
            .Select(s => new SolicitacaoResponse(
                s.Id, s.UsuarioId, s.Usuario.Nome, s.Usuario.Email, s.PerfilSolicitado, s.Status,
                s.Justificativa, s.SolicitadoEm, s.AnalisadoEm, s.AnalisadoPor != null ? s.AnalisadoPor.Nome : null))
            .ToListAsync();
    }

    [HttpPost("{id:int}/aprovar")]
    public Task<IActionResult> Aprovar(int id, [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] AnaliseRequest? request) =>
        Analisar(id, StatusSolicitacao.APROVADA, request?.Justificativa);

    [HttpPost("{id:int}/rejeitar")]
    public Task<IActionResult> Rejeitar(int id, [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] AnaliseRequest? request) =>
        Analisar(id, StatusSolicitacao.REJEITADA, request?.Justificativa);

    private async Task<IActionResult> Analisar(int id, StatusSolicitacao decisao, string? justificativa)
    {
        var solicitacao = await db.Solicitacoes.Include(s => s.Usuario).SingleOrDefaultAsync(s => s.Id == id);
        if (solicitacao is null)
            return Problem("Solicitação não encontrada.", statusCode: StatusCodes.Status404NotFound);
        if (solicitacao.Status != StatusSolicitacao.PENDENTE)
            return JaAnalisada();

        var agora = DateTime.UtcNow;
        solicitacao.Status = decisao;
        solicitacao.Justificativa = string.IsNullOrWhiteSpace(justificativa) ? null : justificativa.Trim();
        solicitacao.AnalisadoPorId = User.UsuarioId();
        solicitacao.AnalisadoEm = agora;

        if (decisao == StatusSolicitacao.APROVADA)
        {
            solicitacao.Usuario.Perfil = solicitacao.PerfilSolicitado;
            solicitacao.Usuario.AtualizadoEm = agora;
        }

        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            return JaAnalisada();
        }

        return NoContent();
    }

    private ObjectResult JaAnalisada() => Problem("Solicitação já analisada.", statusCode: StatusCodes.Status409Conflict);
}
