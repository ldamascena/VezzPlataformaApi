using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Vezz.Api.Features.Agenda;
using Vezz.Api.Features.Clientes;
using Vezz.Api.Features.ContasCliente;
using Vezz.Api.Features.MinhaEmpresa;
using Vezz.Application.Abstractions;
using Vezz.Application.Agendamentos;
using Vezz.Application.Clientes;
using Vezz.Application.Common;
using Vezz.Application.Pedidos;
using Vezz.Application.Profissionais;
using Vezz.Application.Servicos;
using Vezz.Domain.Empresas;

namespace Vezz.Tests;

/// <summary>Idempotency-Key em POST /pedidos (app) e POST /agendamentos (CRM).</summary>
public class IdempotenciaApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string Crm = "/api/v1/minha-empresa";
    private const string Cabecalho = "Idempotency-Key";
    private static readonly DateTimeOffset Amanha = new(DateTime.UtcNow.Date.AddDays(1).AddHours(14), TimeSpan.Zero);

    private record Cenario(HttpClient Dono, HttpClient App, string AppRota, string ServicoId, string ProfissionalId);

    private async Task<Cenario> PrepararAsync()
    {
        var (dono, empresa) = await factory.CriarEmpresaAsync();
        (await dono.PutAsJsonAsync($"{Crm}/configuracoes", new AtualizarConfiguracaoRequest(false, true)))
            .EnsureSuccessStatusCode();
        var servico = await dono.PostAsJsonAsync($"{Crm}/servicos",
            new ServicoRequest("Corte", Segmento.Barbearia, 40m, 30), ApiFactory.Json);
        servico.EnsureSuccessStatusCode();
        var servicoId = (await servico.Content.ReadFromJsonAsync<ServicoResponse>(ApiFactory.Json))!.ServicoId;
        var profissionais = await dono.GetFromJsonAsync<List<ProfissionalResponse>>($"{Crm}/profissionais");

        var app = factory.CreateClient();
        var telefone = "119" + Random.Shared.Next(10_000_000, 99_999_999);
        (await app.PostAsJsonAsync("/api/v1/clientes/auth/registrar",
            new RegistrarContaRequest("Ana App", telefone, ApiFactory.Senha))).EnsureSuccessStatusCode();
        var login = await app.PostAsJsonAsync("/api/v1/clientes/auth/login",
            new LoginClienteRequest(telefone, ApiFactory.Senha));
        var token = await login.Content.ReadFromJsonAsync<TokenGerado>();
        app.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token!.Token);
        var rota = $"/api/v1/minha-conta/empresas/{empresa.Empresa.EmpresaId}";
        (await app.PostAsJsonAsync(rota, new AlergiasRequest())).EnsureSuccessStatusCode();

        return new(dono, app, rota, servicoId, profissionais!.Single().ProfissionalId);
    }

    private static Task<HttpResponseMessage> PostAsync(HttpClient http, string url, object corpo, string? chave)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, url) { Content = JsonContent.Create(corpo, options: ApiFactory.Json) };
        if (chave is not null)
            request.Headers.Add(Cabecalho, chave);
        return http.SendAsync(request);
    }

    private static string Chave() => Guid.NewGuid().ToString("N");

    [Fact]
    public async Task Pedido_repetido_com_a_mesma_chave_devolve_a_primeira_resposta_sem_criar_outro()
    {
        var c = await PrepararAsync();
        var chave = Chave();
        var corpo = new SolicitarPedidoRequest(c.ServicoId, Amanha);

        var primeira = await PostAsync(c.App, $"{c.AppRota}/pedidos", corpo, chave);
        var segunda = await PostAsync(c.App, $"{c.AppRota}/pedidos", corpo, chave);

        Assert.Equal(HttpStatusCode.Created, primeira.StatusCode);
        Assert.Equal(HttpStatusCode.Created, segunda.StatusCode);
        Assert.False(primeira.Headers.Contains("Idempotency-Replayed"));
        Assert.True(segunda.Headers.Contains("Idempotency-Replayed"));
        var a = await primeira.Content.ReadFromJsonAsync<PedidoResponse>(ApiFactory.Json);
        var b = await segunda.Content.ReadFromJsonAsync<PedidoResponse>(ApiFactory.Json);
        Assert.Equal(a!.PedidoId, b!.PedidoId);

        var lista = await c.Dono.GetFromJsonAsync<Pagina<PedidoResponse>>($"{Crm}/pedidos", ApiFactory.Json);
        Assert.Equal(1, lista!.Total);
    }

    [Fact]
    public async Task Mesma_chave_com_outro_corpo_responde_422()
    {
        var c = await PrepararAsync();
        var chave = Chave();

        (await PostAsync(c.App, $"{c.AppRota}/pedidos", new SolicitarPedidoRequest(c.ServicoId, Amanha), chave))
            .EnsureSuccessStatusCode();
        var outra = await PostAsync(c.App, $"{c.AppRota}/pedidos",
            new SolicitarPedidoRequest(c.ServicoId, Amanha.AddHours(2)), chave);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, outra.StatusCode);
    }

    [Fact]
    public async Task Sem_a_chave_o_comportamento_continua_o_mesmo()
    {
        var c = await PrepararAsync();
        var corpo = new SolicitarPedidoRequest(c.ServicoId, Amanha);

        var primeira = await PostAsync(c.App, $"{c.AppRota}/pedidos", corpo, null);
        var segunda = await PostAsync(c.App, $"{c.AppRota}/pedidos", corpo, null);

        Assert.Equal(HttpStatusCode.Created, primeira.StatusCode);
        Assert.Equal(HttpStatusCode.Created, segunda.StatusCode);
        var lista = await c.Dono.GetFromJsonAsync<Pagina<PedidoResponse>>($"{Crm}/pedidos", ApiFactory.Json);
        Assert.Equal(2, lista!.Total);
    }

    [Theory]
    [InlineData("com espaço")]
    [InlineData("acentuação-é")]
    [InlineData("a-chave-grande-demais-a-chave-grande-demais-a-chave-grande-demais-0123456789")]
    public async Task Chave_com_formato_invalido_responde_400(string chave)
    {
        var c = await PrepararAsync();

        var response = await PostAsync(c.App, $"{c.AppRota}/pedidos", new SolicitarPedidoRequest(c.ServicoId, Amanha), chave);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Resposta_de_erro_nao_e_guardada_e_a_chave_pode_ser_usada_de_novo()
    {
        var c = await PrepararAsync();
        var chave = Chave();
        var servicoInexistente = Guid.CreateVersion7().ToString();

        var falha = await PostAsync(c.App, $"{c.AppRota}/pedidos", new SolicitarPedidoRequest(servicoInexistente, Amanha), chave);
        Assert.False(falha.IsSuccessStatusCode);

        // Mesma chave e mesmo corpo: tenta de novo (o erro não ficou gravado).
        var denovo = await PostAsync(c.App, $"{c.AppRota}/pedidos", new SolicitarPedidoRequest(servicoInexistente, Amanha), chave);
        Assert.Equal(falha.StatusCode, denovo.StatusCode);
        Assert.False(denovo.Headers.Contains("Idempotency-Replayed"));

        // E com um corpo correto a chave também volta a valer.
        var ok = await PostAsync(c.App, $"{c.AppRota}/pedidos", new SolicitarPedidoRequest(c.ServicoId, Amanha), chave);
        Assert.Equal(HttpStatusCode.Created, ok.StatusCode);
    }

    [Fact]
    public async Task Agendamento_repetido_com_a_mesma_chave_devolve_o_mesmo_e_nao_duplica()
    {
        var c = await PrepararAsync();
        var cliente = await c.Dono.PostAsJsonAsync($"{Crm}/clientes",
            new ClienteRequest("Bia Balcao", "119" + Random.Shared.Next(10_000_000, 99_999_999)));
        var clienteId = (await cliente.Content.ReadFromJsonAsync<ClienteResponse>(ApiFactory.Json))!.ClienteId;
        var chave = Chave();
        var corpo = new CriarAgendamentoRequest(clienteId, c.ProfissionalId, c.ServicoId, Amanha);

        var primeira = await PostAsync(c.Dono, $"{Crm}/agendamentos", corpo, chave);
        var segunda = await PostAsync(c.Dono, $"{Crm}/agendamentos", corpo, chave);

        Assert.Equal(HttpStatusCode.Created, primeira.StatusCode);
        Assert.Equal(HttpStatusCode.Created, segunda.StatusCode);
        var a = await primeira.Content.ReadFromJsonAsync<AgendamentoResponse>(ApiFactory.Json);
        var b = await segunda.Content.ReadFromJsonAsync<AgendamentoResponse>(ApiFactory.Json);
        Assert.Equal(a!.AgendamentoId, b!.AgendamentoId);
        var lista = await c.Dono.GetFromJsonAsync<Pagina<AgendamentoResponse>>($"{Crm}/agendamentos", ApiFactory.Json);
        Assert.Equal(1, lista!.Total);
    }

    [Fact]
    public async Task A_mesma_chave_em_outra_empresa_nao_se_mistura()
    {
        var um = await PrepararAsync();
        var dois = await PrepararAsync();
        var chave = Chave();

        var a = await PostAsync(um.App, $"{um.AppRota}/pedidos", new SolicitarPedidoRequest(um.ServicoId, Amanha), chave);
        var b = await PostAsync(dois.App, $"{dois.AppRota}/pedidos", new SolicitarPedidoRequest(dois.ServicoId, Amanha), chave);

        Assert.Equal(HttpStatusCode.Created, a.StatusCode);
        Assert.Equal(HttpStatusCode.Created, b.StatusCode);
        Assert.False(b.Headers.Contains("Idempotency-Replayed"));
    }
}
