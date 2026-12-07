using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Uam.Api.Domain;

namespace Uam.Api.Data;

public class AdminOptions
{
    public string Nome { get; set; } = "Administrador";
    public string Email { get; set; } = "";
    public string Senha { get; set; } = "";
}

public static class AdminSeeder
{
    /// <summary>
    /// Cria o administrador base somente se não houver nenhum administrador ativo.
    /// Não altera contas existentes (nem a senha).
    /// </summary>
    public static async Task SeedAsync(AppDbContext db, IPasswordHasher<Usuario> hasher, AdminOptions options, ILogger logger)
    {
        if (string.IsNullOrWhiteSpace(options.Email) || string.IsNullOrWhiteSpace(options.Senha))
            throw new InvalidOperationException("Configure Admin__Email e Admin__Senha.");

        if (await db.Usuarios.AnyAsync(u => u.Perfil == Perfil.ADMIN && u.Status == StatusUsuario.ATIVO))
            return;

        var email = Usuario.NormalizarEmail(options.Email);
        if (await db.Usuarios.AnyAsync(u => u.Email == email))
        {
            logger.LogWarning("Não há administrador ativo e o e-mail do administrador base já está em uso; nada foi alterado. Configure outro Admin__Email.");
            return;
        }

        var agora = DateTime.UtcNow;
        var admin = new Usuario
        {
            Nome = options.Nome,
            Email = email,
            Perfil = Perfil.ADMIN,
            CriadoEm = agora,
            AtualizadoEm = agora,
        };
        admin.SenhaHash = hasher.HashPassword(admin, options.Senha);
        db.Usuarios.Add(admin);
        await db.SaveChangesAsync();
    }
}
