using Microsoft.EntityFrameworkCore;
using Vezz.Application.Abstractions;
using Vezz.Domain.Configuracoes;

namespace Vezz.Application.Configuracoes.ObterConfiguracao;

public record ObterConfiguracaoQuery(string EmpresaId);

/// <summary>Lida a cada tela do app e quase nunca alterada; AtualizarConfiguracaoHandler remove a chave.</summary>
public class ObterConfiguracaoHandler(IEmpresaContextFactory empresas, ILeituraResiliente leitura, ICache cache)
{
    public static readonly TimeSpan Validade = TimeSpan.FromMinutes(5);

    public Task<ConfiguracaoResponse> HandleAsync(ObterConfiguracaoQuery query, CancellationToken ct) =>
        cache.ObterOuCriarAsync(ChavesCache.Configuracao(query.EmpresaId), async token =>
        {
            await using var context = empresas.Para(query.EmpresaId);
            var configuracao = await leitura.ExecutarAsync<ConfiguracaoEmpresa?>(
                async t => await context.Configuracoes.AsNoTracking()
                    .FirstOrDefaultAsync(c => c.ConfiguracaoId == ConfiguracaoEmpresa.IdUnico, t), token);

            return (configuracao ?? ConfiguracaoEmpresa.Padrao()).ParaResponse();
        }, Validade, ct);
}
