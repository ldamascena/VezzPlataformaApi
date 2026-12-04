using Vezz.Domain.Common;

namespace Vezz.Domain.Clientes;

/// <summary>Cadastro do cliente em um salão. Fica no banco da empresa.</summary>
public class Cliente : Entidade
{
    public string ClienteId { get; private set; } = null!;
    public override string Chave => ClienteId;

    public const int TextoMaximo = 500;

    private Cliente() { }

    public string Nome { get; private set; } = null!;
    public string Telefone { get; private set; } = null!;
    public string? Email { get; private set; }
    public DateOnly? DataNascimento { get; private set; }

    // Anotações internas do salão: o cliente não as vê.
    public string? Observacoes { get; private set; }

    // Dado de saúde: só é gravado com consentimento.
    public string? Alergias { get; private set; }
    public DateTime? ConsentimentoSaudeEm { get; private set; }

    // Nulo em cadastro feito no balcão.
    public string? ContaClienteId { get; private set; }

    public static Cliente CriarNoBalcao(DadosPessoais dados)
    {
        var cliente = new Cliente();
        cliente.Atualizar(dados);
        return cliente;
    }

    /// <summary>O clienteId é o da conta, o que impede dois vínculos da mesma conta no salão.</summary>
    public static Cliente CriarPeloApp(ContaCliente conta)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(conta.ContaClienteId);
        return new Cliente
        {
            ClienteId = conta.ContaClienteId,
            ContaClienteId = conta.ContaClienteId,
            Nome = conta.Nome,
            Telefone = conta.Telefone,
            Email = conta.Email,
            DataNascimento = conta.DataNascimento
        };
    }

    /// <summary>
    /// Quem volta depois de excluído recomeça: dados atuais da conta, sem alergias nem anotações antigas.
    /// </summary>
    public void Reativar(ContaCliente conta)
    {
        Restaurar();
        Nome = conta.Nome;
        Telefone = conta.Telefone;
        Email = conta.Email;
        DataNascimento = conta.DataNascimento;
        Observacoes = null;
        Alergias = null;
        ConsentimentoSaudeEm = null;
    }

    public void Atualizar(DadosPessoais dados)
    {
        Nome = dados.Nome;
        Telefone = dados.Telefone;
        Email = dados.Email;
        DataNascimento = dados.DataNascimento;
    }

    public Result DefinirObservacoes(string? observacoes)
    {
        var texto = Limpar(observacoes);
        if (texto?.Length > TextoMaximo)
            return Result.Falha(ClienteErros.TextoLongo);

        Observacoes = texto;
        return Result.Ok();
    }

    public Result DefinirAlergias(string? alergias, bool consentimento)
    {
        var texto = Limpar(alergias);
        if (texto?.Length > TextoMaximo)
            return Result.Falha(ClienteErros.TextoLongo);

        // Manter o mesmo texto já consentido não exige novo consentimento.
        if (texto == Alergias)
            return Result.Ok();

        if (texto is not null && !consentimento)
            return Result.Falha(ClienteErros.SemConsentimento);

        Alergias = texto;
        ConsentimentoSaudeEm = texto is null ? null : DateTime.UtcNow;
        return Result.Ok();
    }

    private static string? Limpar(string? texto) => string.IsNullOrWhiteSpace(texto) ? null : texto.Trim();
}
