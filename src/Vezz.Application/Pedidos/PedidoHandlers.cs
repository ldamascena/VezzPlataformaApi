using Microsoft.EntityFrameworkCore;
using Vezz.Application.Abstractions;
using Vezz.Application.Common;
using Vezz.Domain.Agenda;
using Vezz.Domain.Common;

namespace Vezz.Application.Pedidos;

public record ListarPedidosQuery(string EmpresaId, StatusPedido? Status, string? ClienteId, int Pagina, int Tamanho);

public class ListarPedidosHandler(IEmpresaContextFactory empresas, ILeituraResiliente leitura)
{
    public async Task<Pagina<PedidoResponse>> HandleAsync(ListarPedidosQuery query, CancellationToken ct)
    {
        await using var context = empresas.Para(query.EmpresaId);
        var filtro = context.Pedidos.AsNoTracking();
        if (query.Status is { } status)
            filtro = filtro.Where(p => p.Status == status);
        if (query.ClienteId is { } cliente)
            filtro = filtro.Where(p => p.ClienteId == cliente);

        var total = await leitura.ExecutarAsync(token => filtro.LongCountAsync(token), ct);
        var itens = await leitura.ExecutarAsync(
            token => filtro.OrderByDescending(p => p.CriadoEm).ThenBy(p => p.PedidoId)
                .Skip((query.Pagina - 1) * query.Tamanho).Take(query.Tamanho).ToListAsync(token), ct);

        return new(itens.Select(p => p.ParaResponse()).ToList(), query.Pagina, query.Tamanho, total);
    }
}

public class ObterPedidoHandler(IEmpresaContextFactory empresas, ILeituraResiliente leitura)
{
    public async Task<Result<PedidoResponse>> HandleAsync(string empresaId, string pedidoId, CancellationToken ct)
    {
        if (!Guid.TryParse(pedidoId, out _))
            return AgendaErros.PedidoNaoEncontrado;

        await using var context = empresas.Para(empresaId);
        var pedido = await leitura.ExecutarAsync<Pedido?>(
            async token => await context.Pedidos.AsNoTracking()
                .FirstOrDefaultAsync(p => p.PedidoId == pedidoId, token), ct);

        return pedido is null ? AgendaErros.PedidoNaoEncontrado : pedido.ParaResponse();
    }
}

/// <summary>Recusa pelo salão ou cancelamento pelo cliente, somente enquanto pendente.</summary>
public class EncerrarPedidoHandler(IEmpresaContextFactory empresas)
{
    /// <param name="clienteId">Quando informado, só o pedido desse cliente é alcançado.</param>
    public async Task<Result> HandleAsync(
        string empresaId, string pedidoId, string? clienteId, Func<Pedido, Result> acao, CancellationToken ct)
    {
        if (!Guid.TryParse(pedidoId, out _))
            return Result.Falha(AgendaErros.PedidoNaoEncontrado);

        await using var context = empresas.Para(empresaId);
        var pedido = await context.Pedidos.FirstOrDefaultAsync(p => p.PedidoId == pedidoId, ct);
        if (pedido is null || (clienteId is not null && pedido.ClienteId != clienteId))
            return Result.Falha(AgendaErros.PedidoNaoEncontrado);

        var resultado = acao(pedido);
        if (!resultado.Sucesso)
            return resultado;

        try
        {
            await context.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            // Outra ação respondeu o pedido nesse meio-tempo.
            return Result.Falha(AgendaErros.StatusNaoPermite);
        }
        return Result.Ok();
    }
}
