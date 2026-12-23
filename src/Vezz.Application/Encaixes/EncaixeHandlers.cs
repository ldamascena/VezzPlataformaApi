using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Vezz.Application.Abstractions;
using Vezz.Application.Agendamentos;
using Vezz.Application.Clientes;
using Vezz.Application.Common;
using Vezz.Application.Profissionais;
using Vezz.Domain.Agenda;
using Vezz.Domain.Clientes;
using Vezz.Domain.Common;

namespace Vezz.Application.Encaixes;

public record ListarEncaixesQuery(
    string EmpresaId, StatusEncaixe? Status, string? ProfissionalId, string? ClienteId, int Pagina, int Tamanho);

public class ListarEncaixesHandler(IEmpresaContextFactory empresas, ILeituraResiliente leitura)
{
    public async Task<Pagina<EncaixeResponse>> HandleAsync(ListarEncaixesQuery query, CancellationToken ct)
    {
        await using var context = empresas.Para(query.EmpresaId);
        var filtro = context.Encaixes.AsNoTracking();
        if (query.Status is { } status)
            filtro = filtro.Where(e => e.Status == status);
        // Id fora do formato não existe no banco; filtrar por ele geraria exceção.
        if (query.ProfissionalId is { } profissional)
            filtro = Guid.TryParse(profissional, out _)
                ? filtro.Where(e => e.ProfissionalId == profissional)
                : filtro.Where(e => false);
        if (query.ClienteId is { } cliente)
            filtro = filtro.Where(e => e.ClienteId == cliente);

        var total = await leitura.ExecutarAsync(token => filtro.LongCountAsync(token), ct);
        var itens = await leitura.ExecutarAsync(
            token => filtro.OrderBy(e => e.InicioDesejado).ThenBy(e => e.CriadoEm).ThenBy(e => e.EncaixeId)
                .Skip((query.Pagina - 1) * query.Tamanho).Take(query.Tamanho).ToListAsync(token), ct);

        // Na lista do app do cliente (filtrada por ele) o nome seria o próprio.
        var nomes = query.ClienteId is null
            ? await leitura.ExecutarAsync(
                token => context.NomesDeClientesAsync(itens.Select(e => e.ClienteId), token), ct)
            : null;

        // Quem está aguardando mostra se o horário desejado já está livre. Uma consulta para a página toda.
        var aguardando = itens.Where(e => e.Status == StatusEncaixe.Aguardando).ToList();
        var ocupados = new List<Agendamento>();
        if (aguardando.Count > 0)
        {
            var profissionais = aguardando.Select(e => e.ProfissionalId).Distinct().ToList();
            var de = aguardando.Min(e => e.InicioDesejado);
            var ate = aguardando.Max(e => e.FimDesejado);
            ocupados = await leitura.ExecutarAsync(
                token => context.Agendamentos.AsNoTracking()
                    .Where(a => profissionais.Contains(a.ProfissionalId) && a.Status == StatusAgendamento.Marcado
                                && a.Inicio < ate && a.Fim > de)
                    .ToListAsync(token), ct);
        }

        bool Cabe(Encaixe e) => !ocupados.Any(a =>
            a.ProfissionalId == e.ProfissionalId && a.Inicio < e.FimDesejado && a.Fim > e.InicioDesejado);

        return new(itens.Select(e => e.ParaResponse(
                nomes?.GetValueOrDefault(e.ClienteId),
                e.Status == StatusEncaixe.Aguardando ? Cabe(e) : null)).ToList(),
            query.Pagina, query.Tamanho, total);
    }
}

