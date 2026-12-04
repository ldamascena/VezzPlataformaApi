using Microsoft.EntityFrameworkCore;
using Vezz.Application.Abstractions;
using Vezz.Domain.Agenda;
using Vezz.Domain.Configuracoes;

namespace Vezz.Application.Pedidos;

public record AvisoPendentesResponse(long Pendentes, int? Limite, bool Ultrapassado);

/// <summary>Total de pedidos da empresa sem resposta, comparado ao limite que ela escolheu.</summary>
public class ObterAvisoPendentesHandler(IEmpresaContextFactory empresas, ILeituraResiliente leitura)
{
    public async Task<AvisoPendentesResponse> HandleAsync(string empresaId, CancellationToken ct)
    {
        await using var context = empresas.Para(empresaId);
        var configuracao = await leitura.ExecutarAsync<ConfiguracaoEmpresa?>(
            async token => await context.Configuracoes.AsNoTracking()
                .FirstOrDefaultAsync(c => c.ConfiguracaoId == ConfiguracaoEmpresa.IdUnico, token), ct);

        var agora = DateTime.UtcNow;
        var pendentes = await leitura.ExecutarAsync(
            token => context.Pedidos.LongCountAsync(
                p => p.Status == StatusPedido.Pendente && p.InicioDesejado > agora, token), ct);

        var limite = configuracao?.Agenda.LimitePendentesAviso;
        return new(pendentes, limite, pendentes > limite);
    }
}
