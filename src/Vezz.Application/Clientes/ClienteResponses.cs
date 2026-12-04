using Vezz.Application.Common;
using Vezz.Domain.Clientes;

namespace Vezz.Application.Clientes;

/// <summary>Usado em listagens: sem alergias nem observações.</summary>
public record ClienteResumoResponse(string ClienteId, string Nome, string Telefone, bool VeioDoApp);

/// <summary>Visão do salão. Cadastro vindo do app tem telefone não verificado.</summary>
public record ClienteResponse(
    string ClienteId, string Nome, string Telefone, string? Email, DateOnly? DataNascimento,
    string? Observacoes, string? Alergias, DateTime? ConsentimentoSaudeEm,
    bool VeioDoApp, bool TelefoneVerificado, DateTime CriadoEm);

public static class ClienteMappings
{
    public static ClienteResumoResponse ParaResumo(this Cliente c) =>
        new(c.ClienteId, c.Nome, c.Telefone, c.ContaClienteId is not null);

    public static ClienteResponse ParaResponse(this Cliente c) => new(
        c.ClienteId, c.Nome, c.Telefone, c.Email, c.DataNascimento,
        c.Observacoes, c.Alergias, c.ConsentimentoSaudeEm,
        VeioDoApp: c.ContaClienteId is not null,
        TelefoneVerificado: false, // não há verificação ainda
        c.CriadoEm);
}
