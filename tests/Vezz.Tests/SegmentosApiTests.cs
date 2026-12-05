using System.Net;
using System.Net.Http.Json;
using System.Text;
using Vezz.Api.Features.Agenda;
using Vezz.Application.Empresas.CriarEmpresa;
using Vezz.Application.Servicos;
using Vezz.Domain.Empresas;

namespace Vezz.Tests;

public class SegmentosApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string Servicos = "/api/v1/minha-empresa/servicos";

    [Fact]
    public async Task Aceita_estabelecimento_e_servico_de_outros_ramos()
    {
        var admin = await factory.CriarAdminAsync();
        var criacao = await admin.PostAsJsonAsync("/api/v1/empresas",
            ApiFactory.NovaEmpresa() with { Segmentos = [Segmento.Automotivo, Segmento.Outros] }, ApiFactory.Json);
        Assert.Equal(HttpStatusCode.Created, criacao.StatusCode);
        var criada = (await criacao.Content.ReadFromJsonAsync<EmpresaCriadaResponse>(ApiFactory.Json))!;
        Assert.Equal([Segmento.Automotivo, Segmento.Outros], criada.Empresa.Segmentos);

        var dono = await factory.EntrarAsync(criada.Dono.Email);
        var resposta = await dono.PostAsJsonAsync(Servicos,
            new ServicoRequest("Troca de óleo", Segmento.Automotivo, 90m, 30), ApiFactory.Json);
        Assert.Equal(HttpStatusCode.Created, resposta.StatusCode);
        var servico = await resposta.Content.ReadFromJsonAsync<ServicoResponse>(ApiFactory.Json);
        Assert.Equal(Segmento.Automotivo, servico!.Segmento);
    }

    [Theory]
    [InlineData("\"Inexistente\"")]
    [InlineData("99")]
    public async Task Recusa_segmento_fora_da_lista(string segmento)
    {
        var (dono, _) = await factory.CriarEmpresaAsync();
        var corpo = new StringContent(
            $$"""{"nome":"Teste","segmento":{{segmento}},"preco":10,"duracaoMinutos":30}""",
            Encoding.UTF8, "application/json");

        var resposta = await dono.PostAsync(Servicos, corpo);

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
    }
}
