using AcaiPos.Domain.Entities;

namespace AcaiPos.Domain.Tests;

public class BuscaClienteTests
{
    [Theory]
    [InlineData("Ana")]
    [InlineData("João Silva")]
    [InlineData("Maria 2")]
    public void Nome_Nao_E_Telefone(string termo)
        => Assert.False(PessoaRegras.EhBuscaDeTelefone(termo));

    [Theory]
    [InlineData("988887777")]
    [InlineData("(11) 98888-7777")]
    [InlineData("11 98888-7777")]
    [InlineData("+55 11 98888-7777")]
    public void Numero_E_Telefone(string termo)
        => Assert.True(PessoaRegras.EhBuscaDeTelefone(termo));
}
