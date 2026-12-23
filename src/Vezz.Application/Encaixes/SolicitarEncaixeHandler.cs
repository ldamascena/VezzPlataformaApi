using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Vezz.Application.Agendamentos;
using Vezz.Application.ContasCliente;
using Vezz.Application.Profissionais;
using Vezz.Domain.Agenda;
using Vezz.Domain.Clientes;
using Vezz.Domain.Common;
using Vezz.Domain.Configuracoes;
using Vezz.Domain.Servicos;

namespace Vezz.Application.Encaixes;

/// <param name="ProfissionalId">Obrigatório: a lista de espera é de uma agenda.</param>
public record SolicitarEncaixeCommand(
    string ContaId, string EmpresaId, string ServicoId, string? ProfissionalId,
    DateTime InicioDesejado, string? Observacao);

/// <summary>O cliente do app entra na lista de espera de um horário que está ocupado.</summary>
public class SolicitarEncaixeHandler(
    AcessoAoSalao acesso, ProfissionalConsultas profissionais, ILogger<SolicitarEncaixeHandler> logger)
{
    public async Task<Result<EncaixeResponse>> HandleAsync(SolicitarEncaixeCommand command, CancellationToken ct)
    {
        var salao = await acesso.AbrirAsync(command.EmpresaId, ct);
        if (!salao.Sucesso)
            return salao.Erro!;
        await using var context = salao.Valor;

        var configuracao = await context.Configuracoes.AsNoTracking()
            .FirstOrDefaultAsync(c => c.ConfiguracaoId == ConfiguracaoEmpresa.IdUnico, ct);
        if (configuracao is not { AceitaAgendamentoOnline: true })
            return AgendaErros.OnlineDesativado;
        if (!configuracao.Agenda.PermiteEncaixe)
            return AgendaErros.EncaixeDesativado;

        // No cadastro vindo do app, o clienteId é o id da conta.
        if (!await context.Clientes.AnyAsync(c => c.ClienteId == command.ContaId, ct))
            return ClienteErros.NaoEncontrado;

        if (!Guid.TryParse(command.ServicoId, out _))
            return ServicoErros.NaoEncontrado;
        var servico = await context.Servicos.AsNoTracking()
            .FirstOrDefaultAsync(s => s.ServicoId == command.ServicoId && s.Ativo, ct);
        if (servico is null)
            return ServicoErros.NaoEncontrado;

        if (string.IsNullOrWhiteSpace(command.ProfissionalId)
            || !await profissionais.ExisteAsync(command.EmpresaId, command.ProfissionalId, ct))
            return AgendaErros.ProfissionalInvalido;

        var agora = DateTime.UtcNow;
        var permitido = configuracao.PermitePedido(command.InicioDesejado, servico.DuracaoMinutos, agora);
        if (!permitido.Sucesso)
            return permitido.Erro!;

        var aguardando = await context.Encaixes.CountAsync(
            e => e.ClienteId == command.ContaId && e.Status == StatusEncaixe.Aguardando && e.InicioDesejado > agora, ct);
        if (aguardando >= Encaixe.MaximoAguardandoPorCliente)
            return AgendaErros.MuitosEncaixes;

        var resultado = Encaixe.Criar(command.ContaId, servico, command.ProfissionalId,
            command.InicioDesejado, command.Observacao);
        if (!resultado.Sucesso)
            return resultado.Erro!;
        var encaixe = resultado.Valor;

        // Horário livre: não há o que esperar, o cliente deve fazer o pedido normal.
        if (await context.ConflitoAsync(encaixe.ProfissionalId, encaixe.InicioDesejado, encaixe.FimDesejado, ct) is null)
            return AgendaErros.HorarioLivre;

        context.Encaixes.Add(encaixe);
        await context.SaveChangesAsync(ct);
        logger.LogInformation("Encaixe {EncaixeId} criado na empresa {EmpresaId}", encaixe.EncaixeId, command.EmpresaId);
        return encaixe.ParaResponse();
    }
}
