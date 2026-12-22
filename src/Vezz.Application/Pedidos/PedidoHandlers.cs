using Microsoft.EntityFrameworkCore;
using Vezz.Application.Abstractions;
using Vezz.Application.Clientes;
using Vezz.Application.Common;
using Vezz.Domain.Agenda;
using Vezz.Domain.Common;

namespace Vezz.Application.Pedidos;

public record ListarPedidosQuery(
    string EmpresaId, StatusPedido? Status, string? ClienteId, int Pagina, int Tamanho,
    DateTime? De = null, DateTime? Ate = null, string? OrdenarPor = null, bool? Decrescente = null);

public class ListarPedidosHandler(IEmpresaContextFactory empresas, ILeituraResiliente leitura)
{
    /// <summary>Campos aceitos em ordenarPor; o primeiro é o padrão (do mais novo para o mais antigo).</summary>
    public static readonly string[] Campos = ["criadoEm", "inicioDesejado"];

    public async Task<Pagina<PedidoResponse>> HandleAsync(ListarPedidosQuery query, CancellationToken ct)
    {
        await using var context = empresas.Para(query.EmpresaId);
        var filtro = context.Pedidos.AsNoTracking();
        if (query.Status is { } status)
            filtro = filtro.Where(p => p.Status == status);
        if (query.ClienteId is { } cliente)
            filtro = filtro.Where(p => p.ClienteId == cliente);
        // O período vale para o horário que o cliente pediu.
        if (query.De is { } de)
            filtro = filtro.Where(p => p.InicioDesejado >= de);
        if (query.Ate is { } ate)
            filtro = filtro.Where(p => p.InicioDesejado < ate);

        var campo = query.OrdenarPor ?? Campos[0];
        var decrescente = query.Decrescente ?? campo == Campos[0];
        var ordenado = campo == "inicioDesejado"
            ? decrescente ? filtro.OrderByDescending(p => p.InicioDesejado) : filtro.OrderBy(p => p.InicioDesejado)
            : decrescente ? filtro.OrderByDescending(p => p.CriadoEm) : filtro.OrderBy(p => p.CriadoEm);

        var total = await leitura.ExecutarAsync(token => filtro.LongCountAsync(token), ct);
        var itens = await leitura.ExecutarAsync(
            token => ordenado.ThenBy(p => p.PedidoId)
                .Skip((query.Pagina - 1) * query.Tamanho).Take(query.Tamanho).ToListAsync(token), ct);

        // Os nomes vêm em uma consulta só. Na lista do app do cliente (filtrada por ele) o nome seria o próprio.
        var nomes = query.ClienteId is null
            ? await leitura.ExecutarAsync(
                token => context.NomesDeClientesAsync(itens.Select(p => p.ClienteId), token), ct)
            : null;

        return new(itens.Select(p => p.ParaResponse(nomes?.GetValueOrDefault(p.ClienteId))).ToList(),
            query.Pagina, query.Tamanho, total);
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

        if (pedido is null)
            return AgendaErros.PedidoNaoEncontrado;

        var nomes = await leitura.ExecutarAsync(token => context.NomesDeClientesAsync([pedido.ClienteId], token), ct);
        return pedido.ParaResponse(nomes.GetValueOrDefault(pedido.ClienteId));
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
