using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Uam.Api.Auth;
using Uam.Api.Contracts;
using Uam.Api.Domain;
using Uam.Api.Domain.Service;

namespace Uam.Api.Controllers;

/// <summary>RF27: o próprio usuário exclui a conta.</summary>
[ApiController]
[Route("api/conta")]
[Authorize]
public class ContaController(IUsuarioService usuarios) : ApiControllerBase
{
    [HttpGet("exclusao")]
    [Authorize(Roles = $"{Perfis.Aluno},{Perfis.Professor}")]
    public async Task<ActionResult<ExclusaoResponse>> PreverExclusao() =>
        Resposta(await usuarios.PreverExclusaoAsync(User.UsuarioId()));

    [HttpPost("excluir")]
    public async Task<IActionResult> Excluir(ExcluirContaRequest request) =>
        SemConteudo((await usuarios.ExcluirPropriaContaAsync(User.UsuarioId(), request.Senha)).Erro);
}
