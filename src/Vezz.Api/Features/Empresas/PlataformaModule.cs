using System.Security.Claims;
using Carter;
using Microsoft.AspNetCore.Http.HttpResults;
using Vezz.Api.Common;
using Vezz.Application.Common;
using Vezz.Application.Plataforma;
using Vezz.Domain.Plataforma;

namespace Vezz.Api.Features.Empresas;

public record IniciarSuporteRequest(string? Motivo);

public record ComunicadoRequest(
    string Titulo, string Mensagem, DateTimeOffset? InicioEm, DateTimeOffset? FimEm, bool? Ativo = null);

public record RecursoRequest(Recurso? Recurso, bool? Habilitado);

public record DefinirRecursosRequest(IReadOnlyList<RecursoRequest>? Recursos);

public class IniciarSuporteValidador : IValidador<IniciarSuporteRequest>
{
    public IEnumerable<(string Campo, string Mensagem)> Validar(IniciarSuporteRequest request)
    {
        if (request.Motivo?.Trim().Length is not (>= 10 and <= 300))
            yield return ("Motivo", PlataformaErros.MotivoInvalido.Mensagem);
    }
}

public class ComunicadoValidador : IValidador<ComunicadoRequest>
{
    public IEnumerable<(string Campo, string Mensagem)> Validar(ComunicadoRequest request)
    {
        if (request.InicioEm is null) yield return ("InicioEm", "Campo obrigatório.");
        if (request.FimEm is null) yield return ("FimEm", "Campo obrigatório.");
        if (request.InicioEm is null || request.FimEm is null)
            yield break;

        var resultado = Comunicado.Criar(
            request.Titulo, request.Mensagem, request.InicioEm.Value.UtcDateTime, request.FimEm.Value.UtcDateTime);
        if (!resultado.Sucesso)
            yield return (resultado.Erro == PlataformaErros.TituloInvalido ? "Titulo"
                : resultado.Erro == PlataformaErros.MensagemInvalida ? "Mensagem" : "FimEm", resultado.Erro!.Mensagem);
    }
}

public class DefinirRecursosValidador : IValidador<DefinirRecursosRequest>
{
    public IEnumerable<(string Campo, string Mensagem)> Validar(DefinirRecursosRequest request)
    {
        if (request.Recursos is null or { Count: 0 })
        {
            yield return ("Recursos", "Informe ao menos um recurso.");
            yield break;
        }

        if (request.Recursos.Any(r => r.Recurso is null || !Enum.IsDefined(r.Recurso.Value) || r.Habilitado is null))
            yield return ("Recursos", "Cada item precisa de um recurso válido e do campo 'habilitado'.");
    }
}

/// <summary>
/// Ferramentas do Admin da plataforma: suporte auditado, eventos, comunicados e recursos por contrato.
/// Dentro do painel das empresas: comunicados vigentes e recursos contratados.
/// </summary>
public class PlataformaModule : ICarterModule
{
    public void AddRoutes(IEndpointRouteBuilder app)
    {
        var admin = app.MapGroup("").WithTags("Plataforma").RequireAuthorization(Politicas.AdminPlataforma);
        admin.MapPost("/empresas/{empresaId}/suporte", IniciarSuporteAsync).Validar<IniciarSuporteRequest>();
        admin.MapGet("/suporte/acessos", ListarAcessosAsync);
        admin.MapGet("/eventos", ListarEventosAsync);
        admin.MapPost("/comunicados", CriarComunicadoAsync).Validar<ComunicadoRequest>();
        admin.MapGet("/comunicados", ListarComunicadosAsync);
        admin.MapPut("/comunicados/{comunicadoId}", AtualizarComunicadoAsync).Validar<ComunicadoRequest>();
        admin.MapGet("/empresas/{empresaId}/recursos", ListarRecursosAsync);
        admin.MapPut("/empresas/{empresaId}/recursos", DefinirRecursosAsync).Validar<DefinirRecursosRequest>();

        app.MapGrupoEmpresa("comunicados", "Comunicados").MapGet("/",
            async (ComunicadosHandlers handler, CancellationToken ct) => TypedResults.Ok(await handler.VigentesAsync(ct)));
        app.MapGrupoEmpresa("recursos", "Recursos").MapGet("/",
            async (ClaimsPrincipal user, RecursosHandlers handler, CancellationToken ct) =>
                TypedResults.Ok(await handler.ListarAsync(user.EmpresaId(), ct)));
    }

