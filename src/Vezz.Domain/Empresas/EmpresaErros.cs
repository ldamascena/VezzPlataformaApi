using Vezz.Domain.Common;

namespace Vezz.Domain.Empresas;

public static class EmpresaErros
{
    public static readonly Erro NaoEncontrada = new(TipoErro.NaoEncontrado, "Empresa não encontrada.");
    public static readonly Erro DocumentoInvalido = new(TipoErro.Validacao, "Informe um CPF ou CNPJ válido.");
    public static readonly Erro DocumentoEmUso = new(TipoErro.Conflito, "CPF ou CNPJ já cadastrado.");
    public static readonly Erro Suspensa = new(TipoErro.Proibido, "Empresa suspensa.");

    public static readonly Erro EnderecoInvalido = new(TipoErro.Validacao,
        "Endereço incompleto: informe CEP, logradouro, número, bairro, cidade e UF.");

    public static readonly Erro CoordenadasInvalidas = new(TipoErro.Validacao,
        "Informe latitude (-90 a 90) e longitude (-180 a 180) juntas.");

    public static readonly Erro DadosIncompativeis = new(TipoErro.Validacao,
        "Pessoa física usa CPF e dados de pessoa física; pessoa jurídica usa CNPJ e dados de pessoa jurídica.");

    public static readonly Erro NomeCompletoInvalido = new(TipoErro.Validacao, "Informe o nome completo.");
    public static readonly Erro DataNascimentoInvalida = new(TipoErro.Validacao, "Data de nascimento inválida.");
    public static readonly Erro RazaoSocialInvalida = new(TipoErro.Validacao, "Informe a razão social.");
    public static readonly Erro InscricaoInvalida = new(TipoErro.Validacao, "Inscrição longa demais.");
    public static readonly Erro ResponsavelInvalido = new(TipoErro.Validacao,
        "Informe o nome e um CPF válido do responsável.");

    public static readonly Erro NomeInvalido = new(TipoErro.Validacao,
        $"O nome deve ter entre {Empresa.NomeMinimo} e {Empresa.NomeMaximo} caracteres.");

    public static readonly Erro SemSegmento = new(TipoErro.Validacao, "Informe ao menos um segmento válido.");
}
