using Vezz.Domain.Agenda;
using Vezz.Domain.Empresas;
using Vezz.Domain.Servicos;

namespace Vezz.Tests;

public class AgendaDomainTests
{
    private static readonly DateTime Amanha = DateTime.UtcNow.Date.AddDays(1).AddHours(14);

    [Fact]
    public void Horario_no_passado_ou_quebrado_e_recusado()
    {
        Assert.False(Horario.Valido(DateTime.UtcNow.Date.AddDays(-1)));
        Assert.False(Horario.Valido(Amanha.AddMinutes(3)));
        Assert.True(Horario.Valido(Amanha));
    }

    [Fact]
    public void Pedido_so_e_respondido_uma_vez()
    {
        var servico = Servico.Criar("Corte", null, Segmento.Barbearia, 40m, 30).Valor;
        var pedido = Pedido.Criar("c", servico, null, Amanha, null).Valor;

        Assert.True(pedido.Cancelar().Sucesso);
        Assert.Equal(AgendaErros.StatusNaoPermite, pedido.Aceitar("a").Erro);
    }

    [Theory]
    [InlineData(-1, 30)]
    [InlineData(10.555, 30)]
    [InlineData(10, 7)]
    public void Servico_com_preco_ou_duracao_invalidos_e_recusado(decimal preco, int minutos) =>
        Assert.False(Servico.Criar("Corte", null, Segmento.Barbearia, preco, minutos).Sucesso);
}
