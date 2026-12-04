using Vezz.Domain.Common;
using Vezz.Domain.Empresas;

namespace Vezz.Application.Empresas;

public record EnderecoDados(
    string Cep, string Logradouro, string Numero, string? Complemento, string Bairro, string Cidade, string Uf,
    double? Latitude = null, double? Longitude = null);

public static class EnderecoMappings
{
    public static Result<Endereco> ParaDominio(this EnderecoDados e) => Endereco.Criar(
        e.Cep, e.Logradouro, e.Numero, e.Complemento, e.Bairro, e.Cidade, e.Uf, e.Latitude, e.Longitude);

    public static EnderecoDados? ParaDados(this Endereco? e) => e is null
        ? null
        : new(e.Cep, e.Logradouro, e.Numero, e.Complemento, e.Bairro, e.Cidade, e.Uf,
            e.Localizacao?.Latitude, e.Localizacao?.Longitude);
}
