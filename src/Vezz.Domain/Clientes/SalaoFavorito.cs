using Vezz.Domain.Common;

namespace Vezz.Domain.Clientes;

/// <summary>Salão que o cliente marcou como favorito. Fica no banco central, ligado à conta.</summary>
public class SalaoFavorito : Entidade
{
    public string SalaoFavoritoId { get; private set; } = null!;
    public override string Chave => SalaoFavoritoId;

    private SalaoFavorito() { }

    public string ContaClienteId { get; private set; } = null!;
    public string EmpresaId { get; private set; } = null!;

    public static SalaoFavorito Criar(string contaClienteId, string empresaId) =>
        new() { ContaClienteId = contaClienteId, EmpresaId = empresaId };
}
