using System.Net;
using System.Net.Http.Json;
using Vezz.Api.Features.MinhaEmpresa;
using Vezz.Application.Configuracoes;
using Vezz.Application.Profissionais;

namespace Vezz.Tests;

/// <summary>O acesso e a configuração ficam em cache, mas quem os altera vale na hora.</summary>
public class CacheApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string Empresas = "/api/v1/empresas";
    private const string Minha = "/api/v1/minha-empresa";

    [Fact]
    public async Task Suspender_vale_na_hora_mesmo_com_o_acesso_ja_em_cache()
    {
        var (dono, criada) = await factory.CriarEmpresaAsync();
        var admin = await factory.CriarAdminAsync();

        // Duas chamadas: a segunda já sai do cache.
        Assert.Equal(HttpStatusCode.OK, (await dono.GetAsync(Minha)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await dono.GetAsync(Minha)).StatusCode);

        await admin.PostAsync($"{Empresas}/{criada.Empresa.EmpresaId}/suspender", null);
        Assert.Equal(HttpStatusCode.Forbidden, (await dono.GetAsync(Minha)).StatusCode);

        await admin.PostAsync($"{Empresas}/{criada.Empresa.EmpresaId}/reativar", null);
        Assert.Equal(HttpStatusCode.OK, (await dono.GetAsync(Minha)).StatusCode);
    }

    [Fact]
    public async Task Desativar_profissional_vale_na_hora_mesmo_com_o_acesso_ja_em_cache()
    {
        var (dono, _) = await factory.CriarEmpresaAsync();
        var email = $"{Guid.NewGuid():N}@teste.local";
        (await dono.PostAsJsonAsync($"{Minha}/profissionais",
            new CadastrarProfissionalRequest("Profissional", email, ApiFactory.Senha))).EnsureSuccessStatusCode();
        var profissional = await factory.EntrarAsync(email);
        var id = (await dono.GetFromJsonAsync<List<ProfissionalResponse>>($"{Minha}/profissionais", ApiFactory.Json))!
            .Single(p => p.Nome == "Profissional").ProfissionalId;

        Assert.Equal(HttpStatusCode.OK, (await profissional.GetAsync(Minha)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await profissional.GetAsync(Minha)).StatusCode);

        (await dono.PostAsync($"{Minha}/profissionais/{id}/desativar", null)).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Forbidden, (await profissional.GetAsync(Minha)).StatusCode);

        (await dono.PostAsync($"{Minha}/profissionais/{id}/reativar", null)).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.OK, (await profissional.GetAsync(Minha)).StatusCode);
    }

    [Fact]
    public async Task Atualizar_configuracao_aparece_na_proxima_leitura()
    {
        var (dono, _) = await factory.CriarEmpresaAsync();

        var antes = await dono.GetFromJsonAsync<ConfiguracaoResponse>($"{Minha}/configuracoes", ApiFactory.Json);
        await dono.GetFromJsonAsync<ConfiguracaoResponse>($"{Minha}/configuracoes", ApiFactory.Json); // do cache
        (await dono.PutAsJsonAsync($"{Minha}/configuracoes",
            new AtualizarConfiguracaoRequest(!antes!.EmiteNotaFiscal, antes.AceitaAgendamentoOnline))).EnsureSuccessStatusCode();
        var depois = await dono.GetFromJsonAsync<ConfiguracaoResponse>($"{Minha}/configuracoes", ApiFactory.Json);

        Assert.Equal(!antes.EmiteNotaFiscal, depois!.EmiteNotaFiscal);
    }
}
