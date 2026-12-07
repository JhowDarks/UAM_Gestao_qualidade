namespace Uam.Api.Domain;

public enum TipoNotificacao { CANCELAMENTO_RESERVA, CONFIRMACAO_INSCRICAO, LEMBRETE_24H, LEMBRETE_1H, ALTERACAO_RESERVA }

/// <summary>
/// Aviso dentro do sistema. Só aparece para o usuário quando <see cref="EnviadaEm"/> está preenchido: confirmação,
/// cancelamento e alteração já nascem enviados; os lembretes esperam o processador na hora de <see cref="AgendadaPara"/>.
/// </summary>
public class Notificacao
{
    public int Id { get; set; }
    public int UsuarioId { get; set; }
    public Usuario Usuario { get; set; } = null!;
    public int? ReservaId { get; set; }
    public Reserva? Reserva { get; set; }
    public int? InscricaoId { get; set; }
    public Inscricao? Inscricao { get; set; }
    public TipoNotificacao Tipo { get; set; }
    public required string Mensagem { get; set; }
    public DateTime AgendadaPara { get; set; }
    public DateTime? EnviadaEm { get; set; }
    public bool Lida { get; set; }
    public DateTime? LidaEm { get; set; }

    public bool EhLembrete => Tipo is TipoNotificacao.LEMBRETE_24H or TipoNotificacao.LEMBRETE_1H;
}
