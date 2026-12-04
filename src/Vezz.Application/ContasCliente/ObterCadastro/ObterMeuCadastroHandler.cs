using Microsoft.EntityFrameworkCore;
using Vezz.Application.Common;
using Vezz.Domain.Clientes;
using Vezz.Domain.Common;

namespace Vezz.Application.ContasCliente.ObterCadastro;

public record ObterMeuCadastroQuery(string ContaId, string EmpresaId);

public class ObterMeuCadastroHandler(AcessoAoSalao acesso)
{
    public async Task<Result<MeuCadastroResponse>> HandleAsync(ObterMeuCadastroQuery query, CancellationToken ct)
    {
        var salao = await acesso.AbrirAsync(query.EmpresaId, ct);
        if (!salao.Sucesso)
            return salao.Erro!;

        await using var context = salao.Valor;
        var cliente = await context.Clientes.AsNoTracking()
            .FirstOrDefaultAsync(c => c.ClienteId == query.ContaId, ct);
        return cliente is null ? ClienteErros.NaoEncontrado : cliente.ParaMeuCadastro(query.EmpresaId);
    }
}
