using Vezz.Application.Common;

namespace Vezz.Api.Common;

public interface IDadosPessoaisRequest
{
    string Nome { get; }
    string Telefone { get; }
    string? Email { get; }
    DateOnly? DataNascimento { get; }
}

public static class DadosPessoaisRequestMappings
{
    public static DadosPessoaisCommand ParaDados(this IDadosPessoaisRequest r) =>
        new(r.Nome, r.Telefone, r.Email, r.DataNascimento);

    public static IEnumerable<(string Campo, string Mensagem)> ValidarDadosPessoais(
        this IDadosPessoaisRequest request)
    {
        var resultado = request.ParaDados().ParaDominio();
        if (!resultado.Sucesso)
            yield return ("DadosPessoais", resultado.Erro!.Mensagem);
    }
}
