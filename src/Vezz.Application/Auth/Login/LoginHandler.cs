using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Vezz.Application.Abstractions;
using Vezz.Application.Common;
using Vezz.Domain.Common;
using Vezz.Domain.Empresas;
using Vezz.Domain.Usuarios;

namespace Vezz.Application.Auth.Login;

public record LoginCommand(string Email, string Senha);

public class LoginHandler(
    IPlataformaContext context, ILeituraResiliente leitura, ISenhaHasher hasher, ITokenService tokens,
    ILogger<LoginHandler> logger)
{
    public async Task<Result<TokenGerado>> HandleAsync(LoginCommand command, CancellationToken ct)
    {
        var email = Usuario.NormalizarEmail(command.Email);
        var usuario = await leitura.ExecutarAsync<Usuario?>(
            async token => await context.Usuarios.AsNoTracking().FirstOrDefaultAsync(u => u.Email == email, token), ct);

        if (usuario is null || !usuario.Ativo || !hasher.Verificar(usuario.SenhaHash, command.Senha))
        {
            // Sem e-mail no log; só o id, quando o usuário existe.
            logger.LogWarning("Login recusado: credenciais inválidas (UsuarioId {UsuarioId})", usuario?.UsuarioId);
            return UsuarioErros.CredenciaisInvalidas;
        }

        // Só revelamos a suspensão a quem acertou a senha.
        if (usuario.EmpresaId is { } empresaId && !await leitura.ExecutarAsync(
                token => context.Empresas
                    .AnyAsync(e => e.EmpresaId == empresaId && e.Status == StatusEmpresa.Ativa, token), ct))
        {
            logger.LogWarning("Login recusado: empresa {EmpresaId} suspensa (UsuarioId {UsuarioId})",
                empresaId, usuario.UsuarioId);
            return EmpresaErros.Suspensa;
        }

        return tokens.Gerar(usuario);
    }
}
