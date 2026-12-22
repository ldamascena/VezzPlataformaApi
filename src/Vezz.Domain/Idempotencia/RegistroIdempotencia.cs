using Vezz.Domain.Common;

namespace Vezz.Domain.Idempotencia;

public enum EstadoIdempotencia
{
    Processando = 1,
    Concluido = 2,

    /// <summary>A primeira tentativa falhou; a mesma chave pode ser usada de novo.</summary>
    Liberado = 3
}

/// <summary>
/// Resposta guardada para uma Idempotency-Key. A chave vale por usuário. Passada a validade,
/// o próprio registro é reaproveitado, sem apagar nada.
/// </summary>
public class RegistroIdempotencia : Entidade
{
    public static readonly TimeSpan Validade = TimeSpan.FromHours(24);

    // Uma tentativa "processando" além disso é tida como abandonada (processo caiu).
    public static readonly TimeSpan LimiteProcessando = TimeSpan.FromMinutes(2);

    private RegistroIdempotencia() { }

    public string RegistroIdempotenciaId { get; private set; } = null!;
    public override string Chave => RegistroIdempotenciaId;

    public string UsuarioId { get; private set; } = null!;
    public string ChaveCliente { get; private set; } = null!;
    public string Impressao { get; private set; } = null!;
    public EstadoIdempotencia Estado { get; private set; }
    public DateTime IniciadoEm { get; private set; }
    public DateTime ExpiraEm { get; private set; }

    public int? StatusCode { get; private set; }
    public string? Corpo { get; private set; }

    public static RegistroIdempotencia Iniciar(string usuarioId, string chaveCliente, string impressao, DateTime agora)
    {
        var registro = new RegistroIdempotencia { UsuarioId = usuarioId, ChaveCliente = chaveCliente };
        registro.Reiniciar(impressao, agora);
        return registro;
    }

    public bool Expirado(DateTime agora) => agora >= ExpiraEm;

    public bool Abandonado(DateTime agora) =>
        Estado == EstadoIdempotencia.Processando && agora - IniciadoEm >= LimiteProcessando;

    public void Reiniciar(string impressao, DateTime agora)
    {
        Impressao = impressao;
        Estado = EstadoIdempotencia.Processando;
        IniciadoEm = agora;
        ExpiraEm = agora + Validade;
        StatusCode = null;
        Corpo = null;
    }

    public void Concluir(int statusCode, string? corpo)
    {
        Estado = EstadoIdempotencia.Concluido;
        StatusCode = statusCode;
        Corpo = corpo;
    }

    public void Liberar() => Estado = EstadoIdempotencia.Liberado;
}
