using Asp.Versioning;
using Microsoft.OpenApi;

namespace Vezz.Api.Common;

public static class OpenApiExtensions
{
    public static IApiVersioningBuilder AddOpenApiComBearer(this IApiVersioningBuilder builder) =>
        builder.AddOpenApi(options => options.Document.AddDocumentTransformer((document, _, _) =>
        {
            document.Components ??= new OpenApiComponents();
            document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
            document.Components.SecuritySchemes["Bearer"] = new OpenApiSecurityScheme
            {
                Type = SecuritySchemeType.Http,
                Scheme = "bearer",
                BearerFormat = "JWT"
            };
            document.Security ??= [];
            document.Security.Add(new OpenApiSecurityRequirement
            {
                [new OpenApiSecuritySchemeReference("Bearer", document)] = []
            });
            return Task.CompletedTask;
        }));
}
