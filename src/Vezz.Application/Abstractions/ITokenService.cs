using Vezz.Domain.Clientes;
using Vezz.Domain.Usuarios;

namespace Vezz.Application.Abstractions;

public record TokenGerado(string Token, DateTime ExpiraEm);

public interface ITokenService
{
    TokenGerado Gerar(Usuario usuario);
    TokenGerado Gerar(ContaCliente conta);

    /// <summary>
    /// Acesso de suporte: o painel do dono da empresa, curto (<see cref="Vezz.Domain.Plataforma.AcessoSuporte.MinutosDeValidade"/>
    /// minutos) e marcado com o acesso auditado. Quem recebe só consulta.
    /// </summary>
    TokenGerado GerarSuporte(Usuario dono, string acessoSuporteId, DateTime expiraEm);
}
