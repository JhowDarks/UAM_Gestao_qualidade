namespace Uam.Api.Domain;

public enum StatusInscricao { ATIVA, CANCELADA }

/// <summary>
/// Vínculo de um aluno ou professor com uma reserva. Cancelar muda o status (a linha fica para o histórico);
/// inscrever-se de novo depois cria uma nova linha.
/// </summary>
public class Inscricao
{
    /// <summary>Quem se inscreve pode cancelar até este tempo antes do início (RF23).</summary>
    public static readonly TimeSpan PrazoCancelamento = TimeSpan.FromHours(2);

    public int Id { get; set; }
    public int ReservaId { get; set; }
    public Reserva Reserva { get; set; } = null!;
    public int UsuarioId { get; set; }
    public Usuario Usuario { get; set; } = null!;
    public StatusInscricao Status { get; set; } = StatusInscricao.ATIVA;
    public DateTime InscritoEm { get; set; }
    public DateTime? CanceladaEm { get; set; }
}
