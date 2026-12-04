using Microsoft.EntityFrameworkCore;
using Vezz.Application.Abstractions;
using Vezz.Application.Common;
using Vezz.Domain.Common;
using Vezz.Domain.Empresas;
using Vezz.Domain.Servicos;

namespace Vezz.Application.Servicos;

public record ServicoResponse(
    string ServicoId, string Nome, string? Descricao, Segmento Segmento, decimal Preco,
    int DuracaoMinutos, bool Ativo);

public record DadosServico(
    string Nome, string? Descricao, Segmento Segmento, decimal Preco, int DuracaoMinutos);

public static class ServicoMappings
{
    public static ServicoResponse ParaResponse(this Servico s) =>
        new(s.ServicoId, s.Nome, s.Descricao, s.Segmento, s.Preco, s.DuracaoMinutos, s.Ativo);
}

public class CriarServicoHandler(IEmpresaContextFactory empresas)
{
    public async Task<Result<ServicoResponse>> HandleAsync(string empresaId, DadosServico dados, CancellationToken ct)
    {
        var resultado = Servico.Criar(
            dados.Nome, dados.Descricao, dados.Segmento, dados.Preco, dados.DuracaoMinutos);
        if (!resultado.Sucesso)
            return resultado.Erro!;

        await using var context = empresas.Para(empresaId);
        context.Servicos.Add(resultado.Valor);
        await context.SaveChangesAsync(ct);
        return resultado.Valor.ParaResponse();
    }
}

public class AtualizarServicoHandler(IEmpresaContextFactory empresas)
{
    public async Task<Result> HandleAsync(
        string empresaId, string servicoId, DadosServico dados, bool? ativo, CancellationToken ct)
    {
        if (!Guid.TryParse(servicoId, out _))
            return Result.Falha(ServicoErros.NaoEncontrado);

        await using var context = empresas.Para(empresaId);
        var servico = await context.Servicos.FirstOrDefaultAsync(s => s.ServicoId == servicoId, ct);
        if (servico is null)
            return Result.Falha(ServicoErros.NaoEncontrado);

        var resultado = servico.Atualizar(
            dados.Nome, dados.Descricao, dados.Segmento, dados.Preco, dados.DuracaoMinutos, ativo ?? servico.Ativo);
        if (resultado.Sucesso)
            await context.SaveChangesAsync(ct);

        return resultado;
    }
}

public class ExcluirServicoHandler(IEmpresaContextFactory empresas)
{
    public async Task<Result> HandleAsync(string empresaId, string servicoId, CancellationToken ct)
    {
        if (!Guid.TryParse(servicoId, out _))
            return Result.Falha(ServicoErros.NaoEncontrado);

        await using var context = empresas.Para(empresaId);
        var servico = await context.Servicos.FirstOrDefaultAsync(s => s.ServicoId == servicoId, ct);
        if (servico is null)
            return Result.Falha(ServicoErros.NaoEncontrado);

        servico.Excluir();
        await context.SaveChangesAsync(ct);
        return Result.Ok();
    }
}

public class ObterServicoHandler(IEmpresaContextFactory empresas, ILeituraResiliente leitura)
{
    public async Task<Result<ServicoResponse>> HandleAsync(string empresaId, string servicoId, CancellationToken ct)
    {
        if (!Guid.TryParse(servicoId, out _))
            return ServicoErros.NaoEncontrado;

        await using var context = empresas.Para(empresaId);
        var servico = await leitura.ExecutarAsync<Servico?>(
            async token => await context.Servicos.AsNoTracking()
                .FirstOrDefaultAsync(s => s.ServicoId == servicoId, token), ct);

        return servico is null ? ServicoErros.NaoEncontrado : servico.ParaResponse();
    }
}

public class ListarServicosHandler(IEmpresaContextFactory empresas, ILeituraResiliente leitura)
{
    public async Task<Pagina<ServicoResponse>> HandleAsync(
        string empresaId, bool somenteAtivos, int pagina, int tamanho, CancellationToken ct)
    {
        await using var context = empresas.Para(empresaId);
        var filtro = context.Servicos.AsNoTracking();
        if (somenteAtivos)
            filtro = filtro.Where(s => s.Ativo);

        var total = await leitura.ExecutarAsync(token => filtro.LongCountAsync(token), ct);
        var servicos = await leitura.ExecutarAsync(
            token => filtro.OrderBy(s => s.Nome).ThenBy(s => s.ServicoId)
                .Skip((pagina - 1) * tamanho).Take(tamanho).ToListAsync(token), ct);


        return new(servicos.Select(s => s.ParaResponse()).ToList(), pagina, tamanho, total);
    }
}
