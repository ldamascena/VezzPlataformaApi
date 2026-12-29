using Vezz.Domain.Common;

namespace Vezz.Domain.Planos;

public static class PlanoErros
{
    public static readonly Erro NaoEncontrado = new(TipoErro.NaoEncontrado, "Plano não encontrado.");
    public static readonly Erro NomeInvalido = new(TipoErro.Validacao, "O nome do plano deve ter entre 2 e 60 caracteres.");
    public static readonly Erro ValorInvalido = new(TipoErro.Validacao,
        "O valor mensal vai de 0 a 100000, com até duas casas decimais.");
    public static readonly Erro NomeEmUso = new(TipoErro.Conflito, "Já existe um plano com esse nome.");
    public static readonly Erro Inativo = new(TipoErro.Conflito, "O plano está desativado: escolha outro ou reative-o.");
    public static readonly Erro VencimentoInvalido = new(TipoErro.Validacao,
        "Informe um vencimento entre um ano atrás e dois anos à frente.");
    public static readonly Erro SemAssinatura = new(TipoErro.Conflito,
        "A empresa ainda não tem plano: escolha um antes de registrar pagamento.");
    public static readonly Erro ObservacaoLonga = new(TipoErro.Validacao, "A observação tem no máximo 200 caracteres.");
}

/// <summary>Como está a cobrança de uma empresa em relação ao vencimento.</summary>
public enum SituacaoCobranca { SemPlano = 0, EmDia = 1, VenceEmBreve = 2, EmAtraso = 3 }

/// <summary>Plano que o Vezz oferece às empresas (cadastro livre do Admin).</summary>
public class Plano : Entidade
{
    private Plano() { }

    public string PlanoId { get; private set; } = null!;
    public override string Chave => PlanoId;

    public string Nome { get; private set; } = null!;
    public decimal ValorMensal { get; private set; }
    public bool Ativo { get; private set; }

    public static Result<Plano> Criar(string nome, decimal valorMensal)
    {
        var plano = new Plano();
        var resultado = plano.Atualizar(nome, valorMensal, ativo: true);
        return resultado.Sucesso ? plano : resultado.Erro!;
    }

    public Result Atualizar(string nome, decimal valorMensal, bool ativo)
    {
        var limpo = nome?.Trim() ?? "";
        if (limpo.Length is < 2 or > 60)
            return Result.Falha(PlanoErros.NomeInvalido);
        if (valorMensal is < 0 or > 100_000 || decimal.Round(valorMensal, 2) != valorMensal)
            return Result.Falha(PlanoErros.ValorInvalido);

        Nome = limpo;
        ValorMensal = valorMensal;
        Ativo = ativo;
        return Result.Ok();
    }
}

/// <summary>O plano contratado por uma empresa (no máximo uma) e o próximo vencimento.</summary>
public class Assinatura : Entidade
{
    private Assinatura() { }

    public string AssinaturaId { get; private set; } = null!;
    public override string Chave => AssinaturaId;

    public string EmpresaId { get; private set; } = null!;
    public string PlanoId { get; private set; } = null!;

    /// <summary>Valor combinado na contratação; mudar o preço do plano depois não altera quem já contratou.</summary>
    public decimal ValorMensal { get; private set; }

    public DateOnly VenceEm { get; private set; }

    /// <summary>Hoje no horário de Brasília (UTC-3), que é o que o Admin enxerga.</summary>
    public static DateOnly Hoje() => DateOnly.FromDateTime(DateTime.UtcNow.AddHours(-3));

    public static Result<Assinatura> Criar(string empresaId, Plano plano, DateOnly venceEm)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(empresaId);
        var assinatura = new Assinatura { EmpresaId = empresaId };
        var resultado = assinatura.Definir(plano, venceEm);
        return resultado.Sucesso ? assinatura : resultado.Erro!;
    }

    public Result Definir(Plano plano, DateOnly venceEm)
    {
        if (!plano.Ativo && plano.PlanoId != PlanoId)
            return Result.Falha(PlanoErros.Inativo);

        var hoje = Hoje();
        if (venceEm < hoje.AddYears(-1) || venceEm > hoje.AddYears(2))
            return Result.Falha(PlanoErros.VencimentoInvalido);

        // Trocar de plano começa a valer o preço do novo; manter o mesmo plano preserva o valor combinado.
        if (PlanoId is null || plano.PlanoId != PlanoId) ValorMensal = plano.ValorMensal;
        PlanoId = plano.PlanoId;
        VenceEm = venceEm;
        return Result.Ok();
    }

    /// <summary>Registra o pagamento do vencimento atual e avança o ciclo em um mês.</summary>
    public Result<Pagamento> RegistrarPagamento(string? observacao)
    {
        var pagamento = Pagamento.Criar(EmpresaId, PlanoId, ValorMensal, VenceEm, observacao);
        if (!pagamento.Sucesso)
            return pagamento;

        VenceEm = VenceEm.AddMonths(1);
        return pagamento;
    }

    public SituacaoCobranca Situacao(DateOnly? referencia = null)
    {
        var hoje = referencia ?? Hoje();
        if (VenceEm < hoje) return SituacaoCobranca.EmAtraso;
        return VenceEm <= hoje.AddDays(7) ? SituacaoCobranca.VenceEmBreve : SituacaoCobranca.EmDia;
    }
}

/// <summary>Pagamento de uma mensalidade, registrado à mão pelo Admin.</summary>
public class Pagamento : Entidade
{
    private Pagamento() { }

    public string PagamentoId { get; private set; } = null!;
    public override string Chave => PagamentoId;

    public string EmpresaId { get; private set; } = null!;
    public string PlanoId { get; private set; } = null!;
    public decimal Valor { get; private set; }

    /// <summary>O vencimento que este pagamento quitou.</summary>
    public DateOnly ReferenteA { get; private set; }

    public string? Observacao { get; private set; }

    public static Result<Pagamento> Criar(
        string empresaId, string planoId, decimal valor, DateOnly referenteA, string? observacao)
    {
        if (observacao?.Trim().Length > 200)
            return PlanoErros.ObservacaoLonga;

        return new Pagamento
        {
            EmpresaId = empresaId, PlanoId = planoId, Valor = valor, ReferenteA = referenteA,
            Observacao = string.IsNullOrWhiteSpace(observacao) ? null : observacao.Trim()
        };
    }
}
