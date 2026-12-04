using Microsoft.Extensions.Logging;
using Microsoft.EntityFrameworkCore;
using Vezz.Application.Abstractions;
using Vezz.Application.Common;
using Vezz.Domain.Common;
using Vezz.Domain.Empresas;
using Vezz.Domain.Usuarios;

namespace Vezz.Application.Empresas.CriarEmpresa;

public record DonoCommand(string Nome, string Email, string Senha);

public record PessoaFisicaCommand(string NomeCompleto, DateOnly? DataNascimento);

public record PessoaJuridicaCommand(
    string RazaoSocial, string? InscricaoEstadual, string? InscricaoMunicipal,
    string ResponsavelNome, string ResponsavelCpf);

public record CriarEmpresaCommand(
    string NomeFantasia, string Documento, string Email, string Telefone,
    IReadOnlyList<Segmento> Segmentos, DonoCommand Dono,
    TipoPessoa TipoPessoa, PessoaFisicaCommand? PessoaFisica, PessoaJuridicaCommand? PessoaJuridica,
    EnderecoDados Endereco);

public record EmpresaCriadaResponse(EmpresaResponse Empresa, UsuarioResponse Dono);

public class CriarEmpresaHandler(
    IPlataformaContext context, IEmpresaContextFactory bancos, ISenhaHasher hasher,
    ILogger<CriarEmpresaHandler> logger)
{
    public async Task<Result<EmpresaCriadaResponse>> HandleAsync(CriarEmpresaCommand command, CancellationToken ct)
    {
        DadosPessoaFisica? fisica = null;
        if (command.PessoaFisica is { } pf)
        {
            var dados = DadosPessoaFisica.Criar(pf.NomeCompleto, pf.DataNascimento);
            if (!dados.Sucesso)
                return dados.Erro!;
            fisica = dados.Valor;
        }

        DadosPessoaJuridica? juridica = null;
        if (command.PessoaJuridica is { } pj)
        {
            var dados = DadosPessoaJuridica.Criar(pj.RazaoSocial, pj.InscricaoEstadual, pj.InscricaoMunicipal,
                pj.ResponsavelNome, pj.ResponsavelCpf);
            if (!dados.Sucesso)
                return dados.Erro!;
            juridica = dados.Valor;
        }

        var endereco = command.Endereco.ParaDominio();
        if (!endereco.Sucesso)
            return endereco.Erro!;

        var resultado = Empresa.Criar(
            command.NomeFantasia, command.Documento, command.Email, command.Telefone, command.Segmentos,
            command.TipoPessoa, endereco.Valor, fisica, juridica);
        if (!resultado.Sucesso)
            return resultado.Erro!;

        var empresa = resultado.Valor;
        var emailDono = Usuario.NormalizarEmail(command.Dono.Email);
        // Inclui excluídos: o índice único continua reservando o e-mail e o documento deles.
        if (await EmailEmUsoAsync(emailDono, ct))
            return UsuarioErros.EmailEmUso;
        var documento = empresa.Documento;
        if (await context.Empresas.IgnoreQueryFilters().AnyAsync(e => e.Documento == documento, ct))
            return EmpresaErros.DocumentoEmUso;

        // O Add já gera o empresaId, usado pelo dono.
        context.Empresas.Add(empresa);
        var dono = Usuario.CriarDono(
            command.Dono.Nome, emailDono, hasher.Gerar(command.Dono.Senha), empresa.EmpresaId);
        context.Usuarios.Add(dono);

        // O banco é criado antes: assim não existe empresa gravada sem banco.
        await bancos.CriarBancoAsync(empresa, ct);
        try
        {
            // Empresa e dono na mesma transação.
            await context.SaveChangesAsync(ct);
        }
        catch (Exception ex)
        {
            await bancos.RemoverBancoAsync(empresa, CancellationToken.None);
            if (ex is DbUpdateException falha && falha.Duplicado())
                return await EmailEmUsoAsync(emailDono, ct) ? UsuarioErros.EmailEmUso : EmpresaErros.DocumentoEmUso;
            throw;
        }


        logger.LogInformation("Empresa {EmpresaId} criada com dono {UsuarioId}", empresa.EmpresaId, dono.UsuarioId);
        return new EmpresaCriadaResponse(empresa.ParaResponse(), dono.ParaResponse());
    }

    private Task<bool> EmailEmUsoAsync(string email, CancellationToken ct) =>
        context.Usuarios.IgnoreQueryFilters().AnyAsync(u => u.Email == email, ct);
}
