using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Microsoft.EntityFrameworkCore.ValueGeneration;
using Vezz.Domain.Common;
using Vezz.Domain.Empresas;

namespace Vezz.Infrastructure.Persistence;

/// <summary>Peças comuns do mapeamento, feito fora do Domain.</summary>
public static class Mapeamento
{
    // No Domain os ids são texto; no banco, uuid.
    private static readonly ValueConverter<string, Guid> Uuid = new(v => Guid.Parse(v), v => v.ToString());

    public static readonly ValueConverter<Documento, string> DocumentoTexto =
        new(v => v.Valor, v => Documento.Criar(v).Valor);

    public static PropertyBuilder<TId> ComoUuid<TId>(this PropertyBuilder<TId> propriedade) =>
        propriedade.HasConversion((ValueConverter)Uuid);

    /// <summary>Tabela, chave com nome próprio, auditoria, exclusão lógica e controle de versão.</summary>
    public static void Entidade<T>(this EntityTypeBuilder<T> tabela, string nome, string chave)
        where T : Entidade
    {
        tabela.ToTable(nome);
        tabela.HasKey(chave);
        tabela.Property<string>(chave).ComoUuid().ValueGeneratedOnAdd().HasValueGenerator<GeradorDeId>();

        tabela.Ignore(e => e.Chave);
        tabela.Property(e => e.CriadoEm);
        tabela.Property(e => e.CriadoPor).ComoUuid();
        tabela.Property(e => e.AtualizadoEm);
        tabela.Property(e => e.AtualizadoPor).ComoUuid();
        tabela.Property(e => e.ExcluidoEm);

        // Quem precisa dos excluídos usa IgnoreQueryFilters().
        tabela.HasQueryFilter(e => e.ExcluidoEm == null);

        // xmin do PostgreSQL: gravar sobre um registro alterado por outro falha, em vez de sobrescrever.
        tabela.Property<uint>("Versao").HasColumnName("xmin").IsRowVersion();
    }

    private class GeradorDeId : ValueGenerator<string>
    {
        public override bool GeneratesTemporaryValues => false;

        // UUID v7 é ordenado pelo tempo, o que favorece o índice.
        public override string Next(EntityEntry entry) => Guid.CreateVersion7().ToString();
    }
}
