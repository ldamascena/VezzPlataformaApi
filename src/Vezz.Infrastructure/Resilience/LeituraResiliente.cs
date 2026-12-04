using Polly;
using Polly.Registry;
using Polly.Retry;
using Polly.Timeout;
using Vezz.Application.Abstractions;

namespace Vezz.Infrastructure.Resilience;

public class LeituraResiliente(ResiliencePipelineProvider<string> pipelines) : ILeituraResiliente
{
    public const string Pipeline = "banco-leitura";

    public async Task<T> ExecutarAsync<T>(Func<CancellationToken, Task<T>> leitura, CancellationToken ct) =>
        await pipelines.GetPipeline(Pipeline).ExecuteAsync(async token => await leitura(token), ct);

    public static void Configurar(ResiliencePipelineBuilder builder) => builder
        .AddTimeout(TimeSpan.FromSeconds(15))
        .AddRetry(new RetryStrategyOptions
        {
            ShouldHandle = new PredicateBuilder()
                .Handle<Exception>(Transitorio.Falha)
                .Handle<TimeoutRejectedException>(),
            MaxRetryAttempts = 3,
            BackoffType = DelayBackoffType.Exponential,
            UseJitter = true,
            Delay = TimeSpan.FromMilliseconds(200)
        })
        .AddTimeout(TimeSpan.FromSeconds(5));
}
