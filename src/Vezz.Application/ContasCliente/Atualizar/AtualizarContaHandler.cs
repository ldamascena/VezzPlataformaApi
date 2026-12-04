using Microsoft.EntityFrameworkCore;
using Vezz.Application.Abstractions;
using Vezz.Application.Common;
using Vezz.Domain.Clientes;
using Vezz.Domain.Common;

namespace Vezz.Application.ContasCliente.Atualizar;

public record AtualizarContaCommand(string ContaId, DadosPessoaisCommand Dados, string? SenhaAtual);

public class AtualizarContaHandler(IPlataformaContext context, ISenhaHasher hasher)
{
    public async Task<Result> HandleAsync(AtualizarContaCommand command, CancellationToken ct)
    {
        var conta = await context.ContasCliente.FirstOrDefaultAsync(c => c.ContaClienteId == command.ContaId, ct);
        if (conta is null)
            return Result.Falha(ClienteErros.NaoEncontrado);

        var dados = command.Dados.ParaDominio();
        if (!dados.Sucesso)
            return Result.Falha(dados.Erro!);

        // O telefone é o login: um token vazado não pode bastar para trocá-lo.
        if (dados.Valor.Telefone != conta.Telefone
            && (string.IsNullOrEmpty(command.SenhaAtual) || !hasher.Verificar(conta.SenhaHash, command.SenhaAtual)))
            return Result.Falha(ClienteErros.SenhaAtualInvalida);

        conta.Atualizar(dados.Valor);
        try
        {
            await context.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.Duplicado())
        {
            return Result.Falha(ClienteErros.TelefoneEmUso);
        }

        return Result.Ok();
    }
}
