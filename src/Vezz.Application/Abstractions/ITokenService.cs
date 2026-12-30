using Vezz.Domain.Clientes;
using Vezz.Domain.Usuarios;

namespace Vezz.Application.Abstractions;

/// <summary>Token de acesso. O refresh token só vem quando o app pediu para manter a sessão (ManterConectado).</summary>
public record TokenGerado(string Token, DateTime ExpiraEm, string? RefreshToken = null, DateTime? RefreshExpiraEm = null);

public interface ITokenService
{
    TokenGerado Gerar(Usuario usuario);
    TokenGerado Gerar(ContaCliente conta);

    /// <summary>Quando um refresh token emitido agora deixa de valer.</summary>
    DateTime ExpiracaoDoRefresh();

    /// <summary>
    /// Acesso de suporte: o painel do dono da empresa, curto (<see cref="Vezz.Domain.Plataforma.AcessoSuporte.MinutosDeValidade"/>
    /// minutos) e marcado com o acesso auditado. Quem recebe só consulta.
    /// </summary>
    TokenGerado GerarSuporte(Usuario dono, string acessoSuporteId, DateTime expiraEm);
}
