using Microsoft.EntityFrameworkCore;
using Vezz.Application.Abstractions;
using Vezz.Application.Common;
using Vezz.Domain.Common;
using Vezz.Domain.Empresas;
using Vezz.Domain.Plataforma;
using Vezz.Domain.Usuarios;

namespace Vezz.Application.Plataforma;

// ---------- Suporte com acesso auditado ----------

public record SuporteResponse(string Token, DateTime ExpiraEm, string EmpresaId, string EmpresaNome, string AcessoSuporteId);

public record AcessoSuporteResponse(
    string AcessoSuporteId, string EmpresaId, string EmpresaNome, string AdminId, string AdminNome,
    string Motivo, DateTime Em, DateTime ExpiraEm);

public class IniciarSuporteHandler(
    IPlataformaContext context, ITokenService tokens, ILeituraResiliente leitura)
{
    public async Task<Result<SuporteResponse>> HandleAsync(
        string empresaId, string adminId, string motivo, CancellationToken ct)
    {
        if (!Guid.TryParse(empresaId, out _))
            return EmpresaErros.NaoEncontrada;

        var empresa = await leitura.ExecutarAsync<Empresa?>(
            async token => await context.Empresas.AsNoTracking().FirstOrDefaultAsync(e => e.EmpresaId == empresaId, token), ct);
        if (empresa is null)
            return EmpresaErros.NaoEncontrada;
        if (empresa.Status != StatusEmpresa.Ativa)
            return EmpresaErros.Suspensa;

        var acesso = AcessoSuporte.Criar(empresaId, adminId, motivo);
        if (!acesso.Sucesso)
            return acesso.Erro!;

        var dono = await context.Usuarios.AsNoTracking()
            .Where(u => u.EmpresaId == empresaId && u.Perfil == Perfis.Dono && u.Ativo)
            .OrderBy(u => u.CriadoEm).FirstOrDefaultAsync(ct);
        if (dono is null)
            return PlataformaErros.SemDono;

        // Primeiro o registro: sem ele, não há token.
        context.AcessosSuporte.Add(acesso.Valor);
        await context.SaveChangesAsync(ct);

        var token = tokens.GerarSuporte(dono, acesso.Valor.AcessoSuporteId, acesso.Valor.ExpiraEm);
        return new SuporteResponse(token.Token, token.ExpiraEm, empresaId, empresa.NomeFantasia, acesso.Valor.AcessoSuporteId);
    }
}

public class ListarAcessosSuporteHandler(IPlataformaContext context, ILeituraResiliente leitura)
{
    public async Task<Pagina<AcessoSuporteResponse>> HandleAsync(
        string? empresaId, int pagina, int tamanho, CancellationToken ct)
    {
        var consulta = context.AcessosSuporte.AsNoTracking().AsQueryable();
        if (Guid.TryParse(empresaId, out _))
            consulta = consulta.Where(a => a.EmpresaId == empresaId);
        else if (empresaId is not null)
            consulta = consulta.Where(_ => false);

        var total = await leitura.ExecutarAsync(token => consulta.LongCountAsync(token), ct);
        var itens = await leitura.ExecutarAsync(
            token => consulta.OrderByDescending(a => a.CriadoEm).ThenBy(a => a.AcessoSuporteId)
                .Skip((pagina - 1) * tamanho).Take(tamanho).ToListAsync(token), ct);

        var empresaIds = itens.Select(a => a.EmpresaId).Distinct().ToList();
        var adminIds = itens.Select(a => a.AdminId).Distinct().ToList();
        var empresas = await context.Empresas.AsNoTracking().Where(e => empresaIds.Contains(e.EmpresaId))
            .ToDictionaryAsync(e => e.EmpresaId, e => e.NomeFantasia, ct);
        var admins = await context.Usuarios.AsNoTracking().Where(u => adminIds.Contains(u.UsuarioId))
            .ToDictionaryAsync(u => u.UsuarioId, u => u.Nome, ct);

        return new(itens.Select(a => new AcessoSuporteResponse(
            a.AcessoSuporteId, a.EmpresaId, empresas.GetValueOrDefault(a.EmpresaId, "—"), a.AdminId,
            admins.GetValueOrDefault(a.AdminId, "—"), a.Motivo, a.CriadoEm, a.ExpiraEm)).ToList(), pagina, tamanho, total);
    }
}

