using Microsoft.AspNetCore.Identity;
using Vezz.Application.Abstractions;

namespace Vezz.Infrastructure.Security;

public class SenhaHasher : ISenhaHasher
{
    private static readonly object Alvo = new();
    private readonly PasswordHasher<object> _hasher = new();

    public string Gerar(string senha) => _hasher.HashPassword(Alvo, senha);

    public bool Verificar(string senhaHash, string senha) =>
        _hasher.VerifyHashedPassword(Alvo, senhaHash, senha) != PasswordVerificationResult.Failed;
}
