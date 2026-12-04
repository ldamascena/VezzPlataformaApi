namespace Vezz.Domain.Common;

/// <summary>Campos que toda tabela tem.</summary>
public abstract class Entidade
{
    /// <summary>Valor da chave. Cada entidade a expõe com nome próprio (empresaId, clienteId...).</summary>
    public abstract string Chave { get; }
    public DateTime CriadoEm { get; private set; }

    // Nulo quando a ação é do próprio sistema.
    public string? CriadoPor { get; private set; }

    public DateTime? AtualizadoEm { get; private set; }
    public string? AtualizadoPor { get; private set; }
    public DateTime? ExcluidoEm { get; private set; }

    public bool Excluido => ExcluidoEm is not null;

    public void RegistrarCriacao(string? usuarioId)
    {
        CriadoEm = DateTime.UtcNow;
        CriadoPor = usuarioId;
    }

    public void RegistrarAtualizacao(string? usuarioId)
    {
        AtualizadoEm = DateTime.UtcNow;
        AtualizadoPor = usuarioId;
    }

    /// <summary>Exclusão lógica: o registro continua no banco. Quem excluiu fica em AtualizadoPor.</summary>
    public void Excluir() => ExcluidoEm ??= DateTime.UtcNow;

    public void Restaurar() => ExcluidoEm = null;
}
