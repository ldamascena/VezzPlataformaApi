using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Vezz.Api.Features.Auth;
using Vezz.Api.Features.Empresas;
using Vezz.Api.Features.MinhaEmpresa;
using Vezz.Application.Abstractions;
using Vezz.Application.Common;
using Vezz.Application.Empresas;
using Vezz.Application.Plataforma;
using Vezz.Domain.Plataforma;

namespace Vezz.Tests;

public class PlataformaApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string Minha = "/api/v1/minha-empresa";

    private async Task<HttpClient> EntrarComoSuporteAsync(HttpClient admin, string empresaId, string motivo = "Ajudar a configurar o horário")
    {
        var resposta = await admin.PostAsJsonAsync($"/api/v1/empresas/{empresaId}/suporte", new IniciarSuporteRequest(motivo));
        resposta.EnsureSuccessStatusCode();
        var suporte = (await resposta.Content.ReadFromJsonAsync<SuporteResponse>(ApiFactory.Json))!;
        var cliente = factory.CreateClient();
        cliente.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", suporte.Token);
        return cliente;
    }

    private static async Task<Pagina<EventoResponse>> EventosAsync(HttpClient admin, string empresaId, string tipo) =>
        (await admin.GetFromJsonAsync<Pagina<EventoResponse>>(
            $"/api/v1/eventos?empresaId={empresaId}&tipo={tipo}&tamanho=100", ApiFactory.Json))!;

    // ---------- Domínio ----------

    [Theory]
    [InlineData("curto")]
    [InlineData("")]
    public void Acesso_de_suporte_exige_motivo(string motivo) =>
        Assert.Equal(PlataformaErros.MotivoInvalido,
            AcessoSuporte.Criar(Guid.NewGuid().ToString(), Guid.NewGuid().ToString(), motivo).Erro);

    [Fact]
    public void Acesso_de_suporte_expira_em_30_minutos()
    {
        var acesso = AcessoSuporte.Criar(Guid.NewGuid().ToString(), Guid.NewGuid().ToString(), "Conferir a agenda do cliente").Valor;
        var minutos = (acesso.ExpiraEm - DateTime.UtcNow).TotalMinutes;
        Assert.InRange(minutos, 29, 30.1);
    }

    [Fact]
    public void Comunicado_valida_periodo_e_so_vale_dentro_dele()
    {
        var agora = DateTime.UtcNow;
        Assert.Equal(PlataformaErros.PeriodoInvalido, Comunicado.Criar("Aviso", "Manutenção", agora, agora).Erro);
        Assert.Equal(PlataformaErros.TituloInvalido, Comunicado.Criar("A", "Manutenção", agora, agora.AddHours(1)).Erro);

        var c = Comunicado.Criar("Aviso", "Manutenção", agora.AddHours(1), agora.AddHours(2)).Valor;
        Assert.False(c.Vigente(agora));
        Assert.True(c.Vigente(agora.AddMinutes(90)));
        Assert.False(c.Vigente(agora.AddHours(3)));
    }

    // ---------- Segurança ----------

    [Theory]
    [InlineData("GET", "/api/v1/eventos")]
    [InlineData("GET", "/api/v1/suporte/acessos")]
    [InlineData("GET", "/api/v1/comunicados")]
    [InlineData("GET", "/api/v1/minha-empresa/comunicados")]
    [InlineData("GET", "/api/v1/minha-empresa/recursos")]
    public async Task Sem_login_retorna_401(string metodo, string rota)
    {
        var resposta = await factory.CreateClient().SendAsync(new HttpRequestMessage(new HttpMethod(metodo), rota));
        Assert.Equal(HttpStatusCode.Unauthorized, resposta.StatusCode);
    }

    [Fact]
    public async Task Dono_nao_usa_as_ferramentas_do_admin()
    {
        var (dono, empresa) = await factory.CriarEmpresaAsync();
        var id = empresa.Empresa.EmpresaId;

        Assert.Equal(HttpStatusCode.Forbidden, (await dono.GetAsync("/api/v1/eventos")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await dono.GetAsync("/api/v1/suporte/acessos")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await dono.PostAsJsonAsync($"/api/v1/empresas/{id}/suporte", new IniciarSuporteRequest("Quero entrar na minha empresa"))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await dono.GetAsync($"/api/v1/empresas/{id}/recursos")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await dono.GetAsync("/api/v1/comunicados")).StatusCode);
    }

    // ---------- Suporte ----------

    [Fact]
    public async Task Suporte_consulta_a_empresa_mas_nao_altera_nem_ve_clientes()
    {
        var admin = await factory.CriarAdminAsync();
        var (_, empresa) = await factory.CriarEmpresaAsync();
        var suporte = await EntrarComoSuporteAsync(admin, empresa.Empresa.EmpresaId);

        Assert.Equal(HttpStatusCode.OK, (await suporte.GetAsync($"{Minha}/configuracoes")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await suporte.GetAsync($"{Minha}/servicos")).StatusCode);

        var proprios = await suporte.GetFromJsonAsync<EmpresaResponse>(Minha, ApiFactory.Json);
        Assert.Equal(empresa.Empresa.EmpresaId, proprios!.EmpresaId);
        Assert.Null(proprios.Documento);
        Assert.Null(proprios.PessoaJuridica);

        Assert.Equal(HttpStatusCode.Forbidden, (await suporte.GetAsync($"{Minha}/clientes")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await suporte.PostAsJsonAsync($"{Minha}/servicos",
            new Vezz.Api.Features.Agenda.ServicoRequest("Corte", Vezz.Domain.Empresas.Segmento.Barbearia, 40m, 30), ApiFactory.Json)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await suporte.PutAsJsonAsync($"{Minha}/configuracoes",
            new AtualizarConfiguracaoRequest(false, true))).StatusCode);
    }

    [Fact]
    public async Task Token_de_suporte_nao_alcanca_as_rotas_do_admin()
    {
        var admin = await factory.CriarAdminAsync();
        var (_, empresa) = await factory.CriarEmpresaAsync();
        var suporte = await EntrarComoSuporteAsync(admin, empresa.Empresa.EmpresaId);

        Assert.Equal(HttpStatusCode.Forbidden, (await suporte.GetAsync("/api/v1/empresas/resumo")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await suporte.GetAsync("/api/v1/eventos")).StatusCode);
    }

    [Fact]
    public async Task Todo_acesso_de_suporte_fica_registrado_com_o_motivo()
    {
        var admin = await factory.CriarAdminAsync();
        var (_, empresa) = await factory.CriarEmpresaAsync();
        var (_, outra) = await factory.CriarEmpresaAsync();
        await EntrarComoSuporteAsync(admin, empresa.Empresa.EmpresaId, "Cliente reclamou de horário errado");

        var da = await admin.GetFromJsonAsync<Pagina<AcessoSuporteResponse>>(
            $"/api/v1/suporte/acessos?empresaId={empresa.Empresa.EmpresaId}", ApiFactory.Json);
        var item = Assert.Single(da!.Itens);
        Assert.Equal("Cliente reclamou de horário errado", item.Motivo);
        Assert.Equal(empresa.Empresa.EmpresaId, item.EmpresaId);
        Assert.False(string.IsNullOrWhiteSpace(item.AdminNome));
        Assert.True(item.ExpiraEm > item.Em);

        var daOutra = await admin.GetFromJsonAsync<Pagina<AcessoSuporteResponse>>(
            $"/api/v1/suporte/acessos?empresaId={outra.Empresa.EmpresaId}", ApiFactory.Json);
        Assert.Empty(daOutra!.Itens);
    }

    [Fact]
    public async Task Suporte_sem_motivo_valido_empresa_inexistente_ou_suspensa_e_recusado()
    {
        var admin = await factory.CriarAdminAsync();
        var (_, empresa) = await factory.CriarEmpresaAsync();
        var id = empresa.Empresa.EmpresaId;

        Assert.Equal(HttpStatusCode.BadRequest,
            (await admin.PostAsJsonAsync($"/api/v1/empresas/{id}/suporte", new IniciarSuporteRequest("curto"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await admin.PostAsJsonAsync($"/api/v1/empresas/{Guid.NewGuid()}/suporte", new IniciarSuporteRequest("Motivo válido aqui"))).StatusCode);

        (await admin.PostAsync($"/api/v1/empresas/{id}/suspender", null)).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Forbidden,
            (await admin.PostAsJsonAsync($"/api/v1/empresas/{id}/suporte", new IniciarSuporteRequest("Motivo válido aqui"))).StatusCode);
    }

    // ---------- Eventos ----------

    [Fact]
    public async Task Login_recusado_aparece_so_na_empresa_do_usuario()
    {
        var admin = await factory.CriarAdminAsync();
        var (_, empresa) = await factory.CriarEmpresaAsync();
        var (_, outra) = await factory.CriarEmpresaAsync();

        var recusado = await factory.CreateClient().PostAsJsonAsync("/api/v1/auth/login",
            new LoginRequest(empresa.Dono.Email, "senha-errada-123"));
        Assert.Equal(HttpStatusCode.Unauthorized, recusado.StatusCode);

        var eventos = await EventosAsync(admin, empresa.Empresa.EmpresaId, "LoginRecusado");
        var evento = Assert.Single(eventos.Itens);
        Assert.Equal("Senha incorreta", evento.Descricao);
        Assert.Equal(empresa.Dono.UsuarioId, evento.UsuarioId);
        Assert.DoesNotContain(empresa.Dono.Email, evento.Descricao);
        Assert.Empty((await EventosAsync(admin, outra.Empresa.EmpresaId, "LoginRecusado")).Itens);
    }

    [Fact]
    public async Task Login_de_empresa_suspensa_vira_evento()
    {
        var admin = await factory.CriarAdminAsync();
        var (_, empresa) = await factory.CriarEmpresaAsync();
        (await admin.PostAsync($"/api/v1/empresas/{empresa.Empresa.EmpresaId}/suspender", null)).EnsureSuccessStatusCode();

        var resposta = await factory.CreateClient().PostAsJsonAsync("/api/v1/auth/login",
            new LoginRequest(empresa.Dono.Email, ApiFactory.Senha));
        Assert.Equal(HttpStatusCode.Forbidden, resposta.StatusCode);

        var eventos = await EventosAsync(admin, empresa.Empresa.EmpresaId, "EmpresaSuspensa");
        Assert.Single(eventos.Itens);
    }

    [Fact]
    public async Task Eventos_validam_paginacao_e_tipo()
    {
        var admin = await factory.CriarAdminAsync();
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.GetAsync("/api/v1/eventos?pagina=0")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.GetAsync("/api/v1/eventos?tipo=Inventado")).StatusCode);
        var vazio = await admin.GetFromJsonAsync<Pagina<EventoResponse>>(
            "/api/v1/eventos?empresaId=nao-e-guid", ApiFactory.Json);
        Assert.Empty(vazio!.Itens);
    }

    // ---------- Comunicados ----------

    private static ComunicadoRequest Aviso(string titulo, TimeSpan inicio, TimeSpan fim, bool? ativo = null) =>
        new(titulo, "Haverá manutenção programada.", DateTimeOffset.UtcNow + inicio, DateTimeOffset.UtcNow + fim, ativo);

    [Fact]
    public async Task Comunicado_vigente_aparece_para_a_empresa_e_o_futuro_nao()
    {
        var admin = await factory.CriarAdminAsync();
        var (dono, _) = await factory.CriarEmpresaAsync();
        var titulo = "Manutenção " + Guid.NewGuid().ToString("N")[..6];
        var futuro = "Futuro " + Guid.NewGuid().ToString("N")[..6];

        (await admin.PostAsJsonAsync("/api/v1/comunicados", Aviso(titulo, TimeSpan.FromHours(-1), TimeSpan.FromHours(2)))).EnsureSuccessStatusCode();
        (await admin.PostAsJsonAsync("/api/v1/comunicados", Aviso(futuro, TimeSpan.FromDays(1), TimeSpan.FromDays(2)))).EnsureSuccessStatusCode();

        var vistos = await dono.GetFromJsonAsync<List<ComunicadoResponse>>($"{Minha}/comunicados", ApiFactory.Json);
        Assert.Contains(vistos!, c => c.Titulo == titulo);
        Assert.DoesNotContain(vistos!, c => c.Titulo == futuro);
    }

    [Fact]
    public async Task Comunicado_desativado_some_e_periodo_invalido_retorna_400()
    {
        var admin = await factory.CriarAdminAsync();
        var (dono, _) = await factory.CriarEmpresaAsync();
        var titulo = "Aviso " + Guid.NewGuid().ToString("N")[..6];
        var criado = await admin.PostAsJsonAsync("/api/v1/comunicados", Aviso(titulo, TimeSpan.FromHours(-1), TimeSpan.FromHours(2)));
        var comunicado = (await criado.Content.ReadFromJsonAsync<ComunicadoResponse>(ApiFactory.Json))!;

        (await admin.PutAsJsonAsync($"/api/v1/comunicados/{comunicado.ComunicadoId}",
            Aviso(titulo, TimeSpan.FromHours(-1), TimeSpan.FromHours(2), ativo: false))).EnsureSuccessStatusCode();
        var vistos = await dono.GetFromJsonAsync<List<ComunicadoResponse>>($"{Minha}/comunicados", ApiFactory.Json);
        Assert.DoesNotContain(vistos!, c => c.Titulo == titulo);

        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsJsonAsync("/api/v1/comunicados",
            Aviso("Invertido", TimeSpan.FromHours(2), TimeSpan.FromHours(1)))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.PutAsJsonAsync($"/api/v1/comunicados/{Guid.NewGuid()}",
            Aviso("Qualquer", TimeSpan.FromHours(-1), TimeSpan.FromHours(1)))).StatusCode);
    }

    // ---------- Recursos por contrato ----------

    private static Task<HttpResponseMessage> Recurso(HttpClient admin, string empresaId, Recurso recurso, bool habilitado) =>
        admin.PutAsJsonAsync($"/api/v1/empresas/{empresaId}/recursos",
            new DefinirRecursosRequest([new RecursoRequest(recurso, habilitado)]), ApiFactory.Json);

    [Fact]
    public async Task Sem_registro_todos_os_recursos_valem_como_contratados()
    {
        var admin = await factory.CriarAdminAsync();
        var (dono, empresa) = await factory.CriarEmpresaAsync();

        var lista = await admin.GetFromJsonAsync<List<RecursoResponse>>(
            $"/api/v1/empresas/{empresa.Empresa.EmpresaId}/recursos", ApiFactory.Json);
        Assert.Equal(Enum.GetValues<Recurso>().Length, lista!.Count);
        Assert.All(lista, r => Assert.True(r.Habilitado));
        var daEmpresa = await dono.GetFromJsonAsync<List<RecursoResponse>>($"{Minha}/recursos", ApiFactory.Json);
        Assert.All(daEmpresa!, r => Assert.True(r.Habilitado));
    }

    [Fact]
    public async Task Recurso_fora_do_contrato_nao_pode_ser_ligado_pela_empresa()
    {
        var admin = await factory.CriarAdminAsync();
        var (dono, empresa) = await factory.CriarEmpresaAsync();
        var (outroDono, _) = await factory.CriarEmpresaAsync();
        (await Recurso(admin, empresa.Empresa.EmpresaId, Domain.Plataforma.Recurso.NotaFiscal, false)).EnsureSuccessStatusCode();

        var vista = await dono.GetFromJsonAsync<List<RecursoResponse>>($"{Minha}/recursos", ApiFactory.Json);
        Assert.False(vista!.Single(r => r.Recurso == Domain.Plataforma.Recurso.NotaFiscal).Habilitado);

        Assert.Equal(HttpStatusCode.Forbidden,
            (await dono.PutAsJsonAsync($"{Minha}/configuracoes", new AtualizarConfiguracaoRequest(true, true))).StatusCode);
        // Desligar e manter o que já tinha continua permitido.
        Assert.Equal(HttpStatusCode.NoContent,
            (await dono.PutAsJsonAsync($"{Minha}/configuracoes", new AtualizarConfiguracaoRequest(false, true))).StatusCode);
        // Outra empresa não é afetada.
        Assert.Equal(HttpStatusCode.NoContent,
            (await outroDono.PutAsJsonAsync($"{Minha}/configuracoes", new AtualizarConfiguracaoRequest(true, true))).StatusCode);

        (await Recurso(admin, empresa.Empresa.EmpresaId, Domain.Plataforma.Recurso.NotaFiscal, true)).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.NoContent,
            (await dono.PutAsJsonAsync($"{Minha}/configuracoes", new AtualizarConfiguracaoRequest(true, true))).StatusCode);
    }

    [Fact]
    public async Task Lista_de_espera_depende_do_recurso_e_dados_invalidos_retornam_erro()
    {
        var admin = await factory.CriarAdminAsync();
        var (dono, empresa) = await factory.CriarEmpresaAsync();
        var id = empresa.Empresa.EmpresaId;
        (await Recurso(admin, id, Domain.Plataforma.Recurso.ListaDeEspera, false)).EnsureSuccessStatusCode();

        var comEncaixe = new AtualizarConfiguracaoRequest(false, true, Agendamento: new AgendamentoRequest(PermiteEncaixe: true));
        Assert.Equal(HttpStatusCode.Forbidden, (await dono.PutAsJsonAsync($"{Minha}/configuracoes", comEncaixe)).StatusCode);

        Assert.Equal(HttpStatusCode.BadRequest,
            (await admin.PutAsJsonAsync($"/api/v1/empresas/{id}/recursos", new DefinirRecursosRequest([]))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await Recurso(admin, Guid.NewGuid().ToString(), Domain.Plataforma.Recurso.NotaFiscal, false)).StatusCode);
    }
}
