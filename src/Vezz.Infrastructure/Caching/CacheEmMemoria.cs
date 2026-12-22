using Microsoft.Extensions.Caching.Memory;
using Vezz.Application.Abstractions;

namespace Vezz.Infrastructure.Caching;

public class CacheEmMemoria(IMemoryCache memoria) : ICache
{
    public async Task<T> ObterOuCriarAsync<T>(
        string chave, Func<CancellationToken, Task<T>> criar, TimeSpan validade, CancellationToken ct)
    {
        if (memoria.TryGetValue(chave, out T? guardado) && guardado is not null)
            return guardado;

        var valor = await criar(ct);
        memoria.Set(chave, valor, validade);
        return valor;
    }

    public void Remover(string chave) => memoria.Remove(chave);
}
