using System.Globalization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace Vezz.Api.Common;

public class RateLimitOptions
{
    public int RequisicoesPorMinuto { get; set; } = 100;
    public int AutenticacaoPorMinuto { get; set; } = 5;
}

public static class RateLimitExtensions
{
    public const string Autenticacao = "autenticacao";

    public static IServiceCollection AddRateLimit(this IServiceCollection services)
    {
        services.AddOptions<RateLimitOptions>().BindConfiguration("RateLimit");

        return services.AddRateLimiter(limiter =>
        {
            limiter.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            limiter.OnRejected = (context, _) =>
            {
                if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var espera))
                    context.HttpContext.Response.Headers.RetryAfter =
                        ((int)espera.TotalSeconds).ToString(CultureInfo.InvariantCulture);
                return ValueTask.CompletedTask;
            };

            // Por usuário autenticado; sem token, por IP.
            limiter.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(http =>
                Janela(http.User.Identity?.Name ?? Ip(http), Opcoes(http).RequisicoesPorMinuto));

            limiter.AddPolicy(Autenticacao, http => Janela(Ip(http), Opcoes(http).AutenticacaoPorMinuto));
        });
    }

    private static RateLimitOptions Opcoes(HttpContext http) =>
        http.RequestServices.GetRequiredService<IOptions<RateLimitOptions>>().Value;

    private static string Ip(HttpContext http) => http.Connection.RemoteIpAddress?.ToString() ?? "desconhecido";

    private static RateLimitPartition<string> Janela(string chave, int limite) =>
        RateLimitPartition.GetFixedWindowLimiter(chave, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = limite,
            Window = TimeSpan.FromMinutes(1)
        });
}
