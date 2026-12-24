using Vezz.Domain.Agenda;

namespace Vezz.Application.Encaixes;

/// <param name="CabeAgora">Só para quem está aguardando, nas telas do salão: o horário desejado está livre agora.</param>
public record EncaixeResponse(
    string EncaixeId, string ClienteId, string ServicoId, string ServicoNome, decimal Preco, int DuracaoMinutos,
    string ProfissionalId, DateTime InicioDesejado, string? Observacao, StatusEncaixe Status,
    string? AgendamentoId, DateTime CriadoEm, string? ClienteNome = null, bool? CabeAgora = null);

public static class EncaixeMappings
{
    public static EncaixeResponse ParaResponse(this Encaixe e, string? clienteNome = null, bool? cabeAgora = null) => new(
        e.EncaixeId, e.ClienteId, e.ServicoId, e.ServicoNome, e.Preco, e.DuracaoMinutos,
        e.ProfissionalId, e.InicioDesejado, e.Observacao, e.Status, e.AgendamentoId, e.CriadoEm,
        clienteNome, cabeAgora);
}
