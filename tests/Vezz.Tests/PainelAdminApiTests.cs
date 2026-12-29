using System.Net;
using System.Net.Http.Json;
using Vezz.Api.Features.Agenda;
using Vezz.Api.Features.Clientes;
using Vezz.Api.Features.MinhaEmpresa;
using Vezz.Application.Clientes;
using Vezz.Application.Empresas.PainelAdmin;
using Vezz.Application.Profissionais;
using Vezz.Application.Servicos;
using Vezz.Domain.Empresas;
using Vezz.Domain.Usuarios;

namespace Vezz.Tests;

public class PainelAdminApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string Empresas = "/api/v1/empresas";
    private const string Crm = "/api/v1/minha-empresa";

    private static async Task<ResumoPlataformaResponse> ResumoAsync(HttpClient admin) =>
        (await admin.GetFromJsonAsync<ResumoPlataformaResponse>($"{Empresas}/resumo", ApiFactory.Json))!;

    private static async Task<SaudeEmpresaResponse> SaudeAsync(HttpClient admin, string empresaId) =>
        (await admin.GetFromJsonAsync<SaudeEmpresaResponse>($"{Empresas}/{empresaId}/saude", ApiFactory.Json))!;

    [Fact]
    public void Registrar_acesso_guarda_o_momento_do_login()
    {
        var usuario = Usuario.CriarDono("Ana", "ana@teste.local", "hash", Guid.NewGuid().ToString());
        Assert.Null(usuario.UltimoAcessoEm);

        usuario.RegistrarAcesso();

        Assert.NotNull(usuario.UltimoAcessoEm);
        Assert.True((DateTime.UtcNow - usuario.UltimoAcessoEm!.Value).TotalSeconds < 5);
    }

    [Theory]
    [InlineData("/api/v1/empresas/resumo")]
    [InlineData("/api/v1/empresas/00000000-0000-0000-0000-000000000000/saude")]
    public async Task Sem_login_retorna_401(string rota)
    {
        var resposta = await factory.CreateClient().GetAsync(rota);
        Assert.Equal(HttpStatusCode.Unauthorized, resposta.StatusCode);
    }

    [Fact]
    public async Task Dono_nao_acessa_o_painel_do_admin()
    {
        var (dono, empresa) = await factory.CriarEmpresaAsync();

        Assert.Equal(HttpStatusCode.Forbidden, (await dono.GetAsync($"{Empresas}/resumo")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await dono.GetAsync($"{Empresas}/{empresa.Empresa.EmpresaId}/saude")).StatusCode);
    }

    [Theory]
    [InlineData("00000000-0000-0000-0000-000000000000")]
    [InlineData("nao-e-guid")]
    public async Task Saude_de_empresa_inexistente_retorna_404(string empresaId)
    {
        var admin = await factory.CriarAdminAsync();
        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync($"{Empresas}/{empresaId}/saude")).StatusCode);
    }

    [Fact]
    public async Task Saude_conta_so_os_dados_da_propria_empresa()
    {
        var (dono, empresa) = await factory.CriarEmpresaAsync();
        var (outroDono, outra) = await factory.CriarEmpresaAsync();
        var admin = await factory.CriarAdminAsync();

        (await dono.PostAsJsonAsync($"{Crm}/servicos",
            new ServicoRequest("Corte", Segmento.Barbearia, 40m, 30), ApiFactory.Json)).EnsureSuccessStatusCode();
        (await dono.PostAsJsonAsync($"{Crm}/clientes",
            new ClienteRequest("Ana", "119" + Random.Shared.Next(10_000_000, 99_999_999)))).EnsureSuccessStatusCode();
        (await dono.PostAsJsonAsync($"{Crm}/profissionais",
            new CadastrarProfissionalRequest("Joao", $"{Guid.NewGuid():N}@teste.local", ApiFactory.Senha)))
            .EnsureSuccessStatusCode();

        var saude = await SaudeAsync(admin, empresa.Empresa.EmpresaId);
        Assert.Equal(StatusEmpresa.Ativa, saude.Status);
        Assert.Equal(1, saude.Servicos);
        Assert.Equal(1, saude.Clientes);
        Assert.Equal(1, saude.ProfissionaisAtivos);
        Assert.Equal(0, saude.PedidosPendentes);
        Assert.False(saude.DadosIndisponiveis);

        var outraSaude = await SaudeAsync(admin, outra.Empresa.EmpresaId);
        Assert.Equal(0, outraSaude.Servicos);
        Assert.Equal(0, outraSaude.Clientes);
        Assert.Equal(0, outraSaude.ProfissionaisAtivos);
        Assert.NotNull(outroDono);
    }

    [Fact]
    public async Task Ultimo_acesso_do_dono_aparece_depois_do_login()
    {
        var admin = await factory.CriarAdminAsync();
        var criada = (await (await admin.PostAsJsonAsync(Empresas, ApiFactory.NovaEmpresa(), ApiFactory.Json))
            .Content.ReadFromJsonAsync<Vezz.Application.Empresas.CriarEmpresa.EmpresaCriadaResponse>(ApiFactory.Json))!;
        var id = criada.Empresa.EmpresaId;

        Assert.Null((await SaudeAsync(admin, id)).UltimoAcessoDonoEm);

        await factory.EntrarAsync(criada.Dono.Email);

        var acesso = (await SaudeAsync(admin, id)).UltimoAcessoDonoEm;
        Assert.NotNull(acesso);
        Assert.True((DateTime.UtcNow - acesso!.Value).TotalMinutes < 2);
    }

    [Fact]
    public async Task Resumo_conta_empresas_e_mostra_as_sem_uso()
    {
        var admin = await factory.CriarAdminAsync();
        var antes = await ResumoAsync(admin);
        var (dono, empresa) = await factory.CriarEmpresaAsync();
        var (donoUsada, usada) = await factory.CriarEmpresaAsync();

        // Só a segunda empresa passa a ter atividade (um cliente com agendamento direto).
        var servico = (await (await donoUsada.PostAsJsonAsync($"{Crm}/servicos",
            new ServicoRequest("Corte", Segmento.Barbearia, 40m, 30), ApiFactory.Json))
            .Content.ReadFromJsonAsync<ServicoResponse>(ApiFactory.Json))!;
        var clienteUsada = (await (await donoUsada.PostAsJsonAsync($"{Crm}/clientes",
            new ClienteRequest("Ana", "119" + Random.Shared.Next(10_000_000, 99_999_999))))
            .Content.ReadFromJsonAsync<ClienteResponse>())!;
        var profissional = (await donoUsada.GetFromJsonAsync<List<ProfissionalResponse>>($"{Crm}/profissionais"))!.Single();
        (await donoUsada.PostAsJsonAsync($"{Crm}/agendamentos", new CriarAgendamentoRequest(
            clienteUsada.ClienteId, profissional.ProfissionalId, servico.ServicoId,
            new DateTimeOffset(DateTime.UtcNow.Date.AddDays(2).AddHours(14), TimeSpan.Zero)))).EnsureSuccessStatusCode();

        var depois = await ResumoAsync(admin);

        Assert.True(depois.TotalEmpresas >= antes.TotalEmpresas + 2);
        Assert.True(depois.Ativas >= antes.Ativas + 2);
        Assert.True(depois.NovasEm7Dias >= antes.NovasEm7Dias + 2);
        Assert.True(depois.Agendamentos7Dias >= antes.Agendamentos7Dias + 1);
        Assert.Contains(depois.SemUso, e => e.EmpresaId == empresa.Empresa.EmpresaId);
        Assert.DoesNotContain(depois.SemUso, e => e.EmpresaId == usada.Empresa.EmpresaId);
        Assert.NotNull(dono);
    }

    [Fact]
    public async Task Suspender_move_a_empresa_de_ativa_para_suspensa_no_resumo()
    {
        var (_, empresa) = await factory.CriarEmpresaAsync();
        var admin = await factory.CriarAdminAsync();
        var antes = await ResumoAsync(admin);

        (await admin.PostAsync($"{Empresas}/{empresa.Empresa.EmpresaId}/suspender", null)).EnsureSuccessStatusCode();

        var depois = await ResumoAsync(admin);
        Assert.True(depois.Suspensas >= antes.Suspensas + 1);
        Assert.DoesNotContain(depois.SemUso, e => e.EmpresaId == empresa.Empresa.EmpresaId);
        Assert.Equal(StatusEmpresa.Suspensa, (await SaudeAsync(admin, empresa.Empresa.EmpresaId)).Status);
    }
}
