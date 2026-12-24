using Vezz.Api.Common;
using Vezz.Application.Configuracoes;
using Vezz.Application.Configuracoes.AtualizarConfiguracao;
using Vezz.Application.Usuarios.CadastrarProfissional;
using Vezz.Domain.Configuracoes;

namespace Vezz.Api.Features.MinhaEmpresa;

// Anuláveis para que um campo omitido não vire "false" sem aviso.
// Os grupos omitidos mantêm o que já está gravado.
public record AtualizarConfiguracaoRequest(
    bool? EmiteNotaFiscal, bool? AceitaAgendamentoOnline, SinalRequest? Sinal = null,
    AgendamentoRequest? Agendamento = null, CancelamentoRequest? Cancelamento = null,
    IReadOnlyList<HorarioRequest>? Horarios = null);

public record SinalRequest(bool? Ativo, TipoSinal? Tipo = null, decimal? Valor = null);

public record AgendamentoRequest(
    int? AntecedenciaMinimaHoras = null, int? AntecedenciaMaximaDias = null, bool PermiteEncaixe = false,
    int? LimitePendentesAviso = null, string? FusoHorario = null);

public record CancelamentoRequest(int? PrazoHoras = null, bool RetemSinal = false);

public record HorarioRequest(
    DayOfWeek? DiaSemana, TimeOnly? Abre, TimeOnly? Fecha,
    TimeOnly? IntervaloInicio = null, TimeOnly? IntervaloFim = null);

public record CadastrarProfissionalRequest(string Nome, string Email, string Senha);

public static class MinhaEmpresaRequestMappings
{
    public static AtualizarConfiguracaoCommand ParaCommand(
        this AtualizarConfiguracaoRequest request, string empresaId) =>
        new(empresaId, request.EmiteNotaFiscal!.Value, request.AceitaAgendamentoOnline!.Value,
            request.Sinal.ParaDados(), request.Agendamento.ParaDados(), request.Cancelamento.ParaDados(),
            request.Horarios.ParaDados());

    // Chamar só depois da validação, que garante os campos obrigatórios.
    public static SinalDados? ParaDados(this SinalRequest? r) =>
        r is null ? null : new(r.Ativo!.Value, r.Tipo, r.Valor);

    public static AgendamentoDados? ParaDados(this AgendamentoRequest? r) => r is null
        ? null
        : new(r.AntecedenciaMinimaHoras, r.AntecedenciaMaximaDias, r.PermiteEncaixe,
            r.LimitePendentesAviso, r.FusoHorario);

    public static CancelamentoDados? ParaDados(this CancelamentoRequest? r) =>
        r is null ? null : new(r.PrazoHoras, r.RetemSinal);

    public static IReadOnlyList<HorarioDados>? ParaDados(this IReadOnlyList<HorarioRequest>? horarios) =>
        horarios?.Select(h => new HorarioDados(
            h.DiaSemana!.Value, h.Abre!.Value, h.Fecha!.Value, h.IntervaloInicio, h.IntervaloFim)).ToList();

    public static CadastrarProfissionalCommand ParaCommand(
        this CadastrarProfissionalRequest request, string empresaId) =>
        new(empresaId, request.Nome, request.Email, request.Senha);
}

public class AtualizarConfiguracaoValidador : IValidador<AtualizarConfiguracaoRequest>
{
    public IEnumerable<(string Campo, string Mensagem)> Validar(AtualizarConfiguracaoRequest request)
    {
        if (request.EmiteNotaFiscal is null)
            yield return ("EmiteNotaFiscal", "Campo obrigatório.");
        if (request.AceitaAgendamentoOnline is null)
            yield return ("AceitaAgendamentoOnline", "Campo obrigatório.");

        if (request.Sinal is { Ativo: null })
        {
            yield return ("Sinal.Ativo", "Campo obrigatório.");
            yield break;
        }
        if (request.Horarios?.Any(h => h?.DiaSemana is null || h.Abre is null || h.Fecha is null) == true)
        {
            yield return ("Horarios", "Cada dia precisa de diaSemana, abre e fecha.");
            yield break;
        }

        // As regras ficam no Domain: aqui são aplicadas em um registro descartável.
        var resultado = ConfiguracaoEmpresa.Padrao().Aplicar(
            request.Sinal.ParaDados(), request.Agendamento.ParaDados(), request.Cancelamento.ParaDados(),
            request.Horarios.ParaDados());
        if (!resultado.Sucesso)
            yield return ("Configuracao", resultado.Erro!.Mensagem);
    }
}

public class CadastrarProfissionalValidador : IValidador<CadastrarProfissionalRequest>
{
    public IEnumerable<(string Campo, string Mensagem)> Validar(CadastrarProfissionalRequest request) =>
    [
        .. Regras.Nome("Nome", request.Nome),
        .. Regras.Email("Email", request.Email),
        .. Regras.Senha("Senha", request.Senha)
    ];
}

/// <summary>Aparecer ou não na lista de salões do app do cliente.</summary>
public record AtualizarVisibilidadeRequest(bool? VisivelNoApp);
