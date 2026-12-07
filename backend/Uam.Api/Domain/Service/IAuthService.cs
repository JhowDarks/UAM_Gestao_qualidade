using Microsoft.AspNetCore.Identity;
using Uam.Api.Auth;
using Uam.Api.Contracts;
using Uam.Api.Services;

namespace Uam.Api.Domain.Service;

public interface IAuthService
{
    Task<Resultado<UsuarioResponse>> RegistrarAsync(RegistroRequest request);
    Task<Resultado<LoginResponse>> LoginAsync(LoginRequest request);
    Task<UsuarioResponse> ObterAtualAsync(int id);
    Task PedirNovaSenhaAsync(RecuperarSenhaRequest request);
}
