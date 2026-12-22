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

/// <summary>Pedidos e agendamentos do CRM trazem o nome do cliente, para o app não buscar um por vez.</summary>
public class ClienteNomeApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string Crm = "/api/v1/minha-empresa";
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

    private static async Task<string> CadastrarNoBalcaoAsync(Cenario c, string nome)
    {
        var response = await c.Dono.PostAsJsonAsync($"{Crm}/clientes",
            new ClienteRequest(nome, "119" + Random.Shared.Next(10_000_000, 99_999_999)));
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<ClienteResponse>(ApiFactory.Json))!.ClienteId;
    }

    private static async Task<AgendamentoResponse> AgendarAsync(Cenario c, string clienteId, DateTimeOffset inicio)
    {
        var response = await c.Dono.PostAsJsonAsync($"{Crm}/agendamentos",
            new CriarAgendamentoRequest(clienteId, c.ProfissionalId, c.ServicoId, inicio), ApiFactory.Json);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<AgendamentoResponse>(ApiFactory.Json))!;
    }

    [Fact]
    public async Task Listas_e_consultas_do_crm_trazem_o_nome_do_cliente()
    {
        var c = await PrepararAsync();
        var bia = await CadastrarNoBalcaoAsync(c, "Bia Balcao");
        var caio = await CadastrarNoBalcaoAsync(c, "Caio Balcao");
        var criado = await AgendarAsync(c, bia, Amanha);
        await AgendarAsync(c, caio, Amanha.AddHours(1));
        await AgendarAsync(c, bia, Amanha.AddHours(2));
        var pedido = (await (await c.App.PostAsJsonAsync($"{c.AppRota}/pedidos",
            new SolicitarPedidoRequest(c.ServicoId, Amanha.AddHours(4)))).Content
            .ReadFromJsonAsync<PedidoResponse>(ApiFactory.Json))!;

        var agenda = await c.Dono.GetFromJsonAsync<Pagina<AgendamentoResponse>>($"{Crm}/agendamentos", ApiFactory.Json);
        var pedidos = await c.Dono.GetFromJsonAsync<Pagina<PedidoResponse>>($"{Crm}/pedidos", ApiFactory.Json);
        var umAgendamento = await c.Dono.GetFromJsonAsync<AgendamentoResponse>(
            $"{Crm}/agendamentos/{criado.AgendamentoId}", ApiFactory.Json);
        var umPedido = await c.Dono.GetFromJsonAsync<PedidoResponse>($"{Crm}/pedidos/{pedido.PedidoId}", ApiFactory.Json);

        Assert.Equal("Bia Balcao", criado.ClienteNome);
        Assert.Equal(["Bia Balcao", "Caio Balcao", "Bia Balcao"], agenda!.Itens.Select(a => a.ClienteNome));
        Assert.Equal("Ana App", pedidos!.Itens.Single().ClienteNome);
        Assert.Equal("Bia Balcao", umAgendamento!.ClienteNome);
        Assert.Equal("Ana App", umPedido!.ClienteNome);
    }

    [Fact]
    public async Task Aceitar_um_pedido_devolve_o_agendamento_com_o_nome()
    {
        var c = await PrepararAsync();
        var pedido = (await (await c.App.PostAsJsonAsync($"{c.AppRota}/pedidos",
            new SolicitarPedidoRequest(c.ServicoId, Amanha))).Content.ReadFromJsonAsync<PedidoResponse>(ApiFactory.Json))!;

        var aceite = await c.Dono.PostAsJsonAsync($"{Crm}/pedidos/{pedido.PedidoId}/aceitar",
            new AceitarPedidoRequest(c.ProfissionalId));

        Assert.Equal(HttpStatusCode.OK, aceite.StatusCode);
        Assert.Equal("Ana App", (await aceite.Content.ReadFromJsonAsync<AgendamentoResponse>(ApiFactory.Json))!.ClienteNome);
    }

    [Fact]
    public async Task Listas_do_app_do_cliente_nao_trazem_o_nome()
    {
        var c = await PrepararAsync();
        var pedido = (await (await c.App.PostAsJsonAsync($"{c.AppRota}/pedidos",
            new SolicitarPedidoRequest(c.ServicoId, Amanha))).Content.ReadFromJsonAsync<PedidoResponse>(ApiFactory.Json))!;
        (await c.Dono.PostAsJsonAsync($"{Crm}/pedidos/{pedido.PedidoId}/aceitar",
            new AceitarPedidoRequest(c.ProfissionalId))).EnsureSuccessStatusCode();

        var pedidos = await c.App.GetFromJsonAsync<Pagina<PedidoResponse>>($"{c.AppRota}/pedidos", ApiFactory.Json);
        var agenda = await c.App.GetFromJsonAsync<Pagina<AgendamentoResponse>>($"{c.AppRota}/agendamentos", ApiFactory.Json);

        Assert.All(pedidos!.Itens, p => Assert.Null(p.ClienteNome));
        Assert.All(agenda!.Itens, a => Assert.Null(a.ClienteNome));
        Assert.NotEmpty(agenda.Itens);
    }

    [Fact]
    public async Task Cliente_excluido_volta_sem_nome_e_outra_empresa_nao_ve_nomes()
    {
        var c = await PrepararAsync();
        var bia = await CadastrarNoBalcaoAsync(c, "Bia Balcao");
        var agendamento = await AgendarAsync(c, bia, Amanha);
        await c.Dono.PostAsync($"{Crm}/agendamentos/{agendamento.AgendamentoId}/cancelar", null);
        (await c.Dono.DeleteAsync($"{Crm}/clientes/{bia}")).EnsureSuccessStatusCode();
        var (outroDono, _) = await factory.CriarEmpresaAsync();

        var cancelados = await c.Dono.GetFromJsonAsync<Pagina<AgendamentoResponse>>(
            $"{Crm}/agendamentos?status=Cancelado", ApiFactory.Json);
        var outraEmpresa = await outroDono.GetFromJsonAsync<Pagina<AgendamentoResponse>>($"{Crm}/agendamentos", ApiFactory.Json);

        Assert.Null(cancelados!.Itens.Single().ClienteNome);
        Assert.Empty(outraEmpresa!.Itens);
    }
}
