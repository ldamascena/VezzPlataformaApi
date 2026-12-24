using Microsoft.Extensions.Logging;
using Microsoft.EntityFrameworkCore;
using Vezz.Application.Abstractions;
using Vezz.Application.Clientes;
using Vezz.Application.Common;
using Vezz.Application.Profissionais;
using Vezz.Domain.Agenda;
using Vezz.Domain.Clientes;
using Vezz.Domain.Common;
using Vezz.Domain.Configuracoes;
using Vezz.Domain.Servicos;

namespace Vezz.Application.Agendamentos;

/// <param name="ProfissionalId">Obrigatório para o dono; o profissional pode omitir (assume a si mesmo).</param>
/// <param name="SoParaUsuarioId">Preenchido quando quem cria é um Profissional: só pode agendar para si.</param>
public record CriarAgendamentoCommand(
    string EmpresaId, string ClienteId, string? ProfissionalId, string ServicoId, DateTime Inicio,
    string? SoParaUsuarioId = null);

/// <summary>Agendamento direto pelo salão.</summary>
public class CriarAgendamentoHandler(
    IEmpresaContextFactory empresas, ProfissionalConsultas profissionais,
    ILogger<CriarAgendamentoHandler> logger)
{
    public async Task<Result<AgendamentoResponse>> HandleAsync(CriarAgendamentoCommand command, CancellationToken ct)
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

        var resultado = Agendamento.Criar(command.ClienteId, profissionalId, servico.ServicoId,
            servico.Nome, servico.Preco, servico.DuracaoMinutos, command.Inicio);
        if (!resultado.Sucesso)
            return resultado.Erro!;

        var conflito = await context.ConflitoAsync(profissionalId, resultado.Valor.Inicio, resultado.Valor.Fim, ct);
        if (conflito is not null)
        {
            var configuracao = await context.Configuracoes.AsNoTracking()
                .FirstOrDefaultAsync(c => c.ConfiguracaoId == ConfiguracaoEmpresa.IdUnico, ct);
            return await context.HorarioOcupadoAsync(conflito, configuracao?.Agenda.PermiteEncaixe ?? false,
                profissionalId, resultado.Valor.Inicio, resultado.Valor.Fim, ct);
        }

        context.Agendamentos.Add(resultado.Valor);
        try
        {
            // A restrição de exclusão do banco impede dois horários sobrepostos.
            await context.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.Sobreposto())
        {
            return AgendaErros.HorarioOcupado;
        }

        logger.LogInformation("Agendamento {AgendamentoId} criado na empresa {EmpresaId}",
            resultado.Valor.AgendamentoId, command.EmpresaId);
        var nomes = await context.NomesDeClientesAsync([command.ClienteId], ct);
        return resultado.Valor.ParaResponse(nomes.GetValueOrDefault(command.ClienteId));
    }
}

public record ListarAgendamentosQuery(
    string EmpresaId, DateTime De, DateTime Ate, string? ProfissionalId, string? ClienteId, int Pagina, int Tamanho,
    StatusAgendamento? Status = null, string? OrdenarPor = null, bool? Decrescente = null);

public class ListarAgendamentosHandler(IEmpresaContextFactory empresas, ILeituraResiliente leitura)
{
    /// <summary>Campos aceitos em ordenarPor; o primeiro é o padrão (do mais antigo para o mais novo).</summary>
    public static readonly string[] Campos = ["inicio", "criadoEm"];

