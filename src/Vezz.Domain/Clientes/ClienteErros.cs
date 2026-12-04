using Vezz.Domain.Common;

namespace Vezz.Domain.Clientes;

public static class ClienteErros
{
    public static readonly Erro NaoEncontrado = new(TipoErro.NaoEncontrado, "Cliente não encontrado.");
    public static readonly Erro TelefoneEmUso = new(TipoErro.Conflito, "Telefone já cadastrado.");
    public static readonly Erro TemAgendamentosFuturos = new(TipoErro.Conflito,
        "Cancele os agendamentos futuros do cliente antes de excluí-lo.");
    public static readonly Erro SenhaAtualInvalida = new(TipoErro.Validacao,
        "Para trocar o telefone, informe a senha atual (senhaAtual).");
    public static readonly Erro CredenciaisInvalidas = new(TipoErro.NaoAutorizado, "Telefone ou senha inválidos.");

    public static readonly Erro NomeInvalido = new(TipoErro.Validacao, "O nome deve ter entre 2 e 100 caracteres.");
    public static readonly Erro TelefoneInvalido = new(TipoErro.Validacao, "Informe DDD e número.");
    public static readonly Erro EmailInvalido = new(TipoErro.Validacao, "Informe um e-mail válido.");
    public static readonly Erro DataNascimentoInvalida = new(TipoErro.Validacao, "Data de nascimento inválida.");


    public static readonly Erro TextoLongo = new(TipoErro.Validacao,
        "Observações e alergias têm no máximo 500 caracteres.");

    public static readonly Erro SemConsentimento = new(TipoErro.Validacao,
        "Para registrar alergias é preciso o consentimento do cliente (consentimentoDadosSaude).");
}
