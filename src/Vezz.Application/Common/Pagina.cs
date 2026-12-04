namespace Vezz.Application.Common;

public record Pagina<T>(IReadOnlyList<T> Itens, int Numero, int Tamanho, long Total);