// ---------- Eventos (logs por empresa) ----------

public record EventoResponse(
    string EventoId, TipoEvento Tipo, string? EmpresaId, string? EmpresaNome, string? UsuarioId,
    string Descricao, string? Caminho, int? StatusHttp, DateTime Em);

public class ListarEventosHandler(IPlataformaContext context, ILeituraResiliente leitura)
{
    /// <summary>Só os últimos 30 dias: o que é mais antigo deixa de aparecer.</summary>
    public const int DiasVisiveis = 30;

    public async Task<Pagina<EventoResponse>> HandleAsync(
        string? empresaId, TipoEvento? tipo, int pagina, int tamanho, CancellationToken ct)
    {
        var desde = DateTime.UtcNow.AddDays(-DiasVisiveis);
        var consulta = context.Eventos.AsNoTracking().Where(e => e.CriadoEm >= desde);
        if (empresaId is not null)
            consulta = Guid.TryParse(empresaId, out _) ? consulta.Where(e => e.EmpresaId == empresaId) : consulta.Where(_ => false);
        if (tipo is { } t)
            consulta = consulta.Where(e => e.Tipo == t);

        var total = await leitura.ExecutarAsync(token => consulta.LongCountAsync(token), ct);
        var itens = await leitura.ExecutarAsync(
            token => consulta.OrderByDescending(e => e.CriadoEm).ThenBy(e => e.EventoId)
                .Skip((pagina - 1) * tamanho).Take(tamanho).ToListAsync(token), ct);

        var ids = itens.Where(e => e.EmpresaId != null).Select(e => e.EmpresaId!).Distinct().ToList();
        var nomes = await context.Empresas.AsNoTracking().Where(e => ids.Contains(e.EmpresaId))
            .ToDictionaryAsync(e => e.EmpresaId, e => e.NomeFantasia, ct);

        return new(itens.Select(e => new EventoResponse(
            e.EventoId, e.Tipo, e.EmpresaId, e.EmpresaId is null ? null : nomes.GetValueOrDefault(e.EmpresaId),
            e.UsuarioId, e.Descricao, e.Caminho, e.StatusHttp, e.CriadoEm)).ToList(), pagina, tamanho, total);
    }
}

// ---------- Comunicados ----------

public record ComunicadoResponse(
    string ComunicadoId, string Titulo, string Mensagem, DateTime InicioEm, DateTime FimEm, bool Ativo);

public record DadosComunicado(string Titulo, string Mensagem, DateTime InicioEm, DateTime FimEm);

public static class ComunicadoMappings
{
    public static ComunicadoResponse ParaResponse(this Comunicado c) =>
        new(c.ComunicadoId, c.Titulo, c.Mensagem, c.InicioEm, c.FimEm, c.Ativo);
}

public class ComunicadosHandlers(IPlataformaContext context, ILeituraResiliente leitura)
{
    public async Task<Result<ComunicadoResponse>> CriarAsync(DadosComunicado dados, CancellationToken ct)
    {
        var resultado = Comunicado.Criar(dados.Titulo, dados.Mensagem, dados.InicioEm, dados.FimEm);
        if (!resultado.Sucesso)
            return resultado.Erro!;
        context.Comunicados.Add(resultado.Valor);
        await context.SaveChangesAsync(ct);
        return resultado.Valor.ParaResponse();
    }

