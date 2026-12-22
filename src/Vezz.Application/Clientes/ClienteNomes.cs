using Microsoft.EntityFrameworkCore;
using Vezz.Application.Abstractions;

namespace Vezz.Application.Clientes;

public static class ClienteNomes
{
    /// <summary>
    /// Nomes de vários clientes em uma única consulta (WHERE IN), para listagens não buscarem um por vez.
    /// Só o nome: alergia e demais dados de saúde nunca saem daqui. Cliente excluído fica de fora.
    /// </summary>
    public static async Task<IReadOnlyDictionary<string, string>> NomesDeClientesAsync(
        this IEmpresaContext context, IEnumerable<string> clienteIds, CancellationToken ct)
    {
        var ids = clienteIds.Distinct().ToList();
        if (ids.Count == 0)
            return new Dictionary<string, string>();

        var clientes = await context.Clientes.AsNoTracking()
            .Where(c => ids.Contains(c.ClienteId))
            .Select(c => new { c.ClienteId, c.Nome })
            .ToListAsync(ct);
        return clientes.ToDictionary(c => c.ClienteId, c => c.Nome);
    }
}
