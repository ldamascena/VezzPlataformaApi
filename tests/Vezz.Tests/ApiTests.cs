using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Vezz.Api.Features.Auth;
using Vezz.Api.Features.MinhaEmpresa;
using Vezz.Application.Common;
using Vezz.Application.Configuracoes;
using Vezz.Application.Empresas;
using Vezz.Domain.Empresas;

namespace Vezz.Tests;

public class ApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string Empresas = "/api/v1/empresas";
    private const string Minha = "/api/v1/minha-empresa";

    [Fact]
    public async Task Admin_cria_lista_e_obtem_empresa()
    {
        var (_, criada) = await factory.CriarEmpresaAsync();
        var admin = await factory.CriarAdminAsync();

        var obtida = await admin.GetFromJsonAsync<EmpresaResponse>($"{Empresas}/{criada.Empresa.EmpresaId}", ApiFactory.Json);
        Assert.Equal(criada.Empresa.Documento, obtida!.Documento);

        var pagina = await admin.GetFromJsonAsync<Pagina<EmpresaResponse>>($"{Empresas}?tamanho=100", ApiFactory.Json);
        Assert.Contains(pagina!.Itens, e => e.EmpresaId == criada.Empresa.EmpresaId);
    }

    [Fact]
    public async Task Documento_ou_email_repetido_retorna_409_sem_deixar_empresa_orfa()
    {
        var (_, criada) = await factory.CriarEmpresaAsync();
        var admin = await factory.CriarAdminAsync();
        var emailRepetido = ApiFactory.NovaEmpresa(emailDono: criada.Dono.Email);

        var documento = await admin.PostAsJsonAsync(
            Empresas, ApiFactory.NovaEmpresa(documento: criada.Empresa.Documento), ApiFactory.Json);
        var email = await admin.PostAsJsonAsync(Empresas, emailRepetido, ApiFactory.Json);

        Assert.Equal(HttpStatusCode.Conflict, documento.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, email.StatusCode);
        // O documento da tentativa que falhou continua livre.
        var novaTentativa = await admin.PostAsJsonAsync(
            Empresas, ApiFactory.NovaEmpresa(documento: emailRepetido.Documento), ApiFactory.Json);
        Assert.Equal(HttpStatusCode.Created, novaTentativa.StatusCode);
    }

    [Fact]
    public async Task Dados_invalidos_retornam_400()
    {
        var admin = await factory.CriarAdminAsync();

        var response = await admin.PostAsJsonAsync(
            Empresas, ApiFactory.NovaEmpresa(documento: "123"), ApiFactory.Json);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("Documento", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Endereco_e_obrigatorio_e_volta_com_a_localizacao()
    {
        var admin = await factory.CriarAdminAsync();
        var semEndereco = ApiFactory.NovaEmpresa() with { Endereco = null! };

        var recusada = await admin.PostAsJsonAsync(Empresas, semEndereco, ApiFactory.Json);
        Assert.Equal(HttpStatusCode.BadRequest, recusada.StatusCode);

        var (_, criada) = await factory.CriarEmpresaAsync();
        var obtida = await admin.GetFromJsonAsync<EmpresaResponse>(
            $"{Empresas}/{criada.Empresa.EmpresaId}", ApiFactory.Json);
        Assert.Equal("01001000", obtida!.Endereco!.Cep);
        Assert.Equal(-23.55, obtida.Endereco.Latitude);
        Assert.Equal(-46.63, obtida.Endereco.Longitude);
    }

    [Fact]
    public async Task Pessoa_fisica_pode_contratar_e_profissional_nao_ve_os_dados_dela()
    {
        var admin = await factory.CriarAdminAsync();
        var request = ApiFactory.NovaEmpresa(documento: "529.982.247-25") with
        {
            TipoPessoa = TipoPessoa.Fisica,
            PessoaFisica = new("Maria Silva", new DateOnly(1990, 5, 20)),
            PessoaJuridica = null
        };
        (await admin.PostAsJsonAsync(Empresas, request, ApiFactory.Json)).EnsureSuccessStatusCode();
        var dono = await factory.EntrarAsync(request.Dono.Email);
        var email = $"{Guid.NewGuid():N}@teste.local";
        (await dono.PostAsJsonAsync($"{Minha}/profissionais",
            new CadastrarProfissionalRequest("Profissional", email, ApiFactory.Senha))).EnsureSuccessStatusCode();
        var profissional = await factory.EntrarAsync(email);

        var vistaPeloDono = await dono.GetFromJsonAsync<EmpresaResponse>(Minha, ApiFactory.Json);
        var vistaPeloProfissional = await profissional.GetFromJsonAsync<EmpresaResponse>(Minha, ApiFactory.Json);

        Assert.Equal(new DateOnly(1990, 5, 20), vistaPeloDono!.PessoaFisica!.DataNascimento);
        Assert.Equal("52998224725", vistaPeloDono.Documento);
        Assert.Null(vistaPeloProfissional!.PessoaFisica);
        Assert.Null(vistaPeloProfissional.Documento);
    }

    [Fact]
    public async Task Permissoes_por_perfil()
    {
        var (dono, _) = await factory.CriarEmpresaAsync();
        var email = $"{Guid.NewGuid():N}@teste.local";
        var cadastro = await dono.PostAsJsonAsync($"{Minha}/profissionais",
            new CadastrarProfissionalRequest("Profissional", email, ApiFactory.Senha));
        Assert.Equal(HttpStatusCode.Created, cadastro.StatusCode);
        var profissional = await factory.EntrarAsync(email);
        var admin = await factory.CriarAdminAsync();

        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateClient().GetAsync(Minha)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await dono.GetAsync(Empresas)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.GetAsync(Minha)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await profissional.GetAsync(Minha)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await profissional.PutAsJsonAsync(
            $"{Minha}/configuracoes", new AtualizarConfiguracaoRequest(true, true))).StatusCode);
    }

    [Fact]
    public async Task Configuracao_de_uma_empresa_nao_afeta_outra()
    {
        var (primeira, _) = await factory.CriarEmpresaAsync();
        var (segunda, _) = await factory.CriarEmpresaAsync();

        var atualizacao = await primeira.PutAsJsonAsync(
            $"{Minha}/configuracoes", new AtualizarConfiguracaoRequest(true, false));
        Assert.Equal(HttpStatusCode.NoContent, atualizacao.StatusCode);

        var daPrimeira = await primeira.GetFromJsonAsync<ConfiguracaoResponse>(
            $"{Minha}/configuracoes", ApiFactory.Json);
        var daSegunda = await segunda.GetFromJsonAsync<ConfiguracaoResponse>(
            $"{Minha}/configuracoes", ApiFactory.Json);
        Assert.True(daPrimeira!.EmiteNotaFiscal);
        Assert.False(daSegunda!.EmiteNotaFiscal);
    }

    [Fact]
    public async Task Suspensao_bloqueia_token_antigo_e_novo_login()
    {
        var (dono, criada) = await factory.CriarEmpresaAsync();
        var admin = await factory.CriarAdminAsync();

        await admin.PostAsync($"{Empresas}/{criada.Empresa.EmpresaId}/suspender", null);
        Assert.Equal(HttpStatusCode.Forbidden, (await dono.GetAsync(Minha)).StatusCode);
        var login = await factory.CreateClient().PostAsJsonAsync(
            "/api/v1/auth/login", new LoginRequest(criada.Dono.Email, ApiFactory.Senha));
        Assert.Equal(HttpStatusCode.Forbidden, login.StatusCode);

        await admin.PostAsync($"{Empresas}/{criada.Empresa.EmpresaId}/reativar", null);
        Assert.Equal(HttpStatusCode.OK, (await dono.GetAsync(Minha)).StatusCode);
    }

    [Fact]
    public async Task Excesso_de_tentativas_de_login_retorna_429()
    {
        var client = factory
            .WithWebHostBuilder(b => b.UseSetting("RateLimit:AutenticacaoPorMinuto", "2"))
            .CreateClient();
        var login = new LoginRequest("ninguem@teste.local", "senha-errada");

        await client.PostAsJsonAsync("/api/v1/auth/login", login);
        await client.PostAsJsonAsync("/api/v1/auth/login", login);
        var terceira = await client.PostAsJsonAsync("/api/v1/auth/login", login);

        Assert.Equal(HttpStatusCode.TooManyRequests, terceira.StatusCode);
    }

    [Theory]
    [InlineData("false", HttpStatusCode.NotFound)]
    [InlineData("true", HttpStatusCode.OK)]
    public async Task Fora_de_desenvolvimento_o_scalar_depende_da_configuracao(string habilitado, HttpStatusCode esperado)
    {
        var client = factory
            .WithWebHostBuilder(b => b.UseEnvironment("Production").UseSetting("Scalar:Habilitado", habilitado))
            .CreateClient();

        Assert.Equal(esperado, (await client.GetAsync("/openapi/v1.json")).StatusCode);
        Assert.Equal(esperado, (await client.GetAsync("/scalar/")).StatusCode);
    }

    [Fact]
    public async Task Respostas_trazem_cabecalhos_de_seguranca_e_correlacao()
    {
        var response = await factory.CreateClient().GetAsync("/health/live");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("nosniff", response.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.NotEmpty(response.Headers.GetValues("X-Correlation-Id").Single());
    }
}
