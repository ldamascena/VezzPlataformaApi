namespace Vezz.Application.Abstractions;

public interface IUsuarioLogado
{
    /// <summary>Nulo fora de uma requisição autenticada.</summary>
    string? Id { get; }
}
