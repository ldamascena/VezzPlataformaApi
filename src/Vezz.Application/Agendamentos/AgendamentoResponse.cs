using Vezz.Domain.Agenda;

namespace Vezz.Application.Agendamentos;

public record AgendamentoResponse(
    string AgendamentoId, string ClienteId, string ProfissionalId, string ServicoId, string? PedidoId,
    string ServicoNome, decimal Preco, DateTime Inicio, DateTime Fim, StatusAgendamento Status);

public static class AgendamentoMappings
{
    public static AgendamentoResponse ParaResponse(this Agendamento a) => new(
        a.AgendamentoId, a.ClienteId, a.ProfissionalId, a.ServicoId, a.PedidoId,
        a.ServicoNome, a.Preco, a.Inicio, a.Fim, a.Status);
}
