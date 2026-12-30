using System.Security.Claims;
using System.Text;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Vezz.Application.Abstractions;
using Vezz.Domain.Clientes;
using Vezz.Domain.Usuarios;

namespace Vezz.Infrastructure.Security;

public class TokenService(IOptions<JwtOptions> options) : ITokenService
{
    public TokenGerado Gerar(Usuario usuario)
    {
        List<Claim> claims =
        [
            new("sub", usuario.UsuarioId),
            new("email", usuario.Email),
            new("role", usuario.Perfil)
        ];
        if (usuario.EmpresaId is { } empresaId)
            claims.Add(new("empresa_id", empresaId));

        return Assinar(claims);
    }

    public TokenGerado GerarSuporte(Usuario dono, string acessoSuporteId, DateTime expiraEm) =>
        Assinar(
        [
            new("sub", dono.UsuarioId), new("email", dono.Email), new("role", dono.Perfil),
            new("empresa_id", dono.EmpresaId!), new("suporte", acessoSuporteId)
        ], expiraEm);

    // O token do cliente não tem empresa: a conta vale para todos os salões.
    public TokenGerado Gerar(ContaCliente conta) =>
        Assinar([new("sub", conta.ContaClienteId), new("role", Perfis.Cliente)]);

    public DateTime ExpiracaoDoRefresh() => DateTime.UtcNow.AddDays(options.Value.RefreshExpiraEmDias);

    private TokenGerado Assinar(IEnumerable<Claim> claims, DateTime? validoAte = null)
    {
        var jwt = options.Value;
        var expiraEm = validoAte ?? DateTime.UtcNow.AddMinutes(jwt.ExpiraEmMinutos);

        var token = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = jwt.Issuer,
            Audience = jwt.Audience,
            Expires = expiraEm,
            Subject = new ClaimsIdentity(claims),
            SigningCredentials = new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.Key)), SecurityAlgorithms.HmacSha256)
        });

        return new(token, expiraEm);
    }
}
