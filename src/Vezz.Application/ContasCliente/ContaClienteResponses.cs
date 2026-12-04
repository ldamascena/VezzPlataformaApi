using Vezz.Application.Common;
using Vezz.Domain.Clientes;

namespace Vezz.Application.ContasCliente;

public record ContaClienteResponse(
    string ContaClienteId, string Nome, string Telefone, string? Email, DateOnly? DataNascimento,
    bool TelefoneVerificado);

/// <summary>O que o cliente vê do próprio cadastro no salão: sem as observações internas.</summary>
public record MeuCadastroResponse(
    string EmpresaId, string Nome, string Telefone, string? Email, string? Alergias,
    DateTime? ConsentimentoSaudeEm);

public static class ContaClienteMappings
{
    public static ContaClienteResponse ParaResponse(this ContaCliente c) => new(
        c.ContaClienteId, c.Nome, c.Telefone, c.Email, c.DataNascimento, c.TelefoneVerificado);

    public static MeuCadastroResponse ParaMeuCadastro(this Cliente c, string empresaId) =>
        new(empresaId, c.Nome, c.Telefone, c.Email, c.Alergias, c.ConsentimentoSaudeEm);
}
