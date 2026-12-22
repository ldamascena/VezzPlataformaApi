using System.Security.Claims;
using Carter;
using Microsoft.AspNetCore.Http.HttpResults;
using Vezz.Api.Common;
using Vezz.Application.Agendamentos;
using Vezz.Application.Common;
using Vezz.Domain.Agenda;
using Vezz.Domain.Usuarios;

namespace Vezz.Api.Features.Agenda;

public class AgendamentosModule : ICarterModule
{
    public void AddRoutes(IEndpointRouteBuilder app)
    {
        var group = app.MapGrupoEmpresa("agendamentos", "Agendamentos");

        group.MapPost("/", CriarAsync).Validar<CriarAgendamentoRequest>().RequireIdempotencia();
        group.MapGet("/", ListarAsync);
        group.MapGet("/em-aberto",
            async (ClaimsPrincipal user, ObterAgendamentosEmAbertoHandler handler, CancellationToken ct) =>
                TypedResults.Ok(await handler.HandleAsync(user.EmpresaId(), ct)));
        group.MapGet("/{agendamentoId}", ObterAsync).WithName("ObterAgendamento");
        MapEncerramento(group, "concluir", StatusAgendamento.Concluido);
        MapEncerramento(group, "cancelar", StatusAgendamento.Cancelado);
        MapEncerramento(group, "nao-compareceu", StatusAgendamento.NaoCompareceu);
    }

    private static void MapEncerramento(RouteGroupBuilder group, string acao, StatusAgendamento status) =>
        group.MapPost($"/{{agendamentoId}}/{acao}", async Task<Results<NoContent, ProblemHttpResult>> (
            string agendamentoId, ClaimsPrincipal user, EncerrarAgendamentoHandler handler, CancellationToken ct) =>
        {
            var resultado = await handler.HandleAsync(user.EmpresaId(), agendamentoId, status, ct);
            return resultado.Sucesso ? TypedResults.NoContent() : resultado.Erro!.ParaProblema();
        });

    private static async Task<Results<CreatedAtRoute<AgendamentoResponse>, ProblemHttpResult>> CriarAsync(
        CriarAgendamentoRequest request, ClaimsPrincipal user,
        CriarAgendamentoHandler handler, CancellationToken ct)
    {
        var resultado = await handler.HandleAsync(
            request.ParaCommand(user.EmpresaId(), user.IsInRole(Perfis.Profissional) ? user.UsuarioId() : null), ct);
        return resultado.Sucesso
            ? TypedResults.CreatedAtRoute(resultado.Valor, "ObterAgendamento",
                new { agendamentoId = resultado.Valor.AgendamentoId })
            : resultado.Erro!.ParaProblema();
    }

    private static async Task<Results<Ok<Pagina<AgendamentoResponse>>, ValidationProblem>> ListarAsync(
        ClaimsPrincipal user, ListarAgendamentosHandler handler, CancellationToken ct,
        DateTimeOffset? de = null, DateTimeOffset? ate = null, string? profissionalId = null,
        StatusAgendamento? status = null, string? ordenarPor = null, string? direcao = null,
        int pagina = 1, int tamanho = 50)
    {
        if (!Paginacao.Valida(pagina, tamanho))
            return Paginacao.Problema();
        if (!Ordenacao.Valida(ordenarPor, direcao, ListarAgendamentosHandler.Campos))
            return Ordenacao.Problema(ListarAgendamentosHandler.Campos);

        // Sem período informado: de ontem até 31 dias à frente.
        var inicio = de?.UtcDateTime ?? DateTime.UtcNow.AddDays(-1);
        var limite = DateTime.MaxValue.AddDays(-31);
        var fim = ate?.UtcDateTime ?? (inicio < limite ? inicio.AddDays(31) : DateTime.MaxValue);
        if (fim <= inicio || fim - inicio > TimeSpan.FromDays(92))
            return TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                ["periodo"] = ["'ate' deve ser depois de 'de', com no máximo 92 dias."]
            });

        return TypedResults.Ok(await handler.HandleAsync(new ListarAgendamentosQuery(
            user.EmpresaId(), inicio, fim, profissionalId, null, pagina, tamanho,
            status, ordenarPor, Ordenacao.Decrescente(direcao)), ct));
    }

    private static async Task<Results<Ok<AgendamentoResponse>, ProblemHttpResult>> ObterAsync(
        string agendamentoId, ClaimsPrincipal user, ObterAgendamentoHandler handler, CancellationToken ct)
    {
        var resultado = await handler.HandleAsync(user.EmpresaId(), agendamentoId, ct);
        return resultado.Sucesso ? TypedResults.Ok(resultado.Valor) : resultado.Erro!.ParaProblema();
    }
}
