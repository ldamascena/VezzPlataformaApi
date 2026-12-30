using Vezz.Api.Common;
using Vezz.Application.Auth.Login;
using Vezz.Application.Auth.Refresh;

namespace Vezz.Api.Features.Auth;

public record LoginRequest(string Email, string Senha, bool ManterConectado = false);

public record RefreshRequest(string RefreshToken);

public static class AuthRequestMappings
{
    public static LoginCommand ParaCommand(this LoginRequest request) => new(request.Email, request.Senha, request.ManterConectado);

    public static RefreshCommand ParaCommand(this RefreshRequest request) => new(request.RefreshToken);

    public static SairCommand ParaSair(this RefreshRequest request) => new(request.RefreshToken);
}

public class RefreshValidador : IValidador<RefreshRequest>
{
    public IEnumerable<(string Campo, string Mensagem)> Validar(RefreshRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.RefreshToken) || request.RefreshToken.Length > 200)
            yield return ("RefreshToken", "Informe o token de renovação.");
    }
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
