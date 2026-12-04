using Vezz.Domain.Agenda;

namespace Vezz.Application.Pedidos;

public record PedidoResponse(
    string PedidoId, string ClienteId, string ServicoId, string ServicoNome, decimal Preco, int DuracaoMinutos,
    string? ProfissionalId, DateTime InicioDesejado, string? Observacao, StatusPedido Status,
    string? MotivoRecusa, string? AgendamentoId, DateTime CriadoEm);

public static class PedidoMappings
{
    public static PedidoResponse ParaResponse(this Pedido p) => new(
        p.PedidoId, p.ClienteId, p.ServicoId, p.ServicoNome, p.Preco, p.DuracaoMinutos,
        p.ProfissionalId, p.InicioDesejado, p.Observacao, p.Status, p.MotivoRecusa, p.AgendamentoId, p.CriadoEm);
}
