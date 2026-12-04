using Serilog.Context;

namespace Vezz.Api.Middlewares;

public class CorrelationIdMiddleware(RequestDelegate next)
{
    private const string Cabecalho = "X-Correlation-Id";

    public async Task InvokeAsync(HttpContext context)
    {
        // O valor vem do cliente e vai para o log: só aceitamos um formato curto e simples.
        var recebido = context.Request.Headers[Cabecalho].ToString();
        var id = recebido.Length is > 0 and <= 64 && recebido.All(c => char.IsAsciiLetterOrDigit(c) || c == '-')
            ? recebido
            : Guid.NewGuid().ToString("N");

        context.Response.OnStarting(() =>
        {
            context.Response.Headers[Cabecalho] = id;
            return Task.CompletedTask;
        });

        using (LogContext.PushProperty("CorrelationId", id))
            await next(context);
    }
}
