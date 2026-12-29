using Vezz.Domain.Plataforma;

namespace Vezz.Application.Abstractions;

/// <summary>Guarda eventos para o suporte. Nunca lança: falhar ao registrar não pode derrubar a requisição.</summary>
public interface IRegistroEventos
{
    Task RegistrarAsync(
        TipoEvento tipo, string? empresaId, string? usuarioId, string descricao,
        string? caminho = null, int? statusHttp = null);
}