    public async Task<Pagina<AgendamentoResponse>> HandleAsync(ListarAgendamentosQuery query, CancellationToken ct)
    {
        await using var context = empresas.Para(query.EmpresaId);
        var filtro = context.Agendamentos.AsNoTracking()
            .Where(a => a.Inicio >= query.De && a.Inicio < query.Ate);

        // Id fora do formato não existe no banco; filtrar por ele geraria exceção.
        if (query.ProfissionalId is { } profissional)
            filtro = Guid.TryParse(profissional, out _)
                ? filtro.Where(a => a.ProfissionalId == profissional)
                : filtro.Where(a => false);
        if (query.ClienteId is { } cliente)
            filtro = filtro.Where(a => a.ClienteId == cliente);
        if (query.Status is { } status)
            filtro = filtro.Where(a => a.Status == status);

        var campo = query.OrdenarPor ?? Campos[0];
        var decrescente = query.Decrescente ?? campo == "criadoEm";
        var ordenado = campo == "criadoEm"
            ? decrescente ? filtro.OrderByDescending(a => a.CriadoEm) : filtro.OrderBy(a => a.CriadoEm)
            : decrescente ? filtro.OrderByDescending(a => a.Inicio) : filtro.OrderBy(a => a.Inicio);

        var total = await leitura.ExecutarAsync(token => filtro.LongCountAsync(token), ct);
        var itens = await leitura.ExecutarAsync(
            token => ordenado.ThenBy(a => a.AgendamentoId)
                .Skip((query.Pagina - 1) * query.Tamanho).Take(query.Tamanho).ToListAsync(token), ct);

        // Os nomes vêm em uma consulta só. Na lista do app do cliente (filtrada por ele) o nome seria o próprio.
        var nomes = query.ClienteId is null
            ? await leitura.ExecutarAsync(
                token => context.NomesDeClientesAsync(itens.Select(a => a.ClienteId), token), ct)
            : null;

        return new(itens.Select(a => a.ParaResponse(nomes?.GetValueOrDefault(a.ClienteId))).ToList(),
            query.Pagina, query.Tamanho, total);
    }
}

public record AgendamentosEmAbertoResponse(long EmAberto);

/// <summary>Quantos agendamentos da empresa ainda estão marcados: nem concluídos, nem cancelados, nem com falta.</summary>
public class ObterAgendamentosEmAbertoHandler(IEmpresaContextFactory empresas, ILeituraResiliente leitura)
{
    public async Task<AgendamentosEmAbertoResponse> HandleAsync(string empresaId, CancellationToken ct)
    {
        await using var context = empresas.Para(empresaId);
        var total = await leitura.ExecutarAsync(
            token => context.Agendamentos.LongCountAsync(a => a.Status == StatusAgendamento.Marcado, token), ct);
        return new(total);
    }
}

public class ObterAgendamentoHandler(IEmpresaContextFactory empresas, ILeituraResiliente leitura)
{
    public async Task<Result<AgendamentoResponse>> HandleAsync(
        string empresaId, string agendamentoId, CancellationToken ct)
    {
        if (!Guid.TryParse(agendamentoId, out _))
            return AgendaErros.AgendamentoNaoEncontrado;

        await using var context = empresas.Para(empresaId);
        var agendamento = await leitura.ExecutarAsync<Agendamento?>(
            async token => await context.Agendamentos.AsNoTracking()
                .FirstOrDefaultAsync(a => a.AgendamentoId == agendamentoId, token), ct);

        if (agendamento is null)
            return AgendaErros.AgendamentoNaoEncontrado;

        var nomes = await leitura.ExecutarAsync(
            token => context.NomesDeClientesAsync([agendamento.ClienteId], token), ct);
        return agendamento.ParaResponse(nomes.GetValueOrDefault(agendamento.ClienteId));
    }
}

public class EncerrarAgendamentoHandler(IEmpresaContextFactory empresas)
{
    public async Task<Result> HandleAsync(
        string empresaId, string agendamentoId, StatusAgendamento novo, CancellationToken ct)
    {
        if (!Guid.TryParse(agendamentoId, out _))
            return Result.Falha(AgendaErros.AgendamentoNaoEncontrado);

        await using var context = empresas.Para(empresaId);
        var agendamento = await context.Agendamentos
            .FirstOrDefaultAsync(a => a.AgendamentoId == agendamentoId, ct);
        if (agendamento is null)
            return Result.Falha(AgendaErros.AgendamentoNaoEncontrado);

        var resultado = novo switch
        {
            StatusAgendamento.Concluido => agendamento.Concluir(),
            StatusAgendamento.Cancelado => agendamento.Cancelar(),
            StatusAgendamento.NaoCompareceu => agendamento.RegistrarFalta(),
            _ => Result.Falha(AgendaErros.StatusNaoPermite)
        };
        if (!resultado.Sucesso)
            return resultado;

        try
        {
            await context.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            return Result.Falha(AgendaErros.StatusNaoPermite);
        }
        return Result.Ok();
    }
}
