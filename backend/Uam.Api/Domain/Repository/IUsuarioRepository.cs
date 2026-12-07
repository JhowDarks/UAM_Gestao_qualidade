namespace Uam.Api.Domain.Repository;

public interface IUsuarioRepository
{
    Task<List<Usuario>> ListarAsync(string? busca, Perfil? perfil, StatusUsuario? status);
    Task<Usuario?> ObterSemRastreioAsync(int id);
    /// <summary>Lança se não existir.</summary>
    Task<Usuario> ObterAtualSemRastreioAsync(int id);
    Task<Usuario?> ObterRastreadoAsync(int id);
    Task<Usuario?> ObterPorEmailComSolicitacoesAsync(string email);
    Task<bool> ExisteAsync(int id);
    Task<bool> ExisteEmailAsync(string email, int? ignorarId = null);
    Task<bool> EhAdminAtivoAsync(int id);
    Task<bool> EhProfessorAtivoAsync(int id);
    Task<bool> PodeInscreverAsync(int id);
    Task<List<Usuario>> ListarProfessoresAtivosAsync();
    void Adicionar(Usuario usuario);
    /// <summary>Advisory lock (até o fim da transação) que serializa as edições de usuários.</summary>
    Task TravarEdicaoAsync();
}
