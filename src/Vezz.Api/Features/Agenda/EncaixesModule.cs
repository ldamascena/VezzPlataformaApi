using System.Security.Claims;
using Carter;
using Microsoft.AspNetCore.Http.HttpResults;
using Vezz.Api.Common;
using Vezz.Application.Agendamentos;
using Vezz.Application.Common;
using Vezz.Application.Encaixes;
using Vezz.Domain.Agenda;
using Vezz.Domain.Usuarios;

namespace Vezz.Api.Features.Agenda;

/// <summary>Lista de espera do salão. O Profissional só alcança a própria agenda.</summary>
public class EncaixesModule : ICarterModule
{
    public void AddRoutes(IEndpointRouteBuilder app)
    {
        var group = app.MapGrupoEmpresa("encaixes", "Encaixes");

        group.MapPost("/", CriarAsync).Validar<CriarEncaixeSalaoRequest>().RequireIdempotencia();
        group.MapGet("/", ListarAsync);
        group.MapPost("/{encaixeId}/promover", PromoverAsync);
        group.MapPost("/{encaixeId}/cancelar", CancelarAsync);
    }

    private static string? SoDaPropriaAgenda(ClaimsPrincipal user) =>
        user.IsInRole(Perfis.Profissional) ? user.UsuarioId() : null;

    private static async Task<Results<Created<EncaixeResponse>, ProblemHttpResult>> CriarAsync(
        CriarEncaixeSalaoRequest request, ClaimsPrincipal user, CriarEncaixeSalaoHandler handler, CancellationToken ct)
    {
        var resultado = await handler.HandleAsync(request.ParaCommand(user.EmpresaId(), SoDaPropriaAgenda(user)), ct);
        return resultado.Sucesso
            ? TypedResults.Created((string?)null, resultado.Valor)
            : resultado.Erro!.ParaProblema();
    }

    private static async Task<Results<Ok<Pagina<EncaixeResponse>>, ValidationProblem>> ListarAsync(
        ClaimsPrincipal user, ListarEncaixesHandler handler, CancellationToken ct,
        StatusEncaixe? status = null, string? profissionalId = null, int pagina = 1, int tamanho = 20)
    {
        if (!Paginacao.Valida(pagina, tamanho))
            return Paginacao.Problema();

        return TypedResults.Ok(await handler.HandleAsync(new ListarEncaixesQuery(
            user.EmpresaId(), status, SoDaPropriaAgenda(user) ?? profissionalId, null, pagina, tamanho), ct));
    }

    private static async Task<Results<Ok<AgendamentoResponse>, ProblemHttpResult>> PromoverAsync(
        string encaixeId, ClaimsPrincipal user, PromoverEncaixeHandler handler, CancellationToken ct)
    {
        var resultado = await handler.HandleAsync(
            new PromoverEncaixeCommand(user.EmpresaId(), encaixeId, SoDaPropriaAgenda(user)), ct);
        return resultado.Sucesso ? TypedResults.Ok(resultado.Valor) : resultado.Erro!.ParaProblema();
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> CancelarAsync(
        string encaixeId, ClaimsPrincipal user, CancelarEncaixeHandler handler, CancellationToken ct)
    {
        var resultado = await handler.HandleAsync(user.EmpresaId(), encaixeId, null, SoDaPropriaAgenda(user), ct);
        return resultado.Sucesso ? TypedResults.NoContent() : resultado.Erro!.ParaProblema();
    }
}
