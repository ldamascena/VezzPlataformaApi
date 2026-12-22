using Microsoft.Extensions.Logging;
using Microsoft.EntityFrameworkCore;
using Vezz.Application.Abstractions;
using Vezz.Application.Common;
using Vezz.Domain.Common;
using Vezz.Domain.Usuarios;

namespace Vezz.Application.Usuarios.AlterarAcessoProfissional;

public record AlterarAcessoProfissionalCommand(string EmpresaId, string ProfissionalId, bool Ativo);

public class AlterarAcessoProfissionalHandler(
    IPlataformaContext context, ICache cache, ILogger<AlterarAcessoProfissionalHandler> logger)
{
    public async Task<Result> HandleAsync(AlterarAcessoProfissionalCommand command, CancellationToken ct)
    {
        if (!Guid.TryParse(command.ProfissionalId, out _))
            return Result.Falha(UsuarioErros.ProfissionalNaoEncontrado);

        // Só profissional da própria empresa: o dono não é alterado por aqui.
        var usuario = await context.Usuarios.FirstOrDefaultAsync(
            u => u.UsuarioId == command.ProfissionalId && u.EmpresaId == command.EmpresaId
                && u.Perfil == Perfis.Profissional, ct);
        if (usuario is null)
            return Result.Falha(UsuarioErros.ProfissionalNaoEncontrado);

        if (command.Ativo) usuario.Reativar();
        else usuario.Desativar();

        await context.SaveChangesAsync(ct);
        cache.Remover(ChavesCache.UsuarioAtivo(command.EmpresaId, usuario.UsuarioId));
        logger.LogInformation("Acesso do profissional {UsuarioId} alterado para ativo={Ativo}",
            usuario.UsuarioId, command.Ativo);
        return Result.Ok();
    }
}
