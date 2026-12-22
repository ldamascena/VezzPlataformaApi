using Serilog.Context;

namespace Vezz.Api.Middlewares;

/// <summary>
/// Depois da autenticação: todo log da requisição passa a trazer empresa, usuário e perfil.
/// Só ids e o perfil; nunca e-mail, telefone ou dado de saúde.
/// </summary>
public class ContextoLogMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context)
    {
        var (empresaId, usuarioId, perfil) = Identidade(context);
        using (LogContext.PushProperty("EmpresaId", empresaId))
        using (LogContext.PushProperty("UsuarioId", usuarioId))
        using (LogContext.PushProperty("Perfil", perfil))
            await next(context);
    }

    public static (string? EmpresaId, string? UsuarioId, string? Perfil) Identidade(HttpContext context) =>
        (context.User.FindFirst("empresa_id")?.Value,
         context.User.FindFirst("sub")?.Value,
         context.User.FindFirst("role")?.Value);
}
