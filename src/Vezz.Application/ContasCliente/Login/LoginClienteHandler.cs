using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Vezz.Application.Abstractions;
using Vezz.Application.Auth.Refresh;
using Vezz.Application.Common;
using Vezz.Domain.Clientes;
using Vezz.Domain.Common;

namespace Vezz.Application.ContasCliente.Login;

public record LoginClienteCommand(string Telefone, string Senha, bool ManterConectado = false);

public class LoginClienteHandler(
    IPlataformaContext context, ILeituraResiliente leitura, ISenhaHasher hasher, ITokenService tokens,
    EmissorDeRefresh refresh, ILogger<LoginClienteHandler> logger)
{
    public async Task<Result<TokenGerado>> HandleAsync(LoginClienteCommand command, CancellationToken ct)
    {
        var telefone = DadosPessoais.NormalizarTelefone(command.Telefone);
        var conta = await leitura.ExecutarAsync<ContaCliente?>(
            async token => await context.ContasCliente.AsNoTracking()
                .FirstOrDefaultAsync(c => c.Telefone == telefone, token), ct);

        if (conta is null || !hasher.Verificar(conta.SenhaHash, command.Senha))
        {
            // Sem telefone no log; só o id, quando a conta existe.
            logger.LogWarning("Login de cliente recusado (ContaClienteId {ContaClienteId})", conta?.ContaClienteId);
            return ClienteErros.CredenciaisInvalidas;
        }

        var acesso = tokens.Gerar(conta);
        if (!command.ManterConectado)
            return acesso;

        acesso = refresh.Emitir(conta, acesso);
        await context.SaveChangesAsync(ct);
        return acesso;
    }
}
