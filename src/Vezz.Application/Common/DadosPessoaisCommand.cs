using Vezz.Domain.Clientes;
using Vezz.Domain.Common;

namespace Vezz.Application.Common;

public record DadosPessoaisCommand(string Nome, string Telefone, string? Email, DateOnly? DataNascimento);

public static class DadosPessoaisMappings
{
    public static Result<DadosPessoais> ParaDominio(this DadosPessoaisCommand dados) =>
        DadosPessoais.Criar(dados.Nome, dados.Telefone, dados.Email, dados.DataNascimento);
}
