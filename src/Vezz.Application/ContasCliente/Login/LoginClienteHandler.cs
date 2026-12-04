using Microsoft.EntityFrameworkCore;
using Vezz.Application.Abstractions;
using Vezz.Application.Common;
using Vezz.Domain.Clientes;
using Vezz.Domain.Common;

namespace Vezz.Application.ContasCliente.Login;

public record LoginClienteCommand(string Telefone, string Senha);

public class LoginClienteHandler(
    IPlataformaContext context, ILeituraResiliente leitura, ISenhaHasher hasher, ITokenService tokens)
{
    public async Task<Result<TokenGerado>> HandleAsync(LoginClienteCommand command, CancellationToken ct)
    {
        var telefone = DadosPessoais.NormalizarTelefone(command.Telefone);
        var conta = await leitura.ExecutarAsync<ContaCliente?>(
            async token => await context.ContasCliente.AsNoTracking()
                .FirstOrDefaultAsync(c => c.Telefone == telefone, token), ct);

        if (conta is null || !hasher.Verificar(conta.SenhaHash, command.Senha))
            return ClienteErros.CredenciaisInvalidas;

        return tokens.Gerar(conta);
    }
}
