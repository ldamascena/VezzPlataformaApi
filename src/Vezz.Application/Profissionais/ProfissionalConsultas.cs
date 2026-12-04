using Microsoft.EntityFrameworkCore;
using Vezz.Application.Abstractions;
using Vezz.Application.Common;

namespace Vezz.Application.Profissionais;

public record ProfissionalResponse(string ProfissionalId, string Nome, bool Ativo);

/// <summary>Quem atende é qualquer usuário ativo da empresa: dono ou profissional.</summary>
public class ProfissionalConsultas(IPlataformaContext context, ILeituraResiliente leitura)
{
    public async Task<bool> ExisteAsync(string empresaId, string profissionalId, CancellationToken ct) =>
        Guid.TryParse(profissionalId, out _)
        && await context.Usuarios.AnyAsync(
            u => u.UsuarioId == profissionalId && u.EmpresaId == empresaId && u.Ativo, ct);

    public async Task<IReadOnlyList<ProfissionalResponse>> ListarAsync(
        string empresaId, CancellationToken ct, bool incluirInativos = false)
    {
        var usuarios = await leitura.ExecutarAsync(
            token => context.Usuarios.AsNoTracking()
                .Where(u => u.EmpresaId == empresaId && (incluirInativos || u.Ativo))
                .OrderBy(u => u.Nome).Take(200).ToListAsync(token), ct);

        return usuarios.Select(u => new ProfissionalResponse(u.UsuarioId, u.Nome, u.Ativo)).ToList();
    }
}
