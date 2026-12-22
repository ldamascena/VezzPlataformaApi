using Microsoft.EntityFrameworkCore;
using Vezz.Application.Abstractions;
using Vezz.Application.Common;
using Vezz.Domain.Clientes;

namespace Vezz.Application.Clientes.Listar;

public record ListarClientesQuery(
    string EmpresaId, string? Telefone, int Pagina, int Tamanho,
    string? Nome = null, string? OrdenarPor = null, bool? Decrescente = null);

public class ListarClientesHandler(IEmpresaContextFactory empresas, ILeituraResiliente leitura)
{
    /// <summary>Campos aceitos em ordenarPor; o primeiro é o padrão (A a Z).</summary>
    public static readonly string[] Campos = ["nome", "criadoEm"];

    public async Task<Pagina<ClienteResumoResponse>> HandleAsync(ListarClientesQuery query, CancellationToken ct)
    {
        await using var context = empresas.Para(query.EmpresaId);
        var telefone = DadosPessoais.NormalizarTelefone(query.Telefone);
        var filtro = context.Clientes.AsNoTracking();
        if (telefone.Length > 0)
            filtro = filtro.Where(c => c.Telefone == telefone);
        // Parte do nome, sem diferenciar maiúsculas; o EF escapa os curingas do LIKE.
        if (query.Nome?.Trim().ToLowerInvariant() is { Length: > 0 } nome)
            filtro = filtro.Where(c => c.Nome.ToLower().Contains(nome));

        var campo = query.OrdenarPor ?? Campos[0];
        var decrescente = query.Decrescente ?? campo == "criadoEm";
        var ordenado = campo == "criadoEm"
            ? decrescente ? filtro.OrderByDescending(c => c.CriadoEm) : filtro.OrderBy(c => c.CriadoEm)
            : decrescente ? filtro.OrderByDescending(c => c.Nome) : filtro.OrderBy(c => c.Nome);

        var total = await leitura.ExecutarAsync(token => filtro.LongCountAsync(token), ct);
        var clientes = await leitura.ExecutarAsync(
            token => ordenado.ThenBy(c => c.ClienteId)
                .Skip((query.Pagina - 1) * query.Tamanho)
                .Take(query.Tamanho)
                .ToListAsync(token), ct);

        return new(clientes.Select(c => c.ParaResumo()).ToList(), query.Pagina, query.Tamanho, total);
    }
}
