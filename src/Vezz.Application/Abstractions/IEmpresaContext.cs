using Microsoft.EntityFrameworkCore;
using Vezz.Domain.Agenda;
using Vezz.Domain.Clientes;
using Vezz.Domain.Configuracoes;
using Vezz.Domain.Empresas;
using Vezz.Domain.Idempotencia;
using Vezz.Domain.Servicos;

namespace Vezz.Application.Abstractions;

/// <summary>Banco de uma única empresa. Excluídos ficam fora das consultas.</summary>
public interface IEmpresaContext : IAsyncDisposable
{
    DbSet<ConfiguracaoEmpresa> Configuracoes { get; }
    DbSet<Cliente> Clientes { get; }
    DbSet<Servico> Servicos { get; }
    DbSet<Pedido> Pedidos { get; }
    DbSet<Agendamento> Agendamentos { get; }
    DbSet<Encaixe> Encaixes { get; }
    DbSet<RegistroIdempotencia> Idempotencias { get; }

    Task<int> SaveChangesAsync(CancellationToken ct);
}

public interface IEmpresaContextFactory
{
    /// <summary>Quem chama descarta o contexto (await using).</summary>
    /// <param name="empresaId">Para usuários de empresa, sempre o do token, nunca o enviado na requisição.</param>
    IEmpresaContext Para(string empresaId);

    /// <summary>Cria o banco da empresa, ou aplica o que faltar nele.</summary>
    Task CriarBancoAsync(Empresa empresa, CancellationToken ct);

    /// <summary>Somente para desfazer um cadastro que falhou.</summary>
    Task RemoverBancoAsync(Empresa empresa, CancellationToken ct);
}
