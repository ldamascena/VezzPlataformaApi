using Microsoft.Extensions.Logging;
using Microsoft.EntityFrameworkCore;
using Vezz.Application.Abstractions;
using Vezz.Application.Agendamentos;
using Vezz.Application.ContasCliente;
using Vezz.Application.Profissionais;
using Vezz.Domain.Agenda;
using Vezz.Domain.Clientes;
using Vezz.Domain.Common;
using Vezz.Domain.Configuracoes;
using Vezz.Domain.Servicos;

namespace Vezz.Application.Pedidos;

public record SolicitarPedidoCommand(
    string ContaId, string EmpresaId, string ServicoId, string? ProfissionalId,
    DateTime InicioDesejado, string? Observacao);

/// <summary>Pedido feito pelo cliente no aplicativo.</summary>
public class SolicitarPedidoHandler(
    AcessoAoSalao acesso, ProfissionalConsultas profissionais, ILogger<SolicitarPedidoHandler> logger)
{
    public async Task<Result<PedidoResponse>> HandleAsync(SolicitarPedidoCommand command, CancellationToken ct)
    {
        var salao = await acesso.AbrirAsync(command.EmpresaId, ct);
        if (!salao.Sucesso)
            return salao.Erro!;
        await using var context = salao.Valor;

        var configuracao = await context.Configuracoes.AsNoTracking()
            .FirstOrDefaultAsync(c => c.ConfiguracaoId == ConfiguracaoEmpresa.IdUnico, ct);
        if (configuracao is not { AceitaAgendamentoOnline: true })
            return AgendaErros.OnlineDesativado;

        // No cadastro vindo do app, o clienteId é o id da conta.
        if (!await context.Clientes.AnyAsync(c => c.ClienteId == command.ContaId, ct))
            return ClienteErros.NaoEncontrado;

        if (!Guid.TryParse(command.ServicoId, out _))
            return ServicoErros.NaoEncontrado;
        var servico = await context.Servicos.AsNoTracking()
            .FirstOrDefaultAsync(s => s.ServicoId == command.ServicoId && s.Ativo, ct);
        if (servico is null)
            return ServicoErros.NaoEncontrado;

        if (command.ProfissionalId is { } profissional
            && !await profissionais.ExisteAsync(command.EmpresaId, profissional, ct))
            return AgendaErros.ProfissionalInvalido;

        var agora = DateTime.UtcNow;
        var permitido = configuracao.PermitePedido(command.InicioDesejado, servico.DuracaoMinutos, agora);
        if (!permitido.Sucesso)
            return permitido.Erro!;

        // Com encaixe ligado, o cliente é avisado do horário ocupado antes de pedir e pode entrar na lista de espera.
        if (configuracao.Agenda.PermiteEncaixe && command.ProfissionalId is { } agenda)
        {
            var fim = command.InicioDesejado.AddMinutes(servico.DuracaoMinutos);
            var conflito = await context.ConflitoAsync(agenda, command.InicioDesejado, fim, ct);
            if (conflito is not null)
                return await context.HorarioOcupadoAsync(conflito, true, agenda, command.InicioDesejado, fim, ct);
        }

        var pendentes = await context.Pedidos.CountAsync(
            p => p.ClienteId == command.ContaId && p.Status == StatusPedido.Pendente && p.InicioDesejado > agora, ct);
        if (pendentes >= Pedido.MaximoPendentesPorCliente)
            return AgendaErros.MuitosPendentes;

        var resultado = Pedido.Criar(command.ContaId, servico, command.ProfissionalId,
            command.InicioDesejado, command.Observacao);
        if (!resultado.Sucesso)
            return resultado.Erro!;

        context.Pedidos.Add(resultado.Valor);
        await context.SaveChangesAsync(ct);
        logger.LogInformation("Pedido {PedidoId} criado na empresa {EmpresaId}",
            resultado.Valor.PedidoId, command.EmpresaId);
        return resultado.Valor.ParaResponse();
    }
}
