using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.JsonWebTokens;
using Uam.Api.Repositories;
using Uam.Api.Domain.Repository;

namespace Uam.Api.Auth;

public static class UsuarioAtualValidator
{
    /// <summary>
    /// O token só identifica o usuário. Status e perfil são lidos do banco a cada requisição,
    /// para que inativação ou troca de perfil tenham efeito imediato.
    /// </summary>
    public static async Task ValidarAsync(TokenValidatedContext context)
    {
        var usuarios = context.HttpContext.RequestServices.GetRequiredService<IUsuarioRepository>();
        var sub = context.Principal?.FindFirstValue(JwtRegisteredClaimNames.Sub);
        var usuario = int.TryParse(sub, out var id)
            ? await usuarios.ObterSemRastreioAsync(id)
            : null;

        if (usuario is null || !usuario.PodeAcessar)
        {
            context.Fail("Usuário sem acesso.");
            return;
        }

        ((ClaimsIdentity)context.Principal!.Identity!).AddClaim(new Claim(ClaimTypes.Role, usuario.Perfil.ToString()));
    }

    public static int UsuarioId(this ClaimsPrincipal principal) =>
        int.Parse(principal.FindFirstValue(JwtRegisteredClaimNames.Sub)!);
}
