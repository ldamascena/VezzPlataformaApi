using Microsoft.Extensions.Logging;
using Microsoft.EntityFrameworkCore;
using Vezz.Application.Abstractions;
using Vezz.Application.Common;
using Vezz.Domain.Clientes;
using Vezz.Domain.Common;

namespace Vezz.Application.ContasCliente.Registrar;

public record RegistrarContaCommand(DadosPessoaisCommand Dados, string Senha);

public class RegistrarContaHandler(
    IPlataformaContext context, ISenhaHasher hasher, ILogger<RegistrarContaHandler> logger)
{
    public async Task<Result<ContaClienteResponse>> HandleAsync(RegistrarContaCommand command, CancellationToken ct)
    {
        var dados = command.Dados.ParaDominio();
        if (!dados.Sucesso)
            return dados.Erro!;

        var conta = ContaCliente.Criar(dados.Valor, hasher.Gerar(command.Senha));
        try
        {
            // A unicidade do telefone é garantida por índice no banco.
            context.ContasCliente.Add(conta);
            await context.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.Duplicado())
        {
            return ClienteErros.TelefoneEmUso;
        }

        logger.LogInformation("Conta de cliente {ContaClienteId} criada", conta.ContaClienteId);
        return conta.ParaResponse();
    }
}
