using Carter;
using Microsoft.AspNetCore.Http.HttpResults;
using Vezz.Api.Common;
using Vezz.Application.Abstractions;
using Vezz.Application.ContasCliente;
using Vezz.Application.ContasCliente.Login;
using Vezz.Application.ContasCliente.Registrar;

namespace Vezz.Api.Features.ContasCliente;

public class AuthClienteModule : ICarterModule
{
    public void AddRoutes(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/clientes/auth").WithTags("App do cliente")
            .AllowAnonymous()
            .RequireRateLimiting(RateLimitExtensions.Autenticacao);

        group.MapPost("/registrar", RegistrarAsync).Validar<RegistrarContaRequest>();
        group.MapPost("/login", LoginAsync).Validar<LoginClienteRequest>();
    }

    private static async Task<Results<Created<ContaClienteResponse>, ProblemHttpResult>> RegistrarAsync(
        RegistrarContaRequest request, RegistrarContaHandler handler, CancellationToken ct)
    {
        var resultado = await handler.HandleAsync(request.ParaCommand(), ct);
        return resultado.Sucesso
            ? TypedResults.Created((string?)null, resultado.Valor)
            : resultado.Erro!.ParaProblema();
    }

    private static async Task<Results<Ok<TokenGerado>, ProblemHttpResult>> LoginAsync(
        LoginClienteRequest request, LoginClienteHandler handler, CancellationToken ct)
    {
        var resultado = await handler.HandleAsync(request.ParaCommand(), ct);
        return resultado.Sucesso ? TypedResults.Ok(resultado.Valor) : resultado.Erro!.ParaProblema();
    }
}
