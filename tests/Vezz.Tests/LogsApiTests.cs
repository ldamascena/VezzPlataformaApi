using System.Net.Http.Json;
using System.Text.Json;
using Vezz.Api.Features.Auth;

namespace Vezz.Tests;

/// <summary>Logs em JSON, com empresa e usuário, e sem e-mail nem telefone.</summary>
[Collection(nameof(LogsApiTests))]
public class LogsApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string Minha = "/api/v1/minha-empresa";

    private static async Task<List<JsonElement>> CapturarAsync(ApiFactory factory, Func<HttpClient, Task> acao)
    {
        var original = Console.Out;
        var saida = new StringWriter();
        Console.SetOut(saida);
        try
        {
            var client = factory
                .WithWebHostBuilder(b => b.UseSetting("Logs:Json", "true"))
                .CreateClient();
            await acao(client);
        }
        finally
        {
            Console.SetOut(original);
        }

        return saida.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Select(l => l.Trim())
            .Where(l => l.StartsWith('{') && l.EndsWith('}'))
            .Select(l => JsonDocument.Parse(l).RootElement.Clone())
            .ToList();
    }

    [Fact]
    public async Task Login_recusado_gera_aviso_em_json_sem_o_email()
    {
        var email = $"{Guid.NewGuid():N}@sigilo.local";

        var linhas = await CapturarAsync(factory, async client =>
            await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest(email, "senha-errada-123")));

        Assert.Contains(linhas, l => l.TryGetProperty("@m", out var m) && m.GetString()!.StartsWith("Login recusado"));
        Assert.DoesNotContain(linhas, l => l.ToString().Contains(email, StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Requisicao_de_empresa_traz_empresa_usuario_e_perfil_no_log()
    {
        var (dono, criada) = await factory.CriarEmpresaAsync();

        var linhas = await CapturarAsync(factory, async client =>
        {
            client.DefaultRequestHeaders.Authorization = dono.DefaultRequestHeaders.Authorization;
            (await client.GetAsync(Minha)).EnsureSuccessStatusCode();
        });

        Assert.Contains(linhas, l =>
            l.TryGetProperty("EmpresaId", out var e) && e.GetString() == criada.Empresa.EmpresaId
            && l.TryGetProperty("Perfil", out var p) && p.GetString() == "Dono"
            && l.TryGetProperty("UsuarioId", out _));
    }
}
