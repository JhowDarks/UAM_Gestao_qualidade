using System.Security.Claims;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Uam.Api.Domain;

namespace Uam.Api.Auth;

public class TokenService(IOptions<JwtOptions> options)
{
    public (string Token, DateTime ExpiraEm) Gerar(Usuario usuario)
    {
        var jwt = options.Value;
        var expiraEm = DateTime.UtcNow.AddMinutes(jwt.ExpiracaoMinutos);
        var token = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = jwt.Issuer,
            Audience = jwt.Audience,
            Expires = expiraEm,
            Subject = new ClaimsIdentity([new Claim(JwtRegisteredClaimNames.Sub, usuario.Id.ToString())]),
            SigningCredentials = new SigningCredentials(jwt.SigningKey, SecurityAlgorithms.HmacSha256),
        });
        return (token, expiraEm);
    }
}
