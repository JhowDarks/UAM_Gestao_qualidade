using Microsoft.EntityFrameworkCore;
using Uam.Api.Domain;

namespace Uam.Api.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Usuario> Usuarios => Set<Usuario>();
    public DbSet<SolicitacaoPerfil> Solicitacoes => Set<SolicitacaoPerfil>();
    public DbSet<TipoSala> TiposSala => Set<TipoSala>();
    public DbSet<Sala> Salas => Set<Sala>();

    public DbSet<TipoAtividade> TiposAtividade => Set<TipoAtividade>();
    public DbSet<Reserva> Reservas => Set<Reserva>();
    public DbSet<Inscricao> Inscricoes => Set<Inscricao>();
    public DbSet<Notificacao> Notificacoes => Set<Notificacao>();

    public DbSet<PedidoRecuperacaoSenha> PedidosRecuperacaoSenha => Set<PedidoRecuperacaoSenha>();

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

        builder.Entity<PedidoRecuperacaoSenha>(e =>
        {
            e.ToTable("pedido_recuperacao_senha");
            e.Property(p => p.Id).HasColumnName("id");
            e.Property(p => p.UsuarioId).HasColumnName("usuario_id");
            e.Property(p => p.SolicitadoEm).HasColumnName("solicitado_em");
            e.Property(p => p.AtendidoEm).HasColumnName("atendido_em");
            e.Property(p => p.AtendidoPorId).HasColumnName("atendido_por_id");
            e.HasOne(p => p.Usuario).WithMany().HasForeignKey(p => p.UsuarioId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(p => p.AtendidoPor).WithMany().HasForeignKey(p => p.AtendidoPorId).OnDelete(DeleteBehavior.Restrict);
            // No máximo um pedido pendente por usuário; os atendidos ficam como histórico.
            e.HasIndex(p => p.UsuarioId).IsUnique()
                .HasFilter("atendido_em IS NULL").HasDatabaseName("ux_pedido_senha_pendente");
        });

        builder.Entity<TipoSala>(e =>
        {
            e.ToTable("tipo_sala");
            e.Property(t => t.Id).HasColumnName("id");
            e.Property(t => t.Nome).HasColumnName("nome").HasMaxLength(50);
            e.HasIndex(t => t.Nome).IsUnique().HasDatabaseName("ux_tipo_sala_nome");
            // Lista fixa: não há CRUD de tipos.
            e.HasData(
                new TipoSala { Id = 1, Nome = "Laboratório" },
                new TipoSala { Id = 2, Nome = "Auditório" },
                new TipoSala { Id = 3, Nome = "Sala de aula" });
        });

        builder.Entity<Sala>(e =>
        {
            e.ToTable("sala", t => t.HasCheckConstraint("ck_sala_capacidade", "capacidade > 0"));
            e.Property(s => s.Id).HasColumnName("id");
            e.Property(s => s.TipoSalaId).HasColumnName("tipo_sala_id");
            // A unicidade do nome ignora maiúsculas: índice ux_sala_nome sobre lower(nome), criado na migration.
            e.Property(s => s.Nome).HasColumnName("nome").HasMaxLength(100);
            e.Property(s => s.Capacidade).HasColumnName("capacidade");
            e.Property(s => s.Localizacao).HasColumnName("localizacao").HasMaxLength(150);
            e.Property(s => s.Ativa).HasColumnName("ativa");
            e.Property(s => s.CriadoEm).HasColumnName("criado_em");
            // Token de concorrência: o UPDATE só vale se a linha não mudou desde a leitura.
            e.Property(s => s.AtualizadoEm).HasColumnName("atualizado_em").IsConcurrencyToken();
            e.HasOne(s => s.TipoSala).WithMany()
                .HasForeignKey(s => s.TipoSalaId).OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<TipoAtividade>(e =>
        {
            e.ToTable("tipo_atividade");
            e.Property(t => t.Id).HasColumnName("id");
            e.Property(t => t.Nome).HasColumnName("nome").HasMaxLength(50);
            e.HasIndex(t => t.Nome).IsUnique().HasDatabaseName("ux_tipo_atividade_nome");
            // Lista fixa: não há CRUD de tipos.
            e.HasData(
                new TipoAtividade { Id = 1, Nome = "Aula" },
                new TipoAtividade { Id = 2, Nome = "Workshop" },
                new TipoAtividade { Id = 3, Nome = "Monitoria" });
        });

        builder.Entity<Reserva>(e =>
        {
            // As exclusion constraints de sala e professor (RF13, RF14) são criadas na migration.
            e.ToTable("reserva", t =>
            {
                t.HasCheckConstraint("ck_reserva_horario", "hora_fim > hora_inicio");
                t.HasCheckConstraint("ck_reserva_limite", "limite_participantes > 0");
                t.HasCheckConstraint("ck_reserva_status", "status IN ('CONFIRMADA','CANCELADA')");
            });
            e.Property(r => r.Id).HasColumnName("id");
            e.Property(r => r.SalaId).HasColumnName("sala_id");
            e.Property(r => r.ProfessorId).HasColumnName("professor_id");
            e.Property(r => r.TipoAtividadeId).HasColumnName("tipo_atividade_id");
            e.Property(r => r.Nome).HasColumnName("nome").HasMaxLength(100);
            e.Property(r => r.Descricao).HasColumnName("descricao").HasMaxLength(1000);
            e.Property(r => r.Data).HasColumnName("data");
            e.Property(r => r.HoraInicio).HasColumnName("hora_inicio");
            e.Property(r => r.HoraFim).HasColumnName("hora_fim");
            e.Property(r => r.LimiteParticipantes).HasColumnName("limite_participantes");
            e.Property(r => r.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(20);
            e.Property(r => r.CriadoEm).HasColumnName("criado_em");
            e.Property(r => r.AtualizadoEm).HasColumnName("atualizado_em");
            e.Property(r => r.CanceladaEm).HasColumnName("cancelada_em");
            e.HasOne(r => r.Sala).WithMany().HasForeignKey(r => r.SalaId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(r => r.Professor).WithMany().HasForeignKey(r => r.ProfessorId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(r => r.TipoAtividade).WithMany().HasForeignKey(r => r.TipoAtividadeId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(r => new { r.SalaId, r.Data });
            e.HasIndex(r => new { r.ProfessorId, r.Data });
        });

        builder.Entity<Inscricao>(e =>
        {
            e.ToTable("inscricao", t => t.HasCheckConstraint("ck_inscricao_status", "status IN ('ATIVA','CANCELADA')"));
            e.Property(i => i.Id).HasColumnName("id");
            e.Property(i => i.ReservaId).HasColumnName("reserva_id");
            e.Property(i => i.UsuarioId).HasColumnName("usuario_id");
            e.Property(i => i.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(20);
            e.Property(i => i.InscritoEm).HasColumnName("inscrito_em");
            e.Property(i => i.CanceladaEm).HasColumnName("cancelada_em");
            e.HasOne(i => i.Reserva).WithMany().HasForeignKey(i => i.ReservaId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(i => i.Usuario).WithMany().HasForeignKey(i => i.UsuarioId).OnDelete(DeleteBehavior.Restrict);
            // Uma inscrição ATIVA por usuário e reserva; as canceladas ficam como histórico.
            e.HasIndex(i => new { i.ReservaId, i.UsuarioId }).IsUnique()
                .HasFilter("status = 'ATIVA'").HasDatabaseName("ux_inscricao_ativa");
            e.HasIndex(i => new { i.UsuarioId, i.Status });
        });

        builder.Entity<Notificacao>(e =>
        {
            e.ToTable("notificacao", t => t.HasCheckConstraint("ck_notificacao_tipo",
                "tipo IN ('CANCELAMENTO_RESERVA','CONFIRMACAO_INSCRICAO','LEMBRETE_24H','LEMBRETE_1H','ALTERACAO_RESERVA')"));
            e.Ignore(n => n.EhLembrete);
            e.Property(n => n.Id).HasColumnName("id");
            e.Property(n => n.UsuarioId).HasColumnName("usuario_id");
            e.Property(n => n.ReservaId).HasColumnName("reserva_id");
            e.Property(n => n.InscricaoId).HasColumnName("inscricao_id");
            e.Property(n => n.Tipo).HasColumnName("tipo").HasConversion<string>().HasMaxLength(30);
            e.Property(n => n.Mensagem).HasColumnName("mensagem").HasMaxLength(1000);
            e.Property(n => n.AgendadaPara).HasColumnName("agendada_para");
            e.Property(n => n.EnviadaEm).HasColumnName("enviada_em");
            e.Property(n => n.Lida).HasColumnName("lida");
            e.Property(n => n.LidaEm).HasColumnName("lida_em");
            e.HasOne(n => n.Usuario).WithMany().HasForeignKey(n => n.UsuarioId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(n => n.Reserva).WithMany().HasForeignKey(n => n.ReservaId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(n => n.Inscricao).WithMany().HasForeignKey(n => n.InscricaoId).OnDelete(DeleteBehavior.Restrict);
            // Confirmação e lembretes: no máximo um de cada tipo por inscrição, mesmo com pedidos repetidos ou simultâneos.
            e.HasIndex(n => new { n.InscricaoId, n.Tipo }).IsUnique().HasDatabaseName("ux_notificacao_inscricao_tipo")
                .HasFilter("tipo IN ('CONFIRMACAO_INSCRICAO','LEMBRETE_24H','LEMBRETE_1H')");
            // Lista do usuário (só as enviadas) e contador de não lidas.
            e.HasIndex(n => new { n.UsuarioId, n.EnviadaEm }).HasDatabaseName("ix_notificacao_usuario_enviada")
                .HasFilter("enviada_em IS NOT NULL");
            e.HasIndex(n => n.UsuarioId).HasDatabaseName("ix_notificacao_nao_lidas")
                .HasFilter("enviada_em IS NOT NULL AND lida = false");
            // Fila do processador de lembretes.
            e.HasIndex(n => n.AgendadaPara).HasDatabaseName("ix_notificacao_pendentes")
                .HasFilter("enviada_em IS NULL");
            e.HasIndex(n => n.InscricaoId).HasDatabaseName("ix_notificacao_inscricao");
            e.HasIndex(n => n.ReservaId).HasDatabaseName("ix_notificacao_reserva");
        });
    }
}
