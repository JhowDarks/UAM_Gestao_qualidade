namespace Uam.Api.Domain;

/// <summary>Hora da instituição (fuso fixo). O <see cref="TimeProvider"/> pode ser substituído nos testes.</summary>
public class Relogio(TimeProvider tempo)
{
    private static readonly TimeZoneInfo Fuso = TimeZoneInfo.FindSystemTimeZoneById("America/Sao_Paulo");

    public DateTime AgoraUtc => tempo.GetUtcNow().UtcDateTime;

    /// <summary>Data e hora locais, comparáveis com a data e os horários das reservas.</summary>
    public DateTime AgoraLocal => TimeZoneInfo.ConvertTimeFromUtc(AgoraUtc, Fuso);
}
