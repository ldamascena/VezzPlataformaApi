using Vezz.Domain.Empresas;

namespace Vezz.Tests;

public class DomainTests
{
    private static DadosPessoaFisica Fisica => DadosPessoaFisica.Criar("Maria Silva", null).Valor;

    [Theory]
    [InlineData("529.982.247-25", "52998224725")]
    [InlineData("11.222.333/0001-81", "11222333000181")]
    [InlineData("12.abc.345/01de-35", "12ABC34501DE35")] // CNPJ alfanumérico
    public void Documento_valido_e_normalizado(string entrada, string esperado)
    {
        var resultado = Documento.Criar(entrada);

        Assert.True(resultado.Sucesso);
        Assert.Equal(esperado, resultado.Valor.Valor);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("529.982.247-24")]
    [InlineData("111.111.111-11")]
    [InlineData("11.222.333/0001-80")]
    [InlineData("12.ABC.345/01DE-34")]
    [InlineData("00000000000000")]
    public void Documento_invalido_e_recusado(string? entrada) =>
        Assert.Equal(EmpresaErros.DocumentoInvalido, Documento.Criar(entrada).Erro);

    [Fact]
    public void Empresa_exige_segmento()
    {
        var resultado = Empresa.Criar("Studio", "52998224725", "a@b.com", "11999990000", [],
            TipoPessoa.Fisica, EnderecoTests.Valido(), Fisica);

        Assert.Equal(EmpresaErros.SemSegmento, resultado.Erro);
    }

    [Fact]
    public void Empresa_nasce_ativa_e_pode_ser_suspensa_e_reativada()
    {
        var empresa = Empresa.Criar("Studio", "52998224725", "a@b.com", "11999990000",
            [Segmento.Barbearia, Segmento.Barbearia], TipoPessoa.Fisica, EnderecoTests.Valido(), Fisica).Valor;
        Assert.True(empresa.Ativa);
        Assert.Single(empresa.Segmentos);

        empresa.Suspender();
        Assert.False(empresa.Ativa);

        empresa.Reativar();
        Assert.True(empresa.Ativa);
    }

    [Theory]
    [InlineData("Studio Bela", "studio_bela")]
    [InlineData("  Salão da Conceição & Cia. ", "salao_da_conceicao_cia")]
    [InlineData("!!", "empresa")]
    [InlineData("Barbearia do João Pedro e Filhos Ltda", "barbearia_do_joao_pedro_e_filh")]
    [InlineData("Barbearia e Estetica do Bairro X", "barbearia_e_estetica_do_bairro")]
    public void Nome_do_banco_vem_do_nome_fantasia_com_sufixo(string nomeFantasia, string legivel)
    {
        Empresa Nova() => Empresa.Criar(nomeFantasia, "52998224725", "a@b.com", "11999990000",
            [Segmento.Barbearia], TipoPessoa.Fisica, EnderecoTests.Valido(), Fisica).Valor;

        var nome = Nova().NomeBanco;

        Assert.Matches($"^{legivel}_[0-9a-f]{{6}}$", nome);
        Assert.NotEqual(nome, Nova().NomeBanco);
    }

    [Fact]
    public void Pessoa_fisica_nao_aceita_cnpj()
    {
        var resultado = Empresa.Criar("Studio", "11222333000181", "a@b.com", "11999990000",
            [Segmento.Estetica], TipoPessoa.Fisica, EnderecoTests.Valido(), Fisica);

        Assert.Equal(EmpresaErros.DadosIncompativeis, resultado.Erro);
    }

    [Fact]
    public void Pessoa_juridica_exige_os_proprios_dados()
    {
        var resultado = Empresa.Criar("Studio", "11222333000181", "a@b.com", "11999990000",
            [Segmento.Estetica], TipoPessoa.Juridica, EnderecoTests.Valido(), Fisica);

        Assert.Equal(EmpresaErros.DadosIncompativeis, resultado.Erro);
    }

    [Fact]
    public void Responsavel_precisa_ter_cpf()
    {
        var resultado = DadosPessoaJuridica.Criar(
            "Studio LTDA", null, null, "Maria Silva", "11222333000181");

        Assert.Equal(EmpresaErros.ResponsavelInvalido, resultado.Erro);
    }
}
