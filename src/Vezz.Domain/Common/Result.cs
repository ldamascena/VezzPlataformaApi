namespace Vezz.Domain.Common;

public enum TipoErro { Validacao, NaoEncontrado, Conflito, NaoAutorizado, Proibido }

public record Erro(TipoErro Tipo, string Mensagem, IReadOnlyDictionary<string, object?>? Extensoes = null);

public class Result
{
    protected Result(Erro? erro) => Erro = erro;

    public Erro? Erro { get; }
    public bool Sucesso => Erro is null;

    public static Result Ok() => new(null);
    public static Result Falha(Erro erro) => new(erro);
}

public class Result<T> : Result
{
    private readonly T? _valor;

    private Result(T? valor, Erro? erro) : base(erro) => _valor = valor;

    public T Valor => Sucesso ? _valor! : throw new InvalidOperationException("Resultado sem valor.");

    public static Result<T> De(T valor) => new(valor, null);
    public static implicit operator Result<T>(T valor) => new(valor, null);
    public static implicit operator Result<T>(Erro erro) => new(default, erro);
}
