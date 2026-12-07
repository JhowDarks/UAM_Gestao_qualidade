using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Uam.Api.Data;

/// <summary>Saudável quando o banco aceita conexão. Não expõe detalhes do erro.</summary>
public class BancoHealthCheck(AppDbContext db) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        try
        {
            return await db.Database.CanConnectAsync(cancellationToken)
                ? HealthCheckResult.Healthy()
                : HealthCheckResult.Unhealthy();
        }
        catch (Exception)
        {
            return HealthCheckResult.Unhealthy();
        }
    }
}
