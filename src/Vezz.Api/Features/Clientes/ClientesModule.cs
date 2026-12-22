using System.Security.Claims;
using Carter;
using Microsoft.AspNetCore.Http.HttpResults;
using Vezz.Api.Common;
using Vezz.Application.Clientes;
using Vezz.Application.Clientes.Atualizar;
using Vezz.Application.Clientes.Cadastrar;
using Vezz.Application.Clientes.Excluir;
using Vezz.Application.Clientes.Listar;
using Vezz.Application.Clientes.Obter;
using Vezz.Application.Common;

namespace Vezz.Api.Features.Clientes;

/// <summary>CRM da empresa: clientes do salão. A empresa vem sempre do token.</summary>
public class ClientesModule : ICarterModule
{
    public void AddRoutes(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/minha-empresa/clientes").WithTags("Clientes")
            .RequireAuthorization(Politicas.Empresa)
            .AddEndpointFilter<EmpresaAtivaFilter>()
            .ProducesProblem(StatusCodes.Status403Forbidden);

        group.MapPost("/", CadastrarAsync).Validar<ClienteRequest>();
        group.MapGet("/", ListarAsync);
        group.MapGet("/{clienteId}", ObterAsync).WithName("ObterCliente");
        group.MapPut("/{clienteId}", AtualizarAsync).Validar<ClienteRequest>();
        group.MapDelete("/{clienteId}", ExcluirAsync).RequireAuthorization(Politicas.Dono);
    }

    private static async Task<Results<CreatedAtRoute<ClienteResponse>, ProblemHttpResult>> CadastrarAsync(
        ClienteRequest request, ClaimsPrincipal user, CadastrarClienteHandler handler, CancellationToken ct)
    {
        var resultado = await handler.HandleAsync(request.ParaCommand(user.EmpresaId()), ct);
        return resultado.Sucesso
            ? TypedResults.CreatedAtRoute(resultado.Valor, "ObterCliente", new { clienteId = resultado.Valor.ClienteId })
            : resultado.Erro!.ParaProblema();
    }

    private static async Task<Results<Ok<Pagina<ClienteResumoResponse>>, ValidationProblem>> ListarAsync(
        ClaimsPrincipal user, ListarClientesHandler handler, CancellationToken ct,
        string? telefone = null, string? nome = null, string? ordenarPor = null, string? direcao = null,
        int pagina = 1, int tamanho = 20)
    {
        if (!Paginacao.Valida(pagina, tamanho))
            return Paginacao.Problema();
        if (!Ordenacao.Valida(ordenarPor, direcao, ListarClientesHandler.Campos))
            return Ordenacao.Problema(ListarClientesHandler.Campos);

        return TypedResults.Ok(await handler.HandleAsync(
            new ListarClientesQuery(user.EmpresaId(), telefone, pagina, tamanho,
                nome, ordenarPor, Ordenacao.Decrescente(direcao)), ct));
    }

    private static async Task<Results<Ok<ClienteResponse>, ProblemHttpResult>> ObterAsync(
        string clienteId, ClaimsPrincipal user, ObterClienteHandler handler, CancellationToken ct)
    {
        var resultado = await handler.HandleAsync(new ObterClienteQuery(user.EmpresaId(), clienteId), ct);
        return resultado.Sucesso ? TypedResults.Ok(resultado.Valor) : resultado.Erro!.ParaProblema();
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> AtualizarAsync(
        string clienteId, ClienteRequest request, ClaimsPrincipal user,
        AtualizarClienteHandler handler, CancellationToken ct)
    {
        var resultado = await handler.HandleAsync(request.ParaCommand(user.EmpresaId(), clienteId), ct);
        return resultado.Sucesso ? TypedResults.NoContent() : resultado.Erro!.ParaProblema();
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> ExcluirAsync(
        string clienteId, ClaimsPrincipal user, ExcluirClienteHandler handler, CancellationToken ct)
    {
        var resultado = await handler.HandleAsync(new ExcluirClienteCommand(user.EmpresaId(), clienteId), ct);
        return resultado.Sucesso ? TypedResults.NoContent() : resultado.Erro!.ParaProblema();
    }
}
