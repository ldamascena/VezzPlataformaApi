using Vezz.Domain.Common;

namespace Vezz.Domain.Empresas;

public sealed class Endereco
{
    private static readonly HashSet<string> Estados =
    [
        "AC", "AL", "AP", "AM", "BA", "CE", "DF", "ES", "GO", "MA", "MT", "MS", "MG", "PA",
        "PB", "PR", "PE", "PI", "RJ", "RN", "RS", "RO", "RR", "SC", "SP", "SE", "TO"
    ];

    private Endereco() { }

    public string Cep { get; private set; } = null!;
    public string Logradouro { get; private set; } = null!;
    public string Numero { get; private set; } = null!;
    public string? Complemento { get; private set; }
    public string Bairro { get; private set; } = null!;
    public string Cidade { get; private set; } = null!;
    public string Uf { get; private set; } = null!;

    // Opcional: enviada por quem cadastra (GPS do aparelho ou pino no mapa).
    public Coordenadas? Localizacao { get; private set; }

    public static Result<Endereco> Criar(
        string? cep, string? logradouro, string? numero, string? complemento,
        string? bairro, string? cidade, string? uf, double? latitude = null, double? longitude = null)
    {
        var digitos = (cep ?? "").Replace("-", "").Trim();
        var estado = (uf ?? "").Trim().ToUpperInvariant();
        string[] obrigatorios = [logradouro?.Trim() ?? "", numero?.Trim() ?? "", bairro?.Trim() ?? "", cidade?.Trim() ?? ""];

        if (digitos.Length != 8 || !digitos.All(char.IsAsciiDigit) || !Estados.Contains(estado)
            || obrigatorios.Any(texto => texto.Length is 0 or > 100) || complemento?.Length > 100)
            return EmpresaErros.EnderecoInvalido;

        Coordenadas? localizacao = null;
        if (latitude is not null || longitude is not null)
        {
            // As duas juntas, ou nenhuma.
            if (latitude is not { } lat || longitude is not { } lng)
                return EmpresaErros.CoordenadasInvalidas;

            var coordenadas = Coordenadas.Criar(lat, lng);
            if (!coordenadas.Sucesso)
                return coordenadas.Erro!;
            localizacao = coordenadas.Valor;
        }

        return new Endereco
        {
            Cep = digitos,
            Logradouro = obrigatorios[0],
            Numero = obrigatorios[1],
            Complemento = string.IsNullOrWhiteSpace(complemento) ? null : complemento.Trim(),
            Bairro = obrigatorios[2],
            Cidade = obrigatorios[3],
            Uf = estado,
            Localizacao = localizacao
        };
    }
}
