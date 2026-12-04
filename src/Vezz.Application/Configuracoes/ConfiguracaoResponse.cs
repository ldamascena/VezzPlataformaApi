using Vezz.Domain.Common;
using Vezz.Domain.Configuracoes;

namespace Vezz.Application.Configuracoes;

public record SinalDados(bool Ativo, TipoSinal? Tipo = null, decimal? Valor = null);

public record AgendamentoDados(
    int? AntecedenciaMinimaHoras = null, int? AntecedenciaMaximaDias = null, bool PermiteEncaixe = false,
    int? LimitePendentesAviso = null, string? FusoHorario = null);

public record CancelamentoDados(int? PrazoHoras = null, bool RetemSinal = false);

public record HorarioDados(
    DayOfWeek DiaSemana, TimeOnly Abre, TimeOnly Fecha,
    TimeOnly? IntervaloInicio = null, TimeOnly? IntervaloFim = null);

public record ConfiguracaoResponse(
    bool EmiteNotaFiscal, bool AceitaAgendamentoOnline, SinalDados Sinal, AgendamentoDados Agendamento,
    CancelamentoDados Cancelamento, IReadOnlyList<HorarioDados> Horarios);

public static class ConfiguracaoMappings
{
    public static ConfiguracaoResponse ParaResponse(this ConfiguracaoEmpresa c) => new(
        c.EmiteNotaFiscal,
        c.AceitaAgendamentoOnline,
        c.Sinal is { } sinal ? new SinalDados(true, sinal.Tipo, sinal.Valor) : new SinalDados(false),
        new AgendamentoDados(c.Agenda.AntecedenciaMinimaHoras, c.Agenda.AntecedenciaMaximaDias,
            c.Agenda.PermiteEncaixe, c.Agenda.LimitePendentesAviso, c.Agenda.FusoHorario),
        new CancelamentoDados(c.Cancelamento.PrazoHoras, c.Cancelamento.RetemSinal),
        c.Horarios.Select(h => new HorarioDados(
            h.DiaSemana, h.Abre, h.Fecha, h.IntervaloInicio, h.IntervaloFim)).ToList());

    /// <summary>Grupo nulo mantém o que já está gravado; grupo informado substitui o anterior inteiro.</summary>
    public static Result Aplicar(
        this ConfiguracaoEmpresa configuracao, SinalDados? sinal, AgendamentoDados? agendamento,
        CancelamentoDados? cancelamento, IReadOnlyList<HorarioDados>? horarios)
    {
        if (sinal is { Ativo: false })
            configuracao.DefinirSinal(null);
        else if (sinal is not null)
        {
            var novo = Sinal.Criar(sinal.Tipo, sinal.Valor);
            if (!novo.Sucesso)
                return Result.Falha(novo.Erro!);
            configuracao.DefinirSinal(novo.Valor);
        }

        if (agendamento is { } a)
        {
            var regras = RegrasAgenda.Criar(a.AntecedenciaMinimaHoras, a.AntecedenciaMaximaDias,
                a.PermiteEncaixe, a.LimitePendentesAviso, a.FusoHorario);
            if (!regras.Sucesso)
                return Result.Falha(regras.Erro!);
            configuracao.DefinirAgenda(regras.Valor);
        }

        if (cancelamento is not null)
        {
            var regra = RegraCancelamento.Criar(cancelamento.PrazoHoras, cancelamento.RetemSinal);
            if (!regra.Sucesso)
                return Result.Falha(regra.Erro!);
            configuracao.DefinirCancelamento(regra.Valor);
        }

        if (horarios is null)
            return Result.Ok();

        var dias = new List<HorarioDia>();
        foreach (var h in horarios)
        {
            var dia = HorarioDia.Criar(h.DiaSemana, h.Abre, h.Fecha, h.IntervaloInicio, h.IntervaloFim);
            if (!dia.Sucesso)
                return Result.Falha(dia.Erro!);
            dias.Add(dia.Valor);
        }
        return configuracao.DefinirHorarios(dias);
    }
}
