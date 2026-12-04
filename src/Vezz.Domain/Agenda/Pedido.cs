using Vezz.Domain.Common;
using Vezz.Domain.Servicos;

namespace Vezz.Domain.Agenda;

// Os números são gravados no banco: não reordene nem reaproveite.
public enum StatusPedido { Pendente = 1, Aceito = 2, Recusado = 3, Cancelado = 4 }

/// <summary>Solicitação do cliente. Vira agendamento quando o salão aceita.</summary>
public class Pedido : Entidade
{
    public const int MaximoPendentesPorCliente = 3;

    private Pedido() { }

    public string PedidoId { get; private set; } = null!;
    public override string Chave => PedidoId;

    public string ClienteId { get; private set; } = null!;
    public string ServicoId { get; private set; } = null!;

    // Cópia do serviço no momento do pedido: mudar o preço depois não altera o combinado.
    public string ServicoNome { get; private set; } = null!;
    public decimal Preco { get; private set; }
    public int DuracaoMinutos { get; private set; }

    public string? ProfissionalId { get; private set; }
    public DateTime InicioDesejado { get; private set; }
    public string? Observacao { get; private set; }
    public StatusPedido Status { get; private set; }
    public string? MotivoRecusa { get; private set; }
    public string? AgendamentoId { get; private set; }

    public static Result<Pedido> Criar(
        string clienteId, Servico servico, string? profissionalId, DateTime inicioDesejado, string? observacao)
    {
        if (!Horario.Valido(inicioDesejado))
            return AgendaErros.HorarioInvalido;
        if (observacao?.Length > 500)
            return AgendaErros.ObservacaoLonga;

        return new Pedido
        {
            ClienteId = clienteId,
            ServicoId = servico.ServicoId,
            ServicoNome = servico.Nome,
            Preco = servico.Preco,
            DuracaoMinutos = servico.DuracaoMinutos,
            ProfissionalId = profissionalId,
            InicioDesejado = inicioDesejado,
            Observacao = string.IsNullOrWhiteSpace(observacao) ? null : observacao.Trim(),
            Status = StatusPedido.Pendente
        };
    }

    public Result Aceitar(string agendamentoId) => Responder(StatusPedido.Aceito, () => AgendamentoId = agendamentoId);

    public Result Recusar(string? motivo)
    {
        if (motivo?.Length > 500)
            return Result.Falha(AgendaErros.ObservacaoLonga);

        return Responder(StatusPedido.Recusado, () => MotivoRecusa = motivo?.Trim());
    }

    public Result Cancelar() => Responder(StatusPedido.Cancelado, () => { });

    private Result Responder(StatusPedido novo, Action alterar)
    {
        if (Status != StatusPedido.Pendente)
            return Result.Falha(AgendaErros.StatusNaoPermite);

        Status = novo;
        alterar();
        return Result.Ok();
    }
}
