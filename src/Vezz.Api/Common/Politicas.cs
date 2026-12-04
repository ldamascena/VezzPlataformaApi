using Microsoft.AspNetCore.Authorization;
using Vezz.Domain.Usuarios;

namespace Vezz.Api.Common;

public static class Politicas
{
    public const string AdminPlataforma = nameof(AdminPlataforma);
    public const string Dono = nameof(Dono);
    public const string Empresa = nameof(Empresa);
    public const string Cliente = nameof(Cliente);

    public static void Configurar(AuthorizationOptions options)
    {
        options.AddPolicy(AdminPlataforma, p => p.RequireRole(Perfis.AdminPlataforma));
        options.AddPolicy(Cliente, p => p.RequireRole(Perfis.Cliente));
        options.AddPolicy(Dono, p => p.RequireRole(Perfis.Dono).RequireClaim("empresa_id"));
        options.AddPolicy(Empresa, p => p.RequireRole(Perfis.Dono, Perfis.Profissional).RequireClaim("empresa_id"));
    }
}
