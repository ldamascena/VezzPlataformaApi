using Vezz.Domain.Common;

namespace Vezz.Domain.Empresas;

/// <summary>CPF ou CNPJ, sem pontuação. O CNPJ pode ter letras nas 12 primeiras posições.</summary>
public sealed record Documento
{
    private static readonly int[] PesosCnpj = [6, 5, 4, 3, 2, 9, 8, 7, 6, 5, 4, 3, 2];

    private Documento(string valor) => Valor = valor;

    public string Valor { get; }

    public TipoPessoa Tipo => Valor.Length == 11 ? TipoPessoa.Fisica : TipoPessoa.Juridica;

    public static Result<Documento> Criar(string? texto)
    {
        var valor = new string((texto ?? "").Where(c => c is not ('.' or '-' or '/' or ' ')).ToArray())
            .ToUpperInvariant();

        return CpfValido(valor) || CnpjValido(valor)
            ? new Documento(valor)
            : EmpresaErros.DocumentoInvalido;
    }

    private static bool CpfValido(string v) =>
        v.Length == 11 && v.All(char.IsAsciiDigit) && v.Distinct().Count() > 1
        && Digito(v, 9, i => 10 - i) == v[9] - '0'
        && Digito(v, 10, i => 11 - i) == v[10] - '0';

    private static bool CnpjValido(string v) =>
        v.Length == 14
        && v.Take(12).All(c => char.IsAsciiDigit(c) || char.IsAsciiLetterUpper(c))
        && v.Skip(12).All(char.IsAsciiDigit)
        && v.Distinct().Count() > 1
        && Digito(v, 12, i => PesosCnpj[i + 1]) == v[12] - '0'
        && Digito(v, 13, i => PesosCnpj[i]) == v[13] - '0';

    // Módulo 11. Cada caractere vale o código ASCII menos 48, o que também cobre as letras do CNPJ.
    private static int Digito(string valor, int quantidade, Func<int, int> peso)
    {
        var resto = Enumerable.Range(0, quantidade).Sum(i => (valor[i] - '0') * peso(i)) % 11;
        return resto < 2 ? 0 : 11 - resto;
    }

    public override string ToString() => Valor;
}
