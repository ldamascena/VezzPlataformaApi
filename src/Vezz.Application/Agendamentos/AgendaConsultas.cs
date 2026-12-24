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

    /// <summary>Há encaixe aguardando do profissional cujo horário desejado se sobrepõe a [inicio, fim)?</summary>
    public static async Task<bool> EncaixeEmEsperaAsync(
        this IEmpresaContext context, string profissionalId, DateTime inicio, DateTime fim, CancellationToken ct)
    {
        // O fim do encaixe depende da duração gravada nele: a janela de um dia traz os candidatos
        // e a comparação final é feita aqui, sem depender da tradução de soma de datas para SQL.
        var janela = inicio.AddDays(-1);
        var candidatos = await context.Encaixes.AsNoTracking()
            .Where(e => e.ProfissionalId == profissionalId && e.Status == StatusEncaixe.Aguardando
                        && e.InicioDesejado < fim && e.InicioDesejado > janela)
            .ToListAsync(ct);
        return candidatos.Any(e => e.FimDesejado > inicio);
    }

    /// <summary>
    /// O erro de horário ocupado, com o intervalo ocupado (sem dados do cliente). Com encaixe ligado, diz se o
    /// cliente pode entrar na lista de espera ou se o horário já tem encaixe aguardando (sem horário disponível).
    /// </summary>
    public static async Task<Erro> HorarioOcupadoAsync(
        this IEmpresaContext context, Agendamento ocupante, bool permiteEncaixe,
        string profissionalId, DateTime inicio, DateTime fim, CancellationToken ct)
    {
        var emEspera = permiteEncaixe && await context.EncaixeEmEsperaAsync(profissionalId, inicio, fim, ct);
        return HorarioOcupadoCom(ocupante, encaixeDisponivel: permiteEncaixe && !emEspera, encaixeEmEspera: emEspera);
    }

    /// <param name="encaixeDisponivel">O estabelecimento aceita encaixe e o cliente pode entrar na lista de espera.</param>
    /// <param name="encaixeEmEspera">Já há um encaixe aguardando nesse horário: não há horário disponível.</param>
    public static Erro HorarioOcupadoCom(Agendamento ocupante, bool encaixeDisponivel = false, bool encaixeEmEspera = false) =>
        AgendaErros.HorarioOcupado with
        {
            Extensoes = new Dictionary<string, object?>
            {
                ["ocupadoInicio"] = ocupante.Inicio,
                ["ocupadoFim"] = ocupante.Fim,
                ["encaixeDisponivel"] = encaixeDisponivel,
                ["encaixeEmEspera"] = encaixeEmEspera
            }
        };
}
