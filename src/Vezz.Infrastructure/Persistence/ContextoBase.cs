using Microsoft.EntityFrameworkCore;
using Vezz.Application.Abstractions;
using Vezz.Domain.Common;

namespace Vezz.Infrastructure.Persistence;

/// <summary>Preenche a auditoria de toda entidade criada ou alterada.</summary>
public abstract class ContextoBase(DbContextOptions options, IUsuarioLogado usuario) : DbContext(options)
{
    public override Task<int> SaveChangesAsync(
        bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        Auditar();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        Auditar();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    private void Auditar()
    {
        foreach (var registro in ChangeTracker.Entries<Entidade>())
        {
            if (registro.State == EntityState.Added)
                registro.Entity.RegistrarCriacao(usuario.Id);
            else if (registro.State == EntityState.Modified)
                registro.Entity.RegistrarAtualizacao(usuario.Id);
        }
    }
}
