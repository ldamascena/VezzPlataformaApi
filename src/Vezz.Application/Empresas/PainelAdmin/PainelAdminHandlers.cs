using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Vezz.Application.Abstractions;
using Vezz.Domain.Agenda;
using Vezz.Domain.Common;
using Vezz.Domain.Configuracoes;
using Vezz.Domain.Empresas;
using Vezz.Domain.Planos;
using Vezz.Domain.Usuarios;

namespace Vezz.Application.Empresas.PainelAdmin;

public record EmpresaSemUsoResponse(string EmpresaId, string NomeFantasia);

public record EmpresaEmAtrasoResponse(string EmpresaId, string NomeFantasia, DateOnly VenceEm, int DiasEmAtraso);

/// <summary>Visão geral da plataforma para o Admin: números do banco central e da atividade de cada empresa.</summary>
/// <param name="EmpresasSemDados">Empresas ativas cujo banco não respondeu; ficam fora das somas de atividade.</param>
public record ResumoPlataformaResponse(
    int TotalEmpresas, int Ativas, int Suspensas, int VisiveisNoApp, int NovasEm7Dias, int NovasEm30Dias,
    int Agendamentos7Dias, int Agendamentos30Dias, int Pedidos7Dias, int Pedidos30Dias,
    IReadOnlyList<EmpresaSemUsoResponse> SemUso, int EmpresasSemDados,
    int EmAtraso, int VencemEm7Dias, int SemPlano, decimal ReceitaMensalPrevista,
    IReadOnlyList<EmpresaEmAtrasoResponse> EmpresasEmAtraso);

public class ObterResumoPlataformaHandler(
    IPlataformaContext context, IEmpresaContextFactory empresas, ILeituraResiliente leitura,
    ILogger<ObterResumoPlataformaHandler> logger)
{
    public async Task<ResumoPlataformaResponse> HandleAsync(CancellationToken ct)
    {
        var agora = DateTime.UtcNow;
        var d7 = agora.AddDays(-7);
        var d30 = agora.AddDays(-30);

        var lista = await leitura.ExecutarAsync(
            token => context.Empresas.AsNoTracking()
                .Select(e => new { e.EmpresaId, e.NomeFantasia, e.Status, e.VisivelNoApp, e.CriadoEm })
                .ToListAsync(token), ct);

        var assinaturas = await leitura.ExecutarAsync(
            token => context.Assinaturas.AsNoTracking()
                .Select(a => new { a.EmpresaId, a.VenceEm, a.ValorMensal }).ToListAsync(token), ct);
        var hojeCobranca = Assinatura.Hoje();
        var ativas = lista.Where(e => e.Status == StatusEmpresa.Ativa).ToList();
        var porEmpresa = assinaturas.ToDictionary(a => a.EmpresaId);
        var emAtraso = ativas
            .Where(e => porEmpresa.TryGetValue(e.EmpresaId, out var a) && a.VenceEm < hojeCobranca)
            .Select(e => new EmpresaEmAtrasoResponse(
                e.EmpresaId, e.NomeFantasia, porEmpresa[e.EmpresaId].VenceEm,
                hojeCobranca.DayNumber - porEmpresa[e.EmpresaId].VenceEm.DayNumber))
            .OrderByDescending(e => e.DiasEmAtraso).ToList();
        var vencem7 = ativas.Count(e => porEmpresa.TryGetValue(e.EmpresaId, out var a)
            && a.VenceEm >= hojeCobranca && a.VenceEm <= hojeCobranca.AddDays(7));
        var receita = ativas.Where(e => porEmpresa.ContainsKey(e.EmpresaId)).Sum(e => porEmpresa[e.EmpresaId].ValorMensal);

        int ag7 = 0, ag30 = 0, pe7 = 0, pe30 = 0, semDados = 0;
        var semUso = new List<EmpresaSemUsoResponse>();

        // Um banco por empresa: lê um de cada vez e isola a falha de cada um.
        foreach (var empresa in lista.Where(e => e.Status == StatusEmpresa.Ativa).OrderBy(e => e.NomeFantasia))
        {
            try
            {
                await using var banco = empresas.Para(empresa.EmpresaId);
                var a7 = await banco.Agendamentos.AsNoTracking().CountAsync(a => a.CriadoEm >= d7, ct);
                var a30 = await banco.Agendamentos.AsNoTracking().CountAsync(a => a.CriadoEm >= d30, ct);
                var p7 = await banco.Pedidos.AsNoTracking().CountAsync(p => p.CriadoEm >= d7, ct);
                var p30 = await banco.Pedidos.AsNoTracking().CountAsync(p => p.CriadoEm >= d30, ct);
                ag7 += a7; ag30 += a30; pe7 += p7; pe30 += p30;
                if (a30 == 0 && p30 == 0)
                    semUso.Add(new(empresa.EmpresaId, empresa.NomeFantasia));
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                semDados++;
                logger.LogWarning(ex, "Resumo da plataforma: banco da empresa {EmpresaId} indisponível", empresa.EmpresaId);
            }
        }

        return new(
            lista.Count,
            lista.Count(e => e.Status == StatusEmpresa.Ativa),
            lista.Count(e => e.Status == StatusEmpresa.Suspensa),
            lista.Count(e => e.VisivelNoApp),
            lista.Count(e => e.CriadoEm >= d7),
            lista.Count(e => e.CriadoEm >= d30),
            ag7, ag30, pe7, pe30, semUso, semDados,
            emAtraso.Count, vencem7, ativas.Count(e => !porEmpresa.ContainsKey(e.EmpresaId)), receita, emAtraso);
    }
}

