using Vezz.Domain.Common;

namespace Vezz.Domain.Clientes;

/// <summary>Login único do cliente no Vezz, válido para todos os salões.</summary>
public class ContaCliente : Entidade
{
    public string ContaClienteId { get; private set; } = null!;
    public override string Chave => ContaClienteId;

    private ContaCliente() { }

    public string Nome { get; private set; } = null!;
    public string Telefone { get; private set; } = null!;
    public string SenhaHash { get; private set; } = null!;
    public string? Email { get; private set; }
    public DateOnly? DataNascimento { get; private set; }

    // Sempre falso até existir verificação por SMS ou WhatsApp.
    public bool TelefoneVerificado { get; private set; }

    public static ContaCliente Criar(DadosPessoais dados, string senhaHash)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(senhaHash);
        var conta = new ContaCliente { SenhaHash = senhaHash };
        conta.Atualizar(dados);
        return conta;
    }

    public void Atualizar(DadosPessoais dados)
    {
        if (dados.Telefone != Telefone)
            TelefoneVerificado = false;

        Nome = dados.Nome;
        Telefone = dados.Telefone;
        Email = dados.Email;
        DataNascimento = dados.DataNascimento;
    }
}
