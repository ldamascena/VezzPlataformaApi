using Microsoft.Extensions.Logging;
using Microsoft.EntityFrameworkCore;
using Vezz.Application.Abstractions;
using Vezz.Application.Common;
using Vezz.Domain.Common;
using Vezz.Domain.Usuarios;

namespace Vezz.Application.Usuarios.CadastrarProfissional;

public record CadastrarProfissionalCommand(string EmpresaId, string Nome, string Email, string Senha);

public class CadastrarProfissionalHandler(
    IPlataformaContext context, ISenhaHasher hasher,
    ILogger<CadastrarProfissionalHandler> logger)
{
    public async Task<Result<UsuarioResponse>> HandleAsync(
        CadastrarProfissionalCommand command, CancellationToken ct)
    {
        var usuario = Usuario.CriarProfissional(
            command.Nome, command.Email, hasher.Gerar(command.Senha), command.EmpresaId);
        try
        {
            // A unicidade do e-mail é garantida por índice no banco.
            context.Usuarios.Add(usuario);
            await context.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.Duplicado())
        {
            return UsuarioErros.EmailEmUso;
        }

        logger.LogInformation("Profissional {UsuarioId} cadastrado na empresa {EmpresaId}",
            usuario.UsuarioId, command.EmpresaId);
        return usuario.ParaResponse();
    }
}
