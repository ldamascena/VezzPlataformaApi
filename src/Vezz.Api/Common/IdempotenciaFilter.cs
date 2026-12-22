using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Vezz.Application.Abstractions;
using Vezz.Application.ContasCliente;
using Vezz.Application.Idempotencia;
using Vezz.Domain.Idempotencia;

namespace Vezz.Api.Common;

public static class IdempotenciaExtensions
{
    /// <summary>Aceita o cabeçalho Idempotency-Key. Vem depois da validação, para um pedido inválido não gastar a chave.</summary>
    public static RouteHandlerBuilder RequireIdempotencia(this RouteHandlerBuilder builder) =>
        builder.AddEndpointFilter<IdempotenciaFilter>();
}

/// <summary>
/// Repetir um POST com a mesma Idempotency-Key devolve a primeira resposta em vez de criar de novo.
/// A chave é opcional e vale por usuário, por 24 horas. Só respostas 2xx são guardadas.
/// </summary>
public partial class IdempotenciaFilter(
    IdempotenciaServico servico, AcessoAoSalao acesso, IEmpresaContextFactory empresas,
    IOptions<Microsoft.AspNetCore.Http.Json.JsonOptions> json, ILogger<IdempotenciaFilter> logger) : IEndpointFilter
{
    public const string Cabecalho = "Idempotency-Key";

    [GeneratedRegex("^[A-Za-z0-9_-]{1,64}$")]
    private static partial Regex ChaveValida();

    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var http = context.HttpContext;
        if (!http.Request.Headers.TryGetValue(Cabecalho, out var valores))
            return await next(context);

        var chave = valores.ToString();
        if (!ChaveValida().IsMatch(chave))
            return TypedResults.Problem(
                title: "Idempotency-Key deve ter de 1 a 64 caracteres: letras, números, '-' ou '_'.",
                statusCode: StatusCodes.Status400BadRequest);

        var ct = http.RequestAborted;
        var usuarioId = http.User.UsuarioId();

        // Na rota do cliente o empresaId vem da URL: só abre o banco depois de conferir a empresa.
        IEmpresaContext banco;
        if (http.Request.RouteValues.TryGetValue("empresaId", out var rota))
        {
            var salao = await acesso.AbrirAsync(rota?.ToString() ?? "", ct);
            if (!salao.Sucesso)
                return await next(context); // o próprio endpoint responde ao erro
            banco = salao.Valor;
            // Só quem já tem registro no salão grava chaves nele (evita encher a tabela de qualquer empresa).
            if (!await banco.Clientes.AsNoTracking().AnyAsync(c => c.ContaClienteId == usuarioId, ct))
            {
                await banco.DisposeAsync();
                return await next(context);
            }
        }
        else
        {
            banco = empresas.Para(http.User.EmpresaId());
        }

        await using var _ = banco;

        var decisao = await servico.IniciarAsync(banco, usuarioId, chave, Impressao(context), ct);
        switch (decisao.Decisao)
        {
            case DecisaoIdempotencia.PedidoDiferente:
                return TypedResults.Problem(
                    title: "Esta Idempotency-Key já foi usada em outro pedido.",
                    statusCode: StatusCodes.Status422UnprocessableEntity);
            case DecisaoIdempotencia.EmAndamento:
                return TypedResults.Problem(
                    title: "Já existe uma requisição em andamento com esta Idempotency-Key.",
                    statusCode: StatusCodes.Status409Conflict);
            case DecisaoIdempotencia.Repetir:
                http.Response.Headers["Idempotency-Replayed"] = "true";
                logger.LogInformation("Resposta repetida por Idempotency-Key para o usuário {UsuarioId}", usuarioId);
                return Results.Content(decisao.Registro!.Corpo, "application/json", statusCode: decisao.Registro.StatusCode);
        }

        var registro = decisao.Registro!;
        object? resultado;
        try
        {
            resultado = await next(context);
        }
        catch
        {
            await TentarAsync(() => servico.LiberarAsync(banco, registro, CancellationToken.None), usuarioId);
            throw;
        }

        var (status, valor) = Extrair(resultado);
        if (status is >= 200 and < 300)
        {
            var corpo = valor is null ? null : JsonSerializer.Serialize(valor, valor.GetType(), json.Value.SerializerOptions);
            await TentarAsync(() => servico.ConcluirAsync(banco, registro, status.Value, corpo, CancellationToken.None), usuarioId);
        }
        else
        {
            // Falhou: o cliente pode tentar de novo com a mesma chave.
            if (status is null)
                logger.LogWarning("Resposta sem status HTTP; a Idempotency-Key do usuário {UsuarioId} foi liberada", usuarioId);
            await TentarAsync(() => servico.LiberarAsync(banco, registro, CancellationToken.None), usuarioId);
        }

        return resultado;
    }

    // O recurso já foi gravado: falhar aqui não pode virar 500 nem mascarar a exceção original.
    // Se o registro ficar "processando", a chave devolve 409 até o limite de abandono.
    private async Task TentarAsync(Func<Task> acao, string usuarioId)
    {
        try
        {
            await acao();
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Falha ao atualizar a Idempotency-Key do usuário {UsuarioId}", usuarioId);
        }
    }

    private string Impressao(EndpointFilterInvocationContext context)
    {
        var request = context.HttpContext.Request;
        var corpo = context.Arguments
            .Where(a => a is not null && a is not CancellationToken && a is not System.Security.Claims.ClaimsPrincipal
                && !a.GetType().Namespace!.StartsWith("Vezz.Application", StringComparison.Ordinal))
            .Select(a => JsonSerializer.Serialize(a, a!.GetType(), json.Value.SerializerOptions));
        var texto = $"{request.Method}|{request.Path}|{string.Join('|', corpo)}";
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(texto)));
    }

    private static (int? Status, object? Valor) Extrair(object? resultado)
    {
        while (resultado is INestedHttpResult aninhado)
            resultado = aninhado.Result;

        var status = (resultado as IStatusCodeHttpResult)?.StatusCode;
        var valor = (resultado as IValueHttpResult)?.Value;
        return (status, valor);
    }
}
