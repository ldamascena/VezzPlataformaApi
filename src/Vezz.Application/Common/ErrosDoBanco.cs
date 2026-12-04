using System.Data.Common;
using Microsoft.EntityFrameworkCore;

namespace Vezz.Application.Common;

/// <summary>Restrições do banco, pelos códigos padrão SQLSTATE.</summary>
public static class ErrosDoBanco
{
    public static bool Duplicado(this DbUpdateException ex) => ex.InnerException is DbException { SqlState: "23505" };

    public static bool Sobreposto(this DbUpdateException ex) => ex.InnerException is DbException { SqlState: "23P01" };
}
