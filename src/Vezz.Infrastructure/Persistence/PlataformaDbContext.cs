using Microsoft.EntityFrameworkCore;
using Vezz.Application.Abstractions;
using Vezz.Domain.Clientes;
using Vezz.Domain.Empresas;
using Vezz.Domain.Usuarios;

namespace Vezz.Infrastructure.Persistence;

public class PlataformaDbContext(DbContextOptions<PlataformaDbContext> options, IUsuarioLogado usuario)
    : ContextoBase(options, usuario), IPlataformaContext
{
    public DbSet<Empresa> Empresas => Set<Empresa>();
    public DbSet<Usuario> Usuarios => Set<Usuario>();
    public DbSet<ContaCliente> ContasCliente => Set<ContaCliente>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.Entity<Empresa>(b =>
        {
            b.Entidade("empresas", nameof(Empresa.EmpresaId));
            b.Property(e => e.TipoPessoa);
            b.Property(e => e.NomeFantasia);
            b.Property(e => e.NomeBanco);
            b.Property(e => e.Documento).HasConversion(Mapeamento.DocumentoTexto);
            b.Property(e => e.Email);
            b.Property(e => e.Telefone);
            b.PrimitiveCollection(e => e.Segmentos);
            b.Property(e => e.Status);

            b.ComplexProperty(e => e.Endereco, endereco =>
                endereco.ComplexProperty(e => e.Localizacao));
            b.ComplexProperty(e => e.PessoaFisica, pessoa => pessoa.ToJson());
            b.ComplexProperty(e => e.PessoaJuridica, pessoa =>
            {
                pessoa.ToJson();
                pessoa.Property(p => p.ResponsavelCpf).HasConversion(Mapeamento.DocumentoTexto);
            });

            // Inclui os excluídos: o documento continua reservado.
            b.HasIndex(e => e.Documento).IsUnique();
            b.HasIndex(e => e.NomeBanco).IsUnique();
        });

        model.Entity<Usuario>(b =>
        {
            b.Entidade("usuarios", nameof(Usuario.UsuarioId));
            b.Property(u => u.Nome);
            b.Property(u => u.Email);
            b.Property(u => u.SenhaHash);
            b.Property(u => u.Perfil);
            b.Property(u => u.EmpresaId).ComoUuid();
            b.Property(u => u.Ativo);
            b.HasOne<Empresa>().WithMany().HasForeignKey(u => u.EmpresaId).OnDelete(DeleteBehavior.Restrict);
            b.HasIndex(u => u.Email).IsUnique();
        });

        model.Entity<ContaCliente>(b =>
        {
            b.Entidade("contas_cliente", nameof(ContaCliente.ContaClienteId));
            b.Property(c => c.Nome);
            b.Property(c => c.Telefone);
            b.Property(c => c.SenhaHash);
            b.Property(c => c.Email);
            b.Property(c => c.DataNascimento);
            b.Property(c => c.TelefoneVerificado);
            b.HasIndex(c => c.Telefone).IsUnique();
        });
    }
}
