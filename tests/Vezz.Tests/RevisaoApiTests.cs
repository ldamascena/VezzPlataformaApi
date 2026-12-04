using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using Vezz.Api.Features.Agenda;
using Vezz.Api.Features.Auth;
using Vezz.Api.Features.Clientes;
using Vezz.Api.Features.ContasCliente;
using Vezz.Api.Features.MinhaEmpresa;
using Vezz.Application.Abstractions;
using Vezz.Application.Agendamentos;
using Vezz.Application.Clientes;
using Vezz.Application.Common;
using Vezz.Application.ContasCliente;
using Vezz.Application.Empresas;
using Vezz.Application.Profissionais;
using Vezz.Application.Servicos;
using Vezz.Domain.Empresas;

namespace Vezz.Tests;

public class RevisaoApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string Crm = "/api/v1/minha-empresa";
    private const string MinhaConta = "/api/v1/minha-conta";
    private static readonly DateTimeOffset Amanha = new(DateTime.UtcNow.Date.AddDays(1).AddHours(14), TimeSpan.Zero);

    private static string NovoTelefone() => "119" + Random.Shared.Next(10_000_000, 99_999_999);

    private async Task<(HttpClient Http, string ContaId, string Telefone)> CriarContaAsync()
    {
        var http = factory.CreateClient();
        var telefone = NovoTelefone();
        (await http.PostAsJsonAsync("/api/v1/clientes/auth/registrar",
            new RegistrarContaRequest("Ana", telefone, ApiFactory.Senha))).EnsureSuccessStatusCode();
        var login = await http.PostAsJsonAsync("/api/v1/clientes/auth/login",
            new LoginClienteRequest(telefone, ApiFactory.Senha));
        var token = await login.Content.ReadFromJsonAsync<TokenGerado>();
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token!.Token);
        var conta = await http.GetFromJsonAsync<ContaClienteResponse>(MinhaConta);
        return (http, conta!.ContaClienteId, telefone);
    }

    private static async Task<ServicoResponse> CriarServicoAsync(HttpClient dono)
    {
        var response = await dono.PostAsJsonAsync($"{Crm}/servicos",
            new ServicoRequest("Corte", Segmento.Barbearia, 40m, 30), ApiFactory.Json);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<ServicoResponse>(ApiFactory.Json))!;
    }

    private static StringContent Json(string corpo) => new(corpo, Encoding.UTF8, "application/json");

    [Theory]
    [InlineData("/api/v1/auth/login", "null")]
    [InlineData("/api/v1/auth/login", "")]
    [InlineData("/api/v1/auth/login", "{")]
    [InlineData("/api/v1/clientes/auth/registrar", "null")]
    public async Task Corpo_nulo_vazio_ou_quebrado_retorna_400(string rota, string corpo)
    {
        var response = await factory.CreateClient().PostAsync(rota, Json(corpo));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Vinculo_refeito_nao_traz_alergias_nem_observacoes_antigas()
    {
        var (dono, empresa) = await factory.CriarEmpresaAsync();
        var (cliente, contaId, telefone) = await CriarContaAsync();
        var app = $"{MinhaConta}/empresas/{empresa.Empresa.EmpresaId}";
        var balcao = $"{Crm}/clientes/{contaId}";
        (await cliente.PostAsJsonAsync(app, new AlergiasRequest())).EnsureSuccessStatusCode();

        // Com o vínculo já ativo, a alergia enviada é gravada.
        (await cliente.PostAsJsonAsync(app, new AlergiasRequest("Acetona", true))).EnsureSuccessStatusCode();
        Assert.Equal("Acetona", (await dono.GetFromJsonAsync<ClienteResponse>(balcao))!.Alergias);
        (await dono.PutAsJsonAsync(balcao, new ClienteRequest("Ana", telefone,
            Observacoes: "nota antiga", Alergias: "Acetona"))).EnsureSuccessStatusCode();

        (await dono.DeleteAsync(balcao)).EnsureSuccessStatusCode();
        var semConsentimento = await cliente.PostAsJsonAsync(app, new AlergiasRequest("Acetona"));
        Assert.Equal(HttpStatusCode.BadRequest, semConsentimento.StatusCode);
        (await cliente.PostAsJsonAsync(app, new AlergiasRequest())).EnsureSuccessStatusCode();

        var voltou = await dono.GetFromJsonAsync<ClienteResponse>(balcao);
        Assert.Null(voltou!.Alergias);
        Assert.Null(voltou.Observacoes);
    }

    [Fact]
    public async Task Vinculos_simultaneos_respondem_200()
    {
        var (_, empresa) = await factory.CriarEmpresaAsync();
        var (cliente, _, _) = await CriarContaAsync();
        var app = $"{MinhaConta}/empresas/{empresa.Empresa.EmpresaId}";

        var respostas = await Task.WhenAll(
            Enumerable.Range(0, 5).Select(_ => cliente.PostAsJsonAsync(app, new AlergiasRequest())));

        Assert.All(respostas, r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));
    }

    [Fact]
    public async Task Cliente_com_agendamento_futuro_so_e_excluido_apos_cancelar()
    {
        var (dono, _) = await factory.CriarEmpresaAsync();
        var servico = await CriarServicoAsync(dono);
        var profissionais = await dono.GetFromJsonAsync<List<ProfissionalResponse>>($"{Crm}/profissionais");
        var criacaoCliente = await dono.PostAsJsonAsync($"{Crm}/clientes", new ClienteRequest("Ana", NovoTelefone()));
        var cliente = (await criacaoCliente.Content.ReadFromJsonAsync<ClienteResponse>())!;
        var criacao = await dono.PostAsJsonAsync($"{Crm}/agendamentos", new CriarAgendamentoRequest(
            cliente.ClienteId, profissionais!.Single().ProfissionalId, servico.ServicoId, Amanha));
        Assert.Equal(HttpStatusCode.Created, criacao.StatusCode);
        var agendamento = (await criacao.Content.ReadFromJsonAsync<AgendamentoResponse>(ApiFactory.Json))!;
        var rota = $"{Crm}/clientes/{cliente.ClienteId}";

        Assert.Equal(HttpStatusCode.Conflict, (await dono.DeleteAsync(rota)).StatusCode);

        await dono.PostAsync($"{Crm}/agendamentos/{agendamento.AgendamentoId}/cancelar", null);
        Assert.Equal(HttpStatusCode.NoContent, (await dono.DeleteAsync(rota)).StatusCode);
    }

    [Fact]
    public async Task Editar_servico_sem_informar_ativo_nao_o_reativa()
    {
        var (dono, _) = await factory.CriarEmpresaAsync();
        var servico = await CriarServicoAsync(dono);
        var rota = $"{Crm}/servicos/{servico.ServicoId}";
        (await dono.PutAsJsonAsync(rota, new ServicoRequest("Corte", Segmento.Barbearia, 40m, 30, Ativo: false),
            ApiFactory.Json)).EnsureSuccessStatusCode();

        (await dono.PutAsync(rota, Json(
            """{"nome":"Corte","segmento":"Barbearia","preco":45,"duracaoMinutos":30}"""))).EnsureSuccessStatusCode();

        var atual = await dono.GetFromJsonAsync<ServicoResponse>(rota, ApiFactory.Json);
        Assert.Equal(45m, atual!.Preco);
        Assert.False(atual.Ativo);
    }

    [Theory]
    [InlineData("2027-01-10T14:00:00")]
    [InlineData("2027-01-10")]
    [InlineData("9999-12-31T23:55:00Z")]
    public async Task Agendamento_sem_fuso_ou_distante_demais_retorna_400(string inicio)
    {
        var (dono, _) = await factory.CriarEmpresaAsync();
        var servico = await CriarServicoAsync(dono);
        var profissionais = await dono.GetFromJsonAsync<List<ProfissionalResponse>>($"{Crm}/profissionais");
        var criacao = await dono.PostAsJsonAsync($"{Crm}/clientes", new ClienteRequest("Ana", NovoTelefone()));
        var cliente = (await criacao.Content.ReadFromJsonAsync<ClienteResponse>())!;

        var response = await dono.PostAsync($"{Crm}/agendamentos", Json(
            $$"""{"clienteId":"{{cliente.ClienteId}}","profissionalId":"{{profissionais!.Single().ProfissionalId}}","servicoId":"{{servico.ServicoId}}","inicio":"{{inicio}}"}"""));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Listagem_com_data_extrema_nao_gera_erro_interno()
    {
        var (dono, _) = await factory.CriarEmpresaAsync();

        var response = await dono.GetAsync($"{Crm}/agendamentos?de=9999-12-31T00:00:00Z");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Dono_desativa_e_reativa_profissional()
    {
        var (dono, _) = await factory.CriarEmpresaAsync();
        var (outroDono, _) = await factory.CriarEmpresaAsync();
        var email = $"{Guid.NewGuid():N}@teste.local";
        var criacao = await dono.PostAsJsonAsync($"{Crm}/profissionais",
            new CadastrarProfissionalRequest("Pro", email, ApiFactory.Senha));
        var id = (await criacao.Content.ReadFromJsonAsync<UsuarioResponse>(ApiFactory.Json))!.UsuarioId;
        var profissional = await factory.EntrarAsync(email);
        var rota = $"{Crm}/profissionais/{id}";

        Assert.Equal(HttpStatusCode.Forbidden, (await profissional.PostAsync($"{rota}/desativar", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await outroDono.PostAsync($"{rota}/desativar", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await dono.PostAsync($"{rota}/desativar", null)).StatusCode);

        // O token antigo deixa de valer na hora, e não há novo login.
        Assert.Equal(HttpStatusCode.Forbidden, (await profissional.GetAsync($"{Crm}/clientes")).StatusCode);
        var login = await factory.CreateClient()
            .PostAsJsonAsync("/api/v1/auth/login", new LoginRequest(email, ApiFactory.Senha));
        Assert.Equal(HttpStatusCode.Unauthorized, login.StatusCode);
        var todos = await dono.GetFromJsonAsync<List<ProfissionalResponse>>(
            $"{Crm}/profissionais?incluirInativos=true");
        Assert.Contains(todos!, p => p.ProfissionalId == id && !p.Ativo);

        Assert.Equal(HttpStatusCode.NoContent, (await dono.PostAsync($"{rota}/reativar", null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await profissional.GetAsync($"{Crm}/clientes")).StatusCode);
    }

    [Fact]
    public async Task Trocar_o_telefone_exige_a_senha_atual()
    {
        var (cliente, _, telefone) = await CriarContaAsync();
        var novo = NovoTelefone();

        var soNome = await cliente.PutAsJsonAsync(MinhaConta, new AtualizarContaRequest("Ana Maria", telefone));
        var semSenha = await cliente.PutAsJsonAsync(MinhaConta, new AtualizarContaRequest("Ana", novo));
        var errada = await cliente.PutAsJsonAsync(MinhaConta,
            new AtualizarContaRequest("Ana", novo, SenhaAtual: "outra-senha-123"));
        var certa = await cliente.PutAsJsonAsync(MinhaConta,
            new AtualizarContaRequest("Ana", novo, SenhaAtual: ApiFactory.Senha));

        Assert.Equal(HttpStatusCode.NoContent, soNome.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, semSenha.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, errada.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, certa.StatusCode);
    }
}
