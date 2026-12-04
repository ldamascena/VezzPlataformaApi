using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Vezz.Infrastructure.Persistence;

public class BancoHealthCheck(PlataformaDbContext context, EstadoInicializacao estado) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext healthContext, CancellationToken cancellationToken = default)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(3));
        try
        {
            if (!await context.Database.CanConnectAsync(timeout.Token))
                return HealthCheckResult.Unhealthy("PostgreSQL inacessível");

            return estado.Concluida
                ? HealthCheckResult.Healthy()
                : HealthCheckResult.Unhealthy("Inicialização do banco pendente");
        }
        catch (Exception ex)
        {
            return HealthCheckResult.Unhealthy("PostgreSQL inacessível", ex);
        }
    }
}
