using Microsoft.EntityFrameworkCore;
using Vezz.Application.Abstractions;
using Vezz.Application.Common;
using Vezz.Domain.Clientes;
using Vezz.Domain.Common;

namespace Vezz.Application.Clientes.Atualizar;

public record AtualizarClienteCommand(
    string EmpresaId, string ClienteId, DadosPessoaisCommand Dados, string? Observacoes, string? Alergias,
    bool ConsentimentoDadosSaude);

public class AtualizarClienteHandler(IEmpresaContextFactory empresas)
{
    public async Task<Result> HandleAsync(AtualizarClienteCommand command, CancellationToken ct)
    {
        if (!Guid.TryParse(command.ClienteId, out _))
            return Result.Falha(ClienteErros.NaoEncontrado);

        await using var context = empresas.Para(command.EmpresaId);
        var cliente = await context.Clientes.FirstOrDefaultAsync(c => c.ClienteId == command.ClienteId, ct);
        if (cliente is null)
            return Result.Falha(ClienteErros.NaoEncontrado);

        var dados = command.Dados.ParaDominio();
        if (!dados.Sucesso)
            return Result.Falha(dados.Erro!);

        cliente.Atualizar(dados.Valor);
        var observacoes = cliente.DefinirObservacoes(command.Observacoes);
        if (!observacoes.Sucesso)
            return observacoes;
        var alergias = cliente.DefinirAlergias(command.Alergias, command.ConsentimentoDadosSaude);
        if (!alergias.Sucesso)
            return alergias;

        await context.SaveChangesAsync(ct);
        return Result.Ok();
    }
}
