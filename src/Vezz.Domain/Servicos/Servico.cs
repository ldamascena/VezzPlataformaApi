using Vezz.Domain.Common;
using Vezz.Domain.Empresas;

namespace Vezz.Domain.Servicos;

public static class ServicoErros
{
    public static readonly Erro NaoEncontrado = new(TipoErro.NaoEncontrado, "Serviço não encontrado.");
    public static readonly Erro NomeInvalido = new(TipoErro.Validacao, "O nome deve ter entre 2 e 100 caracteres.");
    public static readonly Erro DescricaoLonga = new(TipoErro.Validacao, "A descrição tem no máximo 500 caracteres.");
    public static readonly Erro SegmentoInvalido = new(TipoErro.Validacao, "Segmento inválido.");
    public static readonly Erro PrecoInvalido = new(TipoErro.Validacao,
        "O preço vai de 0 a 100000, com até duas casas decimais.");
    public static readonly Erro DuracaoInvalida = new(TipoErro.Validacao,
        "A duração vai de 5 a 720 minutos, em múltiplos de 5.");
}

public class Servico : Entidade
{
    private Servico() { }

    public string ServicoId { get; private set; } = null!;
    public override string Chave => ServicoId;

    public string Nome { get; private set; } = null!;
    public string? Descricao { get; private set; }
    public Segmento Segmento { get; private set; }
    public decimal Preco { get; private set; }
    public int DuracaoMinutos { get; private set; }
    public bool Ativo { get; private set; }

    public static Result<Servico> Criar(
        string nome, string? descricao, Segmento segmento, decimal preco, int duracaoMinutos)
    {
        var servico = new Servico();
        var resultado = servico.Atualizar(nome, descricao, segmento, preco, duracaoMinutos, ativo: true);
        return resultado.Sucesso ? servico : resultado.Erro!;
    }

    public Result Atualizar(
        string nome, string? descricao, Segmento segmento, decimal preco, int duracaoMinutos, bool ativo)
    {
        var limpo = nome?.Trim() ?? "";
        if (limpo.Length is < 2 or > 100)
            return Result.Falha(ServicoErros.NomeInvalido);
        if (descricao?.Length > 500)
            return Result.Falha(ServicoErros.DescricaoLonga);
        if (!Enum.IsDefined(segmento))
            return Result.Falha(ServicoErros.SegmentoInvalido);
        if (preco is < 0 or > 100_000 || decimal.Round(preco, 2) != preco)
            return Result.Falha(ServicoErros.PrecoInvalido);
        if (duracaoMinutos is < 5 or > 720 || duracaoMinutos % 5 != 0)
            return Result.Falha(ServicoErros.DuracaoInvalida);

        Nome = limpo;
        Descricao = string.IsNullOrWhiteSpace(descricao) ? null : descricao.Trim();
        Segmento = segmento;
        Preco = preco;
        DuracaoMinutos = duracaoMinutos;
        Ativo = ativo;
        return Result.Ok();
    }
}
