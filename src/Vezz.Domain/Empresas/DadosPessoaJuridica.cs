using Vezz.Domain.Common;

namespace Vezz.Domain.Empresas;

public sealed class DadosPessoaJuridica
{
    public const int InscricaoMaxima = 20;

    private DadosPessoaJuridica() { }

    public string RazaoSocial { get; private set; } = null!;

    // Opcionais no cadastro: nem toda empresa tem as duas.
    public string? InscricaoEstadual { get; private set; }
    public string? InscricaoMunicipal { get; private set; }

    public string ResponsavelNome { get; private set; } = null!;
    public Documento ResponsavelCpf { get; private set; } = null!;

    public static Result<DadosPessoaJuridica> Criar(
        string? razaoSocial, string? inscricaoEstadual, string? inscricaoMunicipal,
        string? responsavelNome, string? responsavelCpf)
    {
        var razao = razaoSocial?.Trim() ?? "";
        if (razao.Length is < Empresa.NomeMinimo or > Empresa.RazaoSocialMaxima)
            return EmpresaErros.RazaoSocialInvalida;

        var estadual = Limpar(inscricaoEstadual);
        var municipal = Limpar(inscricaoMunicipal);
        if (estadual?.Length > InscricaoMaxima || municipal?.Length > InscricaoMaxima)
            return EmpresaErros.InscricaoInvalida;

        var nome = responsavelNome?.Trim() ?? "";
        if (nome.Length is < Empresa.NomeMinimo or > Empresa.NomeMaximo)
            return EmpresaErros.ResponsavelInvalido;

        var cpf = Documento.Criar(responsavelCpf);
        if (!cpf.Sucesso || cpf.Valor.Tipo != TipoPessoa.Fisica)
            return EmpresaErros.ResponsavelInvalido;

        return new DadosPessoaJuridica
        {
            RazaoSocial = razao,
            InscricaoEstadual = estadual,
            InscricaoMunicipal = municipal,
            ResponsavelNome = nome,
            ResponsavelCpf = cpf.Valor
        };
    }

    private static string? Limpar(string? texto) => string.IsNullOrWhiteSpace(texto) ? null : texto.Trim();
}
