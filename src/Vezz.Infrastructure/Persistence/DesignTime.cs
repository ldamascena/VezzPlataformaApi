using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Vezz.Application.Abstractions;

namespace Vezz.Infrastructure.Persistence;

// Usados só pelo "dotnet ef" para gerar migrações: não se conectam ao banco.
internal class SemUsuario : IUsuarioLogado
{
    public string? Id => null;
}

public class PlataformaDesignFactory : IDesignTimeDbContextFactory<PlataformaDbContext>
{
    public PlataformaDbContext CreateDbContext(string[] args) => new(
        new DbContextOptionsBuilder<PlataformaDbContext>()
            .UseNpgsql("Host=localhost;Database=design").UseSnakeCaseNamingConvention().Options,
        new SemUsuario());
}

public class EmpresaDesignFactory : IDesignTimeDbContextFactory<EmpresaDbContext>
{
    public EmpresaDbContext CreateDbContext(string[] args) => new(
        new DbContextOptionsBuilder<EmpresaDbContext>()
            .UseNpgsql("Host=localhost;Database=design").UseSnakeCaseNamingConvention().Options,
        new SemUsuario());
}
