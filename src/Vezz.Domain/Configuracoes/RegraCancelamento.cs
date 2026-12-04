using Vezz.Domain.Common;

namespace Vezz.Domain.Configuracoes;

/// <summary>Até quando o cliente cancela sem penalidade, e se o sinal é retido fora disso ou na falta.</summary>
public sealed record RegraCancelamento
{
    private RegraCancelamento() { }

    public int? PrazoHoras { get; private set; }
    public bool RetemSinal { get; private set; }

    public static RegraCancelamento Padrao() => new();

    public static Result<RegraCancelamento> Criar(int? prazoHoras, bool retemSinal)
    {
        if (prazoHoras is < 0 or > 720)
            return ConfiguracaoErros.CancelamentoInvalido;

        return new RegraCancelamento { PrazoHoras = prazoHoras, RetemSinal = retemSinal };
    }
}
