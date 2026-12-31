using Microsoft.EntityFrameworkCore;
using Vezz.Application.Abstractions;

namespace Vezz.Application.Auth.Refresh;

/// <summary>
/// Apaga de vez as sessões de refresh que não servem mais: vencidas ou revogadas há mais de
/// <see cref="DiasDeRetencao"/> dias. Sessão já usada mas ainda válida fica, porque é ela que denuncia
/// o reuso de um token roubado.
/// </summary>
/// <remarks>
/// Exceção consciente à regra "excluir é lógico": a sessão é só um segredo temporário, sem valor de
/// auditoria, e a exclusão lógica deixaria a tabela crescer para sempre.
/// </remarks>
public class LimparSessoesHandler(IPlataformaContext context)
{
    public const int DiasDeRetencao = 7;

    public Task<int> HandleAsync(DateTime agora, CancellationToken ct)
    {
        var corte = agora.AddDays(-DiasDeRetencao);
        return context.SessoesRefresh.IgnoreQueryFilters()
            .Where(s => s.ExpiraEm < corte || (s.RevogadoEm != null && s.RevogadoEm < corte))
            .ExecuteDeleteAsync(ct);
    }
}
