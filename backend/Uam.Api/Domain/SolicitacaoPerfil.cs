namespace Uam.Api.Domain;

public class SolicitacaoPerfil
{
    public int Id { get; set; }
    public int UsuarioId { get; set; }
    public Usuario Usuario { get; set; } = null!;
    public int? AnalisadoPorId { get; set; }
    public Usuario? AnalisadoPor { get; set; }
    public Perfil PerfilSolicitado { get; set; }
    public StatusSolicitacao Status { get; set; } = StatusSolicitacao.PENDENTE;
    public string? Justificativa { get; set; }
    public DateTime SolicitadoEm { get; set; }
    public DateTime? AnalisadoEm { get; set; }

    /// <summary>Token de concorrência (coluna xmin do PostgreSQL): impede duas análises simultâneas.</summary>
    public uint Versao { get; set; }
}
