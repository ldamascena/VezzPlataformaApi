using Microsoft.EntityFrameworkCore;
using Vezz.Application.Abstractions;
using Vezz.Application.Common;
using Vezz.Domain.Clientes;
using Vezz.Domain.Common;

namespace Vezz.Application.ContasCliente.Obter;

public record ObterContaQuery(string ContaId);

public class ObterContaHandler(IPlataformaContext context, ILeituraResiliente leitura)
{
    public async Task<Result<ContaClienteResponse>> HandleAsync(ObterContaQuery query, CancellationToken ct)
    {
        var conta = await leitura.ExecutarAsync<ContaCliente?>(
            async token => await context.ContasCliente.AsNoTracking()
                .FirstOrDefaultAsync(c => c.ContaClienteId == query.ContaId, token), ct);

        return conta is null ? ClienteErros.NaoEncontrado : conta.ParaResponse();
    }
}
