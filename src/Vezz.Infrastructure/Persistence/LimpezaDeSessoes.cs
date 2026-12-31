using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Vezz.Application.Auth.Refresh;

namespace Vezz.Infrastructure.Persistence;

/// <summary>Uma vez por dia (configurável em Sessoes:LimpezaIntervaloHoras), apaga as sessões de refresh sem uso.</summary>
public class LimpezaDeSessoes(
    IServiceScopeFactory escopos, EstadoInicializacao estado, IConfiguration configuration, ILogger<LimpezaDeSessoes> logger)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var horas = configuration.GetValue("Sessoes:LimpezaIntervaloHoras", 24);
        using var relogio = new PeriodicTimer(TimeSpan.FromHours(Math.Max(horas, 1)));
        try
        {
            // Só começa depois das migrações; a primeira limpeza roda logo, as seguintes a cada intervalo.
            while (!estado.Concluida)
                await Task.Delay(TimeSpan.FromSeconds(2), stoppingToken);

            do
            {
                try
                {
                    await using var escopo = escopos.CreateAsyncScope();
                    var apagadas = await escopo.ServiceProvider.GetRequiredService<LimparSessoesHandler>()
                        .HandleAsync(DateTime.UtcNow, stoppingToken);
                    logger.LogInformation("Limpeza de sessões: {Apagadas} apagadas", apagadas);
                }
                catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
                {
                    logger.LogWarning(ex, "Falha na limpeza de sessões; tenta de novo no próximo ciclo");
                }
            } while (await relogio.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException)
        {
        }
    }
}
