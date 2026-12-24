using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Vezz.Api.Features.Agenda;
using Vezz.Api.Features.Clientes;
using Vezz.Api.Features.ContasCliente;
using Vezz.Api.Features.MinhaEmpresa;
using Vezz.Application.Abstractions;
using Vezz.Application.Agendamentos;
using Vezz.Application.Common;
using Vezz.Application.Clientes;
using Vezz.Application.Configuracoes;
using Vezz.Application.Pedidos;
using Vezz.Application.Profissionais;
using Vezz.Application.Servicos;
using Vezz.Domain.Configuracoes;
using Vezz.Domain.Empresas;

namespace Vezz.Tests;

public class AgendaApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string Crm = "/api/v1/minha-empresa";
    private static readonly DateTimeOffset Amanha = new(DateTime.UtcNow.Date.AddDays(1).AddHours(14), TimeSpan.Zero);

    private record Cenario(HttpClient Dono, HttpClient Cliente, string App, string ServicoId, string ProfissionalId);

    private async Task<Cenario> PrepararAsync()
    {
        var (dono, empresa) = await factory.CriarEmpresaAsync();
        (await dono.PutAsJsonAsync($"{Crm}/configuracoes", new AtualizarConfiguracaoRequest(false, true)))
            .EnsureSuccessStatusCode();
        var criacao = await dono.PostAsJsonAsync($"{Crm}/servicos",
            new ServicoRequest("Corte", Segmento.Barbearia, 40m, 30), ApiFactory.Json);
        criacao.EnsureSuccessStatusCode();
        var servico = (await criacao.Content.ReadFromJsonAsync<ServicoResponse>(ApiFactory.Json))!;
        var profissionais = await dono.GetFromJsonAsync<List<ProfissionalResponse>>($"{Crm}/profissionais");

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

        return new(dono, cliente, app, servico.ServicoId, profissionais!.Single().ProfissionalId);
    }

    private static async Task<PedidoResponse> PedirAsync(Cenario c, DateTimeOffset inicio)
    {
        var response = await c.Cliente.PostAsJsonAsync($"{c.App}/pedidos",
            new SolicitarPedidoRequest(c.ServicoId, inicio));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<PedidoResponse>(ApiFactory.Json))!;
    }

    private static Task<HttpResponseMessage> AceitarAsync(Cenario c, string pedidoId) =>
        c.Dono.PostAsJsonAsync($"{Crm}/pedidos/{pedidoId}/aceitar", new AceitarPedidoRequest(c.ProfissionalId));

    [Fact]
    public async Task Pedido_aceito_vira_agendamento_uma_unica_vez()
    {
        var c = await PrepararAsync();
        var pedido = await PedirAsync(c, Amanha);

        var aceite = await AceitarAsync(c, pedido.PedidoId);
        Assert.Equal(HttpStatusCode.OK, aceite.StatusCode);
        var agendamento = await aceite.Content.ReadFromJsonAsync<AgendamentoResponse>(ApiFactory.Json);
        Assert.Equal(pedido.PedidoId, agendamento!.PedidoId);
        Assert.Equal(40m, agendamento.Preco);

        Assert.Equal(HttpStatusCode.Conflict, (await AceitarAsync(c, pedido.PedidoId)).StatusCode);
    }

    [Fact]
    public async Task Horario_sobreposto_retorna_409_ate_o_anterior_ser_cancelado()
    {
        var c = await PrepararAsync();
        var primeiro = await PedirAsync(c, Amanha);
        var segundo = await PedirAsync(c, Amanha.AddMinutes(15));
        var aceite = await AceitarAsync(c, primeiro.PedidoId);
        var agendamento = await aceite.Content.ReadFromJsonAsync<AgendamentoResponse>(ApiFactory.Json);

        Assert.Equal(HttpStatusCode.Conflict, (await AceitarAsync(c, segundo.PedidoId)).StatusCode);

        await c.Dono.PostAsync($"{Crm}/agendamentos/{agendamento!.AgendamentoId}/cancelar", null);
        Assert.Equal(HttpStatusCode.OK, (await AceitarAsync(c, segundo.PedidoId)).StatusCode);
    }

    [Fact]
    public async Task Pedido_fora_do_expediente_e_recusado_e_o_excesso_de_pendentes_e_avisado()
    {
        var c = await PrepararAsync();
        var outroDia = (DayOfWeek)(((int)Amanha.DayOfWeek + 1) % 7);
        var config = new AtualizarConfiguracaoRequest(false, true,
            Agendamento: new AgendamentoRequest(LimitePendentesAviso: 1),
            Horarios: [new HorarioRequest(outroDia, new(9, 0), new(18, 0))]);
        (await c.Dono.PutAsJsonAsync($"{Crm}/configuracoes", config, ApiFactory.Json)).EnsureSuccessStatusCode();

        var fechado = await c.Cliente.PostAsJsonAsync($"{c.App}/pedidos",
            new SolicitarPedidoRequest(c.ServicoId, Amanha));
        Assert.Equal(HttpStatusCode.BadRequest, fechado.StatusCode);

        // Lista vazia retira a restrição; o grupo omitido (agendamento) continua gravado.
        (await c.Dono.PutAsJsonAsync($"{Crm}/configuracoes",
            new AtualizarConfiguracaoRequest(false, true, Horarios: []))).EnsureSuccessStatusCode();
        await PedirAsync(c, Amanha);
        await PedirAsync(c, Amanha.AddHours(1));

        var aviso = await c.Dono.GetFromJsonAsync<AvisoPendentesResponse>($"{Crm}/pedidos/aviso-pendentes");
        Assert.Equal(new AvisoPendentesResponse(2, 1, true), aviso);
    }

    [Fact]
    public async Task Sinal_invalido_retorna_400_e_o_valido_e_devolvido()
    {
        var c = await PrepararAsync();

        var invalido = await c.Dono.PutAsJsonAsync($"{Crm}/configuracoes", new AtualizarConfiguracaoRequest(
            false, true, new SinalRequest(true, TipoSinal.Percentual, 150m)), ApiFactory.Json);
        Assert.Equal(HttpStatusCode.BadRequest, invalido.StatusCode);

        (await c.Dono.PutAsJsonAsync($"{Crm}/configuracoes", new AtualizarConfiguracaoRequest(
            false, true, new SinalRequest(true, TipoSinal.Percentual, 30m)), ApiFactory.Json))
            .EnsureSuccessStatusCode();
        var atual = await c.Dono.GetFromJsonAsync<ConfiguracaoResponse>($"{Crm}/configuracoes", ApiFactory.Json);
        Assert.Equal(new SinalDados(true, TipoSinal.Percentual, 30m), atual!.Sinal);
    }

    private static async Task<AgendamentoResponse> AgendarAsync(Cenario c, DateTimeOffset inicio)
    {
        var pedido = await PedirAsync(c, inicio);
        var aceite = await AceitarAsync(c, pedido.PedidoId);
        Assert.Equal(HttpStatusCode.OK, aceite.StatusCode);
        return (await aceite.Content.ReadFromJsonAsync<AgendamentoResponse>(ApiFactory.Json))!;
    }

    [Fact]
    public async Task Agendamentos_filtram_por_status_e_contam_os_em_aberto()
    {
        var c = await PrepararAsync();
        var primeiro = await AgendarAsync(c, Amanha);
        await AgendarAsync(c, Amanha.AddHours(2));

        var antes = await c.Dono.GetFromJsonAsync<AgendamentosEmAbertoResponse>($"{Crm}/agendamentos/em-aberto");
        Assert.Equal(2, antes!.EmAberto);

        await c.Dono.PostAsync($"{Crm}/agendamentos/{primeiro.AgendamentoId}/cancelar", null);

        var depois = await c.Dono.GetFromJsonAsync<AgendamentosEmAbertoResponse>($"{Crm}/agendamentos/em-aberto");
        Assert.Equal(1, depois!.EmAberto);
        var marcados = await c.Dono.GetFromJsonAsync<Pagina<AgendamentoResponse>>(
            $"{Crm}/agendamentos?status=Marcado", ApiFactory.Json);
        var cancelados = await c.Dono.GetFromJsonAsync<Pagina<AgendamentoResponse>>(
            $"{Crm}/agendamentos?status=Cancelado", ApiFactory.Json);
        Assert.Equal(1, marcados!.Total);
        Assert.Equal(primeiro.AgendamentoId, cancelados!.Itens.Single().AgendamentoId);
        Assert.Equal(HttpStatusCode.BadRequest, (await c.Dono.GetAsync($"{Crm}/agendamentos?status=Inexistente")).StatusCode);
    }

    [Fact]
    public async Task Contagem_em_aberto_exige_login_e_nao_mistura_empresas()
    {
        var c = await PrepararAsync();
        await AgendarAsync(c, Amanha);
        var (outroDono, _) = await factory.CriarEmpresaAsync();

        var outra = await outroDono.GetFromJsonAsync<AgendamentosEmAbertoResponse>($"{Crm}/agendamentos/em-aberto");

        Assert.Equal(0, outra!.EmAberto);
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await factory.CreateClient().GetAsync($"{Crm}/agendamentos/em-aberto")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await c.Cliente.GetAsync($"{Crm}/agendamentos/em-aberto")).StatusCode);
    }

    [Fact]
    public async Task Agendamentos_aceitam_ordenacao_da_lista_fixa_e_recusam_o_resto()
    {
        var c = await PrepararAsync();
        var cedo = await AgendarAsync(c, Amanha);
        var tarde = await AgendarAsync(c, Amanha.AddHours(3));

        var crescente = await c.Dono.GetFromJsonAsync<Pagina<AgendamentoResponse>>($"{Crm}/agendamentos", ApiFactory.Json);
        var decrescente = await c.Dono.GetFromJsonAsync<Pagina<AgendamentoResponse>>(
            $"{Crm}/agendamentos?ordenarPor=inicio&direcao=desc", ApiFactory.Json);

        Assert.Equal([cedo.AgendamentoId, tarde.AgendamentoId], crescente!.Itens.Select(a => a.AgendamentoId));
        Assert.Equal([tarde.AgendamentoId, cedo.AgendamentoId], decrescente!.Itens.Select(a => a.AgendamentoId));
        foreach (var invalido in new[] { "ordenarPor=preco", "ordenarPor=inicio;drop", "direcao=cima" })
            Assert.Equal(HttpStatusCode.BadRequest, (await c.Dono.GetAsync($"{Crm}/agendamentos?{invalido}")).StatusCode);
    }

    [Fact]
    public async Task Pedidos_filtram_por_periodo_e_ordenam_pelo_horario_pedido()
    {
        var c = await PrepararAsync();
        var hoje = await PedirAsync(c, Amanha);
        var depois = await PedirAsync(c, Amanha.AddDays(2));
        var corte = Uri.EscapeDataString(Amanha.AddDays(1).ToString("O"));

        var recentes = await c.Dono.GetFromJsonAsync<Pagina<PedidoResponse>>(
            $"{Crm}/pedidos?de={corte}", ApiFactory.Json);
        var anteriores = await c.Dono.GetFromJsonAsync<Pagina<PedidoResponse>>(
            $"{Crm}/pedidos?ate={corte}", ApiFactory.Json);
        var porHorario = await c.Dono.GetFromJsonAsync<Pagina<PedidoResponse>>(
            $"{Crm}/pedidos?ordenarPor=inicioDesejado&direcao=desc", ApiFactory.Json);

        Assert.Equal(depois.PedidoId, recentes!.Itens.Single().PedidoId);
        Assert.Equal(hoje.PedidoId, anteriores!.Itens.Single().PedidoId);
        Assert.Equal(depois.PedidoId, porHorario!.Itens.First().PedidoId);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await c.Dono.GetAsync($"{Crm}/pedidos?de={corte}&ate={corte}")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await c.Dono.GetAsync($"{Crm}/pedidos?ordenarPor=status")).StatusCode);
    }

    [Fact]
    public async Task Clientes_filtram_por_parte_do_nome_e_ordenam()
    {
        var (dono, _) = await factory.CriarEmpresaAsync();
        foreach (var nome in new[] { "Maria Souza", "Joao Silva", "Zeca Souza" })
            (await dono.PostAsJsonAsync($"{Crm}/clientes",
                new Vezz.Api.Features.Clientes.ClienteRequest(nome, "119" + Random.Shared.Next(10_000_000, 99_999_999))))
                .EnsureSuccessStatusCode();

        var souza = await dono.GetFromJsonAsync<Pagina<Vezz.Application.Clientes.ClienteResumoResponse>>(
            $"{Crm}/clientes?nome=SOUZA&ordenarPor=nome&direcao=desc");
        var curinga = await dono.GetFromJsonAsync<Pagina<Vezz.Application.Clientes.ClienteResumoResponse>>(
            $"{Crm}/clientes?nome=%25");

        Assert.Equal(["Zeca Souza", "Maria Souza"], souza!.Itens.Select(x => x.Nome));
        Assert.Empty(curinga!.Itens);
        Assert.Equal(HttpStatusCode.BadRequest, (await dono.GetAsync($"{Crm}/clientes?ordenarPor=telefone")).StatusCode);
    }

    [Fact]
    public async Task Outro_salao_nao_alcanca_o_pedido()
    {
        var c = await PrepararAsync();
        var (outroDono, _) = await factory.CriarEmpresaAsync();
        var pedido = await PedirAsync(c, Amanha);

        var response = await outroDono.GetAsync($"{Crm}/pedidos/{pedido.PedidoId}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    private record Balcao(
        HttpClient Dono, HttpClient Profissional, string ProfissionalId, string DonoId, string ServicoId, string ClienteId);

    /// <summary>Empresa com dono, um profissional já autenticado, um serviço e um cliente.</summary>
    private async Task<Balcao> PrepararBalcaoAsync()
    {
        var (dono, _) = await factory.CriarEmpresaAsync();
        var criacaoServico = await dono.PostAsJsonAsync($"{Crm}/servicos",
            new ServicoRequest("Corte", Segmento.Barbearia, 40m, 30), ApiFactory.Json);
        var servico = (await criacaoServico.Content.ReadFromJsonAsync<ServicoResponse>(ApiFactory.Json))!;

        var email = $"{Guid.NewGuid():N}@teste.local";
        (await dono.PostAsJsonAsync($"{Crm}/profissionais", new CadastrarProfissionalRequest("Joao", email, ApiFactory.Senha)))
            .EnsureSuccessStatusCode();
        var profissionais = (await dono.GetFromJsonAsync<List<ProfissionalResponse>>($"{Crm}/profissionais"))!;
        var joao = profissionais.Single(p => p.Nome == "Joao");
        var donoId = profissionais.Single(p => p.Nome != "Joao").ProfissionalId;

        var telefone = "119" + Random.Shared.Next(10_000_000, 99_999_999);
        var criacaoCliente = await dono.PostAsJsonAsync($"{Crm}/clientes", new ClienteRequest("Ana", telefone));
        var cliente = (await criacaoCliente.Content.ReadFromJsonAsync<ClienteResponse>())!;

        return new(dono, await factory.EntrarAsync(email), joao.ProfissionalId, donoId, servico.ServicoId, cliente.ClienteId);
    }

    private static CriarAgendamentoRequest Avulso(Balcao c, string? profissionalId, DateTimeOffset inicio) =>
        new(c.ClienteId, profissionalId, c.ServicoId, inicio);

    [Fact]
    public async Task Profissional_cria_agendamento_na_propria_agenda_com_ou_sem_informar_o_id()
    {
        var c = await PrepararBalcaoAsync();

        var semId = await c.Profissional.PostAsJsonAsync($"{Crm}/agendamentos", Avulso(c, null, Amanha));
        var comId = await c.Profissional.PostAsJsonAsync(
            $"{Crm}/agendamentos", Avulso(c, c.ProfissionalId, Amanha.AddHours(2)));

        Assert.Equal(HttpStatusCode.Created, semId.StatusCode);
        Assert.Equal(HttpStatusCode.Created, comId.StatusCode);
        var criado = (await semId.Content.ReadFromJsonAsync<AgendamentoResponse>(ApiFactory.Json))!;
        Assert.Equal(c.ProfissionalId, criado.ProfissionalId);
        Assert.Null(criado.PedidoId);
    }

    [Fact]
    public async Task Profissional_nao_cria_agendamento_para_outro_profissional()
    {
        var c = await PrepararBalcaoAsync();

        var response = await c.Profissional.PostAsJsonAsync($"{Crm}/agendamentos", Avulso(c, c.DonoId, Amanha));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Dono_cria_agendamento_para_qualquer_profissional_e_precisa_informar_qual()
    {
        var c = await PrepararBalcaoAsync();

        var paraJoao = await c.Dono.PostAsJsonAsync($"{Crm}/agendamentos", Avulso(c, c.ProfissionalId, Amanha));
        var semProfissional = await c.Dono.PostAsJsonAsync($"{Crm}/agendamentos", Avulso(c, null, Amanha.AddHours(3)));

        Assert.Equal(HttpStatusCode.Created, paraJoao.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, semProfissional.StatusCode);
    }

    [Fact]
    public async Task Agendamento_avulso_em_horario_ocupado_retorna_409()
    {
        var c = await PrepararBalcaoAsync();
        (await c.Profissional.PostAsJsonAsync($"{Crm}/agendamentos", Avulso(c, null, Amanha))).EnsureSuccessStatusCode();

        var repetido = await c.Dono.PostAsJsonAsync($"{Crm}/agendamentos", Avulso(c, c.ProfissionalId, Amanha));

        Assert.Equal(HttpStatusCode.Conflict, repetido.StatusCode);
        var problema = await repetido.Content.ReadAsStringAsync();
        Assert.Contains("ocupadoInicio", problema);
        Assert.Contains("ocupadoFim", problema);
        Assert.DoesNotContain(c.ClienteId, problema);
    }
}
