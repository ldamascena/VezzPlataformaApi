using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Vezz.Application.Abstractions;
using Vezz.Domain.Autenticacao;
using Vezz.Domain.Clientes;
using Vezz.Domain.Common;
using Vezz.Domain.Empresas;
using Vezz.Domain.Plataforma;
using Vezz.Domain.Usuarios;

namespace Vezz.Application.Auth.Refresh;

public record RefreshCommand(string RefreshToken);
public record SairCommand(string RefreshToken);

/// <summary>Cria sessões de longa duração. Quem chama grava com SaveChanges.</summary>
public class EmissorDeRefresh(IPlataformaContext context, ITokenService tokens)
{
    public TokenGerado Emitir(Usuario usuario, TokenGerado acesso, string? familiaId = null)
    {
        var (token, hash) = SessaoRefresh.NovoToken();
        var expira = tokens.ExpiracaoDoRefresh();
        context.SessoesRefresh.Add(SessaoRefresh.ParaUsuario(usuario.UsuarioId, hash, familiaId, expira));
        return acesso with { RefreshToken = token, RefreshExpiraEm = expira };
    }

    public TokenGerado Emitir(ContaCliente conta, TokenGerado acesso, string? familiaId = null)
    {
        var (token, hash) = SessaoRefresh.NovoToken();
        var expira = tokens.ExpiracaoDoRefresh();
        context.SessoesRefresh.Add(SessaoRefresh.ParaConta(conta.ContaClienteId, hash, familiaId, expira));
        return acesso with { RefreshToken = token, RefreshExpiraEm = expira };
    }
}

public class RefreshHandler(
    IPlataformaContext context, ITokenService tokens, EmissorDeRefresh emissor, ILogger<RefreshHandler> logger)
{
    public async Task<Result<TokenGerado>> HandleAsync(RefreshCommand command, CancellationToken ct)
    {
        var agora = DateTime.UtcNow;
        var hash = SessaoRefresh.HashDe(command.RefreshToken);
        var sessao = await context.SessoesRefresh.FirstOrDefaultAsync(s => s.TokenHash == hash, ct);
        if (sessao is null)
            return SessaoErros.Invalida;

        switch (sessao.Avaliar(agora))
        {
            case SituacaoSessao.Expirada or SituacaoSessao.Revogada or SituacaoSessao.UsadaHaPouco:
                return SessaoErros.Invalida;
            case SituacaoSessao.Reutilizada:
                // Um token já gasto voltou: alguém copiou. Derruba todas as sessões desse acesso.
                logger.LogWarning("Refresh token reutilizado: família {FamiliaId} revogada", sessao.FamiliaId);
                await RevogarFamiliaAsync(sessao.FamiliaId, agora, ct);
                return SessaoErros.Invalida;
        }

        TokenGerado? acesso = null;
        if (sessao.UsuarioId is { } usuarioId)
        {
            var usuario = await context.Usuarios.AsNoTracking().FirstOrDefaultAsync(u => u.UsuarioId == usuarioId, ct);
            if (usuario is null || !usuario.Ativo)
            {
                await RevogarFamiliaAsync(sessao.FamiliaId, agora, ct);
                return SessaoErros.Invalida;
            }

            if (usuario.EmpresaId is { } empresaId && !await context.Empresas
                    .AnyAsync(e => e.EmpresaId == empresaId && e.Status == StatusEmpresa.Ativa, ct))
                return EmpresaErros.Suspensa;

            acesso = emissor.Emitir(usuario, tokens.Gerar(usuario), sessao.FamiliaId);
        }
        else if (sessao.ContaClienteId is { } contaId)
        {
            var conta = await context.ContasCliente.AsNoTracking().FirstOrDefaultAsync(c => c.ContaClienteId == contaId, ct);
            if (conta is null)
            {
                await RevogarFamiliaAsync(sessao.FamiliaId, agora, ct);
                return SessaoErros.Invalida;
            }

            acesso = emissor.Emitir(conta, tokens.Gerar(conta), sessao.FamiliaId);
        }

        if (acesso is null)
            return SessaoErros.Invalida;

        sessao.MarcarUsada(agora);
        try
        {
            await context.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            // Outra renovação do mesmo token chegou junto: esta perde.
            return SessaoErros.Invalida;
        }

        return acesso;
    }

    private async Task RevogarFamiliaAsync(string familiaId, DateTime agora, CancellationToken ct)
    {
        foreach (var s in await context.SessoesRefresh.Where(s => s.FamiliaId == familiaId && s.RevogadoEm == null).ToListAsync(ct))
            s.Revogar(agora);
        await context.SaveChangesAsync(ct);
    }
}

/// <summary>Encerra a sessão do aparelho. Sempre dá certo: sair de uma sessão que não existe não é erro.</summary>
public class SairHandler(IPlataformaContext context)
{
    public async Task<Result> HandleAsync(SairCommand command, CancellationToken ct)
    {
        var hash = SessaoRefresh.HashDe(command.RefreshToken);
        var familia = await context.SessoesRefresh.Where(s => s.TokenHash == hash).Select(s => s.FamiliaId)
            .FirstOrDefaultAsync(ct);
        if (familia is null)
            return Result.Ok();

        var agora = DateTime.UtcNow;
        foreach (var s in await context.SessoesRefresh.Where(s => s.FamiliaId == familia && s.RevogadoEm == null).ToListAsync(ct))
            s.Revogar(agora);
        await context.SaveChangesAsync(ct);
        return Result.Ok();
    }
}
