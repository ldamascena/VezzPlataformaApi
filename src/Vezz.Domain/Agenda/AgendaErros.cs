using Vezz.Domain.Common;

namespace Vezz.Domain.Agenda;

public static class AgendaErros
{
    public static readonly Erro PedidoNaoEncontrado = new(TipoErro.NaoEncontrado, "Pedido não encontrado.");
    public static readonly Erro AgendamentoNaoEncontrado = new(TipoErro.NaoEncontrado, "Agendamento não encontrado.");

    public static readonly Erro HorarioInvalido = new(TipoErro.Validacao,
        "O horário deve ser no futuro e em múltiplos de 5 minutos.");
    public static readonly Erro HorarioDistante = new(TipoErro.Validacao,
        "Agende no máximo um ano à frente.");
    public static readonly Erro ProfissionalInvalido = new(TipoErro.Validacao,
        "Informe um profissional ativo desta empresa.");
    public static readonly Erro ObservacaoLonga = new(TipoErro.Validacao, "O texto tem no máximo 500 caracteres.");

    public static readonly Erro AtrasoInvalido = new(TipoErro.Validacao,
        "Informe o atraso em minutos, de 5 a 60, de 5 em 5.");
    public static readonly Erro HorarioJaPassou = new(TipoErro.Conflito,
        "Esse horário já passou. Fale com o estabelecimento.");

    public static readonly Erro EncaixeNaoEncontrado = new(TipoErro.NaoEncontrado, "Encaixe não encontrado.");

    public static readonly Erro HorarioOcupado = new(TipoErro.Conflito, "O profissional já tem esse horário ocupado.");
    public static readonly Erro StatusNaoPermite = new(TipoErro.Conflito, "A situação atual não permite essa ação.");
    public static readonly Erro MuitosPendentes = new(TipoErro.Conflito,
        "Aguarde o estabelecimento responder os pedidos pendentes.");

    public static readonly Erro HorarioLivre = new(TipoErro.Conflito,
        "O horário está livre: faça o pedido normalmente, sem entrar na lista de espera.");
    public static readonly Erro SemHorarioDisponivel = new(TipoErro.Conflito,
        "Já existe agendamento e encaixe em espera para esse horário.");
    public static readonly Erro MuitosEncaixes = new(TipoErro.Conflito,
        "Você já está em muitas listas de espera. Aguarde o estabelecimento responder.");

    public static readonly Erro EncaixeDesativado = new(TipoErro.Proibido,
        "Este estabelecimento não aceita encaixe.");
    public static readonly Erro ProfissionalSoParaSi = new(TipoErro.Proibido,
        "O profissional só pode criar agendamentos na própria agenda.");

    public static readonly Erro OnlineDesativado = new(TipoErro.Proibido,
        "Este estabelecimento não aceita agendamento pelo aplicativo.");
}
