using Vezz.Domain.Common;

namespace Vezz.Domain.Configuracoes;

public sealed record RegrasAgenda
{
    public const string FusoPadrao = "America/Sao_Paulo";

    private RegrasAgenda() { }

    // Nulo significa sem limite.
    public int? AntecedenciaMinimaHoras { get; private set; }
    public int? AntecedenciaMaximaDias { get; private set; }

    // Lista de espera para quem pede um horário já pedido. Ainda sem efeito.
    public bool PermiteEncaixe { get; private set; }

    // Acima deste total de pedidos sem resposta, o responsável é avisado.
    public int? LimitePendentesAviso { get; private set; }

    public string FusoHorario { get; private set; } = FusoPadrao;

    public static RegrasAgenda Padrao() => new();

    public static Result<RegrasAgenda> Criar(
        int? antecedenciaMinimaHoras, int? antecedenciaMaximaDias, bool permiteEncaixe,
        int? limitePendentesAviso, string? fusoHorario)
    {
        if (antecedenciaMinimaHoras is < 0 or > 720 || antecedenciaMaximaDias is < 1 or > 365
            || antecedenciaMinimaHoras > antecedenciaMaximaDias * 24)
            return ConfiguracaoErros.AntecedenciaInvalida;
        if (limitePendentesAviso is < 1 or > 1000)
            return ConfiguracaoErros.LimitePendentesInvalido;

        var fuso = string.IsNullOrWhiteSpace(fusoHorario) ? FusoPadrao : fusoHorario.Trim();
        if (!TimeZoneInfo.TryFindSystemTimeZoneById(fuso, out var zona) || !zona.HasIanaId)
            return ConfiguracaoErros.FusoInvalido;

        return new RegrasAgenda
        {
            AntecedenciaMinimaHoras = antecedenciaMinimaHoras,
            AntecedenciaMaximaDias = antecedenciaMaximaDias,
            PermiteEncaixe = permiteEncaixe,
            LimitePendentesAviso = limitePendentesAviso,
            FusoHorario = fuso
        };
    }
}
