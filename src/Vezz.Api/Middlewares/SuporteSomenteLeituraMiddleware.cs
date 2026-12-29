namespace Vezz.Api.Middlewares;

/// <summary>
/// Quem entra pelo acesso de suporte (claim "suporte") só consulta, e não vê os dados pessoais dos clientes.
/// O bloqueio vale para qualquer rota, inclusive as que forem criadas depois.
/// </summary>
public class SuporteSomenteLeituraMiddleware(RequestDelegate next)
{
    private static readonly string[] Leitura = ["GET", "HEAD", "OPTIONS"];

    public static bool EhSuporte(HttpContext context) => context.User.HasClaim(c => c.Type == "suporte");

    public async Task InvokeAsync(HttpContext context)
    {
        if (EhSuporte(context))
        {
            string? motivo = null;
            if (!Leitura.Contains(context.Request.Method, StringComparer.OrdinalIgnoreCase))
                motivo = "O acesso de suporte é somente para consulta.";
            else if (context.Request.Path.StartsWithSegments("/api/v1/minha-empresa/clientes", StringComparison.OrdinalIgnoreCase))
                motivo = "Os dados pessoais dos clientes não ficam disponíveis no acesso de suporte.";

            if (motivo is not null)
            {
                await Results.Problem(title: motivo, statusCode: StatusCodes.Status403Forbidden).ExecuteAsync(context);
                return;
            }
        }

        await next(context);
    }
}
