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

    [HttpGet("me")]
    [Authorize]
    public Task<UsuarioResponse> Me() => auth.ObterAtualAsync(User.UsuarioId());
}
