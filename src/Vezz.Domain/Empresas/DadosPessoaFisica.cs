using Vezz.Domain.Common;

namespace Vezz.Domain.Empresas;

public sealed class DadosPessoaFisica
{
    private DadosPessoaFisica() { }

    public string NomeCompleto { get; private set; } = null!;
    public DateOnly? DataNascimento { get; private set; }

    public static Result<DadosPessoaFisica> Criar(string? nomeCompleto, DateOnly? dataNascimento)
    {
        var nome = nomeCompleto?.Trim() ?? "";
        if (nome.Length is < Empresa.NomeMinimo or > Empresa.NomeMaximo)
            return EmpresaErros.NomeCompletoInvalido;

        if (dataNascimento is { } data
            && (data.Year < 1900 || data > DateOnly.FromDateTime(DateTime.UtcNow)))
            return EmpresaErros.DataNascimentoInvalida;

        return new DadosPessoaFisica { NomeCompleto = nome, DataNascimento = dataNascimento };
    }
}
