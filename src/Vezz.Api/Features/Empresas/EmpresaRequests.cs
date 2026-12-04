using Vezz.Api.Common;
using Vezz.Application.Empresas;
using Vezz.Application.Empresas.CriarEmpresa;
using Vezz.Domain.Empresas;

namespace Vezz.Api.Features.Empresas;

public record DonoRequest(string Nome, string Email, string Senha);

public record PessoaFisicaRequest(string NomeCompleto, DateOnly? DataNascimento);

public record PessoaJuridicaRequest(
    string RazaoSocial, string? InscricaoEstadual, string? InscricaoMunicipal,
    string ResponsavelNome, string ResponsavelCpf);

public record EnderecoRequest(
    string Cep, string Logradouro, string Numero, string? Complemento, string Bairro, string Cidade, string Uf,
    double? Latitude = null, double? Longitude = null);

public record CriarEmpresaRequest(
    TipoPessoa TipoPessoa, string NomeFantasia, string Documento, string Email, string Telefone,
    IReadOnlyList<Segmento> Segmentos, DonoRequest Dono, EnderecoRequest Endereco,
    PessoaFisicaRequest? PessoaFisica = null, PessoaJuridicaRequest? PessoaJuridica = null);

public static class EnderecoRequestMappings
{
    public static EnderecoDados ParaDados(this EnderecoRequest e) => new(
        e.Cep, e.Logradouro, e.Numero, e.Complemento, e.Bairro, e.Cidade, e.Uf, e.Latitude, e.Longitude);
}

public static class EmpresaRequestMappings
{
    public static CriarEmpresaCommand ParaCommand(this CriarEmpresaRequest request) => new(
        request.NomeFantasia, request.Documento, request.Email, request.Telefone, request.Segmentos,
        new DonoCommand(request.Dono.Nome, request.Dono.Email, request.Dono.Senha),
        request.TipoPessoa,
        request.PessoaFisica is { } pf ? new(pf.NomeCompleto, pf.DataNascimento) : null,
        request.PessoaJuridica is { } pj
            ? new(pj.RazaoSocial, pj.InscricaoEstadual, pj.InscricaoMunicipal,
                pj.ResponsavelNome, pj.ResponsavelCpf)
            : null,
        request.Endereco.ParaDados());
}

public class CriarEmpresaValidador : IValidador<CriarEmpresaRequest>
{
    public IEnumerable<(string Campo, string Mensagem)> Validar(CriarEmpresaRequest request)
    {
        foreach (var erro in Regras.Nome("NomeFantasia", request.NomeFantasia)) yield return erro;
        foreach (var erro in Regras.Email("Email", request.Email)) yield return erro;
        foreach (var erro in ValidarPessoa(request)) yield return erro;

        if (request.Endereco is null)
            yield return ("Endereco", EmpresaErros.EnderecoInvalido.Mensagem);
        else if (request.Endereco.ParaDados().ParaDominio() is { Sucesso: false } endereco)
            yield return ("Endereco", endereco.Erro!.Mensagem);

        var telefone = request.Telefone?.Trim() ?? "";
        if (telefone.Length is < 10 or > 11 || !telefone.All(char.IsAsciiDigit))
            yield return ("Telefone", "Informe DDD e número, só com dígitos.");

        if (request.Segmentos is not { Count: > 0 } || request.Segmentos.Any(s => !Enum.IsDefined(s)))
            yield return ("Segmentos", EmpresaErros.SemSegmento.Mensagem);

        if (request.Dono is null)
        {
            yield return ("Dono", "Informe os dados do dono.");
            yield break;
        }

        foreach (var erro in Regras.Nome("Dono.Nome", request.Dono.Nome)) yield return erro;
        foreach (var erro in Regras.Email("Dono.Email", request.Dono.Email)) yield return erro;
        foreach (var erro in Regras.Senha("Dono.Senha", request.Dono.Senha)) yield return erro;
    }

    private static IEnumerable<(string Campo, string Mensagem)> ValidarPessoa(CriarEmpresaRequest request)
    {
        var documento = Documento.Criar(request.Documento);
        if (!documento.Sucesso)
            yield return ("Documento", EmpresaErros.DocumentoInvalido.Mensagem);
        else if (documento.Valor.Tipo != request.TipoPessoa)
            yield return ("Documento", EmpresaErros.DadosIncompativeis.Mensagem);

        switch (request.TipoPessoa)
        {
            case TipoPessoa.Fisica when request is { PessoaFisica: { } pf, PessoaJuridica: null }:
                var fisica = DadosPessoaFisica.Criar(pf.NomeCompleto, pf.DataNascimento);
                if (!fisica.Sucesso)
                    yield return ("PessoaFisica", fisica.Erro!.Mensagem);
                break;

            case TipoPessoa.Juridica when request is { PessoaJuridica: { } pj, PessoaFisica: null }:
                var juridica = DadosPessoaJuridica.Criar(pj.RazaoSocial, pj.InscricaoEstadual,
                    pj.InscricaoMunicipal, pj.ResponsavelNome, pj.ResponsavelCpf);
                if (!juridica.Sucesso)
                    yield return ("PessoaJuridica", juridica.Erro!.Mensagem);
                break;

            default:
                yield return ("TipoPessoa", EmpresaErros.DadosIncompativeis.Mensagem);
                break;
        }
    }
}
