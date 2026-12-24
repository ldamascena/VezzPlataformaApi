using System.Text.Json.Serialization;
using Vezz.Api.Common;
using Vezz.Application.Agendamentos;
using Vezz.Application.Encaixes;
using Vezz.Application.Pedidos;
using Vezz.Application.Servicos;
using Vezz.Domain.Empresas;
using Vezz.Domain.Servicos;

namespace Vezz.Api.Features.Agenda;

public record ServicoRequest(
    string Nome, Segmento Segmento, decimal? Preco, int DuracaoMinutos, string? Descricao = null, bool? Ativo = null);

public record CriarAgendamentoRequest(
    string ClienteId, string? ProfissionalId, string ServicoId,
    [property: JsonConverter(typeof(DataHoraComFusoConverter))] DateTimeOffset Inicio);

public record SolicitarPedidoRequest(
    string ServicoId, DateTimeOffset InicioDesejado, string? ProfissionalId = null, string? Observacao = null);

public record SolicitarEncaixeRequest(
    string ServicoId, string ProfissionalId, DateTimeOffset InicioDesejado, string? Observacao = null);

public record CriarEncaixeSalaoRequest(
    string ClienteId, string? ProfissionalId, string ServicoId,
    [property: JsonConverter(typeof(DataHoraComFusoConverter))] DateTimeOffset InicioDesejado, string? Observacao = null);

public record AceitarPedidoRequest(string? ProfissionalId = null, DateTimeOffset? Inicio = null);

public record RecusarPedidoRequest(string? Motivo = null);

public static class AgendaRequestMappings
{
    public static DadosServico ParaDados(this ServicoRequest r) =>
        new(r.Nome, r.Descricao, r.Segmento, r.Preco!.Value, r.DuracaoMinutos);

    public static CriarAgendamentoCommand ParaCommand(
        this CriarAgendamentoRequest r, string empresaId, string? soParaUsuarioId = null) =>
        new(empresaId, r.ClienteId, r.ProfissionalId, r.ServicoId, r.Inicio.UtcDateTime, soParaUsuarioId);

    public static SolicitarPedidoCommand ParaCommand(
        this SolicitarPedidoRequest r, string contaId, string empresaId) =>
        new(contaId, empresaId, r.ServicoId, r.ProfissionalId, r.InicioDesejado.UtcDateTime, r.Observacao);

    public static SolicitarEncaixeCommand ParaCommand(
        this SolicitarEncaixeRequest r, string contaId, string empresaId) =>
        new(contaId, empresaId, r.ServicoId, r.ProfissionalId, r.InicioDesejado.UtcDateTime, r.Observacao);

    public static CriarEncaixeSalaoCommand ParaCommand(
        this CriarEncaixeSalaoRequest r, string empresaId, string? soParaUsuarioId = null) =>
        new(empresaId, r.ClienteId, r.ProfissionalId, r.ServicoId, r.InicioDesejado.UtcDateTime, r.Observacao, soParaUsuarioId);

    public static AceitarPedidoCommand ParaCommand(
        this AceitarPedidoRequest r, string empresaId, string pedidoId) =>
        new(empresaId, pedidoId, r.ProfissionalId, r.Inicio?.UtcDateTime);
}

public class ServicoValidador : IValidador<ServicoRequest>
{
    public IEnumerable<(string Campo, string Mensagem)> Validar(ServicoRequest request)
    {
        if (request.Preco is null)
        {
            yield return ("Preco", "Campo obrigatório.");
            yield break;
        }

        var resultado = Servico.Criar(request.Nome, request.Descricao, request.Segmento,
            request.Preco.Value, request.DuracaoMinutos);
        if (!resultado.Sucesso)
            yield return ("Servico", resultado.Erro!.Mensagem);
    }
}

public class CriarAgendamentoValidador : IValidador<CriarAgendamentoRequest>
{
    public IEnumerable<(string Campo, string Mensagem)> Validar(CriarAgendamentoRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.ClienteId)) yield return ("ClienteId", "Campo obrigatório.");
        if (string.IsNullOrWhiteSpace(request.ServicoId)) yield return ("ServicoId", "Campo obrigatório.");
        if (request.Inicio == default) yield return ("Inicio", "Campo obrigatório.");
    }
}

public class CriarEncaixeSalaoValidador : IValidador<CriarEncaixeSalaoRequest>
{
    public IEnumerable<(string Campo, string Mensagem)> Validar(CriarEncaixeSalaoRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.ClienteId)) yield return ("ClienteId", "Campo obrigatório.");
        if (string.IsNullOrWhiteSpace(request.ServicoId)) yield return ("ServicoId", "Campo obrigatório.");
        if (request.InicioDesejado == default) yield return ("InicioDesejado", "Campo obrigatório.");
        if (request.Observacao?.Length > 500) yield return ("Observacao", "No máximo 500 caracteres.");
    }
}

public record AvisarAtrasoRequest(int Minutos);

public class AvisarAtrasoValidador : IValidador<AvisarAtrasoRequest>
{
    public IEnumerable<(string Campo, string Mensagem)> Validar(AvisarAtrasoRequest request)
    {
        if (request.Minutos is < 5 or > 60 || request.Minutos % 5 != 0)
            yield return ("Minutos", "Informe de 5 a 60 minutos, de 5 em 5.");
    }
}

public class SolicitarEncaixeValidador : IValidador<SolicitarEncaixeRequest>
{
    public IEnumerable<(string Campo, string Mensagem)> Validar(SolicitarEncaixeRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.ServicoId)) yield return ("ServicoId", "Campo obrigatório.");
        if (string.IsNullOrWhiteSpace(request.ProfissionalId)) yield return ("ProfissionalId", "Campo obrigatório.");
        if (request.InicioDesejado == default) yield return ("InicioDesejado", "Campo obrigatório.");
        if (request.Observacao?.Length > 500) yield return ("Observacao", "No máximo 500 caracteres.");
    }
}

public class SolicitarPedidoValidador : IValidador<SolicitarPedidoRequest>
{
    public IEnumerable<(string Campo, string Mensagem)> Validar(SolicitarPedidoRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.ServicoId)) yield return ("ServicoId", "Campo obrigatório.");
        if (request.InicioDesejado == default) yield return ("InicioDesejado", "Campo obrigatório.");
        if (request.Observacao?.Length > 500) yield return ("Observacao", "No máximo 500 caracteres.");
    }
}
