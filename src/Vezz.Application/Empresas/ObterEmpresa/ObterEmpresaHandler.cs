using Microsoft.EntityFrameworkCore;
using Vezz.Application.Abstractions;
using Vezz.Application.Common;
using Vezz.Domain.Common;
using Vezz.Domain.Empresas;

namespace Vezz.Application.Empresas.ObterEmpresa;

public record ObterEmpresaQuery(string EmpresaId);

public class ObterEmpresaHandler(IPlataformaContext context, ILeituraResiliente leitura)
{
    public async Task<Result<EmpresaResponse>> HandleAsync(ObterEmpresaQuery query, CancellationToken ct)
    {
        if (!Guid.TryParse(query.EmpresaId, out _))
            return EmpresaErros.NaoEncontrada;

        var empresa = await leitura.ExecutarAsync<Empresa?>(
            async token => await context.Empresas.AsNoTracking()
                .FirstOrDefaultAsync(e => e.EmpresaId == query.EmpresaId, token), ct);

        return empresa is null ? EmpresaErros.NaoEncontrada : empresa.ParaResponse();
    }
}
