using Vezz.Domain.Usuarios;

namespace Vezz.Application.Common;

public record UsuarioResponse(string UsuarioId, string Nome, string Email, string Perfil);

public static class UsuarioMappings
{
    public static UsuarioResponse ParaResponse(this Usuario usuario) =>
        new(usuario.UsuarioId, usuario.Nome, usuario.Email, usuario.Perfil);
}
