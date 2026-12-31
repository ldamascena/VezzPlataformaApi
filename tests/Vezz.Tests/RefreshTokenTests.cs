using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Vezz.Api.Features.Auth;
using Vezz.Api.Features.ContasCliente;
using Vezz.Application.Abstractions;
using Vezz.Domain.Autenticacao;
using Vezz.Domain.Usuarios;

namespace Vezz.Tests;

public class RefreshTokenDomainTests
{
    private static SessaoRefresh Nova(DateTime expiraEm) =>
        SessaoRefresh.ParaUsuario(Guid.NewGuid().ToString(), SessaoRefresh.NovoToken().Hash, null, expiraEm);

    private static readonly DateTime Agora = new(2027, 1, 1, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Guarda_so_o_hash_e_ele_e_estavel()
    {
        var (token, hash) = SessaoRefresh.NovoToken();
        Assert.NotEqual(token, hash);
        Assert.Equal(hash, SessaoRefresh.HashDe(token));
        Assert.NotEqual(token, SessaoRefresh.NovoToken().Token);
    }

    [Fact]
    public void Tem_exatamente_um_dono()
    {
        var u = SessaoRefresh.ParaUsuario("u", "h", null, Agora);
        Assert.Null(u.ContaClienteId);
        var c = SessaoRefresh.ParaConta("c", "h", null, Agora);
        Assert.Null(c.UsuarioId);
    }

    [Fact]
    public void Situacoes()
    {
        var valida = Nova(Agora.AddDays(30));
        Assert.Equal(SituacaoSessao.Valida, valida.Avaliar(Agora));

        Assert.Equal(SituacaoSessao.Expirada, Nova(Agora.AddSeconds(-1)).Avaliar(Agora));

        var usada = Nova(Agora.AddDays(30));
        usada.MarcarUsada(Agora);
        Assert.Equal(SituacaoSessao.UsadaHaPouco, usada.Avaliar(Agora.AddSeconds(SessaoRefresh.SegundosDeTolerancia - 1)));
        Assert.Equal(SituacaoSessao.Reutilizada, usada.Avaliar(Agora.AddSeconds(SessaoRefresh.SegundosDeTolerancia)));

        usada.Revogar(Agora);
        Assert.Equal(SituacaoSessao.Revogada, usada.Avaliar(Agora));
    }
}

public class RefreshTokenApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string Auth = "/api/v1/auth";

    private async Task<TokenGerado> LoginAsync(string email, bool manter)
    {
        var r = await factory.CreateClient().PostAsJsonAsync($"{Auth}/login", new LoginRequest(email, ApiFactory.Senha, manter));
        r.EnsureSuccessStatusCode();
        return (await r.Content.ReadFromJsonAsync<TokenGerado>())!;
    }

    private Task<HttpResponseMessage> RenovarAsync(string refresh) =>
        factory.CreateClient().PostAsJsonAsync($"{Auth}/refresh", new RefreshRequest(refresh));

    private static async Task<TokenGerado> LerAsync(HttpResponseMessage r)
    {
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        return (await r.Content.ReadFromJsonAsync<TokenGerado>())!;
    }

    private async Task<string> DonoAsync() => (await factory.CriarEmpresaAsync()).Criada.Dono.Email;

    private async Task AlterarAsync(string refresh, Action<SessaoRefresh> acao)
    {
        await using var escopo = factory.Services.CreateAsyncScope();
        var db = escopo.ServiceProvider.GetRequiredService<IPlataformaContext>();
        var hash = SessaoRefresh.HashDe(refresh);
        var sessao = await db.SessoesRefresh.FirstAsync(s => s.TokenHash == hash);
        acao(sessao);
        await db.SaveChangesAsync(CancellationToken.None);
    }

    [Fact]
    public async Task Login_sem_pedir_nao_devolve_refresh_token()
    {
        var token = await LoginAsync(await DonoAsync(), manter: false);
        Assert.Null(token.RefreshToken);
        Assert.Null(token.RefreshExpiraEm);
    }

    [Fact]
    public async Task Login_pedindo_devolve_refresh_token_de_30_dias()
    {
        var token = await LoginAsync(await DonoAsync(), manter: true);
        Assert.False(string.IsNullOrEmpty(token.RefreshToken));
        var dias = (token.RefreshExpiraEm!.Value - DateTime.UtcNow).TotalDays;
        Assert.InRange(dias, 29.9, 30.1);
    }

