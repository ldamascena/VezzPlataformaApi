using System.Collections.Concurrent;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Vezz.Application.Abstractions;
using Vezz.Domain.Empresas;

namespace Vezz.Infrastructure.Persistence;

public class EmpresaContextFactory(
    IOptions<PostgresOptions> options, IUsuarioLogado usuario, IServiceScopeFactory escopos)
    : IEmpresaContextFactory
{
    // O nome do banco não muda depois do cadastro, então basta consultar uma vez.
    private readonly ConcurrentDictionary<Guid, string> _nomes = new();

    public IEmpresaContext Para(string empresaId)
    {
        // Impede que um valor arbitrário chegue à consulta.
        if (!Guid.TryParse(empresaId, out var id))
            throw new ArgumentException("Id de empresa inválido.", nameof(empresaId));

        return Abrir(_nomes.GetOrAdd(id, BuscarNomeBanco));
    }

    public async Task CriarBancoAsync(Empresa empresa, CancellationToken ct)
    {
        await using var context = Abrir(empresa.NomeBanco);
        await context.Database.MigrateAsync(ct);
    }

    public async Task RemoverBancoAsync(Empresa empresa, CancellationToken ct)
    {
        await using var context = Abrir(empresa.NomeBanco);
        await context.Database.EnsureDeletedAsync(ct);
    }

    private string BuscarNomeBanco(Guid id)
    {
        using var escopo = escopos.CreateScope();
        var empresaId = id.ToString();
        return escopo.ServiceProvider.GetRequiredService<PlataformaDbContext>().Empresas
            .IgnoreQueryFilters()
            .Where(e => e.EmpresaId == empresaId)
            .Select(e => e.NomeBanco)
            .FirstOrDefault()
            ?? throw new InvalidOperationException($"Empresa {empresaId} não encontrada.");
    }

    private EmpresaDbContext Abrir(string nomeBanco)
    {
        var builder = new DbContextOptionsBuilder<EmpresaDbContext>()
            .UseNpgsql(options.Value.ConexaoEmpresa(nomeBanco))
            .UseSnakeCaseNamingConvention();

        return new EmpresaDbContext(builder.Options, usuario);
    }
}
