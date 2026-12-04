using Microsoft.EntityFrameworkCore;
using Vezz.Application.Common;
using Vezz.Domain.Clientes;
using Vezz.Domain.Common;

namespace Vezz.Application.ContasCliente.AtualizarAlergias;

public record AtualizarAlergiasCommand(
    string ContaId, string EmpresaId, string? Alergias, bool ConsentimentoDadosSaude);

public class AtualizarAlergiasHandler(AcessoAoSalao acesso)
{
    public async Task<Result> HandleAsync(AtualizarAlergiasCommand command, CancellationToken ct)
    {
        var salao = await acesso.AbrirAsync(command.EmpresaId, ct);
        if (!salao.Sucesso)
            return Result.Falha(salao.Erro!);

        await using var context = salao.Valor;
        var cliente = await context.Clientes.FirstOrDefaultAsync(c => c.ClienteId == command.ContaId, ct);
        if (cliente is null)
            return Result.Falha(ClienteErros.NaoEncontrado);

        var resultado = cliente.DefinirAlergias(command.Alergias, command.ConsentimentoDadosSaude);
        if (resultado.Sucesso)
            await context.SaveChangesAsync(ct);

        return resultado;
    }
}
