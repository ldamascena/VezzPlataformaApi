using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Vezz.Application.Abstractions;
using Vezz.Application.Agendamentos;
using Vezz.Application.Clientes;
using Vezz.Application.Common;
using Vezz.Application.Profissionais;
using Vezz.Domain.Agenda;
using Vezz.Domain.Clientes;
using Vezz.Domain.Common;

namespace Vezz.Application.Pedidos;

public record AceitarPedidoCommand(string EmpresaId, string PedidoId, string? ProfissionalId, DateTime? Inicio);

public class AceitarPedidoHandler(
    IEmpresaContextFactory empresas, ProfissionalConsultas profissionais, ILogger<AceitarPedidoHandler> logger)
{
    public async Task<Result<AgendamentoResponse>> HandleAsync(AceitarPedidoCommand command, CancellationToken ct)
    {
        if (!Guid.TryParse(command.PedidoId, out _))
            return AgendaErros.PedidoNaoEncontrado;

        await using var context = empresas.Para(command.EmpresaId);
        var pedido = await context.Pedidos.FirstOrDefaultAsync(p => p.PedidoId == command.PedidoId, ct);
        if (pedido is null)
            return AgendaErros.PedidoNaoEncontrado;
        if (pedido.Status != StatusPedido.Pendente)
            return AgendaErros.StatusNaoPermite;

        var profissionalId = command.ProfissionalId ?? pedido.ProfissionalId;
        if (profissionalId is null
            || !await profissionais.ExisteAsync(command.EmpresaId, profissionalId, ct))
            return AgendaErros.ProfissionalInvalido;

        if (!await context.Clientes.AnyAsync(c => c.ClienteId == pedido.ClienteId, ct))
            return ClienteErros.NaoEncontrado;

        var resultado = Agendamento.Criar(pedido.ClienteId, profissionalId, pedido.ServicoId,
            pedido.ServicoNome, pedido.Preco, pedido.DuracaoMinutos,
            command.Inicio ?? pedido.InicioDesejado, pedido.PedidoId);
        if (!resultado.Sucesso)
            return resultado.Erro!;
        var agendamento = resultado.Valor;

        var conflito = await context.ConflitoAsync(profissionalId, agendamento.Inicio, agendamento.Fim, ct);
        if (conflito is not null)
            return AgendaConsultas.HorarioOcupadoCom(conflito);

        // O Add gera o agendamentoId, que o pedido guarda.
        context.Agendamentos.Add(agendamento);
        var aceite = pedido.Aceitar(agendamento.AgendamentoId);
        if (!aceite.Sucesso)
            return aceite.Erro!;

        try
        {
            // Agendamento e pedido na mesma transação: ou os dois são gravados, ou nenhum.
            await context.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            return AgendaErros.StatusNaoPermite;
        }
        catch (DbUpdateException ex) when (ex.Sobreposto())
        {
            return AgendaErros.HorarioOcupado;
        }
        catch (DbUpdateException ex) when (ex.Duplicado())
        {
            // O mesmo pedido foi aceito ao mesmo tempo por outra pessoa.
            return AgendaErros.StatusNaoPermite;
        }

        logger.LogInformation("Pedido {PedidoId} aceito: agendamento {AgendamentoId}",
            pedido.PedidoId, agendamento.AgendamentoId);
        var nomes = await context.NomesDeClientesAsync([pedido.ClienteId], ct);
        return agendamento.ParaResponse(nomes.GetValueOrDefault(pedido.ClienteId));
    }
}
