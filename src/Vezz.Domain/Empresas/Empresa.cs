using System.Globalization;
using System.Text;
using Vezz.Domain.Common;

namespace Vezz.Domain.Empresas;

// Os números são gravados no banco: não reordene nem reaproveite.
public enum Segmento
{
    Barbearia = 1,
    ManicurePedicure = 2,
    Estetica = 3,
    Saude = 4,
    Alimentacao = 5,
    Automotivo = 6,
    Pet = 7,
    Educacao = 8,
    Outros = 9
}

public enum StatusEmpresa { Ativa = 1, Suspensa = 2 }

/// <summary>Empresa contratante.</summary>
public class Empresa : Entidade
{
    public string EmpresaId { get; private set; } = null!;
    public override string Chave => EmpresaId;

    public const int NomeMinimo = 2;
    public const int NomeMaximo = 100;
    public const int RazaoSocialMaxima = 150;
    public const int NomeBancoLegivelMaximo = 30;

    private Empresa() { }

    public TipoPessoa TipoPessoa { get; private set; }

    // Nome do negócio como o cliente o conhece, para pessoa física ou jurídica.
    public string NomeFantasia { get; private set; } = null!;

    // Nome do banco da empresa, sem o prefixo. Não muda, mesmo que o nome fantasia mude.
    public string NomeBanco { get; private set; } = null!;
    public Documento Documento { get; private set; } = null!;

    // Somente um dos dois é preenchido, conforme o TipoPessoa.
    public DadosPessoaFisica? PessoaFisica { get; private set; }
    public DadosPessoaJuridica? PessoaJuridica { get; private set; }

    // Nulo apenas em empresas gravadas antes de o endereço existir.
    public Endereco? Endereco { get; private set; }

    public string Email { get; private set; } = null!;
    public string Telefone { get; private set; } = null!;
    public List<Segmento> Segmentos { get; private set; } = [];
    public StatusEmpresa Status { get; private set; }

    public bool Ativa => Status == StatusEmpresa.Ativa;

    // Aparece na lista de salões do app do cliente. Desligado: só é alcançado por link ou QR Code.
    public bool VisivelNoApp { get; private set; }

    public void DefinirVisibilidade(bool visivel) => VisivelNoApp = visivel;

    public static Result<Empresa> Criar(
        string nomeFantasia, string documento, string email, string telefone, IEnumerable<Segmento> segmentos,
        TipoPessoa tipoPessoa, Endereco endereco,
        DadosPessoaFisica? pessoaFisica = null, DadosPessoaJuridica? pessoaJuridica = null)
    {
        var nome = nomeFantasia?.Trim() ?? "";
        if (nome.Length is < NomeMinimo or > NomeMaximo)
            return EmpresaErros.NomeInvalido;

        var documentoValido = Documento.Criar(documento);
        if (!documentoValido.Sucesso)
            return documentoValido.Erro!;

        var compativel = tipoPessoa switch
        {
            TipoPessoa.Fisica => pessoaFisica is not null && pessoaJuridica is null,
            TipoPessoa.Juridica => pessoaJuridica is not null && pessoaFisica is null,
            _ => false
        };
        if (!compativel || documentoValido.Valor.Tipo != tipoPessoa)
            return EmpresaErros.DadosIncompativeis;

        var lista = (segmentos ?? []).Distinct().ToList();
        if (lista.Count == 0 || lista.Any(s => !Enum.IsDefined(s)))
            return EmpresaErros.SemSegmento;

        return new Empresa
        {
            NomeFantasia = nome,
            NomeBanco = GerarNomeBanco(nome),
            TipoPessoa = tipoPessoa,
            Endereco = endereco,
            PessoaFisica = pessoaFisica,
            PessoaJuridica = pessoaJuridica,
            Documento = documentoValido.Valor,
            Email = email.Trim().ToLowerInvariant(),
            Telefone = telefone.Trim(),
            Segmentos = lista,
            Status = StatusEmpresa.Ativa
        };
    }

    // Só a-z, 0-9 e "_", para ser fácil de digitar no banco. O sufixo evita repetição.
    private static string GerarNomeBanco(string nomeFantasia)
    {
        var texto = new StringBuilder();
        // FormD separa a letra do acento, que é descartado.
        foreach (var c in nomeFantasia.Normalize(NormalizationForm.FormD))
        {
            if (char.IsAsciiLetterOrDigit(c))
                texto.Append(char.ToLowerInvariant(c));
            else if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark
                && texto.Length > 0 && texto[^1] != '_')
                texto.Append('_');
        }

        var legivel = texto.ToString();
        legivel = legivel[..Math.Min(legivel.Length, NomeBancoLegivelMaximo)].TrimEnd('_');
        if (legivel.Length == 0)
            legivel = "empresa";

        return $"{legivel}_{Guid.NewGuid().ToString("N")[..6]}";
    }

    public void Suspender() => Status = StatusEmpresa.Suspensa;

    public void Reativar() => Status = StatusEmpresa.Ativa;
}
