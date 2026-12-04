using Vezz.Domain.Clientes;

namespace Vezz.Tests;

public class ClienteDomainTests
{
    private static DadosPessoais Dados => DadosPessoais.Criar("Ana", "(11) 98888-7777", null, null).Valor;

    [Theory]
    [InlineData("(11) 98888-7777")]
    [InlineData("+55 11 98888-7777")]
    [InlineData("11988887777")]
    public void Telefone_e_normalizado(string entrada) =>
        Assert.Equal("11988887777", DadosPessoais.NormalizarTelefone(entrada));

    [Fact]
    public void Alergia_exige_consentimento()
    {
        var cliente = Cliente.CriarNoBalcao(Dados);

        Assert.Equal(ClienteErros.SemConsentimento, cliente.DefinirAlergias("Acetona", false).Erro);
        Assert.Null(cliente.Alergias);

        Assert.True(cliente.DefinirAlergias("Acetona", true).Sucesso);
        Assert.NotNull(cliente.ConsentimentoSaudeEm);

        // Reenviar o mesmo texto não pede consentimento outra vez; apagar limpa a data.
        Assert.True(cliente.DefinirAlergias("Acetona", false).Sucesso);
        Assert.True(cliente.DefinirAlergias(null, false).Sucesso);
        Assert.Null(cliente.ConsentimentoSaudeEm);
    }

}
