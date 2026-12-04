using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Vezz.Application.Abstractions;
using Vezz.Domain.Usuarios;

namespace Vezz.Infrastructure.Persistence;

public class EstadoInicializacao
{
    public volatile bool Concluida;
}

/// <summary>Aplica as migrações e cria o Admin inicial, tentando de novo enquanto o banco não responder.</summary>
public class BancoInicializacao(
    IServiceScopeFactory escopos, IEmpresaContextFactory bancos, ISenhaHasher hasher,
    IConfiguration configuration, EstadoInicializacao estado, ILogger<BancoInicializacao> logger)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var escopo = escopos.CreateAsyncScope();
                var context = escopo.ServiceProvider.GetRequiredService<PlataformaDbContext>();
                await context.Database.MigrateAsync(stoppingToken);
                await CriarAdminAsync(context, stoppingToken);
                await MigrarEmpresasAsync(context, stoppingToken);
                estado.Concluida = true;
                return;
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogWarning(ex, "Falha ao inicializar o banco; nova tentativa em {Segundos}s", 5);
                await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
            }
        }
    }

    private async Task MigrarEmpresasAsync(PlataformaDbContext context, CancellationToken ct)
    {
        var empresas = await context.Empresas.IgnoreQueryFilters().AsNoTracking().ToListAsync(ct);
        foreach (var empresa in empresas)
        {
            try
            {
                await bancos.CriarBancoAsync(empresa, ct);
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                // Um banco com problema não impede os das outras empresas.
                logger.LogError(ex, "Falha ao migrar o banco da empresa {EmpresaId}", empresa.EmpresaId);
            }
        }
    }

    private async Task CriarAdminAsync(PlataformaDbContext context, CancellationToken ct)
    {
        var email = configuration["Admin:Email"];
        var senha = configuration["Admin:Senha"];
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(senha))
            return;

        var normalizado = Usuario.NormalizarEmail(email);
        var existente = await context.Usuarios.IgnoreQueryFilters()
            .AsNoTracking().FirstOrDefaultAsync(u => u.Email == normalizado, ct);
        if (existente is not null)
        {
            if (existente.Perfil != Perfis.AdminPlataforma)
                logger.LogWarning("Usuário {UsuarioId} usa o e-mail do Admin mas não é Admin", existente.UsuarioId);
            return;
        }

        var admin = Usuario.CriarAdminPlataforma("Administrador", normalizado, hasher.Gerar(senha));
        context.Usuarios.Add(admin);
        await context.SaveChangesAsync(ct);
        logger.LogInformation("Admin inicial {UsuarioId} criado", admin.UsuarioId);
    }
}
