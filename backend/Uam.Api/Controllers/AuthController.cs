using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Uam.Api.Auth;
using Uam.Api.Contracts;
using Uam.Api.Services;
using Uam.Api.Domain.Service;

namespace Uam.Api.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController(IAuthService auth) : ApiControllerBase
{
    [HttpPost("registro")]
    [AllowAnonymous]
    public async Task<ActionResult<UsuarioResponse>> Registrar(RegistroRequest request)
    {
        var resultado = await auth.RegistrarAsync(request);
        return resultado.Erro is { } erro ? Problema(erro) : StatusCode(StatusCodes.Status201Created, resultado.Valor);
    }

    [HttpPost("login")]
    [AllowAnonymous]
    public async Task<ActionResult<LoginResponse>> Login(LoginRequest request) => Resposta(await auth.LoginAsync(request));

    /// <summary>RF26: a resposta é sempre a mesma, exista ou não a conta.</summary>
    [HttpPost("recuperar-senha")]
    [AllowAnonymous]
    public async Task<ActionResult<MensagemResponse>> RecuperarSenha(RecuperarSenhaRequest request)
    {
        await auth.PedirNovaSenhaAsync(request);
        return Accepted(new MensagemResponse(
            "Se o e-mail estiver cadastrado, o administrador foi avisado e vai definir uma nova senha."));
    }

    [HttpGet("me")]
    [Authorize]
    public Task<UsuarioResponse> Me() => auth.ObterAtualAsync(User.UsuarioId());
}