    [Fact]
    public async Task Admin_nao_recebe_refresh_token()
    {
        var token = await LoginAsync(ApiFactory.AdminEmail, manter: true);
        Assert.Null(token.RefreshToken);
    }

    [Fact]
    public async Task Renovar_troca_os_dois_tokens_e_o_novo_acesso_funciona()
    {
        var login = await LoginAsync(await DonoAsync(), manter: true);

        var novo = await LerAsync(await RenovarAsync(login.RefreshToken!));
        Assert.NotEqual(login.RefreshToken, novo.RefreshToken);

        var http = factory.CreateClient();
        http.DefaultRequestHeaders.Authorization = new("Bearer", novo.Token);
        Assert.Equal(HttpStatusCode.OK, (await http.GetAsync("/api/v1/minha-empresa")).StatusCode);
    }

    [Fact]
    public async Task Token_gasto_logo_em_seguida_so_e_recusado_e_a_sessao_continua()
    {
        var login = await LoginAsync(await DonoAsync(), manter: true);
        var novo = await LerAsync(await RenovarAsync(login.RefreshToken!));

        Assert.Equal(HttpStatusCode.Unauthorized, (await RenovarAsync(login.RefreshToken!)).StatusCode);
        // Duas renovações simultâneas não derrubam a sessão.
        Assert.Equal(HttpStatusCode.OK, (await RenovarAsync(novo.RefreshToken!)).StatusCode);
    }

    [Fact]
    public async Task Reuso_tardio_de_token_gasto_derruba_a_familia_inteira()
    {
        var login = await LoginAsync(await DonoAsync(), manter: true);
        var novo = await LerAsync(await RenovarAsync(login.RefreshToken!));
        await AlterarAsync(login.RefreshToken!, s => s.MarcarUsada(DateTime.UtcNow.AddMinutes(-5)));

        Assert.Equal(HttpStatusCode.Unauthorized, (await RenovarAsync(login.RefreshToken!)).StatusCode);
        // O token que ainda não tinha sido usado também morre: quem o tinha pode ser o ladrão.
        Assert.Equal(HttpStatusCode.Unauthorized, (await RenovarAsync(novo.RefreshToken!)).StatusCode);
    }

    [Fact]
    public async Task Token_vencido_retorna_401()
    {
        var login = await LoginAsync(await DonoAsync(), manter: true);
        await AlterarAsync(login.RefreshToken!, s => typeof(SessaoRefresh).GetProperty(nameof(SessaoRefresh.ExpiraEm))!
            .SetValue(s, DateTime.UtcNow.AddMinutes(-1)));

        Assert.Equal(HttpStatusCode.Unauthorized, (await RenovarAsync(login.RefreshToken!)).StatusCode);
    }

    [Fact]
    public async Task Sair_revoga_a_sessao_e_e_idempotente()
    {
        var login = await LoginAsync(await DonoAsync(), manter: true);
        var http = factory.CreateClient();

        Assert.Equal(HttpStatusCode.NoContent, (await http.PostAsJsonAsync($"{Auth}/sair", new RefreshRequest(login.RefreshToken!))).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await RenovarAsync(login.RefreshToken!)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await http.PostAsJsonAsync($"{Auth}/sair", new RefreshRequest("nao-existe"))).StatusCode);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Refresh_sem_token_retorna_400(string token) =>
        Assert.Equal(HttpStatusCode.BadRequest, (await RenovarAsync(token)).StatusCode);

    [Fact]
    public async Task Token_inventado_retorna_401() =>
        Assert.Equal(HttpStatusCode.Unauthorized, (await RenovarAsync("inventado")).StatusCode);

    [Fact]
    public async Task Usuario_desativado_nao_renova()
    {
        var email = await DonoAsync();
        var login = await LoginAsync(email, manter: true);

        await using (var escopo = factory.Services.CreateAsyncScope())
        {
            var db = escopo.ServiceProvider.GetRequiredService<IPlataformaContext>();
            (await db.Usuarios.FirstAsync(u => u.Email == email)).Desativar();
            await db.SaveChangesAsync(CancellationToken.None);
        }

        Assert.Equal(HttpStatusCode.Unauthorized, (await RenovarAsync(login.RefreshToken!)).StatusCode);
    }

