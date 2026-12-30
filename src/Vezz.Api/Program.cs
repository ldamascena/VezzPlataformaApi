using Asp.Versioning;
using Carter;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Scalar.AspNetCore;
using Serilog;
using Vezz.Application;
using Vezz.Application.Abstractions;
using Vezz.Api.Common;
using Vezz.Api.Features.Agenda;
using Vezz.Api.Features.Auth;
using Vezz.Api.Features.Clientes;
using Vezz.Api.Features.ContasCliente;
using System.Text.Json.Serialization;
using Vezz.Api.Features.Empresas;
using Vezz.Api.Features.MinhaEmpresa;
using Vezz.Infrastructure;
using Vezz.Api.Middlewares;

var builder = WebApplication.CreateBuilder(args);

// JSON (uma linha por evento) fora do desenvolvimento, para o agregador de logs; Logs:Json força um ou outro.
var logsEmJson = builder.Configuration.GetValue("Logs:Json", !builder.Environment.IsDevelopment());
builder.Services.AddSerilog(config =>
{
    config.ReadFrom.Configuration(builder.Configuration);
    if (logsEmJson)
        config.WriteTo.Console(new Serilog.Formatting.Compact.RenderedCompactJsonFormatter());
    else
        config.WriteTo.Console(
            outputTemplate: "[{Timestamp:HH:mm:ss} {Level:u3}] {CorrelationId} {Message:lj}{NewLine}{Exception}");
});
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<DatabaseExceptionHandler>();
builder.Services.AddExceptionHandler<ErroNaoTratadoHandler>();

builder.Services.AddApplication();
builder.Services.AddInfrastructure();

builder.Services.AddJwtAuth();
builder.Services.AddHttpContextAccessor();
builder.Services.AddSingleton<IUsuarioLogado, UsuarioLogado>();
builder.Services.AddRateLimit();
builder.Services.AddCarter();
builder.Services
    .AddApiVersioning(options =>
    {
        options.DefaultApiVersion = new ApiVersion(1);
        options.ReportApiVersions = true;
    })
    .AddApiExplorer(options =>
    {
        options.GroupNameFormat = "'v'V";
        options.SubstituteApiVersionInUrl = true;
    })
    .AddOpenApiComBearer();


// Em Development o padrão é lançar exceção, o que virava 500: corpo ilegível é sempre 400.
builder.Services.Configure<RouteHandlerOptions>(options => options.ThrowOnBadRequest = false);

builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter(allowIntegerValues: false)));

builder.Services.AddSingleton<IValidador<LoginRequest>, LoginValidador>();
builder.Services.AddSingleton<IValidador<RefreshRequest>, RefreshValidador>();
builder.Services.AddSingleton<IValidador<CriarEmpresaRequest>, CriarEmpresaValidador>();
builder.Services.AddSingleton<IValidador<AtualizarConfiguracaoRequest>, AtualizarConfiguracaoValidador>();
builder.Services.AddSingleton<IValidador<CadastrarProfissionalRequest>, CadastrarProfissionalValidador>();
builder.Services.AddSingleton<IValidador<ClienteRequest>, ClienteValidador>();
builder.Services.AddSingleton<IValidador<RegistrarContaRequest>, RegistrarContaValidador>();
builder.Services.AddSingleton<IValidador<LoginClienteRequest>, LoginClienteValidador>();
builder.Services.AddSingleton<IValidador<AtualizarContaRequest>, AtualizarContaValidador>();
builder.Services.AddSingleton<IValidador<AlergiasRequest>, AlergiasValidador>();
builder.Services.AddSingleton<IValidador<ServicoRequest>, ServicoValidador>();
builder.Services.AddSingleton<IValidador<CriarAgendamentoRequest>, CriarAgendamentoValidador>();
builder.Services.AddSingleton<IValidador<SolicitarPedidoRequest>, SolicitarPedidoValidador>();
builder.Services.AddSingleton<IValidador<SolicitarEncaixeRequest>, SolicitarEncaixeValidador>();
builder.Services.AddSingleton<IValidador<CriarEncaixeSalaoRequest>, CriarEncaixeSalaoValidador>();
builder.Services.AddSingleton<IValidador<AvisarAtrasoRequest>, AvisarAtrasoValidador>();
builder.Services.AddSingleton<IValidador<PlanoRequest>, PlanoValidador>();
builder.Services.AddSingleton<IValidador<IniciarSuporteRequest>, IniciarSuporteValidador>();
builder.Services.AddSingleton<IValidador<ComunicadoRequest>, ComunicadoValidador>();
builder.Services.AddSingleton<IValidador<DefinirRecursosRequest>, DefinirRecursosValidador>();
builder.Services.AddSingleton<IValidador<DefinirAssinaturaRequest>, DefinirAssinaturaValidador>();
builder.Services.AddSingleton<IValidador<RegistrarPagamentoRequest>, RegistrarPagamentoValidador>();

var app = builder.Build();

// Primeiro, para o limite de requisições e os logs verem o IP real.
app.UseProxyConfiavel();
app.UseMiddleware<CorrelationIdMiddleware>();
app.UseSerilogRequestLogging(opcoes =>
{
    // Falha do cliente (401, 403, 409...) é aviso, e erro do servidor é erro; 404 segue como informação.
    opcoes.GetLevel = (http, _, ex) => ex is not null || http.Response.StatusCode >= 500
        ? Serilog.Events.LogEventLevel.Error
        : http.Response.StatusCode is >= 400 and not 404
            ? Serilog.Events.LogEventLevel.Warning
            : Serilog.Events.LogEventLevel.Information;
    // Este log sai antes da autenticação; a identidade entra aqui, já preenchida no fim da requisição.
    opcoes.EnrichDiagnosticContext = (diagnostico, http) =>
    {
        var (empresaId, usuarioId, perfil) = ContextoLogMiddleware.Identidade(http);
        diagnostico.Set("EmpresaId", empresaId);
        diagnostico.Set("UsuarioId", usuarioId);
        diagnostico.Set("Perfil", perfil);
    };
});
app.UseMiddleware<SecurityHeadersMiddleware>();
app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseAuthentication();
app.UseMiddleware<ContextoLogMiddleware>();
app.UseMiddleware<SuporteSomenteLeituraMiddleware>();
app.UseRateLimiter();
app.UseAuthorization();

// Scalar:Habilitado libera a tela em um ambiente de teste sem sair do modo Production.
if (app.Environment.IsDevelopment() || app.Configuration.GetValue<bool>("Scalar:Habilitado"))
{
    app.MapOpenApi().WithDocumentPerVersion();
    app.MapScalarApiReference();
}

app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false })
    .DisableRateLimiting();
app.MapHealthChecks("/health/ready", new HealthCheckOptions { Predicate = check => check.Tags.Contains("ready") })
    .DisableRateLimiting();

var versoes = app.NewApiVersionSet().HasApiVersion(new ApiVersion(1)).ReportApiVersions().Build();
app.MapGroup("/api/v{version:apiVersion}").WithApiVersionSet(versoes).MapCarter();

app.Run();
