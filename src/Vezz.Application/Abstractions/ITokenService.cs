using Vezz.Domain.Clientes;
using Vezz.Domain.Usuarios;

namespace Vezz.Application.Abstractions;

public record TokenGerado(string Token, DateTime ExpiraEm);

public interface ITokenService
{
    TokenGerado Gerar(Usuario usuario);
    TokenGerado Gerar(ContaCliente conta);
}
