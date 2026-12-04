namespace Vezz.Api.Common;

public interface IValidador<in T>
{
    IEnumerable<(string Campo, string Mensagem)> Validar(T valor);
}

public class ValidacaoFilter<T>(IValidador<T> validador) : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        // Corpo nulo, vazio ou ilegível chega aqui sem o argumento.
        if (context.Arguments.OfType<T>().FirstOrDefault() is not { } valor)
            return TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                ["corpo"] = ["Envie um corpo JSON válido."]
            });

        var erros = validador.Validar(valor)
            .GroupBy(e => e.Campo)
            .ToDictionary(g => g.Key, g => g.Select(e => e.Mensagem).ToArray());

        return erros.Count > 0 ? TypedResults.ValidationProblem(erros) : await next(context);
    }
}

public static class ValidacaoExtensions
{
    public static RouteHandlerBuilder Validar<T>(this RouteHandlerBuilder builder) =>
        builder.AddEndpointFilter<ValidacaoFilter<T>>().ProducesValidationProblem();
}
