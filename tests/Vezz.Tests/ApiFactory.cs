using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Npgsql;
using System.Text.Json;
using System.Text.Json.Serialization;
using Vezz.Application.Abstractions;
using Vezz.Api.Features.Auth;
using Vezz.Api.Features.Empresas;
using Vezz.Application.Empresas.CriarEmpresa;
using Vezz.Domain.Empresas;

// Cada classe cria e apaga vários bancos; em paralelo, o disco não acompanha e os comandos expiram.
[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace Vezz.Tests;

/// <summary>
/// API completa sobre o PostgreSQL local, em bancos temporários. A conexão vem de
/// Postgres:ConnectionString (user-secrets da API ou variável Postgres__ConnectionString).
/// </summary>
public class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string AdminEmail = "admin@teste.local";
    public const string Senha = "senha-de-teste-123";

    private readonly string _banco = $"vezz_teste_{Guid.NewGuid().ToString("N")[..8]}";

    private static string Servidor()
    {
        var conexao = new ConfigurationBuilder()
            .AddUserSecrets<Program>(optional: true).AddEnvironmentVariables().Build()["Postgres:ConnectionString"]
            ?? throw new InvalidOperationException("Defina Postgres:ConnectionString para rodar os testes.");

        // Sem pool: são muitos bancos, e conexões ociosas esgotariam o servidor.
        // Tempo maior: criar e apagar bancos força o PostgreSQL a sincronizar o disco.
        return new NpgsqlConnectionStringBuilder(conexao) { Pooling = false, CommandTimeout = 300 }.ConnectionString;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("Postgres:ConnectionString", Servidor());
        builder.UseSetting("Postgres:Database", _banco);
        builder.UseSetting("Postgres:PrefixoBancoEmpresa", _banco + "_");
        builder.UseSetting("Jwt:Key", "chave-usada-somente-nos-testes-automatizados");
        builder.UseSetting("Admin:Email", AdminEmail);
        builder.UseSetting("Admin:Senha", Senha);
        builder.UseSetting("RateLimit:RequisicoesPorMinuto", "1000");
        builder.UseSetting("RateLimit:AutenticacaoPorMinuto", "1000");
    }

    public async Task InitializeAsync()
    {
        await EsperarProntaAsync(CreateClient());
    }

    public static async Task EsperarProntaAsync(HttpClient client)
    {
        for (var tentativa = 0; tentativa < 100; tentativa++)
        {
            if ((await client.GetAsync("/health/ready")).StatusCode == HttpStatusCode.OK)
                return;
            await Task.Delay(200);
        }
        throw new TimeoutException("A API não ficou pronta.");
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        await base.DisposeAsync();
        await ApagarBancosAsync();
    }

    private async Task ApagarBancosAsync()
    {
        var conexao = new NpgsqlConnectionStringBuilder(Servidor()) { Database = "postgres" }.ConnectionString;
        await using var servidor = NpgsqlDataSource.Create(conexao);

        var bancos = new List<string>();
        await using (var consulta = servidor.CreateCommand("SELECT datname FROM pg_database WHERE starts_with(datname, $1)"))
        {
            consulta.Parameters.AddWithValue(_banco);
            await using var leitor = await consulta.ExecuteReaderAsync();
            while (await leitor.ReadAsync())
                bancos.Add(leitor.GetString(0));
        }

        // Os nomes são os gerados acima por esta própria classe.
        foreach (var banco in bancos)
        {
            await using var apagar = servidor.CreateCommand($"DROP DATABASE \"{banco}\" WITH (FORCE)");
            await apagar.ExecuteNonQueryAsync();
        }
    }

    public static readonly JsonSerializerOptions Json =
        new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    public Task<HttpClient> CriarAdminAsync() => EntrarAsync(AdminEmail);

    public static CriarEmpresaRequest NovaEmpresa(string? documento = null, string? emailDono = null) => new(
        TipoPessoa.Juridica, "Studio Teste", documento ?? NovoCnpj(), "contato@teste.local", "11999990000",
        [Segmento.Barbearia],
        new DonoRequest("Dona Teste", emailDono ?? $"{Guid.NewGuid():N}@teste.local", Senha),
        new EnderecoRequest("01001-000", "Praça da Sé", "1", null, "Sé", "São Paulo", "SP", -23.55, -46.63),
        PessoaJuridica: new("Studio Teste LTDA", null, null, "Maria Silva", "52998224725"));

    /// <summary>Cria uma empresa pelo Admin e devolve o cliente já autenticado como dono.</summary>
    public async Task<(HttpClient Dono, EmpresaCriadaResponse Criada)> CriarEmpresaAsync()
    {
        var admin = await CriarAdminAsync();
        var response = await admin.PostAsJsonAsync("/api/v1/empresas", NovaEmpresa(), Json);
        response.EnsureSuccessStatusCode();
        var criada = (await response.Content.ReadFromJsonAsync<EmpresaCriadaResponse>(Json))!;
        return (await EntrarAsync(criada.Dono.Email), criada);
    }

    public async Task<HttpClient> EntrarAsync(string email)
    {
        var client = CreateClient();
        var response = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest(email, Senha));
        response.EnsureSuccessStatusCode();
        var token = await response.Content.ReadFromJsonAsync<TokenGerado>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token!.Token);
        return client;
    }

    // Gera um CNPJ válido e diferente a cada chamada.
    private static string NovoCnpj()
    {
        var baseCnpj = Random.Shared.NextInt64(100_000_000_000, 999_999_999_999).ToString();
        for (var dv = 0; dv < 100; dv++)
        {
            var candidato = baseCnpj + dv.ToString("00");
            if (Documento.Criar(candidato).Sucesso)
                return candidato;
        }
        throw new InvalidOperationException("Não foi possível gerar um CNPJ.");
    }
}
