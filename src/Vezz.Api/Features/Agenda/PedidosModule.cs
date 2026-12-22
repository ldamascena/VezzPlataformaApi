using System.Security.Claims;
using Carter;
using Microsoft.AspNetCore.Http.HttpResults;
using Vezz.Api.Common;
using Vezz.Application.Agendamentos;
using Vezz.Application.Common;
using Vezz.Application.Pedidos;
using Vezz.Domain.Agenda;

namespace Vezz.Api.Features.Agenda;

public class PedidosModule : ICarterModule
{
    public void AddRoutes(IEndpointRouteBuilder app)
    {
        var group = app.MapGrupoEmpresa("pedidos", "Pedidos");

        group.MapGet("/", ListarAsync);
        group.MapGet("/aviso-pendentes",
            async (ClaimsPrincipal user, ObterAvisoPendentesHandler handler, CancellationToken ct) =>
                TypedResults.Ok(await handler.HandleAsync(user.EmpresaId(), ct)))
            .RequireAuthorization(Politicas.Dono);
        group.MapGet("/{pedidoId}", ObterAsync);
        group.MapPost("/{pedidoId}/aceitar", AceitarAsync);
        group.MapPost("/{pedidoId}/recusar", RecusarAsync);
    }

    private static async Task<Results<Ok<Pagina<PedidoResponse>>, ValidationProblem>> ListarAsync(
        ClaimsPrincipal user, ListarPedidosHandler handler, CancellationToken ct,
        StatusPedido? status = null, DateTimeOffset? de = null, DateTimeOffset? ate = null,
        string? ordenarPor = null, string? direcao = null, int pagina = 1, int tamanho = 20)
    {
        if (!Paginacao.Valida(pagina, tamanho))
            return Paginacao.Problema();
        if (!Ordenacao.Valida(ordenarPor, direcao, ListarPedidosHandler.Campos))
            return Ordenacao.Problema(ListarPedidosHandler.Campos);
        if (de is { } inicio && ate is { } fim && fim <= inicio)
            return TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                ["periodo"] = ["'ate' deve ser depois de 'de'."]
            });

        return TypedResults.Ok(await handler.HandleAsync(
            new ListarPedidosQuery(user.EmpresaId(), status, null, pagina, tamanho,
                de?.UtcDateTime, ate?.UtcDateTime, ordenarPor, Ordenacao.Decrescente(direcao)), ct));
    }

    private static async Task<Results<Ok<PedidoResponse>, ProblemHttpResult>> ObterAsync(
        string pedidoId, ClaimsPrincipal user, ObterPedidoHandler handler, CancellationToken ct)
    {
        var resultado = await handler.HandleAsync(user.EmpresaId(), pedidoId, ct);
        return resultado.Sucesso ? TypedResults.Ok(resultado.Valor) : resultado.Erro!.ParaProblema();
    }

    private static async Task<Results<Ok<AgendamentoResponse>, ProblemHttpResult>> AceitarAsync(
        string pedidoId, AceitarPedidoRequest request, ClaimsPrincipal user,
        AceitarPedidoHandler handler, CancellationToken ct)
    {
        var resultado = await handler.HandleAsync(request.ParaCommand(user.EmpresaId(), pedidoId), ct);
        return resultado.Sucesso ? TypedResults.Ok(resultado.Valor) : resultado.Erro!.ParaProblema();
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> RecusarAsync(
        string pedidoId, RecusarPedidoRequest request, ClaimsPrincipal user,
        EncerrarPedidoHandler handler, CancellationToken ct)
    {
        var resultado = await handler.HandleAsync(
            user.EmpresaId(), pedidoId, null, pedido => pedido.Recusar(request.Motivo), ct);
        return resultado.Sucesso ? TypedResults.NoContent() : resultado.Erro!.ParaProblema();
    }
}
