using Microsoft.EntityFrameworkCore;
using Vezz.Application.Abstractions;
using Vezz.Domain.Clientes;
using Vezz.Domain.Common;

namespace Vezz.Application.Clientes.Obter;

public record ObterClienteQuery(string EmpresaId, string ClienteId);

public class ObterClienteHandler(IEmpresaContextFactory empresas, ILeituraResiliente leitura)
{
    public async Task<Result<ClienteResponse>> HandleAsync(ObterClienteQuery query, CancellationToken ct)
    {
        if (!Guid.TryParse(query.ClienteId, out _))
            return ClienteErros.NaoEncontrado;

        await using var context = empresas.Para(query.EmpresaId);
        var cliente = await leitura.ExecutarAsync<Cliente?>(
            async token => await context.Clientes.AsNoTracking()
                .FirstOrDefaultAsync(c => c.ClienteId == query.ClienteId, token), ct);

        return cliente is null ? ClienteErros.NaoEncontrado : cliente.ParaResponse();
    }
}
