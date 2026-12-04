using Vezz.Domain.Common;

namespace Vezz.Domain.Configuracoes;

/// <summary>Expediente de um dia da semana, no fuso da empresa.</summary>
public sealed record HorarioDia
{
    private HorarioDia() { }

    public DayOfWeek DiaSemana { get; private set; }
    public TimeOnly Abre { get; private set; }
    public TimeOnly Fecha { get; private set; }
    public TimeOnly? IntervaloInicio { get; private set; }
    public TimeOnly? IntervaloFim { get; private set; }

    public static Result<HorarioDia> Criar(
        DayOfWeek diaSemana, TimeOnly abre, TimeOnly fecha, TimeOnly? intervaloInicio, TimeOnly? intervaloFim)
    {
        var intervaloValido = (intervaloInicio, intervaloFim) switch
        {
            (null, null) => true,
            ({ } inicio, { } fim) => abre < inicio && inicio < fim && fim < fecha,
            _ => false
        };
        if (!Enum.IsDefined(diaSemana) || abre >= fecha || !intervaloValido)
            return ConfiguracaoErros.HorariosInvalidos;

        return new HorarioDia
        {
            DiaSemana = diaSemana,
            Abre = abre,
            Fecha = fecha,
            IntervaloInicio = intervaloInicio,
            IntervaloFim = intervaloFim
        };
    }

    /// <summary>O atendimento inteiro cabe no expediente, sem tocar o intervalo.</summary>
    public bool Comporta(TimeOnly inicio, TimeOnly fim) =>
        inicio >= Abre && fim <= Fecha && inicio < fim
        && !(IntervaloInicio is { } pausa && IntervaloFim is { } volta && inicio < volta && fim > pausa);
}
