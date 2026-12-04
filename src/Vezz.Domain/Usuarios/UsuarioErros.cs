using Vezz.Domain.Common;

namespace Vezz.Domain.Usuarios;

public static class UsuarioErros
{
    public static readonly Erro ProfissionalNaoEncontrado = new(TipoErro.NaoEncontrado, "Profissional não encontrado.");
    public static readonly Erro EmailEmUso = new(TipoErro.Conflito, "E-mail já cadastrado.");
    public static readonly Erro CredenciaisInvalidas = new(TipoErro.NaoAutorizado, "E-mail ou senha inválidos.");
}
