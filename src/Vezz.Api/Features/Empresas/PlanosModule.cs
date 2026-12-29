using Carter;
using Microsoft.AspNetCore.Http.HttpResults;
using Vezz.Api.Common;
using Vezz.Application.Common;
using Vezz.Application.Planos;
using Vezz.Domain.Planos;

namespace Vezz.Api.Features.Empresas;

public record PlanoRequest(string Nome, decimal? ValorMensal, bool? Ativo = null);

public record DefinirAssinaturaRequest(string PlanoId, DateOnly? VenceEm);

public record RegistrarPagamentoRequest(string? Observacao = null);

public class PlanoValidador : IValidador<PlanoRequest>
{
    public IEnumerable<(string Campo, string Mensagem)> Validar(PlanoRequest request)
    {
        if (request.ValorMensal is null)
        {
            yield return ("ValorMensal", "Campo obrigatório.");
            yield break;
        }

        var resultado = Plano.Criar(request.Nome, request.ValorMensal.Value);
        if (!resultado.Sucesso)
            yield return (resultado.Erro == PlanoErros.NomeInvalido ? "Nome" : "ValorMensal", resultado.Erro!.Mensagem);
    }
}

public class DefinirAssinaturaValidador : IValidador<DefinirAssinaturaRequest>
{
    public IEnumerable<(string Campo, string Mensagem)> Validar(DefinirAssinaturaRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.PlanoId)) yield return ("PlanoId", "Campo obrigatório.");
        if (request.VenceEm is null) yield return ("VenceEm", "Campo obrigatório.");
    }
}

public class RegistrarPagamentoValidador : IValidador<RegistrarPagamentoRequest>
{
    public IEnumerable<(string Campo, string Mensagem)> Validar(RegistrarPagamentoRequest request)
    {
        if (request.Observacao?.Trim().Length > 200) yield return ("Observacao", PlanoErros.ObservacaoLonga.Mensagem);
    }
}

/// <summary>Planos do Vezz e a cobrança de cada empresa (só o Admin da plataforma).</summary>
public class PlanosModule : ICarterModule
{
    public void AddRoutes(IEndpointRouteBuilder app)
    {
        var planos = app.MapGroup("/planos").WithTags("Planos").RequireAuthorization(Politicas.AdminPlataforma);
        planos.MapGet("/", ListarAsync);
        planos.MapPost("/", CriarAsync).Validar<PlanoRequest>();
        planos.MapPut("/{planoId}", AtualizarAsync).Validar<PlanoRequest>();

        var cobranca = app.MapGroup("/empresas/{empresaId}").WithTags("Cobrança")
            .RequireAuthorization(Politicas.AdminPlataforma);
        cobranca.MapGet("/assinatura", ObterAssinaturaAsync);
        cobranca.MapPut("/assinatura", DefinirAssinaturaAsync).Validar<DefinirAssinaturaRequest>();
        cobranca.MapPost("/pagamentos", RegistrarPagamentoAsync).Validar<RegistrarPagamentoRequest>();
        cobranca.MapGet("/pagamentos", ListarPagamentosAsync);
    }

    private static async Task<Results<Ok<Pagina<PlanoResponse>>, ValidationProblem>> ListarAsync(
        ListarPlanosHandler handler, CancellationToken ct, bool incluirInativos = false, int pagina = 1, int tamanho = 20)
    {
        if (!Paginacao.Valida(pagina, tamanho))
            return Paginacao.Problema();
        return TypedResults.Ok(await handler.HandleAsync(incluirInativos, pagina, tamanho, ct));
    }

    private static async Task<Results<Created<PlanoResponse>, ProblemHttpResult>> CriarAsync(
        PlanoRequest request, CriarPlanoHandler handler, CancellationToken ct)
    {
        var resultado = await handler.HandleAsync(new(request.Nome, request.ValorMensal!.Value), ct);
        return resultado.Sucesso
            ? TypedResults.Created($"/api/v1/planos/{resultado.Valor.PlanoId}", resultado.Valor)
            : resultado.Erro!.ParaProblema();
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> AtualizarAsync(
        string planoId, PlanoRequest request, AtualizarPlanoHandler handler, CancellationToken ct)
    {
        var resultado = await handler.HandleAsync(planoId, new(request.Nome, request.ValorMensal!.Value), request.Ativo, ct);
        return resultado.Sucesso ? TypedResults.NoContent() : resultado.Erro!.ParaProblema();
    }

    private static async Task<Results<Ok<AssinaturaResponse>, ProblemHttpResult>> ObterAssinaturaAsync(
        string empresaId, CobrancaHandlers handler, CancellationToken ct)
    {
        var resultado = await handler.ObterAsync(empresaId, ct);
        return resultado.Sucesso ? TypedResults.Ok(resultado.Valor) : resultado.Erro!.ParaProblema();
    }

    private static async Task<Results<Ok<AssinaturaResponse>, ProblemHttpResult>> DefinirAssinaturaAsync(
        string empresaId, DefinirAssinaturaRequest request, CobrancaHandlers handler, CancellationToken ct)
    {
        var resultado = await handler.DefinirAsync(empresaId, request.PlanoId, request.VenceEm!.Value, ct);
        return resultado.Sucesso ? TypedResults.Ok(resultado.Valor) : resultado.Erro!.ParaProblema();
    }

    private static async Task<Results<Ok<AssinaturaResponse>, ProblemHttpResult>> RegistrarPagamentoAsync(
        string empresaId, RegistrarPagamentoRequest request, CobrancaHandlers handler, CancellationToken ct)
    {
        var resultado = await handler.RegistrarPagamentoAsync(empresaId, request.Observacao, ct);
        return resultado.Sucesso ? TypedResults.Ok(resultado.Valor) : resultado.Erro!.ParaProblema();
    }

    private static async Task<Results<Ok<Pagina<PagamentoResponse>>, ValidationProblem, ProblemHttpResult>> ListarPagamentosAsync(
        string empresaId, CobrancaHandlers handler, CancellationToken ct, int pagina = 1, int tamanho = 20)
    {
        if (!Paginacao.Valida(pagina, tamanho))
            return Paginacao.Problema();
        var resultado = await handler.ListarPagamentosAsync(empresaId, pagina, tamanho, ct);
        return resultado.Sucesso ? TypedResults.Ok(resultado.Valor) : resultado.Erro!.ParaProblema();
    }
}
