using System.Security.Claims;
using Carter;
using Microsoft.AspNetCore.Http.HttpResults;
using Vezz.Api.Common;
using Vezz.Application.Common;
using Vezz.Application.Profissionais;
using Vezz.Application.Servicos;
using Vezz.Domain.Usuarios;

namespace Vezz.Api.Features.Agenda;

public class ServicosModule : ICarterModule
{
    public void AddRoutes(IEndpointRouteBuilder app)
    {
        var group = app.MapGrupoEmpresa("servicos", "Serviços");

        group.MapGet("/", ListarAsync);
        group.MapGet("/{servicoId}", ObterAsync).WithName("ObterServico");
        group.MapPost("/", CriarAsync).RequireAuthorization(Politicas.Dono).Validar<ServicoRequest>();
        group.MapPut("/{servicoId}", AtualizarAsync).RequireAuthorization(Politicas.Dono).Validar<ServicoRequest>();
        group.MapDelete("/{servicoId}", ExcluirAsync).RequireAuthorization(Politicas.Dono);

        app.MapGrupoEmpresa("profissionais", "Profissionais").MapGet("/",
            async (ClaimsPrincipal user, ProfissionalConsultas profissionais, CancellationToken ct,
                    bool incluirInativos = false) =>
                // Só o dono vê os desativados.
                TypedResults.Ok(await profissionais.ListarAsync(
                    user.EmpresaId(), ct, incluirInativos && user.IsInRole(Perfis.Dono))));
    }

    private static async Task<Results<Ok<Pagina<ServicoResponse>>, ValidationProblem>> ListarAsync(
        ClaimsPrincipal user, ListarServicosHandler handler, CancellationToken ct, int pagina = 1, int tamanho = 20)
    {
        if (!Paginacao.Valida(pagina, tamanho))
            return Paginacao.Problema();

        return TypedResults.Ok(await handler.HandleAsync(
            user.EmpresaId(), somenteAtivos: false, pagina, tamanho, ct));
    }

    private static async Task<Results<Ok<ServicoResponse>, ProblemHttpResult>> ObterAsync(
        string servicoId, ClaimsPrincipal user, ObterServicoHandler handler, CancellationToken ct)
    {
        var resultado = await handler.HandleAsync(user.EmpresaId(), servicoId, ct);
        return resultado.Sucesso ? TypedResults.Ok(resultado.Valor) : resultado.Erro!.ParaProblema();
    }

    private static async Task<Results<CreatedAtRoute<ServicoResponse>, ProblemHttpResult>> CriarAsync(
        ServicoRequest request, ClaimsPrincipal user, CriarServicoHandler handler, CancellationToken ct)
    {
        var resultado = await handler.HandleAsync(user.EmpresaId(), request.ParaDados(), ct);
        return resultado.Sucesso
            ? TypedResults.CreatedAtRoute(resultado.Valor, "ObterServico", new { servicoId = resultado.Valor.ServicoId })
            : resultado.Erro!.ParaProblema();
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> AtualizarAsync(
        string servicoId, ServicoRequest request, ClaimsPrincipal user,
        AtualizarServicoHandler handler, CancellationToken ct)
    {
        var resultado = await handler.HandleAsync(
            user.EmpresaId(), servicoId, request.ParaDados(), request.Ativo, ct);
        return resultado.Sucesso ? TypedResults.NoContent() : resultado.Erro!.ParaProblema();
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> ExcluirAsync(
        string servicoId, ClaimsPrincipal user, ExcluirServicoHandler handler, CancellationToken ct)
    {
        var resultado = await handler.HandleAsync(user.EmpresaId(), servicoId, ct);
        return resultado.Sucesso ? TypedResults.NoContent() : resultado.Erro!.ParaProblema();
    }
}