    [Fact]
    public async Task Empresa_suspensa_nao_renova()
    {
        var (_, criada) = await factory.CriarEmpresaAsync();
        var login = await LoginAsync(criada.Dono.Email, manter: true);
        var admin = await factory.CriarAdminAsync();
        (await admin.PostAsync($"/api/v1/empresas/{criada.Empresa.EmpresaId}/suspender", null)).EnsureSuccessStatusCode();

        Assert.NotEqual(HttpStatusCode.OK, (await RenovarAsync(login.RefreshToken!)).StatusCode);
    }

    [Fact]
    public async Task Cliente_tambem_renova_e_continua_cliente()
    {
        var http = factory.CreateClient();
        var telefone = "119" + Random.Shared.Next(10_000_000, 99_999_999);
        (await http.PostAsJsonAsync("/api/v1/clientes/auth/registrar",
            new RegistrarContaRequest("Ana", telefone, ApiFactory.Senha))).EnsureSuccessStatusCode();
        var r = await http.PostAsJsonAsync("/api/v1/clientes/auth/login", new LoginClienteRequest(telefone, ApiFactory.Senha, true));
        var login = (await r.Content.ReadFromJsonAsync<TokenGerado>())!;
        Assert.False(string.IsNullOrEmpty(login.RefreshToken));

        var novo = await LerAsync(await RenovarAsync(login.RefreshToken!));
        http.DefaultRequestHeaders.Authorization = new("Bearer", novo.Token);
        Assert.Equal(HttpStatusCode.OK, (await http.GetAsync("/api/v1/minha-conta")).StatusCode);
    }

    [Fact]
    public async Task Sessao_de_um_usuario_nao_serve_a_outro()
    {
        var a = await LoginAsync(await DonoAsync(), manter: true);
        var b = await LoginAsync(await DonoAsync(), manter: true);

        var renovadoA = await LerAsync(await RenovarAsync(a.RefreshToken!));
        var renovadoB = await LerAsync(await RenovarAsync(b.RefreshToken!));

        // Cada renovação devolve o acesso do próprio dono.
        string Sub(string t) => System.Text.Json.JsonDocument.Parse(
            System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(t.Split('.')[1].Replace('-', '+').Replace('_', '/').PadRight((t.Split('.')[1].Length + 3) / 4 * 4, '=')))).RootElement.GetProperty("sub").GetString()!;
        Assert.NotEqual(Sub(renovadoA.Token), Sub(renovadoB.Token));
    }

    [Fact]
    public async Task Limpeza_apaga_vencidas_e_revogadas_antigas_e_mantem_as_demais()
    {
        var vencida = await LoginAsync(await DonoAsync(), manter: true);
        var revogada = await LoginAsync(await DonoAsync(), manter: true);
        var usadaValida = await LoginAsync(await DonoAsync(), manter: true);
        var recente = await LoginAsync(await DonoAsync(), manter: true);
        var antes = DateTime.UtcNow.AddDays(-(Vezz.Application.Auth.Refresh.LimparSessoesHandler.DiasDeRetencao + 1));

        await AlterarAsync(vencida.RefreshToken!, s => typeof(SessaoRefresh).GetProperty(nameof(SessaoRefresh.ExpiraEm))!
            .SetValue(s, antes));
        await AlterarAsync(revogada.RefreshToken!, s => s.Revogar(antes));
        await AlterarAsync(usadaValida.RefreshToken!, s => s.MarcarUsada(antes));
        await AlterarAsync(recente.RefreshToken!, s => s.Revogar(DateTime.UtcNow.AddDays(-1)));

        await using var escopo = factory.Services.CreateAsyncScope();
        var apagadas = await escopo.ServiceProvider.GetRequiredService<Vezz.Application.Auth.Refresh.LimparSessoesHandler>()
            .HandleAsync(DateTime.UtcNow, CancellationToken.None);
        Assert.True(apagadas >= 2);

        var db = escopo.ServiceProvider.GetRequiredService<IPlataformaContext>();
        async Task<bool> Existe(string refresh)
        {
            var hash = SessaoRefresh.HashDe(refresh);
            return await db.SessoesRefresh.IgnoreQueryFilters().AnyAsync(s => s.TokenHash == hash);
        }
        Assert.False(await Existe(vencida.RefreshToken!));
        Assert.False(await Existe(revogada.RefreshToken!));
        Assert.True(await Existe(usadaValida.RefreshToken!));
        Assert.True(await Existe(recente.RefreshToken!));
    }
}
