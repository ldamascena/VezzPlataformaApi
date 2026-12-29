using System.Net;
using System.Net.Http.Json;
using Vezz.Api.Features.Empresas;
using Vezz.Api.Features.Agenda;
using Vezz.Application.Common;
using Vezz.Application.Empresas.PainelAdmin;
using Vezz.Application.Planos;
using Vezz.Domain.Empresas;
using Vezz.Domain.Planos;

namespace Vezz.Tests;

public class PlanosECobrancaApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static string NomeUnico() => "Plano " + Guid.NewGuid().ToString("N")[..8];
    private static DateOnly Hoje => Assinatura.Hoje();

    private static async Task<PlanoResponse> CriarPlanoAsync(HttpClient admin, decimal valor = 99.90m, string? nome = null)
    {
        var resposta = await admin.PostAsJsonAsync("/api/v1/planos", new PlanoRequest(nome ?? NomeUnico(), valor));
        Assert.Equal(HttpStatusCode.Created, resposta.StatusCode);
        return (await resposta.Content.ReadFromJsonAsync<PlanoResponse>(ApiFactory.Json))!;
    }

    private static Task<HttpResponseMessage> Definir(HttpClient admin, string empresaId, string planoId, DateOnly venceEm) =>
        admin.PutAsJsonAsync($"/api/v1/empresas/{empresaId}/assinatura", new DefinirAssinaturaRequest(planoId, venceEm));

    private static async Task<AssinaturaResponse> AssinaturaAsync(HttpClient admin, string empresaId) =>
        (await admin.GetFromJsonAsync<AssinaturaResponse>($"/api/v1/empresas/{empresaId}/assinatura", ApiFactory.Json))!;

    // ---------- Domínio ----------

    [Fact]
    public void Plano_valida_nome_e_valor()
    {
        Assert.Equal(PlanoErros.NomeInvalido, Plano.Criar("A", 10m).Erro);
        Assert.Equal(PlanoErros.ValorInvalido, Plano.Criar("Básico", -1m).Erro);
        Assert.Equal(PlanoErros.ValorInvalido, Plano.Criar("Básico", 10.555m).Erro);
        Assert.True(Plano.Criar("Básico", 0m).Sucesso);
    }

    [Fact]
    public void Pagamento_avanca_o_vencimento_em_um_mes_e_guarda_o_valor_combinado()
    {
        var plano = Plano.Criar("Básico", 50m).Valor;
        var assinatura = Assinatura.Criar(Guid.NewGuid().ToString(), plano, new DateOnly(Hoje.Year, Hoje.Month, 1)).Valor;
        var vencimento = assinatura.VenceEm;

        var pagamento = assinatura.RegistrarPagamento("Pix").Valor;

        Assert.Equal(vencimento.AddMonths(1), assinatura.VenceEm);
        Assert.Equal(vencimento, pagamento.ReferenteA);
        Assert.Equal(50m, pagamento.Valor);
    }

    [Fact]
    public void Situacao_depende_da_distancia_do_vencimento()
    {
        var plano = Plano.Criar("Básico", 50m).Valor;
        SituacaoCobranca Em(int dias) =>
            Assinatura.Criar(Guid.NewGuid().ToString(), plano, Hoje.AddDays(dias)).Valor.Situacao();

        Assert.Equal(SituacaoCobranca.EmAtraso, Em(-1));
        Assert.Equal(SituacaoCobranca.VenceEmBreve, Em(0));
        Assert.Equal(SituacaoCobranca.VenceEmBreve, Em(7));
        Assert.Equal(SituacaoCobranca.EmDia, Em(8));
    }

    [Fact]
    public void Vencimento_muito_distante_e_recusado()
    {
        var plano = Plano.Criar("Básico", 50m).Valor;
        Assert.Equal(PlanoErros.VencimentoInvalido,
            Assinatura.Criar(Guid.NewGuid().ToString(), plano, Hoje.AddYears(3)).Erro);
        Assert.Equal(PlanoErros.VencimentoInvalido,
            Assinatura.Criar(Guid.NewGuid().ToString(), plano, Hoje.AddYears(-2)).Erro);
    }

    // ---------- Segurança ----------

    [Theory]
    [InlineData("GET", "/api/v1/planos")]
    [InlineData("GET", "/api/v1/empresas/00000000-0000-0000-0000-000000000000/assinatura")]
    [InlineData("GET", "/api/v1/empresas/00000000-0000-0000-0000-000000000000/onboarding")]
    public async Task Sem_login_retorna_401(string metodo, string rota)
    {
        var resposta = await factory.CreateClient().SendAsync(new HttpRequestMessage(new HttpMethod(metodo), rota));
        Assert.Equal(HttpStatusCode.Unauthorized, resposta.StatusCode);
    }

    [Fact]
    public async Task Dono_nao_acessa_planos_nem_cobranca()
    {
        var (dono, empresa) = await factory.CriarEmpresaAsync();
        var id = empresa.Empresa.EmpresaId;

        Assert.Equal(HttpStatusCode.Forbidden, (await dono.GetAsync("/api/v1/planos")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await dono.PostAsJsonAsync("/api/v1/planos", new PlanoRequest("Plano X", 10m))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await dono.GetAsync($"/api/v1/empresas/{id}/assinatura")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await dono.PostAsJsonAsync($"/api/v1/empresas/{id}/pagamentos", new RegistrarPagamentoRequest())).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await dono.GetAsync($"/api/v1/empresas/{id}/onboarding")).StatusCode);
    }

    // ---------- Planos ----------

    [Fact]
    public async Task Cria_lista_e_desativa_plano()
    {
        var admin = await factory.CriarAdminAsync();
        var plano = await CriarPlanoAsync(admin, 79.90m);

        var lista = await admin.GetFromJsonAsync<Pagina<PlanoResponse>>("/api/v1/planos?tamanho=100", ApiFactory.Json);
        Assert.Contains(lista!.Itens, p => p.PlanoId == plano.PlanoId && p.ValorMensal == 79.90m);

        (await admin.PutAsJsonAsync($"/api/v1/planos/{plano.PlanoId}",
            new PlanoRequest(plano.Nome, 89.90m, Ativo: false))).EnsureSuccessStatusCode();

        var ativos = await admin.GetFromJsonAsync<Pagina<PlanoResponse>>("/api/v1/planos?tamanho=100", ApiFactory.Json);
        Assert.DoesNotContain(ativos!.Itens, p => p.PlanoId == plano.PlanoId);
        var todos = await admin.GetFromJsonAsync<Pagina<PlanoResponse>>(
            "/api/v1/planos?tamanho=100&incluirInativos=true", ApiFactory.Json);
        var editado = todos!.Itens.Single(p => p.PlanoId == plano.PlanoId);
        Assert.False(editado.Ativo);
        Assert.Equal(89.90m, editado.ValorMensal);
    }

    [Fact]
    public async Task Nome_de_plano_repetido_retorna_409_e_dados_invalidos_400()
    {
        var admin = await factory.CriarAdminAsync();
        var plano = await CriarPlanoAsync(admin);

        var repetido = await admin.PostAsJsonAsync("/api/v1/planos", new PlanoRequest(plano.Nome.ToUpperInvariant(), 10m));
        Assert.Equal(HttpStatusCode.Conflict, repetido.StatusCode);

        Assert.Equal(HttpStatusCode.BadRequest,
            (await admin.PostAsJsonAsync("/api/v1/planos", new PlanoRequest("X", 10m))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await admin.PostAsJsonAsync("/api/v1/planos", new PlanoRequest(NomeUnico(), -5m))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await admin.PostAsJsonAsync("/api/v1/planos", new PlanoRequest(NomeUnico(), null))).StatusCode);
    }

    [Fact]
    public async Task Atualizar_plano_inexistente_retorna_404()
    {
        var admin = await factory.CriarAdminAsync();
        var resposta = await admin.PutAsJsonAsync($"/api/v1/planos/{Guid.NewGuid()}", new PlanoRequest("Plano Y", 10m));
        Assert.Equal(HttpStatusCode.NotFound, resposta.StatusCode);
    }

    // ---------- Assinatura e pagamentos ----------

    [Fact]
    public async Task Empresa_sem_plano_aparece_como_sem_plano_e_nao_aceita_pagamento()
    {
        var admin = await factory.CriarAdminAsync();
        var (_, empresa) = await factory.CriarEmpresaAsync();
        var id = empresa.Empresa.EmpresaId;

        Assert.Equal(SituacaoCobranca.SemPlano, (await AssinaturaAsync(admin, id)).Situacao);
        var pagamento = await admin.PostAsJsonAsync($"/api/v1/empresas/{id}/pagamentos", new RegistrarPagamentoRequest());
        Assert.Equal(HttpStatusCode.Conflict, pagamento.StatusCode);
    }

    [Fact]
    public async Task Define_plano_registra_pagamento_e_guarda_historico()
    {
        var admin = await factory.CriarAdminAsync();
        var (_, empresa) = await factory.CriarEmpresaAsync();
        var id = empresa.Empresa.EmpresaId;
        var plano = await CriarPlanoAsync(admin, 120m);
        var vencimento = Hoje.AddDays(-3);

        (await Definir(admin, id, plano.PlanoId, vencimento)).EnsureSuccessStatusCode();
        var atrasada = await AssinaturaAsync(admin, id);
        Assert.Equal(SituacaoCobranca.EmAtraso, atrasada.Situacao);
        Assert.Equal(plano.Nome, atrasada.PlanoNome);
        Assert.Equal(120m, atrasada.ValorMensal);

        var paga = await admin.PostAsJsonAsync($"/api/v1/empresas/{id}/pagamentos",
            new RegistrarPagamentoRequest("Pix recebido"));
        paga.EnsureSuccessStatusCode();
        var depois = (await paga.Content.ReadFromJsonAsync<AssinaturaResponse>(ApiFactory.Json))!;
        Assert.Equal(vencimento.AddMonths(1), depois.VenceEm);

        var historico = await admin.GetFromJsonAsync<Pagina<PagamentoResponse>>(
            $"/api/v1/empresas/{id}/pagamentos", ApiFactory.Json);
        var item = Assert.Single(historico!.Itens);
        Assert.Equal(vencimento, item.ReferenteA);
        Assert.Equal(120m, item.Valor);
        Assert.Equal("Pix recebido", item.Observacao);
    }

    [Fact]
    public async Task Mudar_o_preco_do_plano_nao_altera_quem_ja_contratou()
    {
        var admin = await factory.CriarAdminAsync();
        var (_, empresa) = await factory.CriarEmpresaAsync();
        var id = empresa.Empresa.EmpresaId;
        var plano = await CriarPlanoAsync(admin, 100m);
        (await Definir(admin, id, plano.PlanoId, Hoje.AddDays(10))).EnsureSuccessStatusCode();

        (await admin.PutAsJsonAsync($"/api/v1/planos/{plano.PlanoId}", new PlanoRequest(plano.Nome, 150m)))
            .EnsureSuccessStatusCode();

        Assert.Equal(100m, (await AssinaturaAsync(admin, id)).ValorMensal);
    }

    [Fact]
    public async Task Plano_desativado_nao_pode_ser_escolhido_e_vencimento_invalido_retorna_400()
    {
        var admin = await factory.CriarAdminAsync();
        var (_, empresa) = await factory.CriarEmpresaAsync();
        var id = empresa.Empresa.EmpresaId;
        var plano = await CriarPlanoAsync(admin);
        (await admin.PutAsJsonAsync($"/api/v1/planos/{plano.PlanoId}", new PlanoRequest(plano.Nome, plano.ValorMensal, false)))
            .EnsureSuccessStatusCode();

        Assert.Equal(HttpStatusCode.Conflict, (await Definir(admin, id, plano.PlanoId, Hoje.AddDays(5))).StatusCode);

        var ativo = await CriarPlanoAsync(admin);
        Assert.Equal(HttpStatusCode.BadRequest, (await Definir(admin, id, ativo.PlanoId, Hoje.AddYears(5))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Definir(admin, id, Guid.NewGuid().ToString(), Hoje)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await Definir(admin, Guid.NewGuid().ToString(), ativo.PlanoId, Hoje)).StatusCode);
    }

    [Fact]
    public async Task Pagamentos_de_uma_empresa_nao_aparecem_na_outra()
    {
        var admin = await factory.CriarAdminAsync();
        var (_, a) = await factory.CriarEmpresaAsync();
        var (_, b) = await factory.CriarEmpresaAsync();
        var plano = await CriarPlanoAsync(admin);
        foreach (var e in new[] { a, b })
            (await Definir(admin, e.Empresa.EmpresaId, plano.PlanoId, Hoje.AddDays(2))).EnsureSuccessStatusCode();

        (await admin.PostAsJsonAsync($"/api/v1/empresas/{a.Empresa.EmpresaId}/pagamentos", new RegistrarPagamentoRequest()))
            .EnsureSuccessStatusCode();

        var deB = await admin.GetFromJsonAsync<Pagina<PagamentoResponse>>(
            $"/api/v1/empresas/{b.Empresa.EmpresaId}/pagamentos", ApiFactory.Json);
        Assert.Empty(deB!.Itens);
    }

    [Fact]
    public async Task Resumo_mostra_empresa_em_atraso_e_receita_prevista()
    {
        var admin = await factory.CriarAdminAsync();
        var antes = (await admin.GetFromJsonAsync<ResumoPlataformaResponse>("/api/v1/empresas/resumo", ApiFactory.Json))!;
        var (_, empresa) = await factory.CriarEmpresaAsync();
        var id = empresa.Empresa.EmpresaId;
        var plano = await CriarPlanoAsync(admin, 200m);
        (await Definir(admin, id, plano.PlanoId, Hoje.AddDays(-5))).EnsureSuccessStatusCode();

        var depois = (await admin.GetFromJsonAsync<ResumoPlataformaResponse>("/api/v1/empresas/resumo", ApiFactory.Json))!;

        var atraso = Assert.Single(depois.EmpresasEmAtraso, e => e.EmpresaId == id);
        Assert.Equal(5, atraso.DiasEmAtraso);
        Assert.True(depois.EmAtraso >= antes.EmAtraso + 1);
        Assert.True(depois.ReceitaMensalPrevista >= antes.ReceitaMensalPrevista + 200m);
        Assert.True(antes.SemPlano >= 0);
    }

    // ---------- Onboarding ----------

    [Fact]
    public async Task Onboarding_avanca_conforme_a_empresa_se_configura()
    {
        var admin = await factory.CriarAdminAsync();
        var (dono, empresa) = await factory.CriarEmpresaAsync();
        var id = empresa.Empresa.EmpresaId;

        var inicio = (await admin.GetFromJsonAsync<OnboardingResponse>($"/api/v1/empresas/{id}/onboarding", ApiFactory.Json))!;
        Assert.Equal(7, inicio.Total);
        Assert.True(inicio.Passos.Single(p => p.Chave == "empresa").Feito);
        Assert.True(inicio.Passos.Single(p => p.Chave == "dono").Feito); // CriarEmpresaAsync já entra como dono
        Assert.False(inicio.Passos.Single(p => p.Chave == "servicos").Feito);
        Assert.False(inicio.Passos.Single(p => p.Chave == "plano").Feito);

        (await dono.PostAsJsonAsync("/api/v1/minha-empresa/servicos",
            new ServicoRequest("Corte", Segmento.Barbearia, 40m, 30), ApiFactory.Json)).EnsureSuccessStatusCode();
        var plano = await CriarPlanoAsync(admin);
        (await Definir(admin, id, plano.PlanoId, Hoje.AddDays(20))).EnsureSuccessStatusCode();

        var depois = (await admin.GetFromJsonAsync<OnboardingResponse>($"/api/v1/empresas/{id}/onboarding", ApiFactory.Json))!;
        Assert.True(depois.Passos.Single(p => p.Chave == "servicos").Feito);
        Assert.True(depois.Passos.Single(p => p.Chave == "plano").Feito);
        Assert.Equal(inicio.Concluidos + 2, depois.Concluidos);
        Assert.False(depois.DadosIndisponiveis);
    }

    [Theory]
    [InlineData("nao-e-guid")]
    [InlineData("00000000-0000-0000-0000-000000000000")]
    public async Task Onboarding_de_empresa_inexistente_retorna_404(string empresaId)
    {
        var admin = await factory.CriarAdminAsync();
        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync($"/api/v1/empresas/{empresaId}/onboarding")).StatusCode);
    }
}
