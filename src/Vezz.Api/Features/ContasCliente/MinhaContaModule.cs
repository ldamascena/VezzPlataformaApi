using System.Security.Claims;
using Carter;
using Microsoft.AspNetCore.Http.HttpResults;
using Vezz.Api.Common;
using Vezz.Application.Common;
using Vezz.Application.Saloes;
using Vezz.Domain.Empresas;
using Vezz.Application.ContasCliente;
using Vezz.Application.ContasCliente.Atualizar;
using Vezz.Application.ContasCliente.AtualizarAlergias;
using Vezz.Application.ContasCliente.Obter;
using Vezz.Application.ContasCliente.ObterCadastro;
using Vezz.Application.ContasCliente.Vincular;

namespace Vezz.Api.Features.ContasCliente;

/// <summary>App do cliente. A conta vem sempre do token.</summary>
public class MinhaContaModule : ICarterModule
{
    public void AddRoutes(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/minha-conta").WithTags("App do cliente")
            .RequireAuthorization(Politicas.Cliente);

        group.MapGet("/", ObterAsync);
        group.MapPut("/", AtualizarAsync).Validar<AtualizarContaRequest>()
            .RequireRateLimiting(RateLimitExtensions.Autenticacao);
        group.MapGet("/saloes", SaloesAsync);
        group.MapGet("/saloes/segmentos", SegmentosAsync);
        group.MapPut("/saloes/{empresaId}/favorito", FavoritarAsync);
        group.MapDelete("/saloes/{empresaId}/favorito", DesfavoritarAsync);
        group.MapPost("/empresas/{empresaId}", VincularAsync).Validar<AlergiasRequest>();
        group.MapGet("/empresas/{empresaId}", ObterCadastroAsync);
        group.MapPut("/empresas/{empresaId}", AtualizarAlergiasAsync).Validar<AlergiasRequest>();
    }

    private static async Task<Results<Ok<Pagina<SalaoResumoResponse>>, ValidationProblem>> SaloesAsync(
        ClaimsPrincipal user, ListarSaloesHandler handler, CancellationToken ct,
        Segmento? segmento = null, string? busca = null, bool favoritos = false, int pagina = 1, int tamanho = 20)
    {
        if (!Paginacao.Valida(pagina, tamanho))
            return Paginacao.Problema();
        if (busca?.Length > 80)
            return TypedResults.ValidationProblem(new Dictionary<string, string[]> { ["busca"] = ["No máximo 80 caracteres."] });

        return TypedResults.Ok(await handler.HandleAsync(
            new ListarSaloesQuery(user.UsuarioId(), segmento, busca, favoritos, pagina, tamanho), ct));
    }

    private static async Task<Ok<IReadOnlyList<SegmentoDisponivelResponse>>> SegmentosAsync(
        ListarSegmentosHandler handler, CancellationToken ct) =>
        TypedResults.Ok(await handler.HandleAsync(ct));

    private static async Task<Results<NoContent, ProblemHttpResult>> FavoritarAsync(
        string empresaId, ClaimsPrincipal user, FavoritarSalaoHandler handler, CancellationToken ct)
    {
        var resultado = await handler.HandleAsync(user.UsuarioId(), empresaId, ct);
        return resultado.Sucesso ? TypedResults.NoContent() : resultado.Erro!.ParaProblema();
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> DesfavoritarAsync(
        string empresaId, ClaimsPrincipal user, DesfavoritarSalaoHandler handler, CancellationToken ct)
    {
        var resultado = await handler.HandleAsync(user.UsuarioId(), empresaId, ct);
        return resultado.Sucesso ? TypedResults.NoContent() : resultado.Erro!.ParaProblema();
    }

    private static async Task<Results<Ok<ContaClienteResponse>, ProblemHttpResult>> ObterAsync(
        ClaimsPrincipal user, ObterContaHandler handler, CancellationToken ct)
    {
        var resultado = await handler.HandleAsync(new ObterContaQuery(user.UsuarioId()), ct);
        return resultado.Sucesso ? TypedResults.Ok(resultado.Valor) : resultado.Erro!.ParaProblema();
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> AtualizarAsync(
        AtualizarContaRequest request, ClaimsPrincipal user, AtualizarContaHandler handler, CancellationToken ct)
    {
        var resultado = await handler.HandleAsync(request.ParaCommand(user.UsuarioId()), ct);
        return resultado.Sucesso ? TypedResults.NoContent() : resultado.Erro!.ParaProblema();
    }

    private static async Task<Results<Ok<MeuCadastroResponse>, ProblemHttpResult>> VincularAsync(
        string empresaId, AlergiasRequest request, ClaimsPrincipal user,
        VincularSalaoHandler handler, CancellationToken ct)
    {
        var resultado = await handler.HandleAsync(request.ParaVinculo(user.UsuarioId(), empresaId), ct);
        return resultado.Sucesso ? TypedResults.Ok(resultado.Valor) : resultado.Erro!.ParaProblema();
    }

    private static async Task<Results<Ok<MeuCadastroResponse>, ProblemHttpResult>> ObterCadastroAsync(
        string empresaId, ClaimsPrincipal user, ObterMeuCadastroHandler handler, CancellationToken ct)
    {
        var resultado = await handler.HandleAsync(new ObterMeuCadastroQuery(user.UsuarioId(), empresaId), ct);
        return resultado.Sucesso ? TypedResults.Ok(resultado.Valor) : resultado.Erro!.ParaProblema();
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> AtualizarAlergiasAsync(
        string empresaId, AlergiasRequest request, ClaimsPrincipal user,
        AtualizarAlergiasHandler handler, CancellationToken ct)
    {
        var resultado = await handler.HandleAsync(request.ParaCommand(user.UsuarioId(), empresaId), ct);
        return resultado.Sucesso ? TypedResults.NoContent() : resultado.Erro!.ParaProblema();
    }
}
