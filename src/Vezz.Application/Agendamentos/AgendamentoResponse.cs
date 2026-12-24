using Vezz.Domain.Agenda;

namespace Vezz.Application.Agendamentos;

public record AgendamentoResponse(
    string AgendamentoId, string ClienteId, string ProfissionalId, string ServicoId, string? PedidoId,
    string ServicoNome, decimal Preco, DateTime Inicio, DateTime Fim, StatusAgendamento Status,
    string? ClienteNome = null, int? AtrasoMinutos = null);

public static class AgendamentoMappings
{
    /// <param name="clienteNome">Só nas respostas do CRM; fica nulo quando o cliente foi excluído ou não foi buscado.</param>
    public static AgendamentoResponse ParaResponse(this Agendamento a, string? clienteNome = null) => new(
        a.AgendamentoId, a.ClienteId, a.ProfissionalId, a.ServicoId, a.PedidoId,
        a.ServicoNome, a.Preco, a.Inicio, a.Fim, a.Status, clienteNome, a.AtrasoMinutos);
}
