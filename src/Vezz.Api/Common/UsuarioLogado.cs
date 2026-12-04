using System.Security.Claims;
using Vezz.Application.Abstractions;

namespace Vezz.Api.Common;

public class UsuarioLogado(IHttpContextAccessor accessor) : IUsuarioLogado
{
    public string? Id => accessor.HttpContext?.User.FindFirstValue("sub");
}
