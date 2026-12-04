namespace Vezz.Domain.Agenda;

public static class Horario
{
    public const int MinutosPorBloco = 5;

    public static bool Valido(DateTime inicioUtc) =>
        inicioUtc > DateTime.UtcNow
        && inicioUtc.Ticks % TimeSpan.FromMinutes(MinutosPorBloco).Ticks == 0;

    public static bool DentroDoPrazo(DateTime inicioUtc) => inicioUtc <= DateTime.UtcNow.AddYears(1);
}
