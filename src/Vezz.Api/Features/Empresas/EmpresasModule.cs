using Carter;
using Microsoft.AspNetCore.Http.HttpResults;
using Vezz.Api.Common;
using Vezz.Application.Common;
using Vezz.Application.Empresas;
using Vezz.Application.Empresas.AlterarStatus;
using Vezz.Application.Empresas.CriarEmpresa;
using Vezz.Application.Empresas.ListarEmpresas;
using Vezz.Application.Empresas.ObterEmpresa;
using Vezz.Application.Empresas.PainelAdmin;
using Vezz.Domain.Empresas;

namespace Vezz.Api.Features.Empresas;

/// <summary>CRM geral: gestão das empresas contratantes.</summary>
public class EmpresasModule : ICarterModule
{
    public void AddRoutes(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/empresas").WithTags("Empresas")
            .RequireAuthorization(Politicas.AdminPlataforma);

        group.MapPost("/", CriarAsync).Validar<CriarEmpresaRequest>();
        group.MapGet("/", ListarAsync);
        group.MapGet("/resumo", async (ObterResumoPlataformaHandler handler, CancellationToken ct) =>
            TypedResults.Ok(await handler.HandleAsync(ct)));
        group.MapGet("/{empresaId}/onboarding", async Task<Results<Ok<OnboardingResponse>, ProblemHttpResult>> (
            string empresaId, ObterOnboardingHandler handler, CancellationToken ct) =>
        {
            var resultado = await handler.HandleAsync(empresaId, ct);
            return resultado.Sucesso ? TypedResults.Ok(resultado.Valor) : resultado.Erro!.ParaProblema();
        });
        group.MapGet("/{empresaId}/saude", async Task<Results<Ok<SaudeEmpresaResponse>, ProblemHttpResult>> (
            string empresaId, ObterSaudeEmpresaHandler handler, CancellationToken ct) =>
        {
            var resultado = await handler.HandleAsync(new ObterSaudeEmpresaQuery(empresaId), ct);
            return resultado.Sucesso ? TypedResults.Ok(resultado.Valor) : resultado.Erro!.ParaProblema();
        });
        group.MapGet("/{empresaId}", ObterAsync).WithName("ObterEmpresa");
        group.MapPost("/{empresaId}/suspender", (string empresaId, AlterarStatusHandler handler, CancellationToken ct) =>
            AlterarStatusAsync(new(empresaId, StatusEmpresa.Suspensa), handler, ct));
        group.MapPost("/{empresaId}/reativar", (string empresaId, AlterarStatusHandler handler, CancellationToken ct) =>
            AlterarStatusAsync(new(empresaId, StatusEmpresa.Ativa), handler, ct));
    }

    private static async Task<Results<CreatedAtRoute<EmpresaCriadaResponse>, ProblemHttpResult>> CriarAsync(
        CriarEmpresaRequest request, CriarEmpresaHandler handler, CancellationToken ct)
    {
        var resultado = await handler.HandleAsync(request.ParaCommand(), ct);
        return resultado.Sucesso
            ? TypedResults.CreatedAtRoute(resultado.Valor, "ObterEmpresa", new { empresaId = resultado.Valor.Empresa.EmpresaId })
            : resultado.Erro!.ParaProblema();
    }

    private static async Task<Results<Ok<Pagina<EmpresaResponse>>, ValidationProblem>> ListarAsync(
        ListarEmpresasHandler handler, CancellationToken ct, int pagina = 1, int tamanho = 20)
    {
        if (pagina is < 1 or > 100_000 || tamanho is < 1 or > 100)
            return TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                ["paginacao"] = ["'pagina' vai de 1 a 100000 e 'tamanho' de 1 a 100."]
            });

        return TypedResults.Ok(await handler.HandleAsync(new ListarEmpresasQuery(pagina, tamanho), ct));
    }

    private static async Task<Results<Ok<EmpresaResponse>, ProblemHttpResult>> ObterAsync(
        string empresaId, ObterEmpresaHandler handler, CancellationToken ct)
    {
        var resultado = await handler.HandleAsync(new ObterEmpresaQuery(empresaId), ct);
        return resultado.Sucesso ? TypedResults.Ok(resultado.Valor) : resultado.Erro!.ParaProblema();
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> AlterarStatusAsync(
        AlterarStatusCommand command, AlterarStatusHandler handler, CancellationToken ct)
    {
        var resultado = await handler.HandleAsync(command, ct);
        return resultado.Sucesso ? TypedResults.NoContent() : resultado.Erro!.ParaProblema();
    }
}
