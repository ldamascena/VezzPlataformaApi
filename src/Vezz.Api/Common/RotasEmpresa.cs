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

/// <summary>Ordenação pedida pelo cliente da API: só campos de uma lista fixa, nunca texto livre.</summary>
public static class Ordenacao
{
    public static bool Valida(string? ordenarPor, string? direcao, string[] campos) =>
        (ordenarPor is null || campos.Contains(ordenarPor)) && direcao is null or "asc" or "desc";

    /// <summary>Nulo quando não foi pedida: cada listagem tem a direção padrão do seu campo.</summary>
    public static bool? Decrescente(string? direcao) => direcao switch { "desc" => true, "asc" => false, _ => null };

    public static Microsoft.AspNetCore.Http.HttpResults.ValidationProblem Problema(string[] campos) =>
        TypedResults.ValidationProblem(new Dictionary<string, string[]>
        {
            ["ordenacao"] = [$"'ordenarPor' aceita: {string.Join(", ", campos)}. 'direcao' aceita 'asc' ou 'desc'."]
        });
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
