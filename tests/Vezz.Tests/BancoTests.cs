using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Vezz.Application.Abstractions;
using Vezz.Domain.Agenda;
using Vezz.Domain.Clientes;
using Vezz.Domain.Configuracoes;
using Vezz.Domain.Empresas;
using Vezz.Domain.Servicos;

namespace Vezz.Tests;

/// <summary>O que só o PostgreSQL de verdade comprova: mapeamento e restrições.</summary>
public class BancoTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static readonly CancellationToken Ct = CancellationToken.None;
    private static readonly DateTime Amanha = DateTime.UtcNow.Date.AddDays(1).AddHours(14);

    private IEmpresaContextFactory Bancos => factory.Services.GetRequiredService<IEmpresaContextFactory>();

    private async Task<string> NovaEmpresaAsync() => (await factory.CriarEmpresaAsync()).Criada.Empresa.EmpresaId;

    [Theory]
    // Um CNPJ por caso: o documento é único no banco central.
    [InlineData("11222333000181", -23.55, -46.63)]
    [InlineData("11444777000161", null, null)]
    public async Task Empresa_volta_do_banco_com_os_objetos_internos(string cnpj, double? latitude, double? longitude)
    {
        _ = factory.CreateClient();
        var endereco = EnderecoTests.Valido(latitude, longitude);
        var juridica = DadosPessoaJuridica.Criar("Studio LTDA", null, "123", "Maria Silva", "52998224725").Valor;
        var empresa = Empresa.Criar("Studio", cnpj, $"{Guid.NewGuid():N}@teste.local", "11999990000",
            [Segmento.Barbearia, Segmento.Estetica], TipoPessoa.Juridica, endereco, pessoaJuridica: juridica).Valor;

        await using (var escopo = factory.Services.CreateAsyncScope())
        {
            var context = escopo.ServiceProvider.GetRequiredService<IPlataformaContext>();
            context.Empresas.Add(empresa);
            await context.SaveChangesAsync(Ct);
        }

        await using var outro = factory.Services.CreateAsyncScope();
        var lida = await outro.ServiceProvider.GetRequiredService<IPlataformaContext>()
            .Empresas.AsNoTracking().FirstAsync(e => e.Documento == empresa.Documento);

        Assert.Equal([Segmento.Barbearia, Segmento.Estetica], lida.Segmentos);
        Assert.Equal("52998224725", lida.PessoaJuridica!.ResponsavelCpf.Valor);
        Assert.Null(lida.PessoaFisica);
        Assert.Equal("01001000", lida.Endereco!.Cep);
        Assert.Equal(endereco.Localizacao, lida.Endereco.Localizacao);
        Assert.NotEqual(default, lida.CriadoEm);
    }

    [Fact]
    public async Task Banco_da_empresa_tem_o_nome_gravado_no_cadastro()
    {
        var empresaId = await NovaEmpresaAsync();
        await using var escopo = factory.Services.CreateAsyncScope();
        var empresa = await escopo.ServiceProvider.GetRequiredService<IPlataformaContext>()
            .Empresas.AsNoTracking().FirstAsync(e => e.EmpresaId == empresaId);
        var prefixo = factory.Services.GetRequiredService<IConfiguration>()["Postgres:PrefixoBancoEmpresa"];

        await using var context = Bancos.Para(empresaId);
        var banco = ((DbContext)context).Database.GetDbConnection().Database;

        Assert.StartsWith("studio_teste_", empresa.NomeBanco);
        Assert.Equal(prefixo + empresa.NomeBanco, banco);
        Assert.True(await ((DbContext)context).Database.CanConnectAsync());
    }

    [Fact]
    public async Task Configuracao_e_gravada_lida_e_auditada()
    {
        var empresaId = await NovaEmpresaAsync();
        var configuracao = ConfiguracaoEmpresa.Padrao();
        configuracao.DefinirSinal(Sinal.Criar(TipoSinal.ValorFixo, 20.5m).Valor);
        configuracao.DefinirAgenda(RegrasAgenda.Criar(2, 60, true, 10, null).Valor);
        configuracao.DefinirCancelamento(RegraCancelamento.Criar(24, true).Valor);
        configuracao.DefinirHorarios([HorarioDia.Criar(
            DayOfWeek.Monday, new(9, 0), new(18, 0), new TimeOnly(12, 0), new TimeOnly(13, 0)).Valor]);

        await using (var context = Bancos.Para(empresaId))
        {
            context.Configuracoes.Add(configuracao);
            await context.SaveChangesAsync(Ct);
        }

        await using (var context = Bancos.Para(empresaId))
        {
            var lida = await context.Configuracoes.FirstAsync();
            Assert.Equal(configuracao.Sinal, lida.Sinal);
            Assert.Equal(configuracao.Agenda, lida.Agenda);
            Assert.Equal(configuracao.Cancelamento, lida.Cancelamento);
            Assert.Equal(configuracao.Horarios, lida.Horarios);
            Assert.Null(lida.AtualizadoEm);

            // Mudar só um objeto interno também grava e registra a auditoria.
            lida.DefinirSinal(null);
            await context.SaveChangesAsync(Ct);
        }

        await using var final = Bancos.Para(empresaId);
        var semSinal = await final.Configuracoes.AsNoTracking().FirstAsync();
        Assert.Null(semSinal.Sinal);
        Assert.NotNull(semSinal.AtualizadoEm);
    }

    private async Task<(string EmpresaId, string ClienteId, string ServicoId)> PrepararAgendaAsync()
    {
        var empresaId = await NovaEmpresaAsync();
        var cliente = Cliente.CriarNoBalcao(DadosPessoais.Criar("Ana", "11988887777", null, null).Valor);
        var servico = Servico.Criar("Corte", null, Segmento.Barbearia, 40m, 30).Valor;
        await using var context = Bancos.Para(empresaId);
        context.Clientes.Add(cliente);
        context.Servicos.Add(servico);
        await context.SaveChangesAsync(Ct);
        return (empresaId, cliente.ClienteId, servico.ServicoId);
    }

    [Fact]
    public async Task Banco_impede_horarios_sobrepostos_do_mesmo_profissional()
    {
        var (empresaId, clienteId, servicoId) = await PrepararAgendaAsync();
        var profissional = Guid.NewGuid().ToString();

        async Task<Agendamento> MarcarAsync(DateTime inicio, string quem)
        {
            var agendamento = Agendamento.Criar(clienteId, quem, servicoId, "Corte", 40m, 30, inicio).Valor;
            await using var context = Bancos.Para(empresaId);
            context.Agendamentos.Add(agendamento);
            await context.SaveChangesAsync(Ct);
            return agendamento;
        }

        var primeiro = await MarcarAsync(Amanha, profissional);

        var falha = await Assert.ThrowsAsync<DbUpdateException>(() => MarcarAsync(Amanha.AddMinutes(25), profissional));
        Assert.Equal("23P01", ((DbException)falha.InnerException!).SqlState);
        // Encostado no fim, ou com outro profissional, pode.
        await MarcarAsync(Amanha.AddMinutes(30), profissional);
        await MarcarAsync(Amanha, Guid.NewGuid().ToString());

        // Cancelado libera o horário.
        await using (var context = Bancos.Para(empresaId))
        {
            var atual = await context.Agendamentos.FirstAsync(a => a.AgendamentoId == primeiro.AgendamentoId);
            atual.Cancelar();
            await context.SaveChangesAsync(Ct);
        }
        await MarcarAsync(Amanha, profissional);
    }

    [Fact]
    public async Task Gravacao_sobre_registro_alterado_por_outro_e_recusada()
    {
        var (empresaId, clienteId, _) = await PrepararAgendaAsync();
        await using var salao = Bancos.Para(empresaId);
        await using var app = Bancos.Para(empresaId);
        var peloSalao = await salao.Clientes.FirstAsync(c => c.ClienteId == clienteId);
        var peloApp = await app.Clientes.FirstAsync(c => c.ClienteId == clienteId);

        peloApp.DefinirAlergias("Acetona", true);
        await app.SaveChangesAsync(Ct);
        peloSalao.DefinirObservacoes("prefere manhã");

        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => salao.SaveChangesAsync(Ct));
    }
}
