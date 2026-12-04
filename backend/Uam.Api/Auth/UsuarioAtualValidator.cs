using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.JsonWebTokens;
using Uam.Api.Data;

namespace Uam.Api.Auth;

public static class UsuarioAtualValidator
{
    /// <summary>
    /// O token só identifica o usuário. Status e perfil são lidos do banco a cada requisição,
    /// para que inativação ou troca de perfil tenham efeito imediato.
    /// </summary>
    public static async Task ValidarAsync(TokenValidatedContext context)
    {
        var db = context.HttpContext.RequestServices.GetRequiredService<AppDbContext>();
        var sub = context.Principal?.FindFirstValue(JwtRegisteredClaimNames.Sub);
        var usuario = int.TryParse(sub, out var id)
            ? await db.Usuarios.AsNoTracking().SingleOrDefaultAsync(u => u.Id == id)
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
