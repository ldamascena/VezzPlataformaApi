using System.Security.Claims;
using Carter;
using Microsoft.AspNetCore.Http.HttpResults;
using Vezz.Api.Common;
using Vezz.Application.Agendamentos;
using Vezz.Application.Common;
using Vezz.Application.Encaixes;
using Vezz.Application.ContasCliente;
using Vezz.Application.Pedidos;
using Vezz.Application.Profissionais;
using Vezz.Application.Servicos;

namespace Vezz.Api.Features.Agenda;

/// <summary>App do cliente. A conta vem do token, e o clienteId no salão é o id dela.</summary>
public class AppAgendaModule : ICarterModule
{
    public void AddRoutes(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/minha-conta/empresas/{empresaId}").WithTags("App do cliente")
            .RequireAuthorization(Politicas.Cliente);

        group.MapGet("/servicos", ServicosAsync);
        group.MapGet("/profissionais", ProfissionaisAsync);
        group.MapPost("/pedidos", SolicitarAsync).Validar<SolicitarPedidoRequest>().RequireIdempotencia();
        group.MapGet("/pedidos", PedidosAsync);
        group.MapPost("/pedidos/{pedidoId}/cancelar", CancelarAsync);
        group.MapGet("/agendamentos", AgendamentosAsync);
        group.MapGet("/salao", SalaoAsync);
        group.MapPost("/agendamentos/{agendamentoId}/cancelar", CancelarAgendamentoAsync);
        group.MapPost("/agendamentos/{agendamentoId}/atraso", AvisarAtrasoAsync).Validar<AvisarAtrasoRequest>();
        group.MapPost("/encaixes", SolicitarEncaixeAsync).Validar<SolicitarEncaixeRequest>().RequireIdempotencia();
        group.MapGet("/encaixes", EncaixesAsync);
        group.MapPost("/encaixes/{encaixeId}/cancelar", CancelarEncaixeAsync);
    }