    private static async Task<Results<Ok<SuporteResponse>, ProblemHttpResult>> IniciarSuporteAsync(
        string empresaId, IniciarSuporteRequest request, ClaimsPrincipal user, IniciarSuporteHandler handler, CancellationToken ct)
    {
        var resultado = await handler.HandleAsync(empresaId, user.UsuarioId(), request.Motivo!, ct);
        return resultado.Sucesso ? TypedResults.Ok(resultado.Valor) : resultado.Erro!.ParaProblema();
    }

    private static async Task<Results<Ok<Pagina<AcessoSuporteResponse>>, ValidationProblem>> ListarAcessosAsync(
        ListarAcessosSuporteHandler handler, CancellationToken ct, string? empresaId = null, int pagina = 1, int tamanho = 20)
    {
        if (!Paginacao.Valida(pagina, tamanho))
            return Paginacao.Problema();
        return TypedResults.Ok(await handler.HandleAsync(empresaId, pagina, tamanho, ct));
    }

    private static async Task<Results<Ok<Pagina<EventoResponse>>, ValidationProblem>> ListarEventosAsync(
        ListarEventosHandler handler, CancellationToken ct, string? empresaId = null, TipoEvento? tipo = null,
        int pagina = 1, int tamanho = 20)
    {
        if (!Paginacao.Valida(pagina, tamanho))
            return Paginacao.Problema();
        return TypedResults.Ok(await handler.HandleAsync(empresaId, tipo, pagina, tamanho, ct));
    }

    private static DadosComunicado Dados(ComunicadoRequest r) =>
        new(r.Titulo, r.Mensagem, r.InicioEm!.Value.UtcDateTime, r.FimEm!.Value.UtcDateTime);

    private static async Task<Results<Created<ComunicadoResponse>, ProblemHttpResult>> CriarComunicadoAsync(
        ComunicadoRequest request, ComunicadosHandlers handler, CancellationToken ct)
    {
        var resultado = await handler.CriarAsync(Dados(request), ct);
        return resultado.Sucesso
            ? TypedResults.Created($"/api/v1/comunicados/{resultado.Valor.ComunicadoId}", resultado.Valor)
            : resultado.Erro!.ParaProblema();
    }

    private static async Task<Results<Ok<Pagina<ComunicadoResponse>>, ValidationProblem>> ListarComunicadosAsync(
        ComunicadosHandlers handler, CancellationToken ct, int pagina = 1, int tamanho = 20)
    {
        if (!Paginacao.Valida(pagina, tamanho))
            return Paginacao.Problema();
        return TypedResults.Ok(await handler.ListarAsync(pagina, tamanho, ct));
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> AtualizarComunicadoAsync(
        string comunicadoId, ComunicadoRequest request, ComunicadosHandlers handler, CancellationToken ct)
    {
        var resultado = await handler.AtualizarAsync(comunicadoId, Dados(request), request.Ativo, ct);
        return resultado.Sucesso ? TypedResults.NoContent() : resultado.Erro!.ParaProblema();
    }

    private static async Task<Ok<IReadOnlyList<RecursoResponse>>> ListarRecursosAsync(
        string empresaId, RecursosHandlers handler, CancellationToken ct) =>
        TypedResults.Ok(await handler.ListarAsync(empresaId, ct));

    private static async Task<Results<Ok<IReadOnlyList<RecursoResponse>>, ProblemHttpResult>> DefinirRecursosAsync(
        string empresaId, DefinirRecursosRequest request, RecursosHandlers handler, CancellationToken ct)
    {
        var pedidos = request.Recursos!.Select(r => new RecursoResponse(r.Recurso!.Value, r.Habilitado!.Value)).ToList();
        var resultado = await handler.DefinirAsync(empresaId, pedidos, ct);
        return resultado.Sucesso ? TypedResults.Ok(resultado.Valor) : resultado.Erro!.ParaProblema();
    }
}
