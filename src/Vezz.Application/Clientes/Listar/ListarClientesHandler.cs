using Microsoft.EntityFrameworkCore;
using Vezz.Application.Abstractions;
using Vezz.Application.Common;
using Vezz.Domain.Clientes;

namespace Vezz.Application.Clientes.Listar;

public record ListarClientesQuery(string EmpresaId, string? Telefone, int Pagina, int Tamanho);

public class ListarClientesHandler(IEmpresaContextFactory empresas, ILeituraResiliente leitura)
{
    public async Task<Pagina<ClienteResumoResponse>> HandleAsync(ListarClientesQuery query, CancellationToken ct)
    {
        await using var context = empresas.Para(query.EmpresaId);
        var telefone = DadosPessoais.NormalizarTelefone(query.Telefone);
        var filtro = context.Clientes.AsNoTracking();
        if (telefone.Length > 0)
            filtro = filtro.Where(c => c.Telefone == telefone);

        var total = await leitura.ExecutarAsync(token => filtro.LongCountAsync(token), ct);
        var clientes = await leitura.ExecutarAsync(
            token => filtro.OrderBy(c => c.Nome).ThenBy(c => c.ClienteId)
                .Skip((query.Pagina - 1) * query.Tamanho)
                .Take(query.Tamanho)
                .ToListAsync(token), ct);

        return new(clientes.Select(c => c.ParaResumo()).ToList(), query.Pagina, query.Tamanho, total);
    }
}
