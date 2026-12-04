using Vezz.Domain.Empresas;

namespace Vezz.Tests;

public class EnderecoTests
{
    public static Endereco Valido(double? latitude = null, double? longitude = null) => Endereco.Criar(
        "01001-000", "Praça da Sé", "1", null, "Sé", "São Paulo", "SP", latitude, longitude).Valor;

    [Fact]
    public void Endereco_incompleto_e_recusado() =>
        Assert.Equal(EmpresaErros.EnderecoInvalido,
            Endereco.Criar("01001-000", "Praça da Sé", "", null, "Sé", "São Paulo", "SP").Erro);

    [Theory]
    [InlineData(-23.55, null)]
    [InlineData(null, -46.63)]
    [InlineData(91d, 0d)]
    [InlineData(0d, -181d)]
    [InlineData(double.NaN, 0d)]
    public void Coordenadas_invalidas_sao_recusadas(double? latitude, double? longitude) =>
        Assert.Equal(EmpresaErros.CoordenadasInvalidas, Endereco.Criar(
            "01001-000", "Praça da Sé", "1", null, "Sé", "São Paulo", "SP", latitude, longitude).Erro);
}
