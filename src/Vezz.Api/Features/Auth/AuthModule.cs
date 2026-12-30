using Carter;
using Microsoft.AspNetCore.Http.HttpResults;
using Vezz.Api.Common;
using Vezz.Application.Abstractions;
using Vezz.Application.Auth.Login;
using Vezz.Application.Auth.Refresh;

namespace Vezz.Api.Features.Auth;

public class AuthModule : ICarterModule
{
    public void AddRoutes(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/auth").WithTags("Auth")
            .AllowAnonymous()
            .RequireRateLimiting(RateLimitExtensions.Autenticacao);

        group.MapPost("/login", LoginAsync).Validar<LoginRequest>();
        group.MapPost("/refresh", RefreshAsync).Validar<RefreshRequest>();
        group.MapPost("/sair", SairAsync).Validar<RefreshRequest>();
    }

    private static async Task<Results<Ok<TokenGerado>, ProblemHttpResult>> RefreshAsync(
        RefreshRequest request, RefreshHandler handler, CancellationToken ct)
    {
        var resultado = await handler.HandleAsync(request.ParaCommand(), ct);
        return resultado.Sucesso ? TypedResults.Ok(resultado.Valor) : resultado.Erro!.ParaProblema();
    }

    private static async Task<NoContent> SairAsync(RefreshRequest request, SairHandler handler, CancellationToken ct)
    {
        await handler.HandleAsync(request.ParaSair(), ct);
        return TypedResults.NoContent();
    }

    private static async Task<Results<Ok<TokenGerado>, ProblemHttpResult>> LoginAsync(
        LoginRequest request, LoginHandler handler, CancellationToken ct)
    {
        var resultado = await handler.HandleAsync(request.ParaCommand(), ct);
        return resultado.Sucesso ? TypedResults.Ok(resultado.Valor) : resultado.Erro!.ParaProblema();
    }
}
