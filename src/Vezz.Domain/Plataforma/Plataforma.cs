using Vezz.Domain.Common;

namespace Vezz.Domain.Plataforma;

public static class PlataformaErros
{
    public static readonly Erro MotivoInvalido = new(TipoErro.Validacao, "Informe o motivo do acesso (de 10 a 300 caracteres).");
    public static readonly Erro SemDono = new(TipoErro.Conflito, "A empresa não tem um dono ativo para acessar.");
    public static readonly Erro TituloInvalido = new(TipoErro.Validacao, "O título deve ter entre 3 e 100 caracteres.");
    public static readonly Erro MensagemInvalida = new(TipoErro.Validacao, "A mensagem deve ter entre 3 e 1000 caracteres.");
    public static readonly Erro PeriodoInvalido = new(TipoErro.Validacao, "O fim do aviso deve ser depois do início.");
    public static readonly Erro ComunicadoNaoEncontrado = new(TipoErro.NaoEncontrado, "Comunicado não encontrado.");
    public static readonly Erro RecursoInvalido = new(TipoErro.Validacao, "Recurso inválido.");
    public static readonly Erro RecursoNaoContratado = new(TipoErro.Proibido,
        "Este recurso não está incluído no contrato da empresa. Fale com o suporte do Vezz.");
}

public enum TipoEvento { LoginRecusado = 1, EmpresaSuspensa = 2, ErroServidor = 3 }

/// <summary>
/// Fato relevante para o suporte (login recusado, erro do servidor). Guarda só ids e textos fixos:
/// nunca e-mail, telefone ou dado de saúde.
/// </summary>
public class EventoPlataforma : Entidade
{
    private EventoPlataforma() { }

    public string EventoId { get; private set; } = null!;
    public override string Chave => EventoId;

    public TipoEvento Tipo { get; private set; }
    public string? EmpresaId { get; private set; }
    public string? UsuarioId { get; private set; }
    public string Descricao { get; private set; } = null!;

    /// <summary>Rota sem a query string (ex.: /api/v1/minha-empresa/agendamentos).</summary>
    public string? Caminho { get; private set; }

    public int? StatusHttp { get; private set; }

    public static EventoPlataforma Criar(
        TipoEvento tipo, string? empresaId, string? usuarioId, string descricao, string? caminho = null, int? statusHttp = null) =>
        new()
        {
            Tipo = tipo, EmpresaId = empresaId, UsuarioId = usuarioId,
            Descricao = descricao.Length > 300 ? descricao[..300] : descricao,
            Caminho = caminho is { Length: > 200 } ? caminho[..200] : caminho,
            StatusHttp = statusHttp
        };
}

/// <summary>Cada vez que o Admin abre uma empresa como suporte: quem, quando, por quê.</summary>
public class AcessoSuporte : Entidade
{
    public const int MinutosDeValidade = 30;

    private AcessoSuporte() { }

    public string AcessoSuporteId { get; private set; } = null!;
    public override string Chave => AcessoSuporteId;

    public string EmpresaId { get; private set; } = null!;
    public string AdminId { get; private set; } = null!;
    public string Motivo { get; private set; } = null!;
    public DateTime ExpiraEm { get; private set; }

    public static Result<AcessoSuporte> Criar(string empresaId, string adminId, string motivo)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(empresaId);
        ArgumentException.ThrowIfNullOrWhiteSpace(adminId);
        var limpo = motivo?.Trim() ?? "";
        if (limpo.Length is < 10 or > 300)
            return PlataformaErros.MotivoInvalido;

        return new AcessoSuporte
        {
            EmpresaId = empresaId, AdminId = adminId, Motivo = limpo,
            ExpiraEm = DateTime.UtcNow.AddMinutes(MinutosDeValidade)
        };
    }
}

/// <summary>Aviso do Vezz (ex.: manutenção) mostrado a quem usa o painel das empresas.</summary>
public class Comunicado : Entidade
{
    private Comunicado() { }

    public string ComunicadoId { get; private set; } = null!;
    public override string Chave => ComunicadoId;

    public string Titulo { get; private set; } = null!;
    public string Mensagem { get; private set; } = null!;
    public DateTime InicioEm { get; private set; }
    public DateTime FimEm { get; private set; }
    public bool Ativo { get; private set; }

    public static Result<Comunicado> Criar(string titulo, string mensagem, DateTime inicioEm, DateTime fimEm)
    {
        var comunicado = new Comunicado();
        var resultado = comunicado.Atualizar(titulo, mensagem, inicioEm, fimEm, ativo: true);
        return resultado.Sucesso ? comunicado : resultado.Erro!;
    }

    public Result Atualizar(string titulo, string mensagem, DateTime inicioEm, DateTime fimEm, bool ativo)
    {
        var t = titulo?.Trim() ?? "";
        var m = mensagem?.Trim() ?? "";
        if (t.Length is < 3 or > 100) return Result.Falha(PlataformaErros.TituloInvalido);
        if (m.Length is < 3 or > 1000) return Result.Falha(PlataformaErros.MensagemInvalida);
        if (fimEm <= inicioEm) return Result.Falha(PlataformaErros.PeriodoInvalido);

        Titulo = t;
        Mensagem = m;
        InicioEm = inicioEm;
        FimEm = fimEm;
        Ativo = ativo;
        return Result.Ok();
    }

    public bool Vigente(DateTime agora) => Ativo && InicioEm <= agora && agora < FimEm;
}

/// <summary>Funções que a empresa pode contratar. Sem registro, a função vale como contratada.</summary>
public enum Recurso { NotaFiscal = 1, ListaDeEspera = 2, AgendamentoOnline = 3 }

public class RecursoEmpresa : Entidade
{
    private RecursoEmpresa() { }

    public string RecursoEmpresaId { get; private set; } = null!;
    public override string Chave => RecursoEmpresaId;

    public string EmpresaId { get; private set; } = null!;
    public Recurso Recurso { get; private set; }
    public bool Habilitado { get; private set; }

    public static Result<RecursoEmpresa> Criar(string empresaId, Recurso recurso, bool habilitado)
    {
        if (!Enum.IsDefined(recurso))
            return PlataformaErros.RecursoInvalido;
        return new RecursoEmpresa { EmpresaId = empresaId, Recurso = recurso, Habilitado = habilitado };
    }

    public void Definir(bool habilitado) => Habilitado = habilitado;
}
