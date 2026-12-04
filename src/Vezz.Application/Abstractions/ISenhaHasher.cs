namespace Vezz.Application.Abstractions;

public interface ISenhaHasher
{
    string Gerar(string senha);
    bool Verificar(string senhaHash, string senha);
}
