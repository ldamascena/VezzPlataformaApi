using Vezz.Domain.Configuracoes;

namespace Vezz.Tests;

public class ConfiguracaoDomainTests
{
    // Segunda-feira. São Paulo está em UTC-3, então 12:00Z são 09:00 no salão.
    private static readonly DateTime Agora = new(2027, 3, 1, 0, 0, 0, DateTimeKind.Utc);

    private static DateTime Utc(int dia, int hora, int minuto = 0) =>
        new(2027, 3, dia, hora, minuto, 0, DateTimeKind.Utc);

    private static HorarioDia Segunda() => HorarioDia.Criar(
        DayOfWeek.Monday, new(9, 0), new(18, 0), new TimeOnly(12, 0), new TimeOnly(13, 0)).Valor;

    private static ConfiguracaoEmpresa ComExpediente()
    {
        var configuracao = ConfiguracaoEmpresa.Padrao();
        Assert.True(configuracao.DefinirHorarios([Segunda()]).Sucesso);
        return configuracao;
    }

    [Theory]
    [InlineData(1, 12, 0, true)]    // 09:00, na abertura
    [InlineData(1, 11, 30, false)]  // 08:30, antes de abrir
    [InlineData(1, 14, 30, false)]  // 11:30, entra no almoço
    [InlineData(1, 16, 0, true)]    // 13:00, volta do almoço
    [InlineData(1, 20, 0, true)]    // 17:00, termina no fechamento
    [InlineData(1, 20, 30, false)]  // 17:30, passa do fechamento
    [InlineData(2, 12, 0, false)]   // terça, fechado
    public void Pedido_precisa_caber_no_expediente(int dia, int hora, int minuto, bool permitido) =>
        Assert.Equal(permitido, ComExpediente().PermitePedido(Utc(dia, hora, minuto), 60, Agora).Sucesso);

    [Fact]
    public void Sem_configuracao_nao_ha_restricao() =>
        Assert.True(ConfiguracaoEmpresa.Padrao().PermitePedido(Utc(2, 3), 60, Agora).Sucesso);

    [Fact]
    public void Antecedencia_minima_e_maxima_sao_respeitadas()
    {
        var configuracao = ConfiguracaoEmpresa.Padrao();
        configuracao.DefinirAgenda(RegrasAgenda.Criar(24, 30, false, null, null).Valor);

        Assert.Equal(ConfiguracaoErros.MuitoEmCimaDaHora,
            configuracao.PermitePedido(Agora.AddHours(23), 30, Agora).Erro);
        Assert.True(configuracao.PermitePedido(Agora.AddHours(25), 30, Agora).Sucesso);
        Assert.Equal(ConfiguracaoErros.MuitoDistante,
            configuracao.PermitePedido(Agora.AddDays(31), 30, Agora).Erro);
    }

    [Theory]
    [InlineData(TipoSinal.Percentual, 30, true)]
    [InlineData(TipoSinal.Percentual, 101, false)]
    [InlineData(TipoSinal.Percentual, 0.5, false)]
    [InlineData(TipoSinal.ValorFixo, 150, true)]
    [InlineData(TipoSinal.ValorFixo, 0, false)]
    [InlineData(TipoSinal.ValorFixo, 10.555, false)]
    public void Sinal_e_validado_pelo_tipo(TipoSinal tipo, decimal valor, bool valido) =>
        Assert.Equal(valido, Sinal.Criar(tipo, valor).Sucesso);

    [Fact]
    public void Regras_invalidas_sao_recusadas()
    {
        Assert.False(RegrasAgenda.Criar(48, 1, false, null, null).Sucesso);
        Assert.False(RegrasAgenda.Criar(null, null, false, 0, null).Sucesso);
        Assert.False(RegrasAgenda.Criar(null, null, false, null, "Marte/Base").Sucesso);
        Assert.False(RegraCancelamento.Criar(-1, false).Sucesso);
        Assert.False(HorarioDia.Criar(DayOfWeek.Monday, new(18, 0), new(9, 0), null, null).Sucesso);
        Assert.False(HorarioDia.Criar(DayOfWeek.Monday, new(9, 0), new(18, 0), new TimeOnly(12, 0), null).Sucesso);
        Assert.False(ConfiguracaoEmpresa.Padrao().DefinirHorarios([Segunda(), Segunda()]).Sucesso);
    }
}
