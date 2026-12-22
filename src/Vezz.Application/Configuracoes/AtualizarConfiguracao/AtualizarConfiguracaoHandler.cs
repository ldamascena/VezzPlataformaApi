using Microsoft.EntityFrameworkCore;
using Vezz.Application.Abstractions;
using Vezz.Domain.Common;
using Vezz.Domain.Configuracoes;

namespace Vezz.Application.Configuracoes.AtualizarConfiguracao;

public record AtualizarConfiguracaoCommand(
    string EmpresaId, bool EmiteNotaFiscal, bool AceitaAgendamentoOnline, SinalDados? Sinal,
    AgendamentoDados? Agendamento, CancelamentoDados? Cancelamento, IReadOnlyList<HorarioDados>? Horarios);

public class AtualizarConfiguracaoHandler(IEmpresaContextFactory empresas, ICache cache)
{
    public async Task<Result> HandleAsync(AtualizarConfiguracaoCommand command, CancellationToken ct)
    {
        await using var context = empresas.Para(command.EmpresaId);
        var configuracao = await context.Configuracoes
            .FirstOrDefaultAsync(c => c.ConfiguracaoId == ConfiguracaoEmpresa.IdUnico, ct);
        var nova = configuracao is null;
        configuracao ??= ConfiguracaoEmpresa.Padrao();

        configuracao.Atualizar(command.EmiteNotaFiscal, command.AceitaAgendamentoOnline);
        var resultado = configuracao.Aplicar(
            command.Sinal, command.Agendamento, command.Cancelamento, command.Horarios);
        if (!resultado.Sucesso)
            return resultado;

        if (nova)
            context.Configuracoes.Add(configuracao);
        await context.SaveChangesAsync(ct);
        cache.Remover(ChavesCache.Configuracao(command.EmpresaId));
        return resultado;
    }
}
