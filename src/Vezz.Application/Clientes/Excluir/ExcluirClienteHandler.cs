using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Vezz.Application.Abstractions;
using Vezz.Domain.Agenda;
using Vezz.Domain.Clientes;
using Vezz.Domain.Common;

namespace Vezz.Application.Clientes.Excluir;

public record ExcluirClienteCommand(string EmpresaId, string ClienteId);

public class ExcluirClienteHandler(IEmpresaContextFactory empresas, ILogger<ExcluirClienteHandler> logger)
{
    public async Task<Result> HandleAsync(ExcluirClienteCommand command, CancellationToken ct)
    {
        if (!Guid.TryParse(command.ClienteId, out _))
            return Result.Falha(ClienteErros.NaoEncontrado);

        await using var context = empresas.Para(command.EmpresaId);
        var cliente = await context.Clientes.FirstOrDefaultAsync(c => c.ClienteId == command.ClienteId, ct);
        if (cliente is null)
            return Result.Falha(ClienteErros.NaoEncontrado);

        var agora = DateTime.UtcNow;
        if (await context.Agendamentos.AnyAsync(
                a => a.ClienteId == cliente.ClienteId
                    && a.Status == StatusAgendamento.Marcado && a.Fim > agora, ct))
            return Result.Falha(ClienteErros.TemAgendamentosFuturos);

        cliente.Excluir();
        await context.SaveChangesAsync(ct);
        logger.LogInformation("Cliente {ClienteId} excluído da empresa {EmpresaId}",
            cliente.ClienteId, command.EmpresaId);
        return Result.Ok();
    }
}
