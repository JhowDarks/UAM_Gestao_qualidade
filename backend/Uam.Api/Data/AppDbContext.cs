using Microsoft.EntityFrameworkCore;
using Uam.Api.Domain;

namespace Uam.Api.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Usuario> Usuarios => Set<Usuario>();
    public DbSet<SolicitacaoPerfil> Solicitacoes => Set<SolicitacaoPerfil>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        builder.Entity<Usuario>(e =>
        {
            e.ToTable("usuario", t =>
            {
                t.HasCheckConstraint("ck_usuario_perfil", "perfil IN ('PENDENTE','ADMIN','PROFESSOR','ALUNO')");
                t.HasCheckConstraint("ck_usuario_status", "status IN ('ATIVO','INATIVO','EXCLUIDO')");
            });
            e.Property(u => u.Id).HasColumnName("id");
            e.Property(u => u.Nome).HasColumnName("nome").HasMaxLength(150);
            e.Property(u => u.Email).HasColumnName("email").HasMaxLength(254);
            e.Property(u => u.SenhaHash).HasColumnName("senha_hash");
            e.Property(u => u.Perfil).HasColumnName("perfil").HasConversion<string>().HasMaxLength(20);
            e.Property(u => u.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(20);
            e.Property(u => u.CriadoEm).HasColumnName("criado_em");
            e.Property(u => u.AtualizadoEm).HasColumnName("atualizado_em");
            e.Property(u => u.ExcluidoEm).HasColumnName("excluido_em");
            e.HasIndex(u => u.Email).IsUnique().HasDatabaseName("ux_usuario_email");
        });

        builder.Entity<SolicitacaoPerfil>(e =>
        {
            e.ToTable("solicitacao_perfil", t =>
            {
                t.HasCheckConstraint("ck_solicitacao_perfil", "perfil_solicitado IN ('PROFESSOR','ALUNO')");
                t.HasCheckConstraint("ck_solicitacao_status", "status IN ('PENDENTE','APROVADA','REJEITADA')");
            });
            e.Property(s => s.Id).HasColumnName("id");
            e.Property(s => s.UsuarioId).HasColumnName("usuario_id");
            e.Property(s => s.AnalisadoPorId).HasColumnName("analisado_por");
            e.Property(s => s.PerfilSolicitado).HasColumnName("perfil_solicitado").HasConversion<string>().HasMaxLength(20);
            e.Property(s => s.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(20);
            e.Property(s => s.Justificativa).HasColumnName("justificativa").HasMaxLength(500);
            e.Property(s => s.SolicitadoEm).HasColumnName("solicitado_em");
            e.Property(s => s.AnalisadoEm).HasColumnName("analisado_em");
            e.Property(s => s.Versao).IsRowVersion();
            e.HasOne(s => s.Usuario).WithMany(u => u.Solicitacoes)
                .HasForeignKey(s => s.UsuarioId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(s => s.AnalisadoPor).WithMany()
                .HasForeignKey(s => s.AnalisadoPorId).OnDelete(DeleteBehavior.Restrict);
        });
    }
}
