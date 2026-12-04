using Microsoft.AspNetCore.HttpOverrides;

namespace Vezz.Api.Common;

public static class ProxyExtensions
{
    /// <summary>
    /// Atrás de um proxy, o IP real vem em X-Forwarded-For. Só é aceito das redes em
    /// Proxy:RedesConfiaveis (CIDR, separadas por vírgula), porque o cabeçalho pode ser forjado.
    /// </summary>
    public static WebApplication UseProxyConfiavel(this WebApplication app)
    {
        var redes = app.Configuration["Proxy:RedesConfiaveis"]?
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (redes is not { Length: > 0 })
            return app;

        var options = new ForwardedHeadersOptions
        {
            ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto
        };
        foreach (var rede in redes)
            options.KnownIPNetworks.Add(System.Net.IPNetwork.Parse(rede));

        app.UseForwardedHeaders(options);
        return app;
    }
}
