using Microsoft.Extensions.DependencyInjection;
using Vezz.Application.Agendamentos;
using Vezz.Application.Empresas.PainelAdmin;
using Vezz.Application.Planos;
using Vezz.Application.Plataforma;
using Vezz.Application.Encaixes;
using Vezz.Application.Auth.Login;
using Vezz.Application.Pedidos;
using Vezz.Application.Profissionais;
using Vezz.Application.Saloes;
using Vezz.Application.Servicos;
using Vezz.Application.Clientes.Atualizar;
using Vezz.Application.Clientes.Cadastrar;
using Vezz.Application.Clientes.Excluir;
using Vezz.Application.Clientes.Listar;
using Vezz.Application.Clientes.Obter;
using Vezz.Application.ContasCliente;
using Vezz.Application.ContasCliente.Atualizar;
using Vezz.Application.ContasCliente.AtualizarAlergias;
using Vezz.Application.ContasCliente.Login;
using Vezz.Application.ContasCliente.Obter;
using Vezz.Application.ContasCliente.ObterCadastro;
using Vezz.Application.ContasCliente.Registrar;
using Vezz.Application.ContasCliente.Vincular;
using Vezz.Application.Configuracoes.AtualizarConfiguracao;
using Vezz.Application.Configuracoes.ObterConfiguracao;
using Vezz.Application.Empresas.AlterarStatus;
using Vezz.Application.Empresas.CriarEmpresa;
using Vezz.Application.Empresas.ListarEmpresas;
using Vezz.Application.Empresas.ObterEmpresa;
using Vezz.Application.Empresas.VerificarAcesso;
using Vezz.Application.Usuarios.AlterarAcessoProfissional;
using Vezz.Application.Usuarios.CadastrarProfissional;

namespace Vezz.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services) => services
        .AddScoped<LoginHandler>()
        .AddScoped<Auth.Refresh.EmissorDeRefresh>()
        .AddScoped<Auth.Refresh.RefreshHandler>()
        .AddScoped<Auth.Refresh.SairHandler>()
        .AddScoped<Auth.Refresh.LimparSessoesHandler>()
        .AddScoped<Idempotencia.IdempotenciaServico>()
        .AddScoped<CriarEmpresaHandler>()
        .AddScoped<ObterEmpresaHandler>()
        .AddScoped<ListarEmpresasHandler>()
        .AddScoped<AlterarStatusHandler>()
        .AddScoped<VerificarAcessoHandler>()
        .AddScoped<ObterConfiguracaoHandler>()
        .AddScoped<AtualizarConfiguracaoHandler>()
        .AddScoped<CadastrarProfissionalHandler>()
        .AddScoped<AlterarAcessoProfissionalHandler>()
        .AddScoped<CadastrarClienteHandler>()
        .AddScoped<ListarClientesHandler>()
        .AddScoped<ObterClienteHandler>()
        .AddScoped<AtualizarClienteHandler>()
        .AddScoped<ExcluirClienteHandler>()
        .AddScoped<AcessoAoSalao>()
        .AddScoped<RegistrarContaHandler>()
        .AddScoped<LoginClienteHandler>()
        .AddScoped<ObterContaHandler>()
        .AddScoped<AtualizarContaHandler>()
        .AddScoped<VincularSalaoHandler>()
        .AddScoped<ObterMeuCadastroHandler>()
        .AddScoped<AtualizarAlergiasHandler>()
        .AddScoped<ProfissionalConsultas>()
        .AddScoped<SolicitarEncaixeHandler>()
        .AddScoped<ListarSaloesHandler>()
        .AddScoped<ListarSegmentosHandler>()
        .AddScoped<FavoritarSalaoHandler>()
        .AddScoped<DesfavoritarSalaoHandler>()
        .AddScoped<AtualizarVisibilidadeHandler>()
        .AddScoped<CriarEncaixeSalaoHandler>()
        .AddScoped<ObterResumoPlataformaHandler>()
        .AddScoped<ObterSaudeEmpresaHandler>()
        .AddScoped<ObterOnboardingHandler>()
        .AddScoped<ListarPlanosHandler>()
        .AddScoped<CriarPlanoHandler>()
        .AddScoped<AtualizarPlanoHandler>()
        .AddScoped<CobrancaHandlers>()
        .AddScoped<IniciarSuporteHandler>()
        .AddScoped<ListarAcessosSuporteHandler>()
        .AddScoped<ListarEventosHandler>()
        .AddScoped<ComunicadosHandlers>()
        .AddScoped<RecursosHandlers>()
        .AddScoped<CancelarAgendamentoDoClienteHandler>()
        .AddScoped<AvisarAtrasoHandler>()
        .AddScoped<ObterSalaoDoClienteHandler>()
        .AddScoped<ListarEncaixesHandler>()
        .AddScoped<CancelarEncaixeHandler>()
        .AddScoped<PromoverEncaixeHandler>()
        .AddScoped<CriarServicoHandler>()
        .AddScoped<AtualizarServicoHandler>()
        .AddScoped<ExcluirServicoHandler>()
        .AddScoped<ObterServicoHandler>()
        .AddScoped<ListarServicosHandler>()
        .AddScoped<CriarAgendamentoHandler>()
        .AddScoped<ListarAgendamentosHandler>()
        .AddScoped<ObterAgendamentoHandler>()
        .AddScoped<ObterAgendamentosEmAbertoHandler>()
        .AddScoped<EncerrarAgendamentoHandler>()
        .AddScoped<SolicitarPedidoHandler>()
        .AddScoped<AceitarPedidoHandler>()
        .AddScoped<ListarPedidosHandler>()
        .AddScoped<ObterPedidoHandler>()
        .AddScoped<ObterAvisoPendentesHandler>()
        .AddScoped<EncerrarPedidoHandler>();
}
