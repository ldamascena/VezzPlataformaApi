using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Vezz.Application.Abstractions;
using Vezz.Application.Auth.Refresh;
using Vezz.Application.Common;
using Vezz.Domain.Common;
using Vezz.Domain.Empresas;
using Vezz.Domain.Plataforma;
using Vezz.Domain.Usuarios;

namespace Vezz.Application.Auth.Login;

public record LoginCommand(string Email, string Senha, bool ManterConectado = false);

public class LoginHandler(
    IPlataformaContext context, ILeituraResiliente leitura, ISenhaHasher hasher, ITokenService tokens,
    EmissorDeRefresh refresh, IRegistroEventos eventos, ILogger<LoginHandler> logger)
{
    /// <summary>Guarda quando o usuário entrou. Falhar aqui nunca impede o login.</summary>
    private async Task RegistrarAcessoAsync(string usuarioId, CancellationToken ct)
    {
        try
        {
            var gravar = await context.Usuarios.FirstOrDefaultAsync(u => u.UsuarioId == usuarioId, ct);
            if (gravar is null) return;
            gravar.RegistrarAcesso();
            await context.SaveChangesAsync(ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Não foi possível registrar o acesso do usuário {UsuarioId}", usuarioId);
        }
    }

    public async Task<Result<TokenGerado>> HandleAsync(LoginCommand command, CancellationToken ct)
    {
        var email = Usuario.NormalizarEmail(command.Email);
        var usuario = await leitura.ExecutarAsync<Usuario?>(
            async token => await context.Usuarios.AsNoTracking().FirstOrDefaultAsync(u => u.Email == email, token), ct);

        if (usuario is null || !usuario.Ativo || !hasher.Verificar(usuario.SenhaHash, command.Senha))
        {
            // Sem e-mail no log; só o id, quando o usuário existe.
            logger.LogWarning("Login recusado: credenciais inválidas (UsuarioId {UsuarioId})", usuario?.UsuarioId);
            // Só quando o usuário existe: sem ele não há empresa a quem atribuir, e o e-mail digitado não é guardado.
            if (usuario is not null)
                await eventos.RegistrarAsync(TipoEvento.LoginRecusado, usuario.EmpresaId, usuario.UsuarioId,
                    usuario.Ativo ? "Senha incorreta" : "Usuário desativado");
            return UsuarioErros.CredenciaisInvalidas;
        }

        // Só revelamos a suspensão a quem acertou a senha.
        if (usuario.EmpresaId is { } empresaId && !await leitura.ExecutarAsync(
                token => context.Empresas
                    .AnyAsync(e => e.EmpresaId == empresaId && e.Status == StatusEmpresa.Ativa, token), ct))
        {
            logger.LogWarning("Login recusado: empresa {EmpresaId} suspensa (UsuarioId {UsuarioId})",
                empresaId, usuario.UsuarioId);
            await eventos.RegistrarAsync(TipoEvento.EmpresaSuspensa, empresaId, usuario.UsuarioId,
                "Login recusado: empresa suspensa");
            return EmpresaErros.Suspensa;
        }

        await RegistrarAcessoAsync(usuario.UsuarioId, ct);
        var acesso = tokens.Gerar(usuario);
        // Só o app pede para manter a sessão; o painel web e o admin seguem só com o token curto.
        if (!command.ManterConectado || usuario.Perfil == Perfis.AdminPlataforma)
            return acesso;

        acesso = refresh.Emitir(usuario, acesso);
        await context.SaveChangesAsync(ct);
        return acesso;
    }
}
