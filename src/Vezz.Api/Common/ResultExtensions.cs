using Microsoft.AspNetCore.Http.HttpResults;
using Vezz.Domain.Common;

namespace Vezz.Api.Common;

public static class ResultExtensions
{
    public static ProblemHttpResult ParaProblema(this Erro erro) => TypedResults.Problem(
        title: erro.Mensagem,
        extensions: erro.Extensoes is null ? null : new Dictionary<string, object?>(erro.Extensoes),
        statusCode: erro.Tipo switch
        {
            TipoErro.Validacao => StatusCodes.Status400BadRequest,
            TipoErro.NaoAutorizado => StatusCodes.Status401Unauthorized,
            TipoErro.Proibido => StatusCodes.Status403Forbidden,
            TipoErro.NaoEncontrado => StatusCodes.Status404NotFound,
            TipoErro.Conflito => StatusCodes.Status409Conflict,
            _ => StatusCodes.Status500InternalServerError
        });
}
