using Microsoft.AspNetCore.Diagnostics;
using Vezz.Application.Abstractions;
using Vezz.Domain.Plataforma;

namespace Vezz.Api.Middlewares;

/// <summary>
/// Guarda os erros 500 para o Admin ver por empresa. Só tipo da exceção e rota (sem query string):
/// a mensagem pode trazer dados. Devolve false: quem responde ao cliente continua sendo o tratamento padrão.
/// </summary>
public class ErroNaoTratadoHandler(IRegistroEventos eventos) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken cancellationToken)
    {
        if (exception is OperationCanceledException)
            return false;

        var (empresaId, usuarioId, _) = ContextoLogMiddleware.Identidade(context);
        await eventos.RegistrarAsync(
            TipoEvento.ErroServidor, empresaId, usuarioId, $"Erro não tratado: {exception.GetType().Name}",
            context.Request.Path.Value, StatusCodes.Status500InternalServerError);
        return false;
    }
}
