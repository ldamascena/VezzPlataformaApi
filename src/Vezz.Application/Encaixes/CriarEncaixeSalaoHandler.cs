using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Vezz.Application.Abstractions;
using Vezz.Application.Clientes;
using Vezz.Application.Profissionais;
using Vezz.Domain.Agenda;
using Vezz.Domain.Clientes;
using Vezz.Domain.Common;
using Vezz.Domain.Configuracoes;
using Vezz.Domain.Servicos;

namespace Vezz.Application.Encaixes;

/// <param name="ProfissionalId">Obrigatório para o dono; o profissional pode omitir (assume a si mesmo).</param>
/// <param name="SoParaUsuarioId">Preenchido quando quem cria é um Profissional: só pode usar a própria agenda.</param>
public record CriarEncaixeSalaoCommand(
    string EmpresaId, string ClienteId, string? ProfissionalId, string ServicoId, DateTime InicioDesejado,
    string? Observacao, string? SoParaUsuarioId = null);

/// <summary>O salão coloca um cliente na lista de espera de um horário ocupado.</summary>
public class CriarEncaixeSalaoHandler(
    IEmpresaContextFactory empresas, ProfissionalConsultas profissionais, ILogger<CriarEncaixeSalaoHandler> logger)
{
    public async Task<Result<EncaixeResponse>> HandleAsync(CriarEncaixeSalaoCommand command, CancellationToken ct)
    {
        var profissionalId = command.ProfissionalId;
        if (command.SoParaUsuarioId is { } proprio)
        {
            if (profissionalId is not null && profissionalId != proprio)
                return AgendaErros.ProfissionalSoParaSi;
            profissionalId = proprio;
        }
        if (string.IsNullOrWhiteSpace(profissionalId))
            return AgendaErros.ProfissionalInvalido;

        await using var context = empresas.Para(command.EmpresaId);

        var configuracao = await context.Configuracoes.AsNoTracking()
            .FirstOrDefaultAsync(c => c.ConfiguracaoId == ConfiguracaoEmpresa.IdUnico, ct);
        if (configuracao is not { Agenda.PermiteEncaixe: true })
            return AgendaErros.EncaixeDesativado;

        if (!Guid.TryParse(command.ClienteId, out _)
            || !await context.Clientes.AnyAsync(c => c.ClienteId == command.ClienteId, ct))
            return ClienteErros.NaoEncontrado;

        if (!Guid.TryParse(command.ServicoId, out _))
            return ServicoErros.NaoEncontrado;
        var servico = await context.Servicos.AsNoTracking()
            .FirstOrDefaultAsync(s => s.ServicoId == command.ServicoId && s.Ativo, ct);
        if (servico is null)
            return ServicoErros.NaoEncontrado;

        if (!await profissionais.ExisteAsync(command.EmpresaId, profissionalId, ct))
            return AgendaErros.ProfissionalInvalido;

        var resultado = await EncaixeCriacao.CriarAsync(context, command.ClienteId, servico, profissionalId,
            command.InicioDesejado, command.Observacao, ct);
        if (!resultado.Sucesso)
            return resultado.Erro!;

        await context.SaveChangesAsync(ct);
        logger.LogInformation("Encaixe {EncaixeId} criado pelo salão na empresa {EmpresaId}",
            resultado.Valor.EncaixeId, command.EmpresaId);
        var nomes = await context.NomesDeClientesAsync([command.ClienteId], ct);
        return resultado.Valor.ParaResponse(nomes.GetValueOrDefault(command.ClienteId));
    }
}
