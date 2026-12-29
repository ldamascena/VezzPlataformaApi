using Microsoft.EntityFrameworkCore;
using Vezz.Application.Abstractions;
using Vezz.Application.Common;
using Vezz.Domain.Common;
using Vezz.Domain.Empresas;
using Vezz.Domain.Planos;

namespace Vezz.Application.Planos;

public record PlanoResponse(string PlanoId, string Nome, decimal ValorMensal, bool Ativo);

public record DadosPlano(string Nome, decimal ValorMensal);

public static class PlanoMappings
{
    public static PlanoResponse ParaResponse(this Plano p) => new(p.PlanoId, p.Nome, p.ValorMensal, p.Ativo);
}

public class ListarPlanosHandler(IPlataformaContext context, ILeituraResiliente leitura)
{
    public async Task<Pagina<PlanoResponse>> HandleAsync(
        bool incluirInativos, int pagina, int tamanho, CancellationToken ct)
    {
        IQueryable<Plano> consulta = context.Planos.AsNoTracking();
        if (!incluirInativos)
            consulta = consulta.Where(p => p.Ativo);

        var total = await leitura.ExecutarAsync(token => consulta.LongCountAsync(token), ct);
        var itens = await leitura.ExecutarAsync(
            token => consulta.OrderBy(p => p.Nome).ThenBy(p => p.PlanoId)
                .Skip((pagina - 1) * tamanho).Take(tamanho).ToListAsync(token), ct);
        return new(itens.Select(p => p.ParaResponse()).ToList(), pagina, tamanho, total);
    }
}

public class CriarPlanoHandler(IPlataformaContext context)
{
    public async Task<Result<PlanoResponse>> HandleAsync(DadosPlano dados, CancellationToken ct)
    {
        var resultado = Plano.Criar(dados.Nome, dados.ValorMensal);
        if (!resultado.Sucesso)
            return resultado.Erro!;

        // O índice único (que inclui excluídos) é a garantia final; esta checagem dá a resposta amigável.
        var nome = resultado.Valor.Nome;
        if (await context.Planos.AnyAsync(p => p.Nome.ToLower() == nome.ToLower(), ct))
            return PlanoErros.NomeEmUso;

        context.Planos.Add(resultado.Valor);
        await context.SaveChangesAsync(ct);
        return resultado.Valor.ParaResponse();
    }
}

public class AtualizarPlanoHandler(IPlataformaContext context)
{
    public async Task<Result> HandleAsync(string planoId, DadosPlano dados, bool? ativo, CancellationToken ct)
    {
        if (!Guid.TryParse(planoId, out _))
            return Result.Falha(PlanoErros.NaoEncontrado);

        var plano = await context.Planos.FirstOrDefaultAsync(p => p.PlanoId == planoId, ct);
        if (plano is null)
            return Result.Falha(PlanoErros.NaoEncontrado);

        var resultado = plano.Atualizar(dados.Nome, dados.ValorMensal, ativo ?? plano.Ativo);
        if (!resultado.Sucesso)
            return resultado;

        var nome = plano.Nome;
        if (await context.Planos.AnyAsync(p => p.PlanoId != planoId && p.Nome.ToLower() == nome.ToLower(), ct))
            return Result.Falha(PlanoErros.NomeEmUso);

        await context.SaveChangesAsync(ct);
        return resultado;
    }
}

public record AssinaturaResponse(
    string EmpresaId, string? PlanoId, string? PlanoNome, decimal? ValorMensal, DateOnly? VenceEm,
    SituacaoCobranca Situacao, int? DiasParaVencer);

public record PagamentoResponse(
    string PagamentoId, decimal Valor, DateTime PagoEm, DateOnly ReferenteA, string? Observacao);

public static class CobrancaMappings
{
    public static AssinaturaResponse SemPlano(string empresaId) =>
        new(empresaId, null, null, null, null, SituacaoCobranca.SemPlano, null);

    public static AssinaturaResponse ParaResponse(this Assinatura a, string planoNome) => new(
        a.EmpresaId, a.PlanoId, planoNome, a.ValorMensal, a.VenceEm, a.Situacao(),
        a.VenceEm.DayNumber - Assinatura.Hoje().DayNumber);

    public static PagamentoResponse ParaResponse(this Pagamento p) =>
        new(p.PagamentoId, p.Valor, p.CriadoEm, p.ReferenteA, p.Observacao);
}

