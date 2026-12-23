using Vezz.Domain.Common;

namespace Vezz.Domain.Agenda;

public enum StatusAgendamento { Marcado = 1, Concluido = 2, Cancelado = 3, NaoCompareceu = 4 }

public class Agendamento : Entidade
{
    private Agendamento() { }

    public string AgendamentoId { get; private set; } = null!;
    public override string Chave => AgendamentoId;

    public string ClienteId { get; private set; } = null!;

    // É o usuarioId de quem atende.
    public string ProfissionalId { get; private set; } = null!;

    public string ServicoId { get; private set; } = null!;
    public string? PedidoId { get; private set; }
    public string ServicoNome { get; private set; } = null!;
    public decimal Preco { get; private set; }
    public DateTime Inicio { get; private set; }
    public DateTime Fim { get; private set; }
    public StatusAgendamento Status { get; private set; }

    // Aviso do cliente de que vai chegar depois do horário (só informativo para o salão).
    public int? AtrasoMinutos { get; private set; }
    public DateTime? AtrasoAvisadoEm { get; private set; }

    public static Result<Agendamento> Criar(
        string clienteId, string profissionalId, string servicoId, string servicoNome, decimal preco,
        int duracaoMinutos, DateTime inicio, string? pedidoId = null)
    {
        if (!Horario.Valido(inicio))
            return AgendaErros.HorarioInvalido;
        if (!Horario.DentroDoPrazo(inicio))
            return AgendaErros.HorarioDistante;

        return new Agendamento
        {
            ClienteId = clienteId,
            ProfissionalId = profissionalId,
            ServicoId = servicoId,
            PedidoId = pedidoId,
            ServicoNome = servicoNome,
            Preco = preco,
            Inicio = inicio,
            Fim = inicio.AddMinutes(duracaoMinutos),
            Status = StatusAgendamento.Marcado
        };
    }

    /// <summary>O cliente avisa que vai atrasar: de 5 a 60 minutos, em múltiplos de 5, só enquanto está marcado.</summary>
    public Result RegistrarAtraso(int minutos)
    {
        if (minutos is < 5 or > 60 || minutos % 5 != 0)
            return Result.Falha(AgendaErros.AtrasoInvalido);
        if (Status != StatusAgendamento.Marcado)
            return Result.Falha(AgendaErros.StatusNaoPermite);

        AtrasoMinutos = minutos;
        AtrasoAvisadoEm = DateTime.UtcNow;
        return Result.Ok();
    }

    public Result Concluir() => Encerrar(StatusAgendamento.Concluido);
    public Result Cancelar() => Encerrar(StatusAgendamento.Cancelado);
    public Result RegistrarFalta() => Encerrar(StatusAgendamento.NaoCompareceu);

    private Result Encerrar(StatusAgendamento novo)
    {
        if (Status != StatusAgendamento.Marcado)
            return Result.Falha(AgendaErros.StatusNaoPermite);

        Status = novo;
        return Result.Ok();
    }
}
