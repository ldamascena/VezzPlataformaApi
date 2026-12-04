using Microsoft.EntityFrameworkCore;
using Vezz.Application.Abstractions;
using Vezz.Application.Common;

namespace Vezz.Application.Empresas.ListarEmpresas;

public record ListarEmpresasQuery(int Pagina, int Tamanho);

public class ListarEmpresasHandler(IPlataformaContext context, ILeituraResiliente leitura)
{
    public async Task<Pagina<EmpresaResponse>> HandleAsync(ListarEmpresasQuery query, CancellationToken ct)
    {
        var total = await leitura.ExecutarAsync(token => context.Empresas.LongCountAsync(token), ct);
        var empresas = await leitura.ExecutarAsync(
            token => context.Empresas.AsNoTracking()
                .OrderByDescending(e => e.CriadoEm).ThenBy(e => e.EmpresaId)
                .Skip((query.Pagina - 1) * query.Tamanho)
                .Take(query.Tamanho)
                .ToListAsync(token), ct);

        return new(empresas.Select(e => e.ParaResponse()).ToList(), query.Pagina, query.Tamanho, total);
    }
}
