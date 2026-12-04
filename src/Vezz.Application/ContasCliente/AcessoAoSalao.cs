using Microsoft.EntityFrameworkCore;
using Vezz.Application.Abstractions;
using Vezz.Application.Common;
using Vezz.Domain.Common;
using Vezz.Domain.Empresas;

namespace Vezz.Application.ContasCliente;

/// <summary>
/// Nas rotas do cliente o empresaId vem da URL. Antes de abrir o banco, conferimos que a empresa
/// existe e está ativa; o acesso depois se limita ao registro com o id da própria conta.
/// </summary>
public class AcessoAoSalao(IPlataformaContext context, IEmpresaContextFactory empresas)
{
    public async Task<Result<IEmpresaContext>> AbrirAsync(string empresaId, CancellationToken ct)
    {
        if (!Guid.TryParse(empresaId, out _))
            return EmpresaErros.NaoEncontrada;

        var empresa = await context.Empresas.AsNoTracking().FirstOrDefaultAsync(e => e.EmpresaId == empresaId, ct);
        if (empresa is null)
            return EmpresaErros.NaoEncontrada;

        return empresa.Ativa
            ? Result<IEmpresaContext>.De(empresas.Para(empresaId))
            : EmpresaErros.Suspensa;
    }
}
