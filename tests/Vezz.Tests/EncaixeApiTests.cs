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
using Vezz.Application.Encaixes;
using Vezz.Application.Pedidos;
using Vezz.Application.Profissionais;
using Vezz.Application.Servicos;
using Vezz.Domain.Agenda;
using Vezz.Domain.Empresas;

namespace Vezz.Tests;

public class EncaixeApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string Crm = "/api/v1/minha-empresa";
    private static readonly DateTimeOffset Amanha = new(DateTime.UtcNow.Date.AddDays(1).AddHours(14), TimeSpan.Zero);

    private record Cenario(
        HttpClient Dono, HttpClient Cliente, string App, string ServicoId, string DonoId, string BalcaoClienteId);

    private async Task<Cenario> PrepararAsync(bool permiteEncaixe = true)
    {
        var (dono, empresa) = await factory.CriarEmpresaAsync();
        (await dono.PutAsJsonAsync($"{Crm}/configuracoes",
            new AtualizarConfiguracaoRequest(false, true, Agendamento: new AgendamentoRequest(PermiteEncaixe: permiteEncaixe))))
            .EnsureSuccessStatusCode();
        var criacao = await dono.PostAsJsonAsync($"{Crm}/servicos",
            new ServicoRequest("Corte", Segmento.Barbearia, 40m, 30), ApiFactory.Json);
        var servico = (await criacao.Content.ReadFromJsonAsync<ServicoResponse>(ApiFactory.Json))!;
        var donoId = (await dono.GetFromJsonAsync<List<ProfissionalResponse>>($"{Crm}/profissionais"))!.Single().ProfissionalId;

        var cliente = factory.CreateClient();
        var telefone = "119" + Random.Shared.Next(10_000_000, 99_999_999);
        (await cliente.PostAsJsonAsync("/api/v1/clientes/auth/registrar",
            new RegistrarContaRequest("Ana", telefone, ApiFactory.Senha))).EnsureSuccessStatusCode();
        var login = await cliente.PostAsJsonAsync("/api/v1/clientes/auth/login",
            new LoginClienteRequest(telefone, ApiFactory.Senha));
        var token = await login.Content.ReadFromJsonAsync<TokenGerado>();
        cliente.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token!.Token);
        var app = $"/api/v1/minha-conta/empresas/{empresa.Empresa.EmpresaId}";
        (await cliente.PostAsJsonAsync(app, new AlergiasRequest())).EnsureSuccessStatusCode();

        var balcao = await dono.PostAsJsonAsync($"{Crm}/clientes",
            new ClienteRequest("Bia", "119" + Random.Shared.Next(10_000_000, 99_999_999)));
        var balcaoId = (await balcao.Content.ReadFromJsonAsync<ClienteResponse>())!.ClienteId;

        return new(dono, cliente, app, servico.ServicoId, donoId, balcaoId);
    }

    /// <summary>O salão marca um agendamento direto, que deixa o horário ocupado.</summary>
    private static async Task<AgendamentoResponse> OcuparAsync(Cenario c, DateTimeOffset inicio)
    {
        var response = await c.Dono.PostAsJsonAsync($"{Crm}/agendamentos",
            new CriarAgendamentoRequest(c.BalcaoClienteId, c.DonoId, c.ServicoId, inicio));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<AgendamentoResponse>(ApiFactory.Json))!;
    }

    private static Task<HttpResponseMessage> EntrarNaListaAsync(Cenario c, DateTimeOffset inicio) =>
        c.Cliente.PostAsJsonAsync($"{c.App}/encaixes", new SolicitarEncaixeRequest(c.ServicoId, c.DonoId, inicio));

    private static async Task<EncaixeResponse> EntrarNaListaComSucessoAsync(Cenario c, DateTimeOffset inicio)
    {
        var response = await EntrarNaListaAsync(c, inicio);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<EncaixeResponse>(ApiFactory.Json))!;
    }

    private static async Task<EncaixeResponse> ListadoAsync(Cenario c, string encaixeId)
    {
        var pagina = await c.Dono.GetFromJsonAsync<Pagina<EncaixeResponse>>($"{Crm}/encaixes", ApiFactory.Json);
        return pagina!.Itens.Single(e => e.EncaixeId == encaixeId);
    }

    [Fact]
    public async Task Pedido_em_horario_ocupado_avisa_do_encaixe_quando_a_empresa_aceita()
    {
        var c = await PrepararAsync();
        await OcuparAsync(c, Amanha);

        var response = await c.Cliente.PostAsJsonAsync($"{c.App}/pedidos",
            new SolicitarPedidoRequest(c.ServicoId, Amanha.AddMinutes(15), c.DonoId));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var problema = await response.Content.ReadAsStringAsync();
        Assert.Contains("\"encaixeDisponivel\":true", problema);
        Assert.Contains("ocupadoInicio", problema);
    }

    [Fact]
    public async Task Pedido_em_horario_ocupado_segue_normal_quando_a_empresa_nao_aceita_encaixe()
    {
        var c = await PrepararAsync(permiteEncaixe: false);
        await OcuparAsync(c, Amanha);

        var response = await c.Cliente.PostAsJsonAsync($"{c.App}/pedidos",
            new SolicitarPedidoRequest(c.ServicoId, Amanha.AddMinutes(15), c.DonoId));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task Encaixe_com_a_empresa_sem_encaixe_retorna_403()
    {
        var c = await PrepararAsync(permiteEncaixe: false);
        await OcuparAsync(c, Amanha);

        Assert.Equal(HttpStatusCode.Forbidden, (await EntrarNaListaAsync(c, Amanha)).StatusCode);
    }

    [Fact]
    public async Task Encaixe_em_horario_livre_retorna_409()
    {
        var c = await PrepararAsync();

        Assert.Equal(HttpStatusCode.Conflict, (await EntrarNaListaAsync(c, Amanha)).StatusCode);
    }

    [Fact]
    public async Task Encaixe_sem_profissional_retorna_400()
    {
        var c = await PrepararAsync();

        var response = await c.Cliente.PostAsJsonAsync($"{c.App}/encaixes",
            new SolicitarEncaixeRequest(c.ServicoId, "", Amanha));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Encaixe_sem_login_retorna_401_e_o_salao_nao_usa_a_rota_do_cliente()
    {
        var c = await PrepararAsync();
        var anonimo = factory.CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await anonimo.PostAsJsonAsync($"{c.App}/encaixes",
            new SolicitarEncaixeRequest(c.ServicoId, c.DonoId, Amanha))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await c.Dono.PostAsJsonAsync($"{c.App}/encaixes",
            new SolicitarEncaixeRequest(c.ServicoId, c.DonoId, Amanha))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await c.Cliente.GetAsync($"{Crm}/encaixes")).StatusCode);
    }

    [Fact]
    public async Task Fluxo_completo_da_lista_de_espera_ate_virar_agendamento()
    {
        var c = await PrepararAsync();
        var ocupante = await OcuparAsync(c, Amanha);
        var encaixe = await EntrarNaListaComSucessoAsync(c, Amanha);
        Assert.Equal(StatusEncaixe.Aguardando, encaixe.Status);

        // Enquanto o horário está ocupado, o salão vê que ainda não cabe e não consegue promover.
        Assert.False((await ListadoAsync(c, encaixe.EncaixeId)).CabeAgora);
        Assert.Equal(HttpStatusCode.Conflict,
            (await c.Dono.PostAsync($"{Crm}/encaixes/{encaixe.EncaixeId}/promover", null)).StatusCode);

        (await c.Dono.PostAsync($"{Crm}/agendamentos/{ocupante.AgendamentoId}/cancelar", null)).EnsureSuccessStatusCode();
        Assert.True((await ListadoAsync(c, encaixe.EncaixeId)).CabeAgora);

        var promocao = await c.Dono.PostAsync($"{Crm}/encaixes/{encaixe.EncaixeId}/promover", null);
        Assert.Equal(HttpStatusCode.OK, promocao.StatusCode);
        var agendamento = (await promocao.Content.ReadFromJsonAsync<AgendamentoResponse>(ApiFactory.Json))!;
        Assert.Equal(c.DonoId, agendamento.ProfissionalId);
        Assert.Equal(Amanha.UtcDateTime, agendamento.Inicio);

        var depois = await ListadoAsync(c, encaixe.EncaixeId);
        Assert.Equal(StatusEncaixe.Atendido, depois.Status);
        Assert.Equal(agendamento.AgendamentoId, depois.AgendamentoId);
        Assert.Null(depois.CabeAgora);
        Assert.Equal(HttpStatusCode.Conflict,
            (await c.Dono.PostAsync($"{Crm}/encaixes/{encaixe.EncaixeId}/promover", null)).StatusCode);
    }

    [Fact]
    public async Task Cliente_lista_e_cancela_o_proprio_encaixe()
    {
        var c = await PrepararAsync();
        await OcuparAsync(c, Amanha);
        var encaixe = await EntrarNaListaComSucessoAsync(c, Amanha);

        var minhaLista = await c.Cliente.GetFromJsonAsync<Pagina<EncaixeResponse>>($"{c.App}/encaixes", ApiFactory.Json);
        Assert.Equal(encaixe.EncaixeId, minhaLista!.Itens.Single().EncaixeId);

        Assert.Equal(HttpStatusCode.NoContent,
            (await c.Cliente.PostAsync($"{c.App}/encaixes/{encaixe.EncaixeId}/cancelar", null)).StatusCode);
        Assert.Equal(StatusEncaixe.Cancelado, (await ListadoAsync(c, encaixe.EncaixeId)).Status);
        Assert.Equal(HttpStatusCode.Conflict,
            (await c.Cliente.PostAsync($"{c.App}/encaixes/{encaixe.EncaixeId}/cancelar", null)).StatusCode);
    }

    [Fact]
    public async Task Cliente_nao_alcanca_o_encaixe_de_outro_cliente()
    {
        var c = await PrepararAsync();
        await OcuparAsync(c, Amanha);
        var encaixe = await EntrarNaListaComSucessoAsync(c, Amanha);

        var outro = factory.CreateClient();
        var telefone = "119" + Random.Shared.Next(10_000_000, 99_999_999);
        (await outro.PostAsJsonAsync("/api/v1/clientes/auth/registrar",
            new RegistrarContaRequest("Caio", telefone, ApiFactory.Senha))).EnsureSuccessStatusCode();
        var login = await outro.PostAsJsonAsync("/api/v1/clientes/auth/login",
            new LoginClienteRequest(telefone, ApiFactory.Senha));
        outro.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", (await login.Content.ReadFromJsonAsync<TokenGerado>())!.Token);
        (await outro.PostAsJsonAsync(c.App, new AlergiasRequest())).EnsureSuccessStatusCode();

        Assert.Equal(HttpStatusCode.NotFound,
            (await outro.PostAsync($"{c.App}/encaixes/{encaixe.EncaixeId}/cancelar", null)).StatusCode);
    }

    [Fact]
    public async Task Outro_salao_nao_alcanca_o_encaixe()
    {
        var c = await PrepararAsync();
        await OcuparAsync(c, Amanha);
        var encaixe = await EntrarNaListaComSucessoAsync(c, Amanha);
        var (outroDono, _) = await factory.CriarEmpresaAsync();

        Assert.Equal(HttpStatusCode.NotFound,
            (await outroDono.PostAsync($"{Crm}/encaixes/{encaixe.EncaixeId}/promover", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await outroDono.PostAsync($"{Crm}/encaixes/{encaixe.EncaixeId}/cancelar", null)).StatusCode);
        Assert.Empty((await outroDono.GetFromJsonAsync<Pagina<EncaixeResponse>>($"{Crm}/encaixes", ApiFactory.Json))!.Itens);
    }

    [Fact]
    public async Task Profissional_so_alcanca_encaixes_da_propria_agenda()
    {
        var c = await PrepararAsync();
        await OcuparAsync(c, Amanha);
        var encaixe = await EntrarNaListaComSucessoAsync(c, Amanha);

        var email = $"{Guid.NewGuid():N}@teste.local";
        (await c.Dono.PostAsJsonAsync($"{Crm}/profissionais", new CadastrarProfissionalRequest("Joao", email, ApiFactory.Senha)))
            .EnsureSuccessStatusCode();
        var joao = await factory.EntrarAsync(email);

        Assert.Empty((await joao.GetFromJsonAsync<Pagina<EncaixeResponse>>($"{Crm}/encaixes", ApiFactory.Json))!.Itens);
        Assert.Equal(HttpStatusCode.NotFound,
            (await joao.PostAsync($"{Crm}/encaixes/{encaixe.EncaixeId}/promover", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await joao.PostAsync($"{Crm}/encaixes/{encaixe.EncaixeId}/cancelar", null)).StatusCode);
    }

    [Fact]
    public async Task Cliente_tem_limite_de_encaixes_aguardando()
    {
        var c = await PrepararAsync();
        for (var i = 0; i < Encaixe.MaximoAguardandoPorCliente; i++)
        {
            var horario = Amanha.AddHours(i * 2);
            await OcuparAsync(c, horario);
            await EntrarNaListaComSucessoAsync(c, horario);
        }
        var extra = Amanha.AddHours(Encaixe.MaximoAguardandoPorCliente * 2);
        await OcuparAsync(c, extra);

        Assert.Equal(HttpStatusCode.Conflict, (await EntrarNaListaAsync(c, extra)).StatusCode);
    }

    private static Task<HttpResponseMessage> EncaixeDoSalaoAsync(
        Cenario c, DateTimeOffset inicio, HttpClient? quem = null, string? profissionalId = null, string? clienteId = null) =>
        (quem ?? c.Dono).PostAsJsonAsync($"{Crm}/encaixes",
            new CriarEncaixeSalaoRequest(clienteId ?? c.BalcaoClienteId, profissionalId ?? c.DonoId, c.ServicoId, inicio),
            ApiFactory.Json);

    [Fact]
    public async Task Avulso_em_horario_ocupado_avisa_do_encaixe_conforme_a_configuracao()
    {
        var ligado = await PrepararAsync();
        await OcuparAsync(ligado, Amanha);
        var desligado = await PrepararAsync(permiteEncaixe: false);
        await OcuparAsync(desligado, Amanha);

        var comEncaixe = await ligado.Dono.PostAsJsonAsync($"{Crm}/agendamentos",
            new CriarAgendamentoRequest(ligado.BalcaoClienteId, ligado.DonoId, ligado.ServicoId, Amanha.AddMinutes(10)));
        var semEncaixe = await desligado.Dono.PostAsJsonAsync($"{Crm}/agendamentos",
            new CriarAgendamentoRequest(desligado.BalcaoClienteId, desligado.DonoId, desligado.ServicoId, Amanha.AddMinutes(10)));

        Assert.Equal(HttpStatusCode.Conflict, comEncaixe.StatusCode);
        var avisoLigado = await comEncaixe.Content.ReadAsStringAsync();
        Assert.Contains("\"encaixeDisponivel\":true", avisoLigado);
        Assert.Contains("\"encaixeEmEspera\":false", avisoLigado);
        Assert.Equal(HttpStatusCode.Conflict, semEncaixe.StatusCode);
        Assert.Contains("\"encaixeDisponivel\":false", await semEncaixe.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Salao_cria_encaixe_e_o_horario_passa_a_nao_ter_vaga()
    {
        var c = await PrepararAsync();
        await OcuparAsync(c, Amanha);

        var criado = await EncaixeDoSalaoAsync(c, Amanha);
        Assert.Equal(HttpStatusCode.Created, criado.StatusCode);
        var encaixe = (await criado.Content.ReadFromJsonAsync<EncaixeResponse>(ApiFactory.Json))!;
        Assert.Equal(c.BalcaoClienteId, encaixe.ClienteId);
        Assert.Equal("Bia", encaixe.ClienteNome);

        // Já há agendamento e encaixe aguardando no horário (mesmo parcialmente sobreposto): sem vaga.
        var avulso = await c.Dono.PostAsJsonAsync($"{Crm}/agendamentos",
            new CriarAgendamentoRequest(c.BalcaoClienteId, c.DonoId, c.ServicoId, Amanha.AddMinutes(10)));
        Assert.Equal(HttpStatusCode.Conflict, avulso.StatusCode);
        var aviso = await avulso.Content.ReadAsStringAsync();
        Assert.Contains("\"encaixeEmEspera\":true", aviso);
        Assert.Contains("\"encaixeDisponivel\":false", aviso);

        var segundo = await EncaixeDoSalaoAsync(c, Amanha.AddMinutes(10));
        Assert.Equal(HttpStatusCode.Conflict, segundo.StatusCode);
        Assert.Contains("encaixe em espera", await segundo.Content.ReadAsStringAsync());
        // A rota do app respeita a mesma regra.
        Assert.Equal(HttpStatusCode.Conflict, (await EntrarNaListaAsync(c, Amanha)).StatusCode);
        var pedido = await c.Cliente.PostAsJsonAsync($"{c.App}/pedidos",
            new SolicitarPedidoRequest(c.ServicoId, Amanha, c.DonoId));
        Assert.Contains("\"encaixeEmEspera\":true", await pedido.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Encaixe_do_salao_valida_as_regras()
    {
        var c = await PrepararAsync();
        var semEncaixe = await PrepararAsync(permiteEncaixe: false);
        await OcuparAsync(c, Amanha);
        await OcuparAsync(semEncaixe, Amanha);
        var outra = await PrepararAsync();

        Assert.Equal(HttpStatusCode.Forbidden, (await EncaixeDoSalaoAsync(semEncaixe, Amanha)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await EncaixeDoSalaoAsync(c, Amanha.AddHours(5))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await EncaixeDoSalaoAsync(c, Amanha, clienteId: Guid.CreateVersion7().ToString())).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await EncaixeDoSalaoAsync(c, Amanha, quem: outra.Dono, profissionalId: outra.DonoId)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await EncaixeDoSalaoAsync(c, Amanha, clienteId: "")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await EncaixeDoSalaoAsync(c, Amanha, quem: factory.CreateClient())).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await EncaixeDoSalaoAsync(c, Amanha, quem: c.Cliente)).StatusCode);
    }

    [Fact]
    public async Task Profissional_cria_encaixe_so_na_propria_agenda()
    {
        var c = await PrepararAsync();
        var email = $"{Guid.NewGuid():N}@teste.local";
        (await c.Dono.PostAsJsonAsync($"{Crm}/profissionais", new CadastrarProfissionalRequest("Joao", email, ApiFactory.Senha)))
            .EnsureSuccessStatusCode();
        var joao = await factory.EntrarAsync(email);
        var joaoId = (await c.Dono.GetFromJsonAsync<List<ProfissionalResponse>>($"{Crm}/profissionais"))!
            .Single(p => p.Nome == "Joao").ProfissionalId;
        (await c.Dono.PostAsJsonAsync($"{Crm}/agendamentos",
            new CriarAgendamentoRequest(c.BalcaoClienteId, joaoId, c.ServicoId, Amanha))).EnsureSuccessStatusCode();

        // Na agenda do dono (outra pessoa): 403. Na própria agenda: 201.
        Assert.Equal(HttpStatusCode.Forbidden, (await EncaixeDoSalaoAsync(c, Amanha, joao, c.DonoId)).StatusCode);
        var proprio = await EncaixeDoSalaoAsync(c, Amanha, joao, joaoId);
        Assert.Equal(HttpStatusCode.Created, proprio.StatusCode);
        Assert.Equal(joaoId, (await proprio.Content.ReadFromJsonAsync<EncaixeResponse>(ApiFactory.Json))!.ProfissionalId);
    }

    [Fact]
    public async Task Encaixe_do_salao_repetido_com_a_mesma_chave_devolve_a_primeira_resposta()
    {
        var c = await PrepararAsync();
        await OcuparAsync(c, Amanha);
        var corpo = new CriarEncaixeSalaoRequest(c.BalcaoClienteId, c.DonoId, c.ServicoId, Amanha);
        var chave = Guid.NewGuid().ToString("N");

        async Task<HttpResponseMessage> EnviarAsync()
        {
            var requisicao = new HttpRequestMessage(HttpMethod.Post, $"{Crm}/encaixes") { Content = JsonContent.Create(corpo, options: ApiFactory.Json) };
            requisicao.Headers.Add("Idempotency-Key", chave);
            return await c.Dono.SendAsync(requisicao);
        }

        var primeira = await EnviarAsync();
        var segunda = await EnviarAsync();

        Assert.Equal(HttpStatusCode.Created, primeira.StatusCode);
        Assert.Equal(HttpStatusCode.Created, segunda.StatusCode);
        var lista = await c.Dono.GetFromJsonAsync<Pagina<EncaixeResponse>>($"{Crm}/encaixes", ApiFactory.Json);
        Assert.Single(lista!.Itens);
    }
}
