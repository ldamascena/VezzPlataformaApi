using Microsoft.EntityFrameworkCore;
using Vezz.Application.Abstractions;
using Vezz.Application.ContasCliente;
using Vezz.Domain.Agenda;
using Vezz.Domain.Common;
using Vezz.Domain.Configuracoes;
using Vezz.Domain.Empresas;

namespace Vezz.Application.Agendamentos;

/// <summary>Quanto depois do início o cliente ainda pode cancelar ou avisar atraso (ex.: já a caminho).</summary>
internal static class AcoesDoCliente
{
    public static readonly TimeSpan Tolerancia = TimeSpan.FromMinutes(30);

    /// <summary>Só alcança o agendamento do próprio cliente: o de outra pessoa responde como inexistente.</summary>
    public static async Task<Agendamento?> BuscarAsync(
        IEmpresaContext context, string agendamentoId, string clienteId, CancellationToken ct)
    {
        if (!Guid.TryParse(agendamentoId, out _))
            return null;
        return await context.Agendamentos.FirstOrDefaultAsync(
            a => a.AgendamentoId == agendamentoId && a.ClienteId == clienteId, ct);
    }
}

public class CancelarAgendamentoDoClienteHandler(AcessoAoSalao acesso)
{
    public async Task<Result> HandleAsync(
        string empresaId, string agendamentoId, string clienteId, CancellationToken ct)
    {
        var salao = await acesso.AbrirAsync(empresaId, ct);
        if (!salao.Sucesso)
            return Result.Falha(salao.Erro!);
        await using var context = salao.Valor;

        var agendamento = await AcoesDoCliente.BuscarAsync(context, agendamentoId, clienteId, ct);
        if (agendamento is null)
            return Result.Falha(AgendaErros.AgendamentoNaoEncontrado);
        if (agendamento.Status == StatusAgendamento.Marcado && agendamento.Inicio + AcoesDoCliente.Tolerancia < DateTime.UtcNow)
            return Result.Falha(AgendaErros.HorarioJaPassou);

        var resultado = agendamento.Cancelar();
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

public class AvisarAtrasoHandler(AcessoAoSalao acesso)
{
    public async Task<Result> HandleAsync(
        string empresaId, string agendamentoId, string clienteId, int minutos, CancellationToken ct)
    {
        var salao = await acesso.AbrirAsync(empresaId, ct);
        if (!salao.Sucesso)
            return Result.Falha(salao.Erro!);
        await using var context = salao.Valor;

        var agendamento = await AcoesDoCliente.BuscarAsync(context, agendamentoId, clienteId, ct);
        if (agendamento is null)
            return Result.Falha(AgendaErros.AgendamentoNaoEncontrado);
        if (agendamento.Status == StatusAgendamento.Marcado && agendamento.Inicio + AcoesDoCliente.Tolerancia < DateTime.UtcNow)
            return Result.Falha(AgendaErros.HorarioJaPassou);

        var resultado = agendamento.RegistrarAtraso(minutos);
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

public record EnderecoDoSalaoResponse(
    string Cep, string Logradouro, string Numero, string? Complemento, string Bairro, string Cidade, string Uf,
    double? Latitude, double? Longitude);

/// <summary>O que o cliente precisa para ligar, chegar ao salão e saber até quando cancela sem penalidade.</summary>
public record SalaoDoClienteResponse(
    string NomeFantasia, string Telefone, EnderecoDoSalaoResponse? Endereco, int? PrazoCancelamentoHoras);

public class ObterSalaoDoClienteHandler(IPlataformaContext plataforma, AcessoAoSalao acesso)
{
    public async Task<Result<SalaoDoClienteResponse>> HandleAsync(string empresaId, CancellationToken ct)
    {
        var salao = await acesso.AbrirAsync(empresaId, ct);
        if (!salao.Sucesso)
            return salao.Erro!;
        await using var context = salao.Valor;

        var empresa = await plataforma.Empresas.AsNoTracking().FirstOrDefaultAsync(e => e.EmpresaId == empresaId, ct);
        if (empresa is null)
            return EmpresaErros.NaoEncontrada;

        var configuracao = await context.Configuracoes.AsNoTracking()
            .FirstOrDefaultAsync(c => c.ConfiguracaoId == ConfiguracaoEmpresa.IdUnico, ct);

        var e = empresa.Endereco;
        var endereco = e is null
            ? null
            : new EnderecoDoSalaoResponse(
                e.Cep, e.Logradouro, e.Numero, e.Complemento, e.Bairro, e.Cidade, e.Uf,
                e.Localizacao?.Latitude, e.Localizacao?.Longitude);

        return new SalaoDoClienteResponse(
            empresa.NomeFantasia, empresa.Telefone, endereco, configuracao?.Cancelamento.PrazoHoras);
    }
}
