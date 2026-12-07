namespace Uam.Api.Domain;

/// <summary>RF26: pedido de nova senha, atendido por um administrador.</summary>
public class PedidoRecuperacaoSenha
{
    public int Id { get; set; }
    public int UsuarioId { get; set; }
    public DateTime SolicitadoEm { get; set; }
    public DateTime? AtendidoEm { get; set; }
    public int? AtendidoPorId { get; set; }

    public Usuario Usuario { get; set; } = null!;
    public Usuario? AtendidoPor { get; set; }
}
