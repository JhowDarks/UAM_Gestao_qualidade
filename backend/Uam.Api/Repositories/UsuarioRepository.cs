using Microsoft.EntityFrameworkCore;
using Uam.Api.Data;
using Uam.Api.Domain;
using Uam.Api.Domain.Repository;

namespace Uam.Api.Repositories;

public sealed class UsuarioRepository(AppDbContext db) : IUsuarioRepository
{
    /// <summary>Chave do advisory lock do PostgreSQL que serializa as edições de usuários.</summary>
    private const long TravaEdicaoUsuarios = 0x55414D01;

    public Task<List<Usuario>> ListarAsync(string? busca, Perfil? perfil, StatusUsuario? status)
    {
        // Contas excluídas não aparecem na gestão de usuários.
        var query = db.Usuarios.AsNoTracking().Where(u => u.Status != StatusUsuario.EXCLUIDO);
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

    public Task<bool> PodeInscreverAsync(int id) =>
        db.Usuarios.AnyAsync(u => u.Id == id && u.Status == StatusUsuario.ATIVO
            && (u.Perfil == Perfil.ALUNO || u.Perfil == Perfil.PROFESSOR));

    public Task<List<Usuario>> ListarProfessoresAtivosAsync() =>
        db.Usuarios.AsNoTracking().Where(u => u.Perfil == Perfil.PROFESSOR && u.Status == StatusUsuario.ATIVO)
            .OrderBy(u => u.Nome).ThenBy(u => u.Id).ToListAsync();

    public void Adicionar(Usuario usuario) => db.Usuarios.Add(usuario);

    public Task TravarEdicaoAsync() =>
        db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock({TravaEdicaoUsuarios})");
}
