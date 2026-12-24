using Vezz.Application.Abstractions;
using Vezz.Application.Agendamentos;
using Vezz.Domain.Agenda;
using Vezz.Domain.Common;
using Vezz.Domain.Servicos;

namespace Vezz.Application.Encaixes;

/// <summary>Regras de entrada na lista de espera que valem para o app do cliente e para o salão.</summary>
internal static class EncaixeCriacao
{
    /// <summary>Cria o encaixe (sem gravar). O horário precisa estar ocupado e sem outro encaixe aguardando.</summary>
    public static async Task<Result<Encaixe>> CriarAsync(
        IEmpresaContext context, string clienteId, Servico servico, string profissionalId,
        DateTime inicioDesejado, string? observacao, CancellationToken ct)
    {
        var resultado = Encaixe.Criar(clienteId, servico, profissionalId, inicioDesejado, observacao);
        if (!resultado.Sucesso)
            return resultado;
        var encaixe = resultado.Valor;

        // Horário livre: não há o que esperar, o agendamento (ou pedido) normal resolve.
        if (await context.ConflitoAsync(profissionalId, encaixe.InicioDesejado, encaixe.FimDesejado, ct) is null)
            return AgendaErros.HorarioLivre;
        if (await context.EncaixeEmEsperaAsync(profissionalId, encaixe.InicioDesejado, encaixe.FimDesejado, ct))
            return AgendaErros.SemHorarioDisponivel;

        context.Encaixes.Add(encaixe);
        return encaixe;
    }
}
