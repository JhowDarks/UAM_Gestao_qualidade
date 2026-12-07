using Uam.Api.Domain;

namespace Uam.Api.Contracts;

public record NotificacaoResponse(
    int Id, TipoNotificacao Tipo, string Mensagem, DateTime EnviadaEm, bool Lida, DateTime? LidaEm, int? ReservaId, int? InscricaoId)
{
    public static NotificacaoResponse De(Notificacao n) =>
        new(n.Id, n.Tipo, n.Mensagem, n.EnviadaEm!.Value, n.Lida, n.LidaEm, n.ReservaId, n.InscricaoId);
}

public record ContagemNaoLidasResponse(int NaoLidas);

public record MarcadasResponse(int Marcadas);

/// <summary>Corpo opcional de cancelar reserva e desativar sala (só o administrador; até 200 caracteres).</summary>
public record MotivoRequest([SemCaractereNulo] string? Motivo = null);

/// <summary>Inscrição cancelada por uma ação em cascata, com o necessário para avisar o inscrito.</summary>
public record InscricaoCancelada(
    int InscricaoId, int UsuarioId, int ReservaId, string ReservaNome, DateOnly Data, TimeOnly HoraInicio, string Sala);

/// <summary>Reserva cancelada por uma ação em cascata, com o necessário para avisar o professor.</summary>
public record ReservaCancelada(int Id, string Nome, DateOnly Data, TimeOnly HoraInicio, string Sala, int ProfessorId);
