using System.Security.Claims;
using Carter;
using Microsoft.AspNetCore.Http.HttpResults;
using Vezz.Api.Common;
using Vezz.Application.Common;
using Vezz.Application.Configuracoes;
using Vezz.Application.Configuracoes.AtualizarConfiguracao;
using Vezz.Application.Configuracoes.ObterConfiguracao;
using Vezz.Application.Empresas;
using Vezz.Application.Empresas.ObterEmpresa;
using Vezz.Application.Saloes;
using Vezz.Application.Usuarios.AlterarAcessoProfissional;
using Vezz.Application.Usuarios.CadastrarProfissional;
using Vezz.Domain.Usuarios;

namespace Vezz.Api.Features.MinhaEmpresa;

/// <summary>CRM da empresa. A empresa vem sempre do token.</summary>
public class MinhaEmpresaModule : ICarterModule
{
    public void AddRoutes(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/minha-empresa").WithTags("Minha empresa")
            .RequireAuthorization(Politicas.Empresa)
            .AddEndpointFilter<EmpresaAtivaFilter>()
            .ProducesProblem(StatusCodes.Status403Forbidden);

        group.MapGet("/", ObterAsync);
        group.MapGet("/configuracoes", ObterConfiguracaoAsync);
        group.MapPut("/configuracoes", AtualizarConfiguracaoAsync)
            .RequireAuthorization(Politicas.Dono)
            .Validar<AtualizarConfiguracaoRequest>();
        group.MapPut("/visibilidade", AtualizarVisibilidadeAsync)
            .RequireAuthorization(Politicas.Dono);
        group.MapPost("/profissionais", CadastrarProfissionalAsync)
            .RequireAuthorization(Politicas.Dono)
            .Validar<CadastrarProfissionalRequest>();
        MapAcesso(group, "desativar", ativo: false);
        MapAcesso(group, "reativar", ativo: true);
    }

    private static void MapAcesso(RouteGroupBuilder group, string acao, bool ativo) =>
        group.MapPost($"/profissionais/{{profissionalId}}/{acao}", async Task<Results<NoContent, ProblemHttpResult>> (
            string profissionalId, ClaimsPrincipal user,
            AlterarAcessoProfissionalHandler handler, CancellationToken ct) =>
        {
            var resultado = await handler.HandleAsync(
                new AlterarAcessoProfissionalCommand(user.EmpresaId(), profissionalId, ativo), ct);
            return resultado.Sucesso ? TypedResults.NoContent() : resultado.Erro!.ParaProblema();
        }).RequireAuthorization(Politicas.Dono);

    private static async Task<Results<Ok<EmpresaResponse>, ProblemHttpResult>> ObterAsync(
        ClaimsPrincipal user, ObterEmpresaHandler handler, CancellationToken ct)
    {
        var resultado = await handler.HandleAsync(new ObterEmpresaQuery(user.EmpresaId()), ct);
        if (!resultado.Sucesso)
            return resultado.Erro!.ParaProblema();

        // Documento e dados pessoais do contratante são visíveis só para o dono.
        return TypedResults.Ok(user.IsInRole(Perfis.Dono) && !user.HasClaim(c => c.Type == "suporte")
            ? resultado.Valor
            : resultado.Valor.SemDadosCadastrais());
    }

    private static async Task<Ok<ConfiguracaoResponse>> ObterConfiguracaoAsync(
        ClaimsPrincipal user, ObterConfiguracaoHandler handler, CancellationToken ct) =>
        TypedResults.Ok(await handler.HandleAsync(new ObterConfiguracaoQuery(user.EmpresaId()), ct));

    private static async Task<Results<NoContent, ValidationProblem, ProblemHttpResult>> AtualizarVisibilidadeAsync(
        AtualizarVisibilidadeRequest request, ClaimsPrincipal user,
        AtualizarVisibilidadeHandler handler, CancellationToken ct)
    {
        if (request.VisivelNoApp is not { } visivel)
            return TypedResults.ValidationProblem(
                new Dictionary<string, string[]> { ["VisivelNoApp"] = ["Campo obrigatório."] });

        var resultado = await handler.HandleAsync(user.EmpresaId(), visivel, ct);
        return resultado.Sucesso ? TypedResults.NoContent() : resultado.Erro!.ParaProblema();
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> AtualizarConfiguracaoAsync(
        AtualizarConfiguracaoRequest request, ClaimsPrincipal user,
        AtualizarConfiguracaoHandler handler, CancellationToken ct)
    {
        var resultado = await handler.HandleAsync(request.ParaCommand(user.EmpresaId()), ct);
        return resultado.Sucesso ? TypedResults.NoContent() : resultado.Erro!.ParaProblema();
    }

    private static async Task<Results<Created<UsuarioResponse>, ProblemHttpResult>> CadastrarProfissionalAsync(
        CadastrarProfissionalRequest request, ClaimsPrincipal user,
        CadastrarProfissionalHandler handler, CancellationToken ct)
    {
        var resultado = await handler.HandleAsync(request.ParaCommand(user.EmpresaId()), ct);
        return resultado.Sucesso
            ? TypedResults.Created((string?)null, resultado.Valor)
            : resultado.Erro!.ParaProblema();
    }
}
