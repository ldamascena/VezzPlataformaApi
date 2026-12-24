using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Vezz.Api.Features.Agenda;
using Vezz.Api.Features.Clientes;
using Vezz.Api.Features.ContasCliente;
using Vezz.Application.Abstractions;
using Vezz.Application.Agendamentos;
using Vezz.Application.Clientes;
using Vezz.Application.Common;
using Vezz.Application.Profissionais;
using Vezz.Application.Servicos;
using Vezz.Domain.Agenda;
using Vezz.Domain.Empresas;

namespace Vezz.Tests;

public class AcoesDoClienteApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string Crm = "/api/v1/minha-empresa";
    private static readonly DateTimeOffset Amanha = new(DateTime.UtcNow.Date.AddDays(1).AddHours(14), TimeSpan.Zero);

    private record Cenario(HttpClient Dono, HttpClient Cliente, string App, string AgendamentoId, string ServicoId, string DonoId);

    private async Task<HttpClient> NovoClienteAsync(string nome, string app)
    {
        var cliente = factory.CreateClient();
        var telefone = "119" + Random.Shared.Next(10_000_000, 99_999_999);
        (await cliente.PostAsJsonAsync("/api/v1/clientes/auth/registrar",
            new RegistrarContaRequest(nome, telefone, ApiFactory.Senha))).EnsureSuccessStatusCode();
        var login = await cliente.PostAsJsonAsync("/api/v1/clientes/auth/login",
            new LoginClienteRequest(telefone, ApiFactory.Senha));
        var token = await login.Content.ReadFromJsonAsync<TokenGerado>();
        cliente.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token!.Token);
        (await cliente.PostAsJsonAsync(app, new AlergiasRequest())).EnsureSuccessStatusCode();
        return cliente;
    }

    /// <summary>Um cliente do app com um agendamento marcado amanhã.</summary>
    private async Task<Cenario> PrepararAsync()
    {
        var (dono, empresa) = await factory.CriarEmpresaAsync();
        var criacao = await dono.PostAsJsonAsync($"{Crm}/servicos",
            new ServicoRequest("Corte", Segmento.Barbearia, 40m, 30), ApiFactory.Json);
        var servico = (await criacao.Content.ReadFromJsonAsync<ServicoResponse>(ApiFactory.Json))!;
        var donoId = (await dono.GetFromJsonAsync<List<ProfissionalResponse>>($"{Crm}/profissionais"))!.Single().ProfissionalId;

        var app = $"/api/v1/minha-conta/empresas/{empresa.Empresa.EmpresaId}";
        var cliente = await NovoClienteAsync("Ana", app);

        var clientes = await dono.GetFromJsonAsync<Pagina<ClienteResumoResponse>>($"{Crm}/clientes", ApiFactory.Json);
        var clienteId = clientes!.Itens.Single(c => c.Nome == "Ana").ClienteId;
        var marcado = await dono.PostAsJsonAsync($"{Crm}/agendamentos",
            new CriarAgendamentoRequest(clienteId, donoId, servico.ServicoId, Amanha));
        Assert.Equal(HttpStatusCode.Created, marcado.StatusCode);
        var agendamento = (await marcado.Content.ReadFromJsonAsync<AgendamentoResponse>(ApiFactory.Json))!;

        return new(dono, cliente, app, agendamento.AgendamentoId, servico.ServicoId, donoId);
    }

    [Fact]
    public async Task Salao_traz_contato_e_endereco_para_o_cliente()
    {
        var c = await PrepararAsync();

        var salao = await c.Cliente.GetFromJsonAsync<SalaoDoClienteResponse>($"{c.App}/salao", ApiFactory.Json);

        Assert.False(string.IsNullOrWhiteSpace(salao!.NomeFantasia));
        Assert.False(string.IsNullOrWhiteSpace(salao.Telefone));
        Assert.NotNull(salao.Endereco);
    }

    [Fact]
    public async Task Salao_exige_login_de_cliente()
    {
        var c = await PrepararAsync();

        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateClient().GetAsync($"{c.App}/salao")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await c.Dono.GetAsync($"{c.App}/salao")).StatusCode);
    }

    [Fact]
    public async Task Cliente_avisa_atraso_e_o_salao_enxerga()
    {
        var c = await PrepararAsync();

        var response = await c.Cliente.PostAsJsonAsync(
            $"{c.App}/agendamentos/{c.AgendamentoId}/atraso", new AvisarAtrasoRequest(10));

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var agenda = await c.Dono.GetFromJsonAsync<Pagina<AgendamentoResponse>>($"{Crm}/agendamentos", ApiFactory.Json);
        Assert.Equal(10, agenda!.Itens.Single(a => a.AgendamentoId == c.AgendamentoId).AtrasoMinutos);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(7)]
    [InlineData(65)]
    public async Task Atraso_invalido_responde_400(int minutos)
    {
        var c = await PrepararAsync();

        var response = await c.Cliente.PostAsJsonAsync(
            $"{c.App}/agendamentos/{c.AgendamentoId}/atraso", new AvisarAtrasoRequest(minutos));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Cliente_cancela_o_proprio_agendamento_e_o_horario_fica_livre()
    {
        var c = await PrepararAsync();

        var response = await c.Cliente.PostAsync($"{c.App}/agendamentos/{c.AgendamentoId}/cancelar", null);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var outro = await c.Dono.PostAsJsonAsync($"{Crm}/agendamentos",
            new CriarAgendamentoRequest(
                (await c.Dono.GetFromJsonAsync<Pagina<ClienteResumoResponse>>($"{Crm}/clientes", ApiFactory.Json))!.Itens[0].ClienteId,
                c.DonoId, c.ServicoId, Amanha));
        Assert.Equal(HttpStatusCode.Created, outro.StatusCode);
    }

    [Fact]
    public async Task Cancelar_duas_vezes_responde_409_e_atraso_depois_de_cancelado_tambem()
    {
        var c = await PrepararAsync();
        (await c.Cliente.PostAsync($"{c.App}/agendamentos/{c.AgendamentoId}/cancelar", null)).EnsureSuccessStatusCode();

        Assert.Equal(HttpStatusCode.Conflict,
            (await c.Cliente.PostAsync($"{c.App}/agendamentos/{c.AgendamentoId}/cancelar", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict,
            (await c.Cliente.PostAsJsonAsync($"{c.App}/agendamentos/{c.AgendamentoId}/atraso", new AvisarAtrasoRequest(10))).StatusCode);
    }

    [Fact]
    public async Task Outro_cliente_nao_alcanca_o_agendamento_e_recebe_404()
    {
        var c = await PrepararAsync();
        var intruso = await NovoClienteAsync("Caio", c.App);

        Assert.Equal(HttpStatusCode.NotFound,
            (await intruso.PostAsync($"{c.App}/agendamentos/{c.AgendamentoId}/cancelar", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await intruso.PostAsJsonAsync($"{c.App}/agendamentos/{c.AgendamentoId}/atraso", new AvisarAtrasoRequest(10))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await c.Cliente.PostAsync($"{c.App}/agendamentos/{Guid.NewGuid()}/cancelar", null)).StatusCode);
    }

    [Fact]
    public async Task Acoes_exigem_login_de_cliente()
    {
        var c = await PrepararAsync();

        Assert.Equal(HttpStatusCode.Unauthorized,
            (await factory.CreateClient().PostAsync($"{c.App}/agendamentos/{c.AgendamentoId}/cancelar", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await c.Dono.PostAsync($"{c.App}/agendamentos/{c.AgendamentoId}/cancelar", null)).StatusCode);
    }

    [Fact]
    public void Dominio_aceita_atraso_de_5_a_60_e_so_enquanto_marcado()
    {
        var inicio = DateTime.UtcNow.Date.AddDays(1).AddHours(14);
        var agendamento = Agendamento.Criar(Guid.NewGuid().ToString(), Guid.NewGuid().ToString(),
            Guid.NewGuid().ToString(), "Corte", 40m, 30, inicio).Valor!;

        Assert.False(agendamento.RegistrarAtraso(3).Sucesso);
        Assert.False(agendamento.RegistrarAtraso(65).Sucesso);
        Assert.True(agendamento.RegistrarAtraso(15).Sucesso);
        Assert.Equal(15, agendamento.AtrasoMinutos);

        agendamento.Cancelar();
        Assert.False(agendamento.RegistrarAtraso(10).Sucesso);
    }
}
