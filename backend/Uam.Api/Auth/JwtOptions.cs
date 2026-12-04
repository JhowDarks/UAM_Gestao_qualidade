using System.Text;
using Microsoft.IdentityModel.Tokens;

namespace Uam.Api.Auth;

public class JwtOptions
{
    public string Key { get; set; } = "";
    public string Issuer { get; set; } = "uam-reservas";
    public string Audience { get; set; } = "uam-reservas";
    public int ExpiracaoMinutos { get; set; } = 480;

    public SymmetricSecurityKey SigningKey => new(Encoding.UTF8.GetBytes(Key));
}
