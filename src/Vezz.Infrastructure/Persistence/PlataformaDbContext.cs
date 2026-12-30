using Microsoft.EntityFrameworkCore;
using Vezz.Application.Abstractions;
using Vezz.Domain.Autenticacao;
using Vezz.Domain.Clientes;
using Vezz.Domain.Empresas;
using Vezz.Domain.Planos;
using Vezz.Domain.Plataforma;
using Vezz.Domain.Usuarios;

namespace Vezz.Infrastructure.Persistence;

public class PlataformaDbContext(DbContextOptions<PlataformaDbContext> options, IUsuarioLogado usuario)
    : ContextoBase(options, usuario), IPlataformaContext
{
    public DbSet<Empresa> Empresas => Set<Empresa>();
    public DbSet<Usuario> Usuarios => Set<Usuario>();
    public DbSet<ContaCliente> ContasCliente => Set<ContaCliente>();
    public DbSet<SalaoFavorito> SaloesFavoritos => Set<SalaoFavorito>();
    public DbSet<Plano> Planos => Set<Plano>();
    public DbSet<Assinatura> Assinaturas => Set<Assinatura>();
    public DbSet<Pagamento> Pagamentos => Set<Pagamento>();
    public DbSet<EventoPlataforma> Eventos => Set<EventoPlataforma>();
    public DbSet<AcessoSuporte> AcessosSuporte => Set<AcessoSuporte>();
    public DbSet<Comunicado> Comunicados => Set<Comunicado>();
    public DbSet<RecursoEmpresa> RecursosEmpresa => Set<RecursoEmpresa>();
    public DbSet<SessaoRefresh> SessoesRefresh => Set<SessaoRefresh>();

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
            b.Property(e => e.VisivelNoApp);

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
            b.Property(u => u.UltimoAcessoEm);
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

        model.Entity<SalaoFavorito>(b =>
        {
            b.Entidade("saloes_favoritos", nameof(SalaoFavorito.SalaoFavoritoId));
            b.Property(f => f.ContaClienteId).ComoUuid();
            b.Property(f => f.EmpresaId).ComoUuid();
            b.HasOne<ContaCliente>().WithMany().HasForeignKey(f => f.ContaClienteId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne<Empresa>().WithMany().HasForeignKey(f => f.EmpresaId).OnDelete(DeleteBehavior.Restrict);
            // Inclui os excluídos: desfavoritar e favoritar de novo reaproveita o mesmo registro.
            b.HasIndex(f => new { f.ContaClienteId, f.EmpresaId }).IsUnique();
        });

        model.Entity<SessaoRefresh>(b =>
        {
            b.Entidade("sessoes_refresh", nameof(SessaoRefresh.SessaoRefreshId));
            b.Property(s => s.UsuarioId).ComoUuid();
            b.Property(s => s.ContaClienteId).ComoUuid();
            b.Property(s => s.TokenHash).HasMaxLength(64);
            b.Property(s => s.FamiliaId).ComoUuid();
            b.Property(s => s.ExpiraEm);
            b.Property(s => s.UsadoEm);
            b.Property(s => s.RevogadoEm);
            b.HasOne<Usuario>().WithMany().HasForeignKey(s => s.UsuarioId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne<ContaCliente>().WithMany().HasForeignKey(s => s.ContaClienteId).OnDelete(DeleteBehavior.Restrict);
            // Inclui os excluídos: o hash nunca se repete.
            b.HasIndex(s => s.TokenHash).IsUnique();
            b.HasIndex(s => s.FamiliaId);
            // Exatamente um dono: usuário do salão ou conta de cliente.
            b.ToTable(t => t.HasCheckConstraint("ck_sessoes_refresh_dono", "(usuario_id IS NULL) <> (conta_cliente_id IS NULL)"));
        });

        model.Entity<Plano>(b =>
        {
            b.Entidade("planos", nameof(Plano.PlanoId));
            b.Property(p => p.Nome);
            b.Property(p => p.ValorMensal).HasPrecision(10, 2);
            b.Property(p => p.Ativo);
        });

        model.Entity<Assinatura>(b =>
        {
            b.Entidade("assinaturas", nameof(Assinatura.AssinaturaId));
            b.Property(a => a.EmpresaId).ComoUuid();
            b.Property(a => a.PlanoId).ComoUuid();
            b.Property(a => a.ValorMensal).HasPrecision(10, 2);
            b.Property(a => a.VenceEm);
            b.HasOne<Empresa>().WithMany().HasForeignKey(a => a.EmpresaId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne<Plano>().WithMany().HasForeignKey(a => a.PlanoId).OnDelete(DeleteBehavior.Restrict);
            // Uma assinatura por empresa.
            b.HasIndex(a => a.EmpresaId).IsUnique();
        });

        model.Entity<EventoPlataforma>(b =>
        {
            b.Entidade("eventos_plataforma", nameof(EventoPlataforma.EventoId));
            b.Property(e => e.Tipo);
            b.Property(e => e.EmpresaId).ComoUuid();
            b.Property(e => e.UsuarioId).ComoUuid();
            b.Property(e => e.Descricao);
            b.Property(e => e.Caminho);
            b.Property(e => e.StatusHttp);
            b.HasIndex(e => new { e.EmpresaId, e.CriadoEm });
            b.HasIndex(e => e.CriadoEm);
        });

        model.Entity<AcessoSuporte>(b =>
        {
            b.Entidade("acessos_suporte", nameof(AcessoSuporte.AcessoSuporteId));
            b.Property(a => a.EmpresaId).ComoUuid();
            b.Property(a => a.AdminId).ComoUuid();
            b.Property(a => a.Motivo);
            b.Property(a => a.ExpiraEm);
            b.HasOne<Empresa>().WithMany().HasForeignKey(a => a.EmpresaId).OnDelete(DeleteBehavior.Restrict);
            b.HasIndex(a => new { a.EmpresaId, a.CriadoEm });
        });

        model.Entity<Comunicado>(b =>
        {
            b.Entidade("comunicados", nameof(Comunicado.ComunicadoId));
            b.Property(c => c.Titulo);
            b.Property(c => c.Mensagem);
            b.Property(c => c.InicioEm);
            b.Property(c => c.FimEm);
            b.Property(c => c.Ativo);
        });

        model.Entity<RecursoEmpresa>(b =>
        {
            b.Entidade("recursos_empresa", nameof(RecursoEmpresa.RecursoEmpresaId));
            b.Property(r => r.EmpresaId).ComoUuid();
            b.Property(r => r.Recurso);
            b.Property(r => r.Habilitado);
            b.HasOne<Empresa>().WithMany().HasForeignKey(r => r.EmpresaId).OnDelete(DeleteBehavior.Restrict);
            b.HasIndex(r => new { r.EmpresaId, r.Recurso }).IsUnique();
        });

        model.Entity<Pagamento>(b =>
        {
            b.Entidade("pagamentos", nameof(Pagamento.PagamentoId));
            b.Property(p => p.EmpresaId).ComoUuid();
            b.Property(p => p.PlanoId).ComoUuid();
            b.Property(p => p.Valor).HasPrecision(10, 2);
            b.Property(p => p.ReferenteA);
            b.Property(p => p.Observacao);
            b.HasOne<Empresa>().WithMany().HasForeignKey(p => p.EmpresaId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne<Plano>().WithMany().HasForeignKey(p => p.PlanoId).OnDelete(DeleteBehavior.Restrict);
            b.HasIndex(p => new { p.EmpresaId, p.CriadoEm });
        });
    }
}