/// <summary>Cancelamento pelo cliente ou pelo salão, somente enquanto aguarda.</summary>
public class CancelarEncaixeHandler(IEmpresaContextFactory empresas)
{
    /// <param name="clienteId">Quando informado, só o encaixe desse cliente é alcançado.</param>
    /// <param name="profissionalId">Quando informado, só o encaixe dessa agenda é alcançado.</param>
    public async Task<Result> HandleAsync(
        string empresaId, string encaixeId, string? clienteId, string? profissionalId, CancellationToken ct)
    {
        if (!Guid.TryParse(encaixeId, out _))
            return Result.Falha(AgendaErros.EncaixeNaoEncontrado);

        await using var context = empresas.Para(empresaId);
        var encaixe = await context.Encaixes.FirstOrDefaultAsync(e => e.EncaixeId == encaixeId, ct);
        if (encaixe is null
            || (clienteId is not null && encaixe.ClienteId != clienteId)
            || (profissionalId is not null && encaixe.ProfissionalId != profissionalId))
            return Result.Falha(AgendaErros.EncaixeNaoEncontrado);

        var resultado = encaixe.Cancelar();
        if (!resultado.Sucesso)
            return resultado;

        try
        {
            await context.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            // Outra ação respondeu o encaixe nesse meio-tempo.
            return Result.Falha(AgendaErros.StatusNaoPermite);
        }
        return Result.Ok();
    }
}

/// <param name="SoParaUsuarioId">Preenchido quando quem promove é um Profissional: só a própria agenda.</param>
public record PromoverEncaixeCommand(string EmpresaId, string EncaixeId, string? SoParaUsuarioId = null);

/// <summary>O salão transforma o encaixe em agendamento quando o horário desejado ficou livre.</summary>
public class PromoverEncaixeHandler(
    IEmpresaContextFactory empresas, ProfissionalConsultas profissionais, ILogger<PromoverEncaixeHandler> logger)
{
    public async Task<Result<AgendamentoResponse>> HandleAsync(PromoverEncaixeCommand command, CancellationToken ct)
    {
        if (!Guid.TryParse(command.EncaixeId, out _))
            return AgendaErros.EncaixeNaoEncontrado;

        await using var context = empresas.Para(command.EmpresaId);
        var encaixe = await context.Encaixes.FirstOrDefaultAsync(e => e.EncaixeId == command.EncaixeId, ct);
        if (encaixe is null || (command.SoParaUsuarioId is not null && encaixe.ProfissionalId != command.SoParaUsuarioId))
            return AgendaErros.EncaixeNaoEncontrado;
        if (encaixe.Status != StatusEncaixe.Aguardando)
            return AgendaErros.StatusNaoPermite;

        if (!await profissionais.ExisteAsync(command.EmpresaId, encaixe.ProfissionalId, ct))
            return AgendaErros.ProfissionalInvalido;
        if (!await context.Clientes.AnyAsync(c => c.ClienteId == encaixe.ClienteId, ct))
            return ClienteErros.NaoEncontrado;

        var resultado = Agendamento.Criar(encaixe.ClienteId, encaixe.ProfissionalId, encaixe.ServicoId,
            encaixe.ServicoNome, encaixe.Preco, encaixe.DuracaoMinutos, encaixe.InicioDesejado);
        if (!resultado.Sucesso)
            return resultado.Erro!;
        var agendamento = resultado.Valor;

        var conflito = await context.ConflitoAsync(encaixe.ProfissionalId, agendamento.Inicio, agendamento.Fim, ct);
        if (conflito is not null)
            return AgendaConsultas.HorarioOcupadoCom(conflito);

        // O Add gera o agendamentoId, que o encaixe guarda.
        context.Agendamentos.Add(agendamento);
        var atendido = encaixe.Atender(agendamento.AgendamentoId);
        if (!atendido.Sucesso)
            return atendido.Erro!;

        try
        {
            // Agendamento e encaixe na mesma transação: ou os dois são gravados, ou nenhum.
            await context.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            return AgendaErros.StatusNaoPermite;
        }
        catch (DbUpdateException ex) when (ex.Sobreposto())
        {
            return AgendaErros.HorarioOcupado;
        }

        logger.LogInformation("Encaixe {EncaixeId} promovido: agendamento {AgendamentoId}",
            encaixe.EncaixeId, agendamento.AgendamentoId);
        var nomes = await context.NomesDeClientesAsync([encaixe.ClienteId], ct);
        return agendamento.ParaResponse(nomes.GetValueOrDefault(encaixe.ClienteId));
    }
}
