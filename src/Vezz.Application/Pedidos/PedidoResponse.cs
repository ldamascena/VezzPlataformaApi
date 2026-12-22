using Vezz.Domain.Agenda;

namespace Vezz.Application.Pedidos;

public record PedidoResponse(
    string PedidoId, string ClienteId, string ServicoId, string ServicoNome, decimal Preco, int DuracaoMinutos,
    string? ProfissionalId, DateTime InicioDesejado, string? Observacao, StatusPedido Status,
    string? MotivoRecusa, string? AgendamentoId, DateTime CriadoEm, string? ClienteNome = null);

public static class PedidoMappings
{
    /// <param name="clienteNome">Só nas respostas do CRM; fica nulo quando o cliente foi excluído ou não foi buscado.</param>
    public static PedidoResponse ParaResponse(this Pedido p, string? clienteNome = null) => new(
        p.PedidoId, p.ClienteId, p.ServicoId, p.ServicoNome, p.Preco, p.DuracaoMinutos,
        p.ProfissionalId, p.InicioDesejado, p.Observacao, p.Status, p.MotivoRecusa, p.AgendamentoId, p.CriadoEm,
        clienteNome);
}
