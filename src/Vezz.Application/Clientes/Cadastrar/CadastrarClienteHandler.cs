using Microsoft.Extensions.Logging;
using Vezz.Application.Abstractions;
using Vezz.Application.Common;
using Vezz.Domain.Clientes;
using Vezz.Domain.Common;

namespace Vezz.Application.Clientes.Cadastrar;

public record CadastrarClienteCommand(
    string EmpresaId, DadosPessoaisCommand Dados, string? Observacoes, string? Alergias,
    bool ConsentimentoDadosSaude);

public class CadastrarClienteHandler(IEmpresaContextFactory empresas, ILogger<CadastrarClienteHandler> logger)
{
    public async Task<Result<ClienteResponse>> HandleAsync(CadastrarClienteCommand command, CancellationToken ct)
    {
        var dados = command.Dados.ParaDominio();
        if (!dados.Sucesso)
            return dados.Erro!;

        var cliente = Cliente.CriarNoBalcao(dados.Valor);
        var observacoes = cliente.DefinirObservacoes(command.Observacoes);
        if (!observacoes.Sucesso)
            return observacoes.Erro!;
        var alergias = cliente.DefinirAlergias(command.Alergias, command.ConsentimentoDadosSaude);
        if (!alergias.Sucesso)
            return alergias.Erro!;

        await using var context = empresas.Para(command.EmpresaId);
        context.Clientes.Add(cliente);
        await context.SaveChangesAsync(ct);

        logger.LogInformation("Cliente {ClienteId} cadastrado na empresa {EmpresaId}",
            cliente.ClienteId, command.EmpresaId);
        return cliente.ParaResponse();
    }
}
