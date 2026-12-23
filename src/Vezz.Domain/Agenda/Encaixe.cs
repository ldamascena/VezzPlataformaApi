using Vezz.Domain.Common;
using Vezz.Domain.Servicos;

namespace Vezz.Domain.Agenda;

// Os números são gravados no banco: não reordene nem reaproveite.
public enum StatusEncaixe { Aguardando = 1, Atendido = 2, Cancelado = 3 }

/// <summary>
/// Cliente na lista de espera de um horário já ocupado. Nunca ocupa a agenda:
/// só vira agendamento quando o salão o promove e o horário está livre.
/// </summary>
public class Encaixe : Entidade
{
    public const int MaximoAguardandoPorCliente = 3;

    private Encaixe() { }

    public string EncaixeId { get; private set; } = null!;
    public override string Chave => EncaixeId;

    public string ClienteId { get; private set; } = null!;
    public string ServicoId { get; private set; } = null!;

    // Cópia do serviço no momento do encaixe: mudar o preço depois não altera o combinado.
    public string ServicoNome { get; private set; } = null!;
    public decimal Preco { get; private set; }
    public int DuracaoMinutos { get; private set; }

    // O encaixe é sempre de um profissional: a fila é por agenda.
    public string ProfissionalId { get; private set; } = null!;
    public DateTime InicioDesejado { get; private set; }
    public DateTime FimDesejado => InicioDesejado.AddMinutes(DuracaoMinutos);
    public string? Observacao { get; private set; }
    public StatusEncaixe Status { get; private set; }
    public string? AgendamentoId { get; private set; }

    public static Result<Encaixe> Criar(
        string clienteId, Servico servico, string profissionalId, DateTime inicioDesejado, string? observacao)
    {
        if (!Horario.Valido(inicioDesejado))
            return AgendaErros.HorarioInvalido;
        if (!Horario.DentroDoPrazo(inicioDesejado))
            return AgendaErros.HorarioDistante;
        if (observacao?.Length > 500)
            return AgendaErros.ObservacaoLonga;

        return new Encaixe
        {
            ClienteId = clienteId,
            ServicoId = servico.ServicoId,
            ServicoNome = servico.Nome,
            Preco = servico.Preco,
            DuracaoMinutos = servico.DuracaoMinutos,
            ProfissionalId = profissionalId,
            InicioDesejado = inicioDesejado,
            Observacao = string.IsNullOrWhiteSpace(observacao) ? null : observacao.Trim(),
            Status = StatusEncaixe.Aguardando
        };
    }

    public Result Atender(string agendamentoId) => Encerrar(StatusEncaixe.Atendido, () => AgendamentoId = agendamentoId);

    public Result Cancelar() => Encerrar(StatusEncaixe.Cancelado, () => { });

    private Result Encerrar(StatusEncaixe novo, Action alterar)
    {
        if (Status != StatusEncaixe.Aguardando)
            return Result.Falha(AgendaErros.StatusNaoPermite);

        Status = novo;
        alterar();
        return Result.Ok();
    }
}
