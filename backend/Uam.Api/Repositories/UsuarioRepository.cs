using Microsoft.EntityFrameworkCore;
using Uam.Api.Data;
using Uam.Api.Domain;

namespace Uam.Api.Repositories;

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
    void Adicionar(Usuario usuario);
    /// <summary>Advisory lock (até o fim da transação) que serializa as edições de usuários.</summary>
    Task TravarEdicaoAsync();
}

public sealed class UsuarioRepository(AppDbContext db) : IUsuarioRepository
{
    /// <summary>Chave do advisory lock do PostgreSQL que serializa as edições de usuários.</summary>
    private const long TravaEdicaoUsuarios = 0x55414D01;

    public Task<List<Usuario>> ListarAsync(string? busca, Perfil? perfil, StatusUsuario? status)
    {
        var query = db.Usuarios.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(busca))
        {
            var termo = busca.Trim().ToLower();
            query = query.Where(u => u.Nome.ToLower().Contains(termo) || u.Email.Contains(termo));
        }
        if (perfil is not null)
            query = query.Where(u => u.Perfil == perfil);
        if (status is not null)
            query = query.Where(u => u.Status == status);

        return query.OrderBy(u => u.Nome).ThenBy(u => u.Id).ToListAsync();
    }

    public Task<Usuario?> ObterSemRastreioAsync(int id) =>
        db.Usuarios.AsNoTracking().SingleOrDefaultAsync(u => u.Id == id);

    public Task<Usuario> ObterAtualSemRastreioAsync(int id) =>
        db.Usuarios.AsNoTracking().SingleAsync(u => u.Id == id);

    public Task<Usuario?> ObterRastreadoAsync(int id) => db.Usuarios.SingleOrDefaultAsync(u => u.Id == id);

    public Task<Usuario?> ObterPorEmailComSolicitacoesAsync(string email) =>
        db.Usuarios.Include(u => u.Solicitacoes).SingleOrDefaultAsync(u => u.Email == email);

    public Task<bool> ExisteAsync(int id) => db.Usuarios.AnyAsync(u => u.Id == id);

    public Task<bool> ExisteEmailAsync(string email, int? ignorarId = null) =>
        db.Usuarios.AnyAsync(u => u.Email == email && (ignorarId == null || u.Id != ignorarId));

    public Task<bool> EhAdminAtivoAsync(int id) =>
        db.Usuarios.AnyAsync(u => u.Id == id && u.Perfil == Perfil.ADMIN && u.Status == StatusUsuario.ATIVO);

    public Task<bool> EhProfessorAtivoAsync(int id) =>
        db.Usuarios.AnyAsync(u => u.Id == id && u.Perfil == Perfil.PROFESSOR && u.Status == StatusUsuario.ATIVO);

    public void Adicionar(Usuario usuario) => db.Usuarios.Add(usuario);

    public Task TravarEdicaoAsync() =>
        db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock({TravaEdicaoUsuarios})");
}
