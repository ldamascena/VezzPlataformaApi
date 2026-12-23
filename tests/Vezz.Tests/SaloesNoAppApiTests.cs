using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Vezz.Api.Features.ContasCliente;
using Vezz.Api.Features.MinhaEmpresa;
using Vezz.Application.Abstractions;
using Vezz.Application.Common;
using Vezz.Application.Saloes;
using Vezz.Domain.Empresas;

namespace Vezz.Tests;

public class SaloesNoAppApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string Conta = "/api/v1/minha-conta";

    private async Task<HttpClient> NovoClienteAsync()
    {
        var cliente = factory.CreateClient();
        var telefone = "119" + Random.Shared.Next(10_000_000, 99_999_999);
        (await cliente.PostAsJsonAsync("/api/v1/clientes/auth/registrar",
            new RegistrarContaRequest("Ana", telefone, ApiFactory.Senha))).EnsureSuccessStatusCode();
        var login = await cliente.PostAsJsonAsync("/api/v1/clientes/auth/login",
            new LoginClienteRequest(telefone, ApiFactory.Senha));
        var token = await login.Content.ReadFromJsonAsync<TokenGerado>();
        cliente.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token!.Token);
        return cliente;
    }

    private static Task<HttpResponseMessage> Visibilidade(HttpClient dono, bool visivel) =>
        dono.PutAsJsonAsync("/api/v1/minha-empresa/visibilidade", new AtualizarVisibilidadeRequest(visivel));

    private static async Task<Pagina<SalaoResumoResponse>> ListarAsync(HttpClient cliente, string consulta = "")
    {
        var pagina = await cliente.GetFromJsonAsync<Pagina<SalaoResumoResponse>>(
            $"{Conta}/saloes?tamanho=100{consulta}", ApiFactory.Json);
        return pagina!;
    }

    private async Task<(HttpClient Dono, string EmpresaId)> SalaoVisivelAsync()
    {
        var (dono, empresa) = await factory.CriarEmpresaAsync();
        (await Visibilidade(dono, true)).EnsureSuccessStatusCode();
        return (dono, empresa.Empresa.EmpresaId);
    }

    [Fact]
    public async Task Salao_so_aparece_na_lista_depois_de_optar()
    {
        var (dono, empresa) = await factory.CriarEmpresaAsync();
        var cliente = await NovoClienteAsync();
        Assert.DoesNotContain((await ListarAsync(cliente)).Itens, s => s.EmpresaId == empresa.Empresa.EmpresaId);

        (await Visibilidade(dono, true)).EnsureSuccessStatusCode();
        var salao = (await ListarAsync(cliente)).Itens.Single(s => s.EmpresaId == empresa.Empresa.EmpresaId);
        Assert.Equal("São Paulo", salao.Cidade);
        Assert.Contains(Segmento.Barbearia, salao.Segmentos);

        (await Visibilidade(dono, false)).EnsureSuccessStatusCode();
        Assert.DoesNotContain((await ListarAsync(cliente)).Itens, s => s.EmpresaId == empresa.Empresa.EmpresaId);
    }

    [Fact]
    public async Task Salao_suspenso_some_da_lista()
    {
        var (_, empresaId) = await SalaoVisivelAsync();
        var cliente = await NovoClienteAsync();
        Assert.Contains((await ListarAsync(cliente)).Itens, s => s.EmpresaId == empresaId);

        var admin = await factory.CriarAdminAsync();
        (await admin.PostAsync($"/api/v1/empresas/{empresaId}/suspender", null)).EnsureSuccessStatusCode();

        Assert.DoesNotContain((await ListarAsync(cliente)).Itens, s => s.EmpresaId == empresaId);
    }

    [Fact]
    public async Task Lista_filtra_por_segmento_e_por_nome()
    {
        var (_, empresaId) = await SalaoVisivelAsync();
        var cliente = await NovoClienteAsync();

        Assert.Contains((await ListarAsync(cliente, "&segmento=Barbearia")).Itens, s => s.EmpresaId == empresaId);
        Assert.DoesNotContain((await ListarAsync(cliente, "&segmento=Pet")).Itens, s => s.EmpresaId == empresaId);
        Assert.Contains((await ListarAsync(cliente, "&busca=studio%20TESTE")).Itens, s => s.EmpresaId == empresaId);
        Assert.DoesNotContain((await ListarAsync(cliente, "&busca=inexistente-xyz")).Itens, s => s.EmpresaId == empresaId);

        var segmentos = await cliente.GetFromJsonAsync<List<SegmentoDisponivelResponse>>(
            $"{Conta}/saloes/segmentos", ApiFactory.Json);
        Assert.Contains(segmentos!, s => s.Segmento == Segmento.Barbearia && s.Saloes >= 1);
    }

    [Fact]
    public async Task Paginacao_invalida_responde_400()
    {
        var cliente = await NovoClienteAsync();

        Assert.Equal(HttpStatusCode.BadRequest, (await cliente.GetAsync($"{Conta}/saloes?pagina=0")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await cliente.GetAsync($"{Conta}/saloes?tamanho=1000")).StatusCode);
    }

    [Fact]
    public async Task Rotas_do_cliente_exigem_login_de_cliente()
    {
        var (dono, empresaId) = await SalaoVisivelAsync();

        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateClient().GetAsync($"{Conta}/saloes")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await dono.GetAsync($"{Conta}/saloes")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await dono.PutAsync($"{Conta}/saloes/{empresaId}/favorito", null)).StatusCode);
    }

    [Fact]
    public async Task Favoritar_e_desfavoritar_sao_idempotentes_e_aparecem_na_lista()
    {
        var (_, empresaId) = await SalaoVisivelAsync();
        var cliente = await NovoClienteAsync();

        for (var i = 0; i < 2; i++)
            Assert.Equal(HttpStatusCode.NoContent, (await cliente.PutAsync($"{Conta}/saloes/{empresaId}/favorito", null)).StatusCode);

        Assert.True((await ListarAsync(cliente)).Itens.Single(s => s.EmpresaId == empresaId).Favorito);
        var favoritos = await ListarAsync(cliente, "&favoritos=true");
        Assert.Equal(empresaId, favoritos.Itens.Single().EmpresaId);

        for (var i = 0; i < 2; i++)
            Assert.Equal(HttpStatusCode.NoContent, (await cliente.DeleteAsync($"{Conta}/saloes/{empresaId}/favorito")).StatusCode);
        Assert.Empty((await ListarAsync(cliente, "&favoritos=true")).Itens);

        // Favoritar de novo reaproveita o registro excluído.
        Assert.Equal(HttpStatusCode.NoContent, (await cliente.PutAsync($"{Conta}/saloes/{empresaId}/favorito", null)).StatusCode);
        Assert.Single((await ListarAsync(cliente, "&favoritos=true")).Itens);
    }

    [Fact]
    public async Task Favorito_e_so_da_propria_conta()
    {
        var (_, empresaId) = await SalaoVisivelAsync();
        var ana = await NovoClienteAsync();
        var caio = await NovoClienteAsync();
        (await ana.PutAsync($"{Conta}/saloes/{empresaId}/favorito", null)).EnsureSuccessStatusCode();

        Assert.False((await ListarAsync(caio)).Itens.Single(s => s.EmpresaId == empresaId).Favorito);
        Assert.Empty((await ListarAsync(caio, "&favoritos=true")).Itens);
    }

    [Fact]
    public async Task Favoritar_salao_oculto_ou_inexistente_responde_404()
    {
        var (dono, _) = await factory.CriarEmpresaAsync();
        var oculto = (await dono.GetFromJsonAsync<Vezz.Application.Empresas.EmpresaResponse>("/api/v1/minha-empresa", ApiFactory.Json))!;
        var cliente = await NovoClienteAsync();

        Assert.Equal(HttpStatusCode.NotFound,
            (await cliente.PutAsync($"{Conta}/saloes/{oculto.EmpresaId}/favorito", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await cliente.PutAsync($"{Conta}/saloes/{Guid.NewGuid()}/favorito", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await cliente.PutAsync($"{Conta}/saloes/nao-e-id/favorito", null)).StatusCode);
    }

    [Fact]
    public async Task Visibilidade_e_so_do_dono_e_exige_valor()
    {
        var (dono, _) = await factory.CriarEmpresaAsync();
        Assert.Equal(HttpStatusCode.BadRequest,
            (await dono.PutAsJsonAsync("/api/v1/minha-empresa/visibilidade", new { })).StatusCode);

        var cliente = await NovoClienteAsync();
        Assert.Equal(HttpStatusCode.Forbidden, (await Visibilidade(cliente, true)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Visibilidade(factory.CreateClient(), true)).StatusCode);

        var empresa = await dono.GetFromJsonAsync<Vezz.Application.Empresas.EmpresaResponse>("/api/v1/minha-empresa", ApiFactory.Json);
        Assert.False(empresa!.VisivelNoApp);
        (await Visibilidade(dono, true)).EnsureSuccessStatusCode();
        empresa = await dono.GetFromJsonAsync<Vezz.Application.Empresas.EmpresaResponse>("/api/v1/minha-empresa", ApiFactory.Json);
        Assert.True(empresa!.VisivelNoApp);
    }
}
