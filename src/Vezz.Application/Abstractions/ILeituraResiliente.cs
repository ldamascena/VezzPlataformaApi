namespace Vezz.Application.Abstractions;

/// <summary>Executa uma leitura com retry. Não use para escritas: repeti-las pode duplicar dados.</summary>
public interface ILeituraResiliente
{
    Task<T> ExecutarAsync<T>(Func<CancellationToken, Task<T>> leitura, CancellationToken ct);
}
