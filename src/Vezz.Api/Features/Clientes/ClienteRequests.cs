using Vezz.Api.Common;
using Vezz.Application.Clientes.Atualizar;
using Vezz.Application.Clientes.Cadastrar;
using Vezz.Domain.Clientes;

namespace Vezz.Api.Features.Clientes;

/// <summary>Usado no cadastro e na edição. Na edição, campo omitido é apagado.</summary>
public record ClienteRequest(
    string Nome, string Telefone, string? Email = null, DateOnly? DataNascimento = null,
    string? Observacoes = null, string? Alergias = null,
    bool ConsentimentoDadosSaude = false) : IDadosPessoaisRequest;

public static class ClienteRequestMappings
{
    public static CadastrarClienteCommand ParaCommand(this ClienteRequest r, string empresaId) =>
        new(empresaId, r.ParaDados(), r.Observacoes, r.Alergias, r.ConsentimentoDadosSaude);

    public static AtualizarClienteCommand ParaCommand(this ClienteRequest r, string empresaId, string clienteId) =>
        new(empresaId, clienteId, r.ParaDados(), r.Observacoes, r.Alergias, r.ConsentimentoDadosSaude);
}

public class ClienteValidador : IValidador<ClienteRequest>
{
    public IEnumerable<(string Campo, string Mensagem)> Validar(ClienteRequest request)
    {
        foreach (var erro in request.ValidarDadosPessoais()) yield return erro;

        if (request.Observacoes?.Length > Cliente.TextoMaximo)
            yield return ("Observacoes", ClienteErros.TextoLongo.Mensagem);
        if (request.Alergias?.Length > Cliente.TextoMaximo)
            yield return ("Alergias", ClienteErros.TextoLongo.Mensagem);
    }
}
