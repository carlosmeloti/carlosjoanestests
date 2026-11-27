using AcaiPos.Domain.Fiscal;

namespace AcaiPos.Domain.Tests;

public class CnpjCertificadoTests
{
    private const string Numero = "11444777000161";

    [Fact]
    public void Le_O_Cnpj_Do_Assunto_Do_Certificado()
    {
        var assunto = $"CN=AÇAÍ DO CENTRO:{Numero}, OU=Matriz, O=ICP-Brasil";

        Assert.Equal(Numero, CnpjCertificado.DeTexto(assunto));
    }

    [Fact]
    public void Prefere_O_Oid_Do_Cnpj_Quando_Ha_Outro_Numero()
    {
        var texto = $"CN=00000000000191, {CnpjCertificado.Oid}={Numero}";

        Assert.Equal(Numero, CnpjCertificado.DeTexto(texto));
    }

    [Fact]
    public void Rejeita_Digitos_Sem_O_Digito_Verificador()
    {
        Assert.False(Cnpj.Valido("11444777000160"));
        Assert.Null(Cnpj.Normalizar("1144477700016"));
    }
}
