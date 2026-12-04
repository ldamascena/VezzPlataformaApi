using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Vezz.Api.Features.Clientes;
using Vezz.Api.Features.ContasCliente;
using Vezz.Application.Abstractions;
using Vezz.Application.Clientes;
using Vezz.Application.Common;
using Vezz.Application.ContasCliente;

namespace Vezz.Tests;

public class ClienteApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string Balcao = "/api/v1/minha-empresa/clientes";
    private const string MinhaConta = "/api/v1/minha-conta";

    private static string NovoTelefone() => "119" + Random.Shared.Next(10_000_000, 99_999_999);

    private async Task<(HttpClient Http, string Telefone)> CriarContaAsync()
    {
        var http = factory.CreateClient();
        var telefone = NovoTelefone();
        (await http.PostAsJsonAsync("/api/v1/clientes/auth/registrar",
            new RegistrarContaRequest("Ana", telefone, ApiFactory.Senha))).EnsureSuccessStatusCode();
        var login = await http.PostAsJsonAsync("/api/v1/clientes/auth/login",
            new LoginClienteRequest(telefone, ApiFactory.Senha));
        var token = await login.Content.ReadFromJsonAsync<TokenGerado>();
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token!.Token);
        return (http, telefone);
    }

    private static async Task<ClienteResponse> CadastrarNoBalcaoAsync(HttpClient dono, ClienteRequest request)
    {
        var response = await dono.PostAsJsonAsync(Balcao, request);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<ClienteResponse>())!;
    }

    [Fact]
    public async Task Telefone_repetido_retorna_409()
    {
        var (http, telefone) = await CriarContaAsync();

        var repetida = await http.PostAsJsonAsync("/api/v1/clientes/auth/registrar",
            new RegistrarContaRequest("Outra", telefone, ApiFactory.Senha));

        Assert.Equal(HttpStatusCode.Conflict, repetida.StatusCode);
    }

    [Fact]
    public async Task Vinculo_nao_assume_cadastro_do_balcao_nem_mostra_observacoes()
    {
        var (dono, empresa) = await factory.CriarEmpresaAsync();
        var (cliente, telefone) = await CriarContaAsync();
        var balcao = await CadastrarNoBalcaoAsync(dono, new ClienteRequest(
            "Ana", telefone, Observacoes: "nota interna", Alergias: "Acetona", ConsentimentoDadosSaude: true));
        var rota = $"{MinhaConta}/empresas/{empresa.Empresa.EmpresaId}";

        var vinculo = await cliente.PostAsJsonAsync(rota, new AlergiasRequest());
        var corpo = await vinculo.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, vinculo.StatusCode);
        Assert.DoesNotContain("Acetona", corpo);
        Assert.DoesNotContain("observacoes", corpo);
        var pagina = await dono.GetFromJsonAsync<Pagina<ClienteResumoResponse>>($"{Balcao}?telefone={telefone}");
        Assert.Equal(2, pagina!.Total);
        Assert.Contains(pagina.Itens, c => c.ClienteId == balcao.ClienteId && !c.VeioDoApp);
    }

    [Fact]
    public async Task Alergia_sem_consentimento_retorna_400()
    {
        var (dono, _) = await factory.CriarEmpresaAsync();

        var response = await dono.PostAsJsonAsync(Balcao,
            new ClienteRequest("Ana", NovoTelefone(), Alergias: "Acetona"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Um_salao_nao_acessa_cliente_de_outro()
    {
        var (primeiro, _) = await factory.CriarEmpresaAsync();
        var (segundo, _) = await factory.CriarEmpresaAsync();
        var cliente = await CadastrarNoBalcaoAsync(primeiro, new ClienteRequest("Ana", NovoTelefone()));
        var rota = $"{Balcao}/{cliente.ClienteId}";

        Assert.Equal(HttpStatusCode.NotFound, (await segundo.GetAsync(rota)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await segundo.DeleteAsync(rota)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await primeiro.GetAsync(rota)).StatusCode);
    }

    [Fact]
    public async Task Conta_so_ve_o_proprio_cadastro_e_volta_apos_exclusao()
    {
        var (dono, empresa) = await factory.CriarEmpresaAsync();
        var (primeira, _) = await CriarContaAsync();
        var (segunda, _) = await CriarContaAsync();
        var rota = $"{MinhaConta}/empresas/{empresa.Empresa.EmpresaId}";
        (await primeira.PostAsJsonAsync(rota, new AlergiasRequest())).EnsureSuccessStatusCode();

        Assert.Equal(HttpStatusCode.NotFound, (await segunda.GetAsync(rota)).StatusCode);

        var conta = await primeira.GetFromJsonAsync<ContaClienteResponse>(MinhaConta);
        Assert.Equal(HttpStatusCode.NoContent, (await dono.DeleteAsync($"{Balcao}/{conta!.ContaClienteId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await primeira.GetAsync(rota)).StatusCode);

        (await primeira.PostAsJsonAsync(rota, new AlergiasRequest())).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.OK, (await primeira.GetAsync(rota)).StatusCode);
    }

    [Fact]
    public async Task Token_de_cliente_nao_entra_no_CRM()
    {
        var (cliente, _) = await CriarContaAsync();
        var (dono, _) = await factory.CriarEmpresaAsync();

        Assert.Equal(HttpStatusCode.Forbidden, (await cliente.GetAsync(Balcao)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await cliente.GetAsync("/api/v1/empresas")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await dono.GetAsync(MinhaConta)).StatusCode);
    }
}
