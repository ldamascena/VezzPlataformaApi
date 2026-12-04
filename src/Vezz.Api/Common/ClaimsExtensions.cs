using System.Security.Claims;

namespace Vezz.Api.Common;

public static class ClaimsExtensions
{
    public static string UsuarioId(this ClaimsPrincipal principal) =>
        principal.FindFirstValue("sub") ?? throw new InvalidOperationException("Token sem 'sub'.");

    public static string EmpresaId(this ClaimsPrincipal principal) =>
        principal.FindFirstValue("empresa_id") ?? throw new InvalidOperationException("Token sem 'empresa_id'.");
}
