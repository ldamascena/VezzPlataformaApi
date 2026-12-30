using System.Security.Cryptography;
using System.Text;
using Vezz.Domain.Common;

namespace Vezz.Domain.Autenticacao;

public enum SituacaoSessao { Valida, Expirada, Revogada, UsadaHaPouco, Reutilizada }

public static class SessaoErros
{
    public static readonly Erro Invalida = new(TipoErro.NaoAutorizado, "Sessão expirada. Entre novamente.");
}

/// <summary>
/// Sessão de longa duração: o app troca o refresh token por um token de acesso novo sem pedir a senha.
/// Guarda só o hash do token. Cada uso gera outro token na mesma família; usar de novo um token já gasto
/// indica roubo e derruba a família inteira.
/// </summary>
public class SessaoRefresh : Entidade
{
    /// <summary>Segundos em que um token recém-gasto é só recusado: duas renovações simultâneas não derrubam a sessão.</summary>
    public const int SegundosDeTolerancia = 30;

    public string SessaoRefreshId { get; private set; } = null!;
    public override string Chave => SessaoRefreshId;

    private SessaoRefresh() { }

    /// <summary>Dono da sessão: um usuário do salão ou uma conta de cliente (exatamente um dos dois).</summary>
    public string? UsuarioId { get; private set; }
    public string? ContaClienteId { get; private set; }

    public string TokenHash { get; private set; } = null!;
    public string FamiliaId { get; private set; } = null!;
    public DateTime ExpiraEm { get; private set; }
    public DateTime? UsadoEm { get; private set; }
    public DateTime? RevogadoEm { get; private set; }

    public static SessaoRefresh ParaUsuario(string usuarioId, string tokenHash, string? familiaId, DateTime expiraEm)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(usuarioId);
        return Nova(usuarioId, null, tokenHash, familiaId, expiraEm);
    }

    public static SessaoRefresh ParaConta(string contaClienteId, string tokenHash, string? familiaId, DateTime expiraEm)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(contaClienteId);
        return Nova(null, contaClienteId, tokenHash, familiaId, expiraEm);
    }

    private static SessaoRefresh Nova(string? usuarioId, string? contaId, string tokenHash, string? familiaId, DateTime expiraEm)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tokenHash);
        return new SessaoRefresh
        {
            UsuarioId = usuarioId,
            ContaClienteId = contaId,
            TokenHash = tokenHash,
            FamiliaId = familiaId ?? Guid.CreateVersion7().ToString(),
            ExpiraEm = expiraEm
        };
    }

    /// <summary>Token novo (aleatório, 256 bits) e o hash que vai para o banco.</summary>
    public static (string Token, string Hash) NovoToken()
    {
        var token = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))
            .Replace('+', '-').Replace('/', '_').TrimEnd('=');
        return (token, HashDe(token));
    }

    public static string HashDe(string token) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    public SituacaoSessao Avaliar(DateTime agora)
    {
        if (RevogadoEm is not null) return SituacaoSessao.Revogada;
        if (ExpiraEm <= agora) return SituacaoSessao.Expirada;
        if (UsadoEm is null) return SituacaoSessao.Valida;
        return (agora - UsadoEm.Value).TotalSeconds < SegundosDeTolerancia
            ? SituacaoSessao.UsadaHaPouco
            : SituacaoSessao.Reutilizada;
    }

    public void MarcarUsada(DateTime agora) => UsadoEm = agora;
    public void Revogar(DateTime agora) => RevogadoEm ??= agora;
}