/// <summary>Como a empresa está usando o Vezz. Campos do banco da empresa ficam nulos se ele não responder.</summary>
public record SaudeEmpresaResponse(
    string EmpresaId, StatusEmpresa Status, bool VisivelNoApp, DateTime? UltimoAcessoDonoEm, int ProfissionaisAtivos,
    int? Clientes, int? Servicos, int? AgendamentosNoMes, int? PedidosPendentes, bool DadosIndisponiveis);

public record ObterSaudeEmpresaQuery(string EmpresaId);

public class ObterSaudeEmpresaHandler(
    IPlataformaContext context, IEmpresaContextFactory empresas, ILeituraResiliente leitura,
    ILogger<ObterSaudeEmpresaHandler> logger)
{
    public async Task<Result<SaudeEmpresaResponse>> HandleAsync(ObterSaudeEmpresaQuery query, CancellationToken ct)
    {
        if (!Guid.TryParse(query.EmpresaId, out _))
            return EmpresaErros.NaoEncontrada;

        var empresa = await leitura.ExecutarAsync<Empresa?>(
            async token => await context.Empresas.AsNoTracking()
                .FirstOrDefaultAsync(e => e.EmpresaId == query.EmpresaId, token), ct);
        if (empresa is null)
            return EmpresaErros.NaoEncontrada;

        var ultimoAcesso = await leitura.ExecutarAsync(
            token => context.Usuarios.AsNoTracking()
                .Where(u => u.EmpresaId == query.EmpresaId && u.Perfil == Perfis.Dono)
                .MaxAsync(u => u.UltimoAcessoEm, token), ct);
        var profissionais = await leitura.ExecutarAsync(
            token => context.Usuarios.AsNoTracking()
                .CountAsync(u => u.EmpresaId == query.EmpresaId && u.Perfil == Perfis.Profissional && u.Ativo, token), ct);

        int? clientes = null, servicos = null, agendamentos = null, pendentes = null;
        var indisponivel = false;
        try
        {
            var hoje = DateTime.UtcNow;
            var inicioMes = new DateTime(hoje.Year, hoje.Month, 1, 0, 0, 0, DateTimeKind.Utc);
            await using var banco = empresas.Para(query.EmpresaId);
            clientes = await banco.Clientes.AsNoTracking().CountAsync(ct);
            servicos = await banco.Servicos.AsNoTracking().CountAsync(ct);
            agendamentos = await banco.Agendamentos.AsNoTracking()
                .CountAsync(a => a.Inicio >= inicioMes && a.Inicio < inicioMes.AddMonths(1), ct);
            pendentes = await banco.Pedidos.AsNoTracking().CountAsync(p => p.Status == StatusPedido.Pendente, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            indisponivel = true;
            clientes = servicos = agendamentos = pendentes = null;
            logger.LogWarning(ex, "Saúde da empresa: banco de {EmpresaId} indisponível", query.EmpresaId);
        }

        return new SaudeEmpresaResponse(
            empresa.EmpresaId, empresa.Status, empresa.VisivelNoApp, ultimoAcesso, profissionais,
            clientes, servicos, agendamentos, pendentes, indisponivel);
    }
}

/// <param name="Feito">Nulo quando o banco da empresa não respondeu e não dá para saber.</param>
public record PassoOnboardingResponse(string Chave, string Titulo, bool? Feito);

public record OnboardingResponse(
    string EmpresaId, IReadOnlyList<PassoOnboardingResponse> Passos, int Concluidos, int Total, bool DadosIndisponiveis);

/// <summary>Em que passo da implantação a empresa está: do primeiro acesso ao primeiro agendamento.</summary>
public class ObterOnboardingHandler(
    IPlataformaContext context, IEmpresaContextFactory empresas, ILeituraResiliente leitura,
    ILogger<ObterOnboardingHandler> logger)
{
    public async Task<Result<OnboardingResponse>> HandleAsync(string empresaId, CancellationToken ct)
    {
        if (!Guid.TryParse(empresaId, out _)
            || !await leitura.ExecutarAsync(token => context.Empresas.AnyAsync(e => e.EmpresaId == empresaId, token), ct))
            return EmpresaErros.NaoEncontrada;

        var donoEntrou = await leitura.ExecutarAsync(
            token => context.Usuarios.AsNoTracking()
                .AnyAsync(u => u.EmpresaId == empresaId && u.Perfil == Perfis.Dono && u.UltimoAcessoEm != null, token), ct);
        var temEquipe = await leitura.ExecutarAsync(
            token => context.Usuarios.AsNoTracking()
                .AnyAsync(u => u.EmpresaId == empresaId && u.Perfil == Perfis.Profissional && u.Ativo, token), ct);
        var temPlano = await leitura.ExecutarAsync(
            token => context.Assinaturas.AsNoTracking().AnyAsync(a => a.EmpresaId == empresaId, token), ct);

        bool? temServicos = null, temHorario = null, temAgendamento = null;
        var indisponivel = false;
        try
        {
            await using var banco = empresas.Para(empresaId);
            temServicos = await banco.Servicos.AsNoTracking().AnyAsync(ct);
            var configuracao = await banco.Configuracoes.AsNoTracking()
                .FirstOrDefaultAsync(c => c.ConfiguracaoId == ConfiguracaoEmpresa.IdUnico, ct);
            temHorario = configuracao is { Horarios.Count: > 0 };
            temAgendamento = await banco.Agendamentos.AsNoTracking().AnyAsync(ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            indisponivel = true;
            temServicos = temHorario = temAgendamento = null;
            logger.LogWarning(ex, "Onboarding: banco de {EmpresaId} indisponível", empresaId);
        }

        var passos = new List<PassoOnboardingResponse>
        {
            new("empresa", "Empresa cadastrada", true),
            new("dono", "Dono já entrou no sistema", donoEntrou),
            new("servicos", "Serviços cadastrados", temServicos),
            new("horario", "Horário de funcionamento definido", temHorario),
            new("equipe", "Profissional na equipe", temEquipe),
            new("agendamento", "Primeiro agendamento feito", temAgendamento),
            new("plano", "Plano e vencimento definidos", temPlano),
        };
        return new OnboardingResponse(
            empresaId, passos, passos.Count(p => p.Feito == true), passos.Count, indisponivel);
    }
}
