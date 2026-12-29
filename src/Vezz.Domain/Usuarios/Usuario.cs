using Vezz.Domain.Common;

namespace Vezz.Domain.Usuarios;

public static class Perfis
{
    public const string AdminPlataforma = "AdminPlataforma";
    public const string Dono = "Dono";
    public const string Profissional = "Profissional";

    // Cliente final dos salões. A conta dele é um ContaCliente, não um Usuario.
    public const string Cliente = "Cliente";
}

public class Usuario : Entidade
{
    public string UsuarioId { get; private set; } = null!;
    public override string Chave => UsuarioId;

    private Usuario() { }

    public string Nome { get; private set; } = null!;
    public string Email { get; private set; } = null!;
    public string SenhaHash { get; private set; } = null!;
    public string Perfil { get; private set; } = null!;

    // Nulo somente para o Admin da plataforma.
    public string? EmpresaId { get; private set; }

    public bool Ativo { get; private set; }

    /// <summary>Último login com sucesso (UTC); nulo se ainda não entrou.</summary>
    public DateTime? UltimoAcessoEm { get; private set; }

    public static Usuario CriarAdminPlataforma(string nome, string email, string senhaHash) =>
        Criar(nome, email, senhaHash, Perfis.AdminPlataforma, null);

    public static Usuario CriarDono(string nome, string email, string senhaHash, string empresaId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(empresaId);
        return Criar(nome, email, senhaHash, Perfis.Dono, empresaId);
    }

    public static Usuario CriarProfissional(string nome, string email, string senhaHash, string empresaId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(empresaId);
        return Criar(nome, email, senhaHash, Perfis.Profissional, empresaId);
    }

    public void RegistrarAcesso() => UltimoAcessoEm = DateTime.UtcNow;
    public void Desativar() => Ativo = false;
    public void Reativar() => Ativo = true;

    public static string NormalizarEmail(string email) => email.Trim().ToLowerInvariant();

    private static Usuario Criar(string nome, string email, string senhaHash, string perfil, string? empresaId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(nome);
        ArgumentException.ThrowIfNullOrWhiteSpace(email);
        ArgumentException.ThrowIfNullOrWhiteSpace(senhaHash);

        return new Usuario
        {
            Nome = nome.Trim(),
            Email = NormalizarEmail(email),
            SenhaHash = senhaHash,
            Perfil = perfil,
            EmpresaId = empresaId,
            Ativo = true
        };
    }
}
