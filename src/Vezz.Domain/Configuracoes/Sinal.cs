using Vezz.Domain.Common;

namespace Vezz.Domain.Configuracoes;

// Os números são gravados no banco: não reordene nem reaproveite.
public enum TipoSinal { Percentual = 1, ValorFixo = 2 }

/// <summary>Pagamento antecipado exigido pela empresa. Por enquanto só a regra, sem cobrança.</summary>
public sealed record Sinal
{
    private Sinal() { }

    public TipoSinal Tipo { get; private set; }
    public decimal Valor { get; private set; }

    public static Result<Sinal> Criar(TipoSinal? tipo, decimal? valor)
    {
        if (tipo is not { } t || !Enum.IsDefined(t) || valor is not { } v
            || v <= 0 || v > 100_000 || decimal.Round(v, 2) != v
            || (t == TipoSinal.Percentual && v is < 1 or > 100))
            return ConfiguracaoErros.SinalInvalido;

        return new Sinal { Tipo = t, Valor = v };
    }
}
