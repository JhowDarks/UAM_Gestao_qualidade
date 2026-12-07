using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Uam.Api.Auth;
using Uam.Api.Contracts;
using Uam.Api.Domain;
using Uam.Api.Services;
using Uam.Api.Domain.Service;

namespace Uam.Api.Controllers;

/// <summary>RF02: análise das solicitações de perfil.</summary>
[ApiController]
[Route("api/solicitacoes")]
[Authorize(Roles = Perfis.Admin)]
public class SolicitacoesController(ISolicitacaoService solicitacoes) : ApiControllerBase
{
    [HttpGet]
    public Task<List<SolicitacaoResponse>> Listar([FromQuery] StatusSolicitacao? status) => solicitacoes.ListarAsync(status);

    [HttpPost("{id:int}/aprovar")]
    public Task<IActionResult> Aprovar(int id, [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] AnaliseRequest? request) =>
        Analisar(id, StatusSolicitacao.APROVADA, request?.Justificativa);

    [HttpPost("{id:int}/rejeitar")]
    public Task<IActionResult> Rejeitar(int id, [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] AnaliseRequest? request) =>
        Analisar(id, StatusSolicitacao.REJEITADA, request?.Justificativa);

    private async Task<IActionResult> Analisar(int id, StatusSolicitacao decisao, string? justificativa) =>
        SemConteudo(await solicitacoes.AnalisarAsync(id, decisao, justificativa, User.UsuarioId()));
}
