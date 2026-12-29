using Microsoft.EntityFrameworkCore;
using Vezz.Application.Abstractions;
using Vezz.Domain.Common;
using Vezz.Application.Plataforma;
using Vezz.Domain.Configuracoes;
using Vezz.Domain.Plataforma;

namespace Vezz.Application.Configuracoes.AtualizarConfiguracao;

public record AtualizarConfiguracaoCommand(
    string EmpresaId, bool EmiteNotaFiscal, bool AceitaAgendamentoOnline, SinalDados? Sinal,
    AgendamentoDados? Agendamento, CancelamentoDados? Cancelamento, IReadOnlyList<HorarioDados>? Horarios);

public class AtualizarConfiguracaoHandler(IEmpresaContextFactory empresas, ICache cache, RecursosHandlers recursos)
{
    public async Task<Result> HandleAsync(AtualizarConfiguracaoCommand command, CancellationToken ct)
    {
        await using var context = empresas.Para(command.EmpresaId);
        var configuracao = await context.Configuracoes
            .FirstOrDefaultAsync(c => c.ConfiguracaoId == ConfiguracaoEmpresa.IdUnico, ct);
        var nova = configuracao is null;
        configuracao ??= ConfiguracaoEmpresa.Padrao();

        // Só quem tem o recurso no contrato pode ligá-lo; desligar é sempre permitido.
        if (await RecursoLigadoSemContratoAsync(command, configuracao, ct))
            return Result.Falha(PlataformaErros.RecursoNaoContratado);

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

    private async Task<bool> RecursoLigadoSemContratoAsync(
        AtualizarConfiguracaoCommand command, ConfiguracaoEmpresa atual, CancellationToken ct)
    {
        var pedidos = new List<Recurso>();
        if (command.EmiteNotaFiscal && !atual.EmiteNotaFiscal) pedidos.Add(Recurso.NotaFiscal);
        if (command.AceitaAgendamentoOnline && !atual.AceitaAgendamentoOnline) pedidos.Add(Recurso.AgendamentoOnline);
        if (command.Agendamento is { PermiteEncaixe: true } && !atual.Agenda.PermiteEncaixe) pedidos.Add(Recurso.ListaDeEspera);
        if (pedidos.Count == 0)
            return false;

        var contratados = await recursos.ListarAsync(command.EmpresaId, ct);
        return pedidos.Any(p => !contratados.Single(r => r.Recurso == p).Habilitado);
    }
}
