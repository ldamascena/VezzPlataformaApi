using Microsoft.EntityFrameworkCore;
using Vezz.Domain.Clientes;
using Vezz.Domain.Empresas;
using Vezz.Domain.Usuarios;

namespace Vezz.Application.Abstractions;

/// <summary>Banco central da plataforma. Excluídos ficam fora das consultas.</summary>
public interface IPlataformaContext
{
    DbSet<Empresa> Empresas { get; }
    DbSet<Usuario> Usuarios { get; }
    DbSet<ContaCliente> ContasCliente { get; }
    DbSet<SalaoFavorito> SaloesFavoritos { get; }

    Task<int> SaveChangesAsync(CancellationToken ct);
}
