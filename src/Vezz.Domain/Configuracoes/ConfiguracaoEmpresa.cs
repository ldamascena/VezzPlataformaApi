using Vezz.Domain.Common;

namespace Vezz.Domain.Configuracoes;

/// <summary>Escolhas feitas pela própria empresa. Existe um único registro no banco dela.</summary>
public class ConfiguracaoEmpresa : Entidade
{
    public string ConfiguracaoId { get; private set; } = null!;
    public override string Chave => ConfiguracaoId;

    // Id fixo: há um único registro por empresa.
    public const string IdUnico = "00000000-0000-0000-0000-000000000001";

    private ConfiguracaoEmpresa() { }

    public bool EmiteNotaFiscal { get; private set; }
    public bool AceitaAgendamentoOnline { get; private set; }

    // Nulo quando a empresa não exige sinal.
    public Sinal? Sinal { get; private set; }

    public RegrasAgenda Agenda { get; private set; } = RegrasAgenda.Padrao();
    public RegraCancelamento Cancelamento { get; private set; } = RegraCancelamento.Padrao();

    // Vazia significa sem restrição; preenchida, dia ausente é dia fechado.
    public List<HorarioDia> Horarios { get; private set; } = [];

    public static ConfiguracaoEmpresa Padrao() => new() { ConfiguracaoId = IdUnico };

    public void Atualizar(bool emiteNotaFiscal, bool aceitaAgendamentoOnline)
    {
        EmiteNotaFiscal = emiteNotaFiscal;
        AceitaAgendamentoOnline = aceitaAgendamentoOnline;
    }

    public void DefinirSinal(Sinal? sinal) => Sinal = sinal;
    public void DefinirAgenda(RegrasAgenda agenda) => Agenda = agenda;
    public void DefinirCancelamento(RegraCancelamento cancelamento) => Cancelamento = cancelamento;

    public Result DefinirHorarios(IReadOnlyList<HorarioDia> horarios)
    {
        if (horarios.DistinctBy(h => h.DiaSemana).Count() != horarios.Count)
            return Result.Falha(ConfiguracaoErros.HorariosInvalidos);

        Horarios = horarios.OrderBy(h => h.DiaSemana).ToList();
        return Result.Ok();
    }

    /// <summary>Vale para pedidos do aplicativo. O salão agenda e aceita quando quiser.</summary>
    public Result PermitePedido(DateTime inicioUtc, int duracaoMinutos, DateTime agoraUtc)
    {
        if (Agenda.AntecedenciaMinimaHoras is { } horas && inicioUtc < agoraUtc.AddHours(horas))
            return Result.Falha(ConfiguracaoErros.MuitoEmCimaDaHora);
        if (Agenda.AntecedenciaMaximaDias is { } dias && inicioUtc > agoraUtc.AddDays(dias))
            return Result.Falha(ConfiguracaoErros.MuitoDistante);
        if (Horarios.Count == 0)
            return Result.Ok();

        // Evita estourar o limite do DateTime nas somas abaixo.
        if (inicioUtc > DateTime.MaxValue.AddDays(-2))
            return Result.Falha(ConfiguracaoErros.ForaDoHorario);

        var fuso = TimeZoneInfo.FindSystemTimeZoneById(Agenda.FusoHorario);
        var inicio = TimeZoneInfo.ConvertTimeFromUtc(inicioUtc, fuso);
        var fim = TimeZoneInfo.ConvertTimeFromUtc(inicioUtc.AddMinutes(duracaoMinutos), fuso);
        var dia = Horarios.FirstOrDefault(h => h.DiaSemana == inicio.DayOfWeek);

        return dia is not null && inicio.Date == fim.Date
            && dia.Comporta(TimeOnly.FromDateTime(inicio), TimeOnly.FromDateTime(fim))
                ? Result.Ok()
                : Result.Falha(ConfiguracaoErros.ForaDoHorario);
    }
}
