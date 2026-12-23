using Vezz.Domain.Empresas;

namespace Vezz.Application.Empresas;

public record PessoaFisicaResponse(string NomeCompleto, DateOnly? DataNascimento);

public record PessoaJuridicaResponse(
    string RazaoSocial, string? InscricaoEstadual, string? InscricaoMunicipal,
    string ResponsavelNome, string ResponsavelCpf);

public record EmpresaResponse(
    string EmpresaId, TipoPessoa TipoPessoa, string NomeFantasia, string? Documento, string Email, string Telefone,
    IReadOnlyList<Segmento> Segmentos, StatusEmpresa Status, DateTime CriadoEm,
    PessoaFisicaResponse? PessoaFisica, PessoaJuridicaResponse? PessoaJuridica, EnderecoDados? Endereco,
    bool VisivelNoApp = false)
{
    /// <summary>Para quem não pode ver documentos e dados pessoais do contratante.</summary>
    public EmpresaResponse SemDadosCadastrais() =>
        this with { Documento = null, PessoaFisica = null, PessoaJuridica = null };
}

public static class EmpresaMappings
{
    public static EmpresaResponse ParaResponse(this Empresa empresa) => new(
        empresa.EmpresaId, empresa.TipoPessoa, empresa.NomeFantasia, empresa.Documento.Valor,
        empresa.Email, empresa.Telefone, empresa.Segmentos, empresa.Status, empresa.CriadoEm,
        empresa.PessoaFisica is { } fisica
            ? new(fisica.NomeCompleto, fisica.DataNascimento)
            : null,
        empresa.PessoaJuridica is { } juridica
            ? new(juridica.RazaoSocial, juridica.InscricaoEstadual, juridica.InscricaoMunicipal,
                juridica.ResponsavelNome, juridica.ResponsavelCpf.Valor)
            : null,
        empresa.Endereco.ParaDados(),
        empresa.VisivelNoApp);
}
