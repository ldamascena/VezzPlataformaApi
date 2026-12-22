using Vezz.Application.Empresas.VerificarAcesso;
using Vezz.Domain.Empresas;

namespace Vezz.Api.Common;

/// <summary>Recusa empresa suspensa ou usuário desativado, mesmo com token ainda válido.</summary>
public class EmpresaAtivaFilter(VerificarAcessoHandler handler, ILogger<EmpresaAtivaFilter> logger) : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var http = context.HttpContext;
        var permitido = await handler.HandleAsync(
            new VerificarAcessoQuery(http.User.EmpresaId(), http.User.UsuarioId()), http.RequestAborted);

        if (!permitido)
            logger.LogWarning("Acesso recusado: empresa {EmpresaId} suspensa ou usuário {UsuarioId} desativado",
                http.User.EmpresaId(), http.User.UsuarioId());

        return permitido
            ? await next(context)
            : TypedResults.Problem(title: "Acesso suspenso.", statusCode: StatusCodes.Status403Forbidden);
    }
}
