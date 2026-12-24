using Microsoft.EntityFrameworkCore;
using Vezz.Application.Abstractions;
using Vezz.Application.Common;
using Vezz.Domain.Clientes;
using Vezz.Domain.Common;
using Vezz.Domain.Empresas;

namespace Vezz.Application.Saloes;

/// <summary>O que o cliente vê de um salão na lista: nada de documento nem dados pessoais do contratante.</summary>
public record SalaoResumoResponse(
    string EmpresaId, string NomeFantasia, IReadOnlyList<Segmento> Segmentos, string? Cidade, string? Uf, bool Favorito);

public record SegmentoDisponivelResponse(Segmento Segmento, int Saloes);

internal static class SaloesVisiveis
{
    /// <summary>Salões ativos que optaram por aparecer no app.</summary>
    public static IQueryable<Empresa> Consulta(IPlataformaContext context) =>
        context.Empresas.AsNoTracking().Where(e => e.Status == StatusEmpresa.Ativa && e.VisivelNoApp);
}

public record ListarSaloesQuery(
    string ContaId, Segmento? Segmento, string? Busca, bool SomenteFavoritos, int Pagina, int Tamanho);

public class ListarSaloesHandler(IPlataformaContext context, ILeituraResiliente leitura)
{
    public async Task<Pagina<SalaoResumoResponse>> HandleAsync(ListarSaloesQuery query, CancellationToken ct)
    {
        var favoritos = await leitura.ExecutarAsync(
            token => context.SaloesFavoritos.AsNoTracking()
                .Where(f => f.ContaClienteId == query.ContaId).Select(f => f.EmpresaId).ToListAsync(token), ct);

        var filtro = SaloesVisiveis.Consulta(context);
        if (query.Segmento is { } segmento)
            filtro = filtro.Where(e => e.Segmentos.Contains(segmento));
        if (!string.IsNullOrWhiteSpace(query.Busca))
        {
            var busca = query.Busca.Trim().ToLower();
            filtro = filtro.Where(e => e.NomeFantasia.ToLower().Contains(busca));
        }
        if (query.SomenteFavoritos)
            filtro = filtro.Where(e => favoritos.Contains(e.EmpresaId));

        var total = await leitura.ExecutarAsync(token => filtro.LongCountAsync(token), ct);
        var empresas = await leitura.ExecutarAsync(
            token => filtro.OrderBy(e => e.NomeFantasia).ThenBy(e => e.EmpresaId)
                .Skip((query.Pagina - 1) * query.Tamanho).Take(query.Tamanho).ToListAsync(token), ct);

        var itens = empresas.Select(e => new SalaoResumoResponse(
            e.EmpresaId, e.NomeFantasia, e.Segmentos, e.Endereco?.Cidade, e.Endereco?.Uf,
            favoritos.Contains(e.EmpresaId))).ToList();
        return new(itens, query.Pagina, query.Tamanho, total);
    }
}

/// <summary>Só os segmentos que têm salão visível, para o filtro do app não mostrar categoria vazia.</summary>
public class ListarSegmentosHandler(IPlataformaContext context, ILeituraResiliente leitura)
{
    public async Task<IReadOnlyList<SegmentoDisponivelResponse>> HandleAsync(CancellationToken ct)
    {
        var listas = await leitura.ExecutarAsync(
            token => SaloesVisiveis.Consulta(context).Select(e => e.Segmentos).ToListAsync(token), ct);
        return listas.SelectMany(s => s.Distinct()).GroupBy(s => s)
            .Select(g => new SegmentoDisponivelResponse(g.Key, g.Count())).OrderBy(s => s.Segmento).ToList();
    }
}

public class FavoritarSalaoHandler(IPlataformaContext context)
{
    /// <summary>Idempotente: favoritar de novo não duplica nem falha. Salão oculto ou suspenso responde como inexistente.</summary>
    public async Task<Result> HandleAsync(string contaId, string empresaId, CancellationToken ct)
    {
        if (!Guid.TryParse(empresaId, out _))
            return Result.Falha(EmpresaErros.NaoEncontrada);
        if (!await SaloesVisiveis.Consulta(context).AnyAsync(e => e.EmpresaId == empresaId, ct))
            return Result.Falha(EmpresaErros.NaoEncontrada);

        var existente = await context.SaloesFavoritos.IgnoreQueryFilters()
            .FirstOrDefaultAsync(f => f.ContaClienteId == contaId && f.EmpresaId == empresaId, ct);
        if (existente is { Excluido: false })
            return Result.Ok();

        if (existente is null)
            context.SaloesFavoritos.Add(SalaoFavorito.Criar(contaId, empresaId));
        else
            existente.Restaurar();

        try
        {
            await context.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            // Duas chamadas ao mesmo tempo: a outra venceu, e o favorito já existe.
        }
        return Result.Ok();
    }
}

public class DesfavoritarSalaoHandler(IPlataformaContext context)
{
    /// <summary>Idempotente: quem não é favorito continua não sendo.</summary>
    public async Task<Result> HandleAsync(string contaId, string empresaId, CancellationToken ct)
    {
        if (!Guid.TryParse(empresaId, out _))
            return Result.Ok();

        var favorito = await context.SaloesFavoritos
            .FirstOrDefaultAsync(f => f.ContaClienteId == contaId && f.EmpresaId == empresaId, ct);
        if (favorito is null)
            return Result.Ok();

        favorito.Excluir();
        try
        {
            await context.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            // Já foi removido por outra chamada.
        }
        return Result.Ok();
    }
}

public class AtualizarVisibilidadeHandler(IPlataformaContext context)
{
    public async Task<Result> HandleAsync(string empresaId, bool visivel, CancellationToken ct)
    {
        var empresa = await context.Empresas.FirstOrDefaultAsync(e => e.EmpresaId == empresaId, ct);
        if (empresa is null)
            return Result.Falha(EmpresaErros.NaoEncontrada);

        empresa.DefinirVisibilidade(visivel);
        await context.SaveChangesAsync(ct);
        return Result.Ok();
    }
}
