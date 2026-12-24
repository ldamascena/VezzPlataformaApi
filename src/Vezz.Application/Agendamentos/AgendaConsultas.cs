using Microsoft.EntityFrameworkCore;
using Vezz.Application.Abstractions;
using Vezz.Domain.Agenda;
using Vezz.Domain.Common;

namespace Vezz.Application.Agendamentos;

public static class AgendaConsultas
{
    /// <summary>
    /// Procura o agendamento marcado do profissional que se sobrepõe a [inicio, fim). Devolve null se o horário está livre.
    /// A restrição do banco continua valendo contra gravações simultâneas.
    /// </summary>
    public static Task<Agendamento?> ConflitoAsync(
        this IEmpresaContext context, string profissionalId, DateTime inicio, DateTime fim, CancellationToken ct) =>
        context.Agendamentos.AsNoTracking()
            .Where(a => a.ProfissionalId == profissionalId && a.Status == StatusAgendamento.Marcado
                        && a.Inicio < fim && a.Fim > inicio)
            .OrderBy(a => a.Inicio)
            .FirstOrDefaultAsync(ct);

    /// <summary>O erro de horário ocupado, com o intervalo que está ocupado (sem dados do cliente).</summary>
    /// <param name="encaixeDisponivel">O estabelecimento aceita encaixe: o cliente pode entrar na lista de espera.</param>
    public static Erro HorarioOcupadoCom(Agendamento ocupante, bool encaixeDisponivel = false) => AgendaErros.HorarioOcupado with
    {
        Extensoes = new Dictionary<string, object?>
        {
            ["ocupadoInicio"] = ocupante.Inicio,
            ["ocupadoFim"] = ocupante.Fim,
            ["encaixeDisponivel"] = encaixeDisponivel
        }
    };
}
