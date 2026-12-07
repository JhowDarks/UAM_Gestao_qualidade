using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Uam.Api.Auth;
using Uam.Api.Domain;

namespace Uam.Tests;

public class TokenServiceTests
{
    [Fact]
    public void Token_identifica_o_usuario_sem_carregar_perfil_nem_dados_pessoais()
    {
        var opcoes = new JwtOptions { Key = new string('k', 40), ExpiracaoMinutos = 15 };
        var usuario = new Usuario { Id = 42, Nome = "Ana", Email = "ana@uam.local", Perfil = Perfil.ADMIN };

        var (token, expiraEm) = new TokenService(Options.Create(opcoes)).Gerar(usuario);

        var jwt = new JsonWebToken(token);
        Assert.Equal("42", jwt.Subject);
        Assert.Equal("uam-reservas", jwt.Issuer);
        Assert.Contains("uam-reservas", jwt.Audiences);
        Assert.Equal("HS256", jwt.Alg);
        Assert.InRange(expiraEm, DateTime.UtcNow.AddMinutes(14), DateTime.UtcNow.AddMinutes(15));
        Assert.DoesNotContain(jwt.Claims, c => c.Type is "role" or "email" or "name");
    }
}
