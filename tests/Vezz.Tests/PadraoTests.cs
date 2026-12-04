using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Vezz.Domain.Common;
using Vezz.Domain.Empresas;
using Vezz.Infrastructure.Persistence;

namespace Vezz.Tests;

/// <summary>Garante que entidades novas sigam o padrão. Lê só o modelo, sem banco.</summary>
public class PadraoTests
{
    private static List<IEntityType> Tabelas()
    {
        using var plataforma = new PlataformaDesignFactory().CreateDbContext([]);
        using var empresa = new EmpresaDesignFactory().CreateDbContext([]);
        return [.. plataforma.Model.GetEntityTypes(), .. empresa.Model.GetEntityTypes()];
    }

    [Fact]
    public void Toda_tabela_guarda_uma_Entidade() =>
        Assert.All(Tabelas(), t => Assert.True(t.ClrType.IsSubclassOf(typeof(Entidade)), t.ClrType.Name));

    [Fact]
    public void Tabelas_e_colunas_usam_snake_case() =>
        Assert.All(Tabelas(), tabela =>
        {
            var nomes = tabela.GetProperties().Select(p => p.GetColumnName()).Append(tabela.GetTableName()!);
            Assert.All(nomes, nome => Assert.Equal(nome.ToLowerInvariant(), nome));
        });

    [Fact]
    public void Cada_entidade_tem_chave_com_nome_proprio_exclusao_logica_e_versao() =>
        Assert.All(Tabelas(), tabela =>
        {
            var chave = Assert.Single(tabela.FindPrimaryKey()!.Properties);
            Assert.NotEqual("Id", chave.Name);
            Assert.EndsWith("Id", chave.Name);
            Assert.NotEmpty(tabela.GetDeclaredQueryFilters());
            Assert.Contains(tabela.GetProperties(), p => p.IsConcurrencyToken && p.GetColumnName() == "xmin");
        });

    [Fact]
    public void Exclusao_logica_guarda_a_primeira_data()
    {
        var empresa = Empresa.Criar("Studio", "52998224725", "a@b.com", "11999990000", [Segmento.Estetica],
            TipoPessoa.Fisica, EnderecoTests.Valido(), DadosPessoaFisica.Criar("Maria Silva", null).Valor).Valor;
        Assert.False(empresa.Excluido);

        empresa.Excluir();
        var primeira = empresa.ExcluidoEm;
        empresa.Excluir();

        Assert.True(empresa.Excluido);
        Assert.Equal(primeira, empresa.ExcluidoEm);
    }
}
