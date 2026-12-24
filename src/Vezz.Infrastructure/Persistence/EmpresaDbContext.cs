using Microsoft.EntityFrameworkCore;
using Vezz.Application.Abstractions;
using Vezz.Domain.Agenda;
using Vezz.Domain.Clientes;
using Vezz.Domain.Configuracoes;
using Vezz.Domain.Idempotencia;
using Vezz.Domain.Servicos;

namespace Vezz.Infrastructure.Persistence;

public class EmpresaDbContext(DbContextOptions<EmpresaDbContext> options, IUsuarioLogado usuario)
    : ContextoBase(options, usuario), IEmpresaContext
{
    public DbSet<ConfiguracaoEmpresa> Configuracoes => Set<ConfiguracaoEmpresa>();
    public DbSet<Cliente> Clientes => Set<Cliente>();
    public DbSet<Servico> Servicos => Set<Servico>();
    public DbSet<Pedido> Pedidos => Set<Pedido>();
    public DbSet<Agendamento> Agendamentos => Set<Agendamento>();
    public DbSet<Encaixe> Encaixes => Set<Encaixe>();
    public DbSet<RegistroIdempotencia> Idempotencias => Set<RegistroIdempotencia>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.Entity<ConfiguracaoEmpresa>(b =>
        {
            b.Entidade("configuracoes", nameof(ConfiguracaoEmpresa.ConfiguracaoId));
            b.Property(c => c.EmiteNotaFiscal);
            b.Property(c => c.AceitaAgendamentoOnline);
            b.ComplexProperty(c => c.Sinal, sinal => sinal.ToJson());
            b.ComplexProperty(c => c.Agenda, agenda => agenda.ToJson());
            b.ComplexProperty(c => c.Cancelamento, regra => regra.ToJson());
            b.ComplexCollection(c => c.Horarios, horario => horario.ToJson());
        });

        model.Entity<Cliente>(b =>
        {
            b.Entidade("clientes", nameof(Cliente.ClienteId));
            b.Property(c => c.Nome);
            b.Property(c => c.Telefone);
            b.Property(c => c.Email);
            b.Property(c => c.DataNascimento);
            b.Property(c => c.Observacoes);
            b.Property(c => c.Alergias);
            b.Property(c => c.ConsentimentoSaudeEm);
            b.Property(c => c.ContaClienteId).ComoUuid();
            b.HasIndex(c => c.Telefone);
            b.HasIndex(c => c.Nome);
        });

        model.Entity<RegistroIdempotencia>(b =>
        {
            b.Entidade("idempotencias", nameof(RegistroIdempotencia.RegistroIdempotenciaId));
            b.Property(r => r.UsuarioId).ComoUuid();
            b.Property(r => r.ChaveCliente).HasMaxLength(64);
            b.Property(r => r.Impressao).HasMaxLength(64);
            b.Property(r => r.Estado);
            b.Property(r => r.IniciadoEm);
            b.Property(r => r.ExpiraEm);
            b.Property(r => r.StatusCode);
            b.Property(r => r.Corpo);
            // Inclui excluídos e expirados: a chave volta a valer reaproveitando o mesmo registro.
            b.HasIndex(r => new { r.UsuarioId, r.ChaveCliente }).IsUnique();
        });

        model.Entity<Servico>(b =>
        {
            b.Entidade("servicos", nameof(Servico.ServicoId));
            b.Property(s => s.Nome);
            b.Property(s => s.Descricao);
            b.Property(s => s.Segmento);
            b.Property(s => s.Preco).HasPrecision(12, 2);
            b.Property(s => s.DuracaoMinutos);
            b.Property(s => s.Ativo);
        });

        // profissionalId não tem chave estrangeira: os usuários ficam no banco central.
        model.Entity<Pedido>(b =>
        {
            b.Entidade("pedidos", nameof(Pedido.PedidoId));
            b.Property(p => p.ClienteId).ComoUuid();
            b.Property(p => p.ServicoId).ComoUuid();
            b.Property(p => p.ServicoNome);
            b.Property(p => p.Preco).HasPrecision(12, 2);
            b.Property(p => p.DuracaoMinutos);
            b.Property(p => p.ProfissionalId).ComoUuid();
            b.Property(p => p.InicioDesejado);
            b.Property(p => p.Observacao);
            b.Property(p => p.Status);
            b.Property(p => p.MotivoRecusa);
            // Sem chave estrangeira: o agendamento já aponta para o pedido, e as duas formariam um ciclo.
            b.Property(p => p.AgendamentoId).ComoUuid();
            b.HasOne<Cliente>().WithMany().HasForeignKey(p => p.ClienteId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne<Servico>().WithMany().HasForeignKey(p => p.ServicoId).OnDelete(DeleteBehavior.Restrict);
            b.HasIndex(p => new { p.Status, p.InicioDesejado });
        });

        // A migração inicial cria a restrição que impede horários sobrepostos do mesmo profissional.
        model.Entity<Agendamento>(b =>
        {
            b.Entidade("agendamentos", nameof(Agendamento.AgendamentoId));
            b.Property(a => a.ClienteId).ComoUuid();
            b.Property(a => a.ProfissionalId).ComoUuid();
            b.Property(a => a.ServicoId).ComoUuid();
            b.Property(a => a.PedidoId).ComoUuid();
            b.Property(a => a.ServicoNome);
            b.Property(a => a.Preco).HasPrecision(12, 2);
            b.Property(a => a.Inicio);
            b.Property(a => a.Fim);
            b.Property(a => a.Status);
            b.Property(a => a.AtrasoMinutos);
            b.Property(a => a.AtrasoAvisadoEm);
            b.HasOne<Cliente>().WithMany().HasForeignKey(a => a.ClienteId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne<Servico>().WithMany().HasForeignKey(a => a.ServicoId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne<Pedido>().WithMany().HasForeignKey(a => a.PedidoId).OnDelete(DeleteBehavior.Restrict);
            // Um pedido gera no máximo um agendamento.
            b.HasIndex(a => a.PedidoId).IsUnique();
            b.HasIndex(a => a.Inicio);
        });

        // Lista de espera: nunca entra na restrição de sobreposição, porque não ocupa a agenda.
        // profissionalId não tem chave estrangeira: os usuários ficam no banco central.
        model.Entity<Encaixe>(b =>
        {
            b.Entidade("encaixes", nameof(Encaixe.EncaixeId));
            b.Property(e => e.ClienteId).ComoUuid();
            b.Property(e => e.ServicoId).ComoUuid();
            b.Property(e => e.ServicoNome);
            b.Property(e => e.Preco).HasPrecision(12, 2);
            b.Property(e => e.DuracaoMinutos);
            b.Property(e => e.ProfissionalId).ComoUuid();
            b.Property(e => e.InicioDesejado);
            b.Property(e => e.Observacao);
            b.Property(e => e.Status);
            b.Property(e => e.AgendamentoId).ComoUuid();
            b.Ignore(e => e.FimDesejado);
            b.HasOne<Cliente>().WithMany().HasForeignKey(e => e.ClienteId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne<Servico>().WithMany().HasForeignKey(e => e.ServicoId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne<Agendamento>().WithMany().HasForeignKey(e => e.AgendamentoId).OnDelete(DeleteBehavior.Restrict);
            b.HasIndex(e => new { e.ProfissionalId, e.InicioDesejado, e.Status });
        });
    }
}
