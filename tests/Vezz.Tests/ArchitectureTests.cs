using System.Reflection;
using Vezz.Application;
using Vezz.Domain.Empresas;

namespace Vezz.Tests;

public class ArchitectureTests
{
    private static string[] Referencias(Assembly assembly) =>
        assembly.GetReferencedAssemblies().Select(a => a.Name!).ToArray();

    [Fact]
    public void Domain_nao_depende_de_outras_camadas_nem_do_banco()
    {
        Assert.DoesNotContain(Referencias(typeof(Empresa).Assembly),
            nome => nome.StartsWith("Vezz") || nome.StartsWith("Npgsql")
                || nome.StartsWith("Microsoft.EntityFrameworkCore")
                || nome.StartsWith("Microsoft.AspNetCore"));
    }

    [Fact]
    public void Application_nao_depende_de_Infrastructure_nem_da_Api()
    {
        var referencias = Referencias(typeof(DependencyInjection).Assembly);

        Assert.DoesNotContain("Vezz.Infrastructure", referencias);
        Assert.DoesNotContain("Vezz.Api", referencias);
        Assert.DoesNotContain(referencias, nome => nome.StartsWith("Microsoft.AspNetCore"));
    }
}
