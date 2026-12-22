using Microsoft.EntityFrameworkCore;
using Vezz.Application.Abstractions;
using Vezz.Application.Common;
using Vezz.Domain.Idempotencia;

namespace Vezz.Application.Idempotencia;

public enum DecisaoIdempotencia
{
    /// <summary>Primeira vez (ou tentativa anterior liberada): executar e depois concluir ou liberar.</summary>
    Executar,

    /// <summary>Mesma chave e mesmo pedido já concluído: devolver o que foi guardado.</summary>
    Repetir,

    /// <summary>Outra requisição com a mesma chave ainda está em andamento.</summary>
    EmAndamento,

    /// <summary>A chave já foi usada com um pedido diferente.</summary>
    PedidoDiferente
}

public record ResultadoIdempotencia(DecisaoIdempotencia Decisao, RegistroIdempotencia? Registro);

public class IdempotenciaServico
{
    public async Task<ResultadoIdempotencia> IniciarAsync(
        IEmpresaContext context, string usuarioId, string chave, string impressao, CancellationToken ct)
    {
        var agora = DateTime.UtcNow;
        var registro = await context.Idempotencias
            .FirstOrDefaultAsync(r => r.UsuarioId == usuarioId && r.ChaveCliente == chave, ct);

        if (registro is null)
        {
            registro = RegistroIdempotencia.Iniciar(usuarioId, chave, impressao, agora);
            context.Idempotencias.Add(registro);
            try
            {
                // O índice único decide quem começa quando duas requisições chegam juntas.
                await context.SaveChangesAsync(ct);
            }
            catch (DbUpdateException ex) when (ex.Duplicado())
            {
                return new(DecisaoIdempotencia.EmAndamento, null);
            }
            return new(DecisaoIdempotencia.Executar, registro);
        }

        if (registro.Estado == EstadoIdempotencia.Concluido && !registro.Expirado(agora))
        {
            return registro.Impressao == impressao
                ? new(DecisaoIdempotencia.Repetir, registro)
                : new(DecisaoIdempotencia.PedidoDiferente, null);
        }

        if (registro.Estado == EstadoIdempotencia.Processando && !registro.Abandonado(agora) && !registro.Expirado(agora))
        {
            return registro.Impressao == impressao
                ? new(DecisaoIdempotencia.EmAndamento, null)
                : new(DecisaoIdempotencia.PedidoDiferente, null);
        }

        // Expirado, liberado ou abandonado: reaproveita o registro.
        registro.Reiniciar(impressao, agora);
        try
        {
            await context.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            return new(DecisaoIdempotencia.EmAndamento, null);
        }
        return new(DecisaoIdempotencia.Executar, registro);
    }

    public Task ConcluirAsync(IEmpresaContext context, RegistroIdempotencia registro,
        int statusCode, string? corpo, CancellationToken ct)
    {
        registro.Concluir(statusCode, corpo);
        return context.SaveChangesAsync(ct);
    }

    public Task LiberarAsync(IEmpresaContext context, RegistroIdempotencia registro, CancellationToken ct)
    {
        registro.Liberar();
        return context.SaveChangesAsync(ct);
    }
}
