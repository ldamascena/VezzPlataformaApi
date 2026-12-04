using Vezz.Api.Common;
using Vezz.Application.Auth.Login;

namespace Vezz.Api.Features.Auth;

public record LoginRequest(string Email, string Senha);

public static class AuthRequestMappings
{
    public static LoginCommand ParaCommand(this LoginRequest request) => new(request.Email, request.Senha);
}

public class LoginValidador : IValidador<LoginRequest>
{
    public IEnumerable<(string Campo, string Mensagem)> Validar(LoginRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Email))
            yield return ("Email", "Informe o e-mail.");
        if (string.IsNullOrEmpty(request.Senha) || request.Senha.Length > 100)
            yield return ("Senha", "Informe a senha.");
    }
}
