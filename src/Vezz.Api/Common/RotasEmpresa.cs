namespace Vezz.Api.Common;

public static class RotasEmpresa
{
    /// <summary>Grupo do CRM da empresa, já com política e verificação de suspensão.</summary>
    public static RouteGroupBuilder MapGrupoEmpresa(this IEndpointRouteBuilder app, string rota, string tag)
    {
        var grupo = app.MapGroup($"/minha-empresa/{rota}").WithTags(tag);
        grupo.RequireAuthorization(Politicas.Empresa)
            .AddEndpointFilter<EmpresaAtivaFilter>()
            .ProducesProblem(StatusCodes.Status403Forbidden);
        return grupo;
    }
}

public static class Paginacao
{
    public static bool Valida(int pagina, int tamanho) => pagina is >= 1 and <= 100_000 && tamanho is >= 1 and <= 100;

    public static Microsoft.AspNetCore.Http.HttpResults.ValidationProblem Problema() =>
        TypedResults.ValidationProblem(new Dictionary<string, string[]>
        {
            ["paginacao"] = ["'pagina' vai de 1 a 100000 e 'tamanho' de 1 a 100."]
        });
}