/// <summary>Plano, vencimento e pagamentos de uma empresa, para o Admin.</summary>
public class CobrancaHandlers(IPlataformaContext context, ILeituraResiliente leitura)
{
    private async Task<bool> EmpresaExisteAsync(string empresaId, CancellationToken ct) =>
        Guid.TryParse(empresaId, out _)
        && await leitura.ExecutarAsync(token => context.Empresas.AnyAsync(e => e.EmpresaId == empresaId, token), ct);

    public async Task<Result<AssinaturaResponse>> ObterAsync(string empresaId, CancellationToken ct)
    {
        if (!await EmpresaExisteAsync(empresaId, ct))
            return EmpresaErros.NaoEncontrada;

        var assinatura = await leitura.ExecutarAsync<Assinatura?>(
            async token => await context.Assinaturas.AsNoTracking()
                .FirstOrDefaultAsync(a => a.EmpresaId == empresaId, token), ct);
        if (assinatura is null)
            return CobrancaMappings.SemPlano(empresaId);

        var nome = await context.Planos.AsNoTracking()
            .Where(p => p.PlanoId == assinatura.PlanoId).Select(p => p.Nome).FirstAsync(ct);
        return assinatura.ParaResponse(nome);
    }

    public async Task<Result<AssinaturaResponse>> DefinirAsync(
        string empresaId, string planoId, DateOnly venceEm, CancellationToken ct)
    {
        if (!await EmpresaExisteAsync(empresaId, ct))
            return EmpresaErros.NaoEncontrada;
        if (!Guid.TryParse(planoId, out _))
            return PlanoErros.NaoEncontrado;

        var plano = await context.Planos.FirstOrDefaultAsync(p => p.PlanoId == planoId, ct);
        if (plano is null)
            return PlanoErros.NaoEncontrado;

        var assinatura = await context.Assinaturas.FirstOrDefaultAsync(a => a.EmpresaId == empresaId, ct);
        if (assinatura is null)
        {
            var criada = Assinatura.Criar(empresaId, plano, venceEm);
            if (!criada.Sucesso)
                return criada.Erro!;
            assinatura = criada.Valor;
            context.Assinaturas.Add(assinatura);
        }
        else
        {
            var resultado = assinatura.Definir(plano, venceEm);
            if (!resultado.Sucesso)
                return resultado.Erro!;
        }

        await context.SaveChangesAsync(ct);
        return assinatura.ParaResponse(plano.Nome);
    }

    public async Task<Result<AssinaturaResponse>> RegistrarPagamentoAsync(
        string empresaId, string? observacao, CancellationToken ct)
    {
        if (!await EmpresaExisteAsync(empresaId, ct))
            return EmpresaErros.NaoEncontrada;

        var assinatura = await context.Assinaturas.FirstOrDefaultAsync(a => a.EmpresaId == empresaId, ct);
        if (assinatura is null)
            return PlanoErros.SemAssinatura;

        var pagamento = assinatura.RegistrarPagamento(observacao);
        if (!pagamento.Sucesso)
            return pagamento.Erro!;

        context.Pagamentos.Add(pagamento.Valor);
        await context.SaveChangesAsync(ct);

        var nome = await context.Planos.AsNoTracking()
            .Where(p => p.PlanoId == assinatura.PlanoId).Select(p => p.Nome).FirstAsync(ct);
        return assinatura.ParaResponse(nome);
    }

    public async Task<Result<Pagina<PagamentoResponse>>> ListarPagamentosAsync(
        string empresaId, int pagina, int tamanho, CancellationToken ct)
    {
        if (!await EmpresaExisteAsync(empresaId, ct))
            return EmpresaErros.NaoEncontrada;

        var consulta = context.Pagamentos.AsNoTracking().Where(p => p.EmpresaId == empresaId);
        var total = await leitura.ExecutarAsync(token => consulta.LongCountAsync(token), ct);
        var itens = await leitura.ExecutarAsync(
            token => consulta.OrderByDescending(p => p.CriadoEm).ThenBy(p => p.PagamentoId)
                .Skip((pagina - 1) * tamanho).Take(tamanho).ToListAsync(token), ct);
        return new Pagina<PagamentoResponse>(itens.Select(p => p.ParaResponse()).ToList(), pagina, tamanho, total);
    }
}
