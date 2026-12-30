using Vezz.Api.Common;
using Vezz.Application.ContasCliente.Atualizar;
using Vezz.Application.ContasCliente.AtualizarAlergias;
using Vezz.Application.ContasCliente.Login;
using Vezz.Application.ContasCliente.Registrar;
using Vezz.Application.ContasCliente.Vincular;
using Vezz.Domain.Clientes;

namespace Vezz.Api.Features.ContasCliente;

public record RegistrarContaRequest(
    string Nome, string Telefone, string Senha, string? Email = null, DateOnly? DataNascimento = null) : IDadosPessoaisRequest;

public record LoginClienteRequest(string Telefone, string Senha, bool ManterConectado = false);

public record AtualizarContaRequest(
    string Nome, string Telefone, string? Email = null, DateOnly? DataNascimento = null,
    string? SenhaAtual = null) : IDadosPessoaisRequest;

public record AlergiasRequest(string? Alergias = null, bool ConsentimentoDadosSaude = false);

public static class ContaClienteRequestMappings
{
    public static RegistrarContaCommand ParaCommand(this RegistrarContaRequest r) => new(r.ParaDados(), r.Senha);

    public static LoginClienteCommand ParaCommand(this LoginClienteRequest r) => new(r.Telefone, r.Senha, r.ManterConectado);

    public static AtualizarContaCommand ParaCommand(this AtualizarContaRequest r, string contaId) =>
        new(contaId, r.ParaDados(), r.SenhaAtual);

    public static VincularSalaoCommand ParaVinculo(this AlergiasRequest r, string contaId, string empresaId) =>
        new(contaId, empresaId, r.Alergias, r.ConsentimentoDadosSaude);

    public static AtualizarAlergiasCommand ParaCommand(this AlergiasRequest r, string contaId, string empresaId) =>
        new(contaId, empresaId, r.Alergias, r.ConsentimentoDadosSaude);
}

public class RegistrarContaValidador : IValidador<RegistrarContaRequest>
{
    public IEnumerable<(string Campo, string Mensagem)> Validar(RegistrarContaRequest request) =>
        [.. request.ValidarDadosPessoais(), .. Regras.Senha("Senha", request.Senha)];
}

public class LoginClienteValidador : IValidador<LoginClienteRequest>
{
    public IEnumerable<(string Campo, string Mensagem)> Validar(LoginClienteRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Telefone) || request.Telefone.Length > 30)
            yield return ("Telefone", "Informe o telefone.");
        if (string.IsNullOrEmpty(request.Senha) || request.Senha.Length > 100)
            yield return ("Senha", "Informe a senha.");
    }
}

public class AtualizarContaValidador : IValidador<AtualizarContaRequest>
{
    public IEnumerable<(string Campo, string Mensagem)> Validar(AtualizarContaRequest request)
    {
        foreach (var erro in request.ValidarDadosPessoais()) yield return erro;
        if (request.SenhaAtual?.Length > 100)
            yield return ("SenhaAtual", "No máximo 100 caracteres.");
    }
}

public class AlergiasValidador : IValidador<AlergiasRequest>
{
    public IEnumerable<(string Campo, string Mensagem)> Validar(AlergiasRequest request)
    {
        if (request.Alergias?.Length > Cliente.TextoMaximo)
            yield return ("Alergias", ClienteErros.TextoLongo.Mensagem);
    }
}
