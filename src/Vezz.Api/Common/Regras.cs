using System.Net.Mail;

namespace Vezz.Api.Common;

/// <summary>Regras de entrada usadas por mais de um validador.</summary>
public static class Regras
{
    public static IEnumerable<(string Campo, string Mensagem)> Nome(string campo, string? nome)
    {
        if ((nome?.Trim().Length ?? 0) is < 2 or > 100)
            yield return (campo, "O nome deve ter entre 2 e 100 caracteres.");
    }

    public static IEnumerable<(string Campo, string Mensagem)> Email(string campo, string? email)
    {
        var texto = email?.Trim();
        if (texto is null || texto.Length > 254 || !MailAddress.TryCreate(texto, out var lido) || lido.Address != texto)
            yield return (campo, "Informe um e-mail válido.");
    }

    public static IEnumerable<(string Campo, string Mensagem)> Senha(string campo, string? senha)
    {
        if (senha is null || senha.Length is < 8 or > 100)
            yield return (campo, "A senha deve ter entre 8 e 100 caracteres.");
    }
}
