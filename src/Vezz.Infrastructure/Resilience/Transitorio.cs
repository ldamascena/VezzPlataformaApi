using System.Data.Common;

namespace Vezz.Infrastructure.Resilience;

/// <summary>Falha passageira do banco: rede, reinício ou excesso de conexões.</summary>
public static class Transitorio
{
    // O EF pode embrulhar a falha do driver em outra exceção.
    public static bool Falha(Exception ex) =>
        ex is TimeoutException or DbException { IsTransient: true }
        || ex.InnerException is TimeoutException or DbException { IsTransient: true };
}
