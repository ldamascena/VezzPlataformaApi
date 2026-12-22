using Microsoft.Extensions.Logging;
using Microsoft.EntityFrameworkCore;
using Vezz.Application.Abstractions;
using Vezz.Application.Common;
using Vezz.Domain.Common;
using Vezz.Domain.Empresas;

namespace Vezz.Application.Empresas.AlterarStatus;

public record AlterarStatusCommand(string EmpresaId, StatusEmpresa Status);

public class AlterarStatusHandler(IPlataformaContext context, ICache cache, ILogger<AlterarStatusHandler> logger)
{
    public async Task<Result> HandleAsync(AlterarStatusCommand command, CancellationToken ct)
    {
        if (!Guid.TryParse(command.EmpresaId, out _))
            return Result.Falha(EmpresaErros.NaoEncontrada);

        var empresa = await context.Empresas.FirstOrDefaultAsync(e => e.EmpresaId == command.EmpresaId, ct);
        if (empresa is null)
            return Result.Falha(EmpresaErros.NaoEncontrada);

        if (command.Status == StatusEmpresa.Suspensa) empresa.Suspender();
        else empresa.Reativar();

        await context.SaveChangesAsync(ct);
        cache.Remover(ChavesCache.EmpresaAtiva(empresa.EmpresaId));
        logger.LogInformation("Empresa {EmpresaId} agora está {Status}", empresa.EmpresaId, empresa.Status);
        return Result.Ok();
    }
}
