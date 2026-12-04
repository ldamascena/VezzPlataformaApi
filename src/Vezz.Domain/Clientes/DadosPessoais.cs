using Vezz.Domain.Common;

namespace Vezz.Domain.Clientes;

/// <summary>Dados já validados, comuns à conta do cliente e ao cadastro dele no salão.</summary>
public sealed record DadosPessoais
{
    private DadosPessoais() { }

    public required string Nome { get; init; }
    public required string Telefone { get; init; }
    public string? Email { get; init; }
    public DateOnly? DataNascimento { get; init; }

    public static Result<DadosPessoais> Criar(
        string? nome, string? telefone, string? email, DateOnly? dataNascimento)
    {
        var nomeLimpo = nome?.Trim() ?? "";
        if (nomeLimpo.Length is < 2 or > 100)
            return ClienteErros.NomeInvalido;

        var numero = NormalizarTelefone(telefone);
        if (numero.Length is < 10 or > 11 || !numero.All(char.IsAsciiDigit))
            return ClienteErros.TelefoneInvalido;

        var correio = string.IsNullOrWhiteSpace(email) ? null : email.Trim().ToLowerInvariant();
        if (correio is not null && (correio.Length > 254 || correio.IndexOf('@') <= 0 || correio.EndsWith('@')
            || correio.Any(char.IsWhiteSpace)))
            return ClienteErros.EmailInvalido;

        if (dataNascimento is { } data && (data.Year < 1900 || data > DateOnly.FromDateTime(DateTime.UtcNow)))
            return ClienteErros.DataNascimentoInvalida;

        return new DadosPessoais
        {
            Nome = nomeLimpo,
            Telefone = numero,
            Email = correio,
            DataNascimento = dataNascimento
        };
    }

    /// <summary>Só DDD e número, para o mesmo telefone não virar duas contas.</summary>
    public static string NormalizarTelefone(string? telefone)
    {
        var numero = new string((telefone ?? "").Where(c => c is not (' ' or '(' or ')' or '-' or '+')).ToArray());
        return numero.Length is 12 or 13 && numero.StartsWith("55") ? numero[2..] : numero;
    }
}
