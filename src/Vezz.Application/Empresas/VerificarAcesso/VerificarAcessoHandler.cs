using Microsoft.EntityFrameworkCore;
using Vezz.Application.Abstractions;
using Vezz.Application.Common;
using Vezz.Domain.Empresas;

namespace Vezz.Application.Empresas.VerificarAcesso;

public record VerificarAcessoQuery(string EmpresaId, string UsuarioId);

/// <summary>
/// Um token continua válido após suspensão ou desativação, por isso conferimos no banco.
/// O resultado fica em cache por pouco tempo; suspender, reativar e ativar/desativar profissional
/// removem a chave na hora (AlterarStatusHandler e AlterarAcessoProfissionalHandler).
/// </summary>
public class VerificarAcessoHandler(IPlataformaContext context, ILeituraResiliente leitura, ICache cache)
{
    // Rede de segurança caso uma invalidação não chegue (ex.: mais de uma instância).
    public static readonly TimeSpan Validade = TimeSpan.FromSeconds(30);

    public async Task<bool> HandleAsync(VerificarAcessoQuery query, CancellationToken ct)
    {
        var empresaAtiva = await cache.ObterOuCriarAsync(
            ChavesCache.EmpresaAtiva(query.EmpresaId),
            token => leitura.ExecutarAsync(
                t => context.Empresas
                    .AnyAsync(e => e.EmpresaId == query.EmpresaId && e.Status == StatusEmpresa.Ativa, t), token),
            Validade, ct);

        return empresaAtiva && await cache.ObterOuCriarAsync(
            ChavesCache.UsuarioAtivo(query.EmpresaId, query.UsuarioId),
            token => leitura.ExecutarAsync(
                t => context.Usuarios.AnyAsync(
                    u => u.UsuarioId == query.UsuarioId && u.EmpresaId == query.EmpresaId && u.Ativo, t), token),
            Validade, ct);
    }
}
