using Uam.Api.Contracts;
using Uam.Api.Services;

namespace Uam.Api.Domain.Service;

public interface IUsuarioService
{
    Task<List<UsuarioResponse>> ListarAsync(string? busca, Perfil? perfil, StatusUsuario? status);
    Task<List<ProfessorResumoResponse>> ListarProfessoresAsync();
    Task<Resultado<UsuarioResponse>> ObterAsync(int id);
    Task<Resultado<DesativacaoResponse>> PreverDesativacaoAsync(int id);
    Task<Resultado<UsuarioAtualizadoResponse>> AtualizarAsync(int id, AtualizarUsuarioRequest request, int autorId);
}
