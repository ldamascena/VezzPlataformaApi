using Microsoft.EntityFrameworkCore;
using Vezz.Application.Abstractions;
using Vezz.Domain.Configuracoes;

namespace Vezz.Application.Configuracoes.ObterConfiguracao;

public record ObterConfiguracaoQuery(string EmpresaId);

public class ObterConfiguracaoHandler(IEmpresaContextFactory empresas, ILeituraResiliente leitura)
{
    public async Task<ConfiguracaoResponse> HandleAsync(ObterConfiguracaoQuery query, CancellationToken ct)
    {
        await using var context = empresas.Para(query.EmpresaId);
        var configuracao = await leitura.ExecutarAsync<ConfiguracaoEmpresa?>(
            async token => await context.Configuracoes.AsNoTracking()
                .FirstOrDefaultAsync(c => c.ConfiguracaoId == ConfiguracaoEmpresa.IdUnico, token), ct);

        return (configuracao ?? ConfiguracaoEmpresa.Padrao()).ParaResponse();
    }
}
