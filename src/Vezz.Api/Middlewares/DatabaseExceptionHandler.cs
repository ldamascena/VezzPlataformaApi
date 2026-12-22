using System.Data.Common;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Polly.Timeout;
using Vezz.Infrastructure.Resilience;

namespace Vezz.Api.Middlewares;

public class DatabaseExceptionHandler(IProblemDetailsService problemDetails, ILogger<DatabaseExceptionHandler> logger)
    : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext context, Exception exception, CancellationToken cancellationToken)
    {
        var problema = exception switch
        {
            // Outra pessoa gravou o mesmo registro entre a leitura e esta gravação.
            DbUpdateConcurrencyException => (StatusCodes.Status409Conflict,
                "O registro foi alterado por outra pessoa. Consulte de novo e repita."),
            // Duplicidade, sobreposição, falha de serialização ou impasse não tratados pelo handler.
            DbUpdateException { InnerException: DbException { SqlState: "23505" or "23P01" or "40001" or "40P01" } } =>
                (StatusCodes.Status409Conflict, "A gravação conflitou com outra. Tente novamente."),
            TimeoutRejectedException => (StatusCodes.Status503ServiceUnavailable, "Banco de dados indisponível"),
            _ when Transitorio.Falha(exception) =>
                (StatusCodes.Status503ServiceUnavailable, "Banco de dados indisponível"),
            _ => ((int Status, string Titulo)?)null
        };
        if (problema is not { } p)
            return false;

        // Só o tipo da exceção: a mensagem do banco pode trazer valores dos registros.
        logger.LogWarning("Conflito ou indisponibilidade do banco ({Status}): {TipoExcecao}",
            p.Status, exception.GetType().Name);
        context.Response.StatusCode = p.Status;
        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = context,
            Exception = exception,
            ProblemDetails = new ProblemDetails { Status = p.Status, Title = p.Titulo }
        });
    }
}
