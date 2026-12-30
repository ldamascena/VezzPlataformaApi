using Microsoft.EntityFrameworkCore;
using Vezz.Domain.Autenticacao;
using Vezz.Domain.Clientes;
using Vezz.Domain.Empresas;
using Vezz.Domain.Planos;
using Vezz.Domain.Plataforma;
using Vezz.Domain.Usuarios;

namespace Vezz.Application.Abstractions;

/// <summary>Banco central da plataforma. Excluídos ficam fora das consultas.</summary>
public interface IPlataformaContext
{
    DbSet<Empresa> Empresas { get; }
    DbSet<Usuario> Usuarios { get; }
    DbSet<ContaCliente> ContasCliente { get; }
    DbSet<SalaoFavorito> SaloesFavoritos { get; }
    DbSet<Plano> Planos { get; }
    DbSet<Assinatura> Assinaturas { get; }
    DbSet<Pagamento> Pagamentos { get; }
    DbSet<EventoPlataforma> Eventos { get; }
    DbSet<AcessoSuporte> AcessosSuporte { get; }
    DbSet<Comunicado> Comunicados { get; }
    DbSet<RecursoEmpresa> RecursosEmpresa { get; }
    DbSet<SessaoRefresh> SessoesRefresh { get; }

    Task<int> SaveChangesAsync(CancellationToken ct);
}