    private static async Task<Results<Ok<SalaoDoClienteResponse>, ProblemHttpResult>> SalaoAsync(
        string empresaId, ObterSalaoDoClienteHandler handler, CancellationToken ct)
    {
        var resultado = await handler.HandleAsync(empresaId, ct);
        return resultado.Sucesso ? TypedResults.Ok(resultado.Valor) : resultado.Erro!.ParaProblema();
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> CancelarAgendamentoAsync(
        string empresaId, string agendamentoId, ClaimsPrincipal user, AcessoAoSalao acesso,
        CancelarAgendamentoDoClienteHandler handler, CancellationToken ct)
    {
        var salao = await acesso.AbrirAsync(empresaId, ct);
        if (!salao.Sucesso)
            return salao.Erro!.ParaProblema();

        var resultado = await handler.HandleAsync(empresaId, agendamentoId, user.UsuarioId(), ct);
        return resultado.Sucesso ? TypedResults.NoContent() : resultado.Erro!.ParaProblema();
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> AvisarAtrasoAsync(
        string empresaId, string agendamentoId, AvisarAtrasoRequest request, ClaimsPrincipal user,
        AcessoAoSalao acesso, AvisarAtrasoHandler handler, CancellationToken ct)
    {
        var salao = await acesso.AbrirAsync(empresaId, ct);
        if (!salao.Sucesso)
            return salao.Erro!.ParaProblema();

        var resultado = await handler.HandleAsync(empresaId, agendamentoId, user.UsuarioId(), request.Minutos, ct);
        return resultado.Sucesso ? TypedResults.NoContent() : resultado.Erro!.ParaProblema();
    }

    private static async Task<Results<Created<EncaixeResponse>, ProblemHttpResult>> SolicitarEncaixeAsync(
        string empresaId, SolicitarEncaixeRequest request, ClaimsPrincipal user,
        SolicitarEncaixeHandler handler, CancellationToken ct)
    {
        var resultado = await handler.HandleAsync(request.ParaCommand(user.UsuarioId(), empresaId), ct);
        return resultado.Sucesso
            ? TypedResults.Created((string?)null, resultado.Valor)
            : resultado.Erro!.ParaProblema();
    }

    private static async Task<Results<Ok<Pagina<EncaixeResponse>>, ValidationProblem, ProblemHttpResult>> EncaixesAsync(
        string empresaId, ClaimsPrincipal user, AcessoAoSalao acesso, ListarEncaixesHandler handler,
        CancellationToken ct, int pagina = 1, int tamanho = 20)
    {
        if (!Paginacao.Valida(pagina, tamanho))
            return Paginacao.Problema();

        var salao = await acesso.AbrirAsync(empresaId, ct);
        if (!salao.Sucesso)
            return salao.Erro!.ParaProblema();

        return TypedResults.Ok(await handler.HandleAsync(
            new ListarEncaixesQuery(empresaId, null, null, user.UsuarioId(), pagina, tamanho), ct));
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> CancelarEncaixeAsync(
        string empresaId, string encaixeId, ClaimsPrincipal user, AcessoAoSalao acesso,
        CancelarEncaixeHandler handler, CancellationToken ct)
    {
        var salao = await acesso.AbrirAsync(empresaId, ct);
        if (!salao.Sucesso)
            return salao.Erro!.ParaProblema();

        var resultado = await handler.HandleAsync(empresaId, encaixeId, user.UsuarioId(), null, ct);
        return resultado.Sucesso ? TypedResults.NoContent() : resultado.Erro!.ParaProblema();
    }

    private static async Task<Results<Ok<Pagina<ServicoResponse>>, ValidationProblem, ProblemHttpResult>> ServicosAsync(
        string empresaId, AcessoAoSalao acesso, ListarServicosHandler handler, CancellationToken ct,
        int pagina = 1, int tamanho = 50)
    {
        if (!Paginacao.Valida(pagina, tamanho))
            return Paginacao.Problema();

        var salao = await acesso.AbrirAsync(empresaId, ct);
        if (!salao.Sucesso)
            return salao.Erro!.ParaProblema();

        return TypedResults.Ok(await handler.HandleAsync(empresaId, somenteAtivos: true, pagina, tamanho, ct));
    }

    private static async Task<Results<Ok<IReadOnlyList<ProfissionalResponse>>, ProblemHttpResult>> ProfissionaisAsync(
        string empresaId, AcessoAoSalao acesso, ProfissionalConsultas profissionais, CancellationToken ct)
    {
        var salao = await acesso.AbrirAsync(empresaId, ct);
        if (!salao.Sucesso)
            return salao.Erro!.ParaProblema();

        return TypedResults.Ok(await profissionais.ListarAsync(empresaId, ct));
    }

    private static async Task<Results<Created<PedidoResponse>, ProblemHttpResult>> SolicitarAsync(
        string empresaId, SolicitarPedidoRequest request, ClaimsPrincipal user,
        SolicitarPedidoHandler handler, CancellationToken ct)
    {
        var resultado = await handler.HandleAsync(request.ParaCommand(user.UsuarioId(), empresaId), ct);
        return resultado.Sucesso
            ? TypedResults.Created((string?)null, resultado.Valor)
            : resultado.Erro!.ParaProblema();
    }

    private static async Task<Results<Ok<Pagina<PedidoResponse>>, ValidationProblem, ProblemHttpResult>> PedidosAsync(
        string empresaId, ClaimsPrincipal user, AcessoAoSalao acesso, ListarPedidosHandler handler,
        CancellationToken ct, int pagina = 1, int tamanho = 20)
    {
        if (!Paginacao.Valida(pagina, tamanho))
            return Paginacao.Problema();

        var salao = await acesso.AbrirAsync(empresaId, ct);
        if (!salao.Sucesso)
            return salao.Erro!.ParaProblema();

        return TypedResults.Ok(await handler.HandleAsync(
            new ListarPedidosQuery(empresaId, null, user.UsuarioId(), pagina, tamanho), ct));
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> CancelarAsync(
        string empresaId, string pedidoId, ClaimsPrincipal user, AcessoAoSalao acesso,
        EncerrarPedidoHandler handler, CancellationToken ct)
    {
        var salao = await acesso.AbrirAsync(empresaId, ct);
        if (!salao.Sucesso)
            return salao.Erro!.ParaProblema();

        var resultado = await handler.HandleAsync(
            empresaId, pedidoId, user.UsuarioId(), pedido => pedido.Cancelar(), ct);
        return resultado.Sucesso ? TypedResults.NoContent() : resultado.Erro!.ParaProblema();
    }

    private static async Task<Results<Ok<Pagina<AgendamentoResponse>>, ValidationProblem, ProblemHttpResult>>
        AgendamentosAsync(
            string empresaId, ClaimsPrincipal user, AcessoAoSalao acesso, ListarAgendamentosHandler handler,
            CancellationToken ct, int pagina = 1, int tamanho = 20)
    {
        if (!Paginacao.Valida(pagina, tamanho))
            return Paginacao.Problema();

        var salao = await acesso.AbrirAsync(empresaId, ct);
        if (!salao.Sucesso)
            return salao.Erro!.ParaProblema();

        // O cliente vê os próprios agendamentos dos últimos 90 dias em diante.
        return TypedResults.Ok(await handler.HandleAsync(new ListarAgendamentosQuery(
            empresaId, DateTime.UtcNow.AddDays(-90), DateTime.UtcNow.AddYears(2),
            null, user.UsuarioId(), pagina, tamanho), ct));
    }
}
