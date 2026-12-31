using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.EntityFrameworkCore;
using Polly;
using Vezz.Application.Abstractions;
using Vezz.Infrastructure.Persistence;
using Vezz.Infrastructure.Resilience;
using Vezz.Infrastructure.Security;

namespace Vezz.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services)
    {
        services.AddOptions<PostgresOptions>().BindConfiguration("Postgres")
            .ValidateDataAnnotations().ValidateOnStart();
        services.AddOptions<JwtOptions>().BindConfiguration("Jwt")
            .ValidateDataAnnotations().ValidateOnStart();

        services.AddDbContext<PlataformaDbContext>((sp, builder) => builder
            .UseNpgsql(sp.GetRequiredService<IOptions<PostgresOptions>>().Value.ConexaoPlataforma())
            .UseSnakeCaseNamingConvention());
        services.AddScoped<IPlataformaContext>(sp => sp.GetRequiredService<PlataformaDbContext>());
        services.AddSingleton<IEmpresaContextFactory, EmpresaContextFactory>();

        services.AddResiliencePipeline(LeituraResiliente.Pipeline, LeituraResiliente.Configurar);
        services.AddSingleton<ILeituraResiliente, LeituraResiliente>();

        services.AddMemoryCache();
        services.AddSingleton<ICache, Caching.CacheEmMemoria>();

        services.AddSingleton<IRegistroEventos, Eventos.RegistroEventos>();
        services.AddSingleton<ISenhaHasher, SenhaHasher>();
        services.AddSingleton<ITokenService, TokenService>();

        services.AddSingleton<EstadoInicializacao>();
        services.AddHostedService<BancoInicializacao>();
        services.AddHostedService<LimpezaDeSessoes>();
        services.AddHealthChecks().AddCheck<BancoHealthCheck>("postgresql", tags: ["ready"]);

        return services;
    }
}
