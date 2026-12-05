using Vezz.Domain.Common;

namespace Vezz.Domain.Configuracoes;

public static class ConfiguracaoErros
{
    public static readonly Erro SinalInvalido = new(TipoErro.Validacao,
        "No sinal, informe um percentual de 1 a 100 ou um valor fixo maior que zero, com até 2 casas.");
    public static readonly Erro AntecedenciaInvalida = new(TipoErro.Validacao,
        "A antecedência mínima vai de 0 a 720 horas e a máxima de 1 a 365 dias, sem a mínima passar da máxima.");
    public static readonly Erro LimitePendentesInvalido = new(TipoErro.Validacao,
        "O limite de pedidos pendentes vai de 1 a 1000.");
    public static readonly Erro FusoInvalido = new(TipoErro.Validacao,
        "Informe um fuso horário IANA, como America/Sao_Paulo.");
    public static readonly Erro CancelamentoInvalido = new(TipoErro.Validacao,
        "O prazo de cancelamento vai de 0 a 720 horas.");
    public static readonly Erro HorariosInvalidos = new(TipoErro.Validacao,
        "Informe cada dia uma vez, com abertura antes do fechamento e o intervalo completo dentro do expediente.");

    public static readonly Erro ForaDoHorario = new(TipoErro.Validacao,
        "O horário está fora do funcionamento do estabelecimento.");
    public static readonly Erro MuitoEmCimaDaHora = new(TipoErro.Validacao,
        "O estabelecimento exige mais antecedência para o pedido.");
    public static readonly Erro MuitoDistante = new(TipoErro.Validacao,
        "O estabelecimento ainda não aceita pedidos para uma data tão distante.");
}
