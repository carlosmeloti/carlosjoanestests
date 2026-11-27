namespace AcaiPos.Contador.Services;

public interface ISalvarArquivo
{
    Task SalvarAsync(string nome, byte[] conteudo);
}
