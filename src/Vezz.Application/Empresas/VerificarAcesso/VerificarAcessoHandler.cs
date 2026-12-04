using Microsoft.EntityFrameworkCore;
using Vezz.Application.Abstractions;
using Vezz.Application.Common;
using Vezz.Domain.Empresas;

namespace Vezz.Application.Empresas.VerificarAcesso;

public record VerificarAcessoQuery(string EmpresaId, string UsuarioId);

/// <summary>Um token continua válido após suspensão ou desativação, por isso conferimos no banco.</summary>
public class VerificarAcessoHandler(IPlataformaContext context, ILeituraResiliente leitura)
{
    public async Task<bool> HandleAsync(VerificarAcessoQuery query, CancellationToken ct)
    {
        var empresaAtiva = await leitura.ExecutarAsync(
            token => context.Empresas
                .AnyAsync(e => e.EmpresaId == query.EmpresaId && e.Status == StatusEmpresa.Ativa, token), ct);

        return empresaAtiva && await leitura.ExecutarAsync(
            token => context.Usuarios.AnyAsync(
                u => u.UsuarioId == query.UsuarioId && u.EmpresaId == query.EmpresaId && u.Ativo, token), ct);
    }
}
