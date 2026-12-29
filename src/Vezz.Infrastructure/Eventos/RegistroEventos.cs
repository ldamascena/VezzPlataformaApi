using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Vezz.Application.Abstractions;
using Vezz.Domain.Plataforma;
using Vezz.Infrastructure.Persistence;

namespace Vezz.Infrastructure.Eventos;

/// <summary>
/// Grava o evento num contexto próprio, para não misturar com a transação da requisição
/// (que pode ter falhado) e para nunca atrapalhar quem registrou.
/// </summary>
public class RegistroEventos(IServiceScopeFactory escopos, ILogger<RegistroEventos> logger) : IRegistroEventos
{
    public async Task RegistrarAsync(
        TipoEvento tipo, string? empresaId, string? usuarioId, string descricao, string? caminho = null, int? statusHttp = null)
    {
        try
        {
            await using var escopo = escopos.CreateAsyncScope();
            var banco = escopo.ServiceProvider.GetRequiredService<PlataformaDbContext>();
            banco.Eventos.Add(EventoPlataforma.Criar(
                tipo, ComoGuid(empresaId), ComoGuid(usuarioId), descricao, caminho, statusHttp));
            await banco.SaveChangesAsync(CancellationToken.None);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Não foi possível registrar o evento {Tipo}", tipo);
        }
    }

    // As colunas são uuid: um valor que não seja guid é descartado em vez de derrubar a gravação.
    private static string? ComoGuid(string? valor) => Guid.TryParse(valor, out _) ? valor : null;
}