    public async Task<Result> AtualizarAsync(string comunicadoId, DadosComunicado dados, bool? ativo, CancellationToken ct)
    {
        if (!Guid.TryParse(comunicadoId, out _))
            return Result.Falha(PlataformaErros.ComunicadoNaoEncontrado);
        var comunicado = await context.Comunicados.FirstOrDefaultAsync(c => c.ComunicadoId == comunicadoId, ct);
        if (comunicado is null)
            return Result.Falha(PlataformaErros.ComunicadoNaoEncontrado);

        var resultado = comunicado.Atualizar(dados.Titulo, dados.Mensagem, dados.InicioEm, dados.FimEm, ativo ?? comunicado.Ativo);
        if (resultado.Sucesso)
            await context.SaveChangesAsync(ct);
        return resultado;
    }

    public async Task<Pagina<ComunicadoResponse>> ListarAsync(int pagina, int tamanho, CancellationToken ct)
    {
        var consulta = context.Comunicados.AsNoTracking();
        var total = await leitura.ExecutarAsync(token => consulta.LongCountAsync(token), ct);
        var itens = await leitura.ExecutarAsync(
            token => consulta.OrderByDescending(c => c.InicioEm).ThenBy(c => c.ComunicadoId)
                .Skip((pagina - 1) * tamanho).Take(tamanho).ToListAsync(token), ct);
        return new(itens.Select(c => c.ParaResponse()).ToList(), pagina, tamanho, total);
    }

    /// <summary>O que quem usa o painel da empresa deve ver agora.</summary>
    public async Task<IReadOnlyList<ComunicadoResponse>> VigentesAsync(CancellationToken ct)
    {
        var agora = DateTime.UtcNow;
        var itens = await leitura.ExecutarAsync(
            token => context.Comunicados.AsNoTracking()
                .Where(c => c.Ativo && c.InicioEm <= agora && agora < c.FimEm)
                .OrderByDescending(c => c.InicioEm).Take(10).ToListAsync(token), ct);
        return itens.Select(c => c.ParaResponse()).ToList();
    }
}

// ---------- Recursos por contrato ----------

public record RecursoResponse(Recurso Recurso, bool Habilitado);

public class RecursosHandlers(IPlataformaContext context, ILeituraResiliente leitura)
{
    /// <summary>Todos os recursos, na ordem do enum; sem registro vale como contratado.</summary>
    public async Task<IReadOnlyList<RecursoResponse>> ListarAsync(string empresaId, CancellationToken ct)
    {
        var gravados = await leitura.ExecutarAsync(
            token => context.RecursosEmpresa.AsNoTracking().Where(r => r.EmpresaId == empresaId).ToListAsync(token), ct);
        return Enum.GetValues<Recurso>()
            .Select(r => new RecursoResponse(r, gravados.FirstOrDefault(g => g.Recurso == r)?.Habilitado ?? true))
            .ToList();
    }

    public async Task<bool> EstaHabilitadoAsync(string empresaId, Recurso recurso, CancellationToken ct) =>
        (await ListarAsync(empresaId, ct)).Single(r => r.Recurso == recurso).Habilitado;

    public async Task<Result<IReadOnlyList<RecursoResponse>>> DefinirAsync(
        string empresaId, IReadOnlyList<RecursoResponse> pedidos, CancellationToken ct)
    {
        if (!Guid.TryParse(empresaId, out _)
            || !await context.Empresas.AnyAsync(e => e.EmpresaId == empresaId, ct))
            return EmpresaErros.NaoEncontrada;
        if (pedidos.Any(p => !Enum.IsDefined(p.Recurso)))
            return PlataformaErros.RecursoInvalido;

        var gravados = await context.RecursosEmpresa.Where(r => r.EmpresaId == empresaId).ToListAsync(ct);
        foreach (var pedido in pedidos.DistinctBy(p => p.Recurso))
        {
            var existente = gravados.FirstOrDefault(g => g.Recurso == pedido.Recurso);
            if (existente is not null)
                existente.Definir(pedido.Habilitado);
            else
                context.RecursosEmpresa.Add(RecursoEmpresa.Criar(empresaId, pedido.Recurso, pedido.Habilitado).Valor);
        }

        await context.SaveChangesAsync(ct);
        return Result<IReadOnlyList<RecursoResponse>>.De(await ListarAsync(empresaId, ct));
    }
}
