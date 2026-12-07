namespace Uam.Api.Domain;

public enum StatusReserva { CONFIRMADA, CANCELADA }

public class TipoAtividade
{
    public int Id { get; set; }
    public required string Nome { get; set; }
}

/// <summary>Data e horários são locais, no fuso da instituição (ver <see cref="Relogio"/>).</summary>
public class Reserva
{
    public int Id { get; set; }
    public int SalaId { get; set; }
    public Sala Sala { get; set; } = null!;
    public int ProfessorId { get; set; }
    public Usuario Professor { get; set; } = null!;
    public int TipoAtividadeId { get; set; }
    public TipoAtividade TipoAtividade { get; set; } = null!;
    public required string Nome { get; set; }
    public required string Descricao { get; set; }
    public DateOnly Data { get; set; }
    public TimeOnly HoraInicio { get; set; }
    public TimeOnly HoraFim { get; set; }
    public int LimiteParticipantes { get; set; }
    public StatusReserva Status { get; set; } = StatusReserva.CONFIRMADA;
    public DateTime CriadoEm { get; set; }
    public DateTime AtualizadoEm { get; set; }
    public DateTime? CanceladaEm { get; set; }

    public bool Iniciada(DateTime agoraLocal) => Data.ToDateTime(HoraInicio) <= agoraLocal;
    public bool Encerrada(DateTime agoraLocal) => Data.ToDateTime(HoraFim) <= agoraLocal;
}
