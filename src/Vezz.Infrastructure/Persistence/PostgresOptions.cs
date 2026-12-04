using System.ComponentModel.DataAnnotations;
using Npgsql;

namespace Vezz.Infrastructure.Persistence;

public class PostgresOptions
{
    // Sem o nome do banco, que é definido conforme o caso. A senha fica em user-secrets ou no .env.
    [Required]
    public string ConnectionString { get; set; } = "";

    [Required]
    public string Database { get; set; } = "vezz_plataforma";

    [Required]
    public string PrefixoBancoEmpresa { get; set; } = "vezz_";

    public string ConexaoPlataforma() =>
        new NpgsqlConnectionStringBuilder(ConnectionString) { Database = Database }.ConnectionString;

    public string ConexaoEmpresa(string nomeBanco)
    {
        var conexao = new NpgsqlConnectionStringBuilder(ConnectionString)
        {
            Database = PrefixoBancoEmpresa + nomeBanco
        };

        // Há um pool por banco: poucos por empresa, para não esgotar as conexões do servidor.
        if (conexao.Pooling)
        {
            conexao.MaxPoolSize = Math.Min(conexao.MaxPoolSize, 10);
            conexao.ConnectionIdleLifetime = 30;
        }

        return conexao.ConnectionString;
    }
}
