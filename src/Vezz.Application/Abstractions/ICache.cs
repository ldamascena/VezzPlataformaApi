namespace Vezz.Application.Abstractions;

/// <summary>
/// Cache de leitura. Hoje em memória, o que vale para uma única instância da API; com mais
/// de uma, a invalidação não chega às outras e a validade curta é a única proteção.
/// Quem altera um dado cacheado remove a chave dele (ver <see cref="ChavesCache"/>).
/// </summary>
public interface ICache
{
    /// <summary>Devolve o valor guardado ou o cria. Se a criação falhar, nada é guardado.</summary>
    Task<T> ObterOuCriarAsync<T>(
        string chave, Func<CancellationToken, Task<T>> criar, TimeSpan validade, CancellationToken ct);

    void Remover(string chave);
}

/// <summary>Todas as chaves num lugar só, para quem lê e quem invalida usarem o mesmo texto.</summary>
public static class ChavesCache
{
    public static string EmpresaAtiva(string empresaId) => $"empresa:{empresaId}:ativa";
    public static string UsuarioAtivo(string empresaId, string usuarioId) => $"usuario:{empresaId}:{usuarioId}:ativo";
    public static string Configuracao(string empresaId) => $"empresa:{empresaId}:configuracao";
}
