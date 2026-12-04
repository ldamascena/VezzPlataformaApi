using Microsoft.Extensions.Logging;
using Microsoft.EntityFrameworkCore;
using Vezz.Application.Abstractions;
using Vezz.Application.Common;
using Vezz.Domain.Clientes;
using Vezz.Domain.Common;

namespace Vezz.Application.ContasCliente.Vincular;

public record VincularSalaoCommand(
    string ContaId, string EmpresaId, string? Alergias, bool ConsentimentoDadosSaude);

/// <summary>
/// Nunca liga a conta a um cadastro de balcão com o mesmo telefone: o telefone não é verificado.
/// </summary>
public class VincularSalaoHandler(
    IPlataformaContext context, AcessoAoSalao acesso, ILogger<VincularSalaoHandler> logger)
{
    public async Task<Result<MeuCadastroResponse>> HandleAsync(VincularSalaoCommand command, CancellationToken ct)
    {
        var salao = await acesso.AbrirAsync(command.EmpresaId, ct);
        if (!salao.Sucesso)
            return salao.Erro!;

        var conta = await context.ContasCliente.AsNoTracking()
            .FirstOrDefaultAsync(c => c.ContaClienteId == command.ContaId, ct);
        if (conta is null)
            return ClienteErros.NaoEncontrado;

        await using var banco = salao.Valor;
        // Inclui excluídos: quem volta tem o mesmo registro restaurado.
        var existente = await banco.Clientes.IgnoreQueryFilters()
            .FirstOrDefaultAsync(c => c.ClienteId == conta.ContaClienteId, ct);
        // Vínculo ativo e nada a gravar.
        if (existente is { Excluido: false } && command.Alergias is null)
            return existente.ParaMeuCadastro(command.EmpresaId);

        var cliente = existente ?? Cliente.CriarPeloApp(conta);
        if (cliente.Excluido)
            cliente.Reativar(conta);

        if (command.Alergias is not null)
        {
            var alergias = cliente.DefinirAlergias(command.Alergias, command.ConsentimentoDadosSaude);
            if (!alergias.Sucesso)
                return alergias.Erro!;
        }

        if (existente is null)
            banco.Clientes.Add(cliente);

        try
        {
            await banco.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (existente is null && ex.Duplicado())
        {
            // Outra requisição vinculou ao mesmo tempo.
            var gravado = await banco.Clientes.AsNoTracking()
                .FirstAsync(c => c.ClienteId == conta.ContaClienteId, ct);
            return gravado.ParaMeuCadastro(command.EmpresaId);
        }


        logger.LogInformation("Conta {ContaClienteId} vinculada à empresa {EmpresaId}",
            conta.ContaClienteId, command.EmpresaId);
        return cliente.ParaMeuCadastro(command.EmpresaId);
    }
}
