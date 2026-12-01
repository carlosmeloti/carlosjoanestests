using System.Security.Cryptography;

namespace AcaiPos.NFe55;

public static class CifraMaterialNFe55
{
    public static byte[] Cifrar(AnelChavesCustodiaNFe55 anel, byte[] claro)
    {
        var chave = anel.Obter(anel.VersaoAtual);
        var nonce = RandomNumberGenerator.GetBytes(12);
        var tag = new byte[16];
        var cifrado = new byte[claro.Length];
        using var aes = new AesGcm(chave, tag.Length);
        aes.Encrypt(nonce, claro, cifrado, tag);
        var resultado = new byte[1 + nonce.Length + tag.Length + cifrado.Length];
        resultado[0] = anel.VersaoAtual;
        nonce.CopyTo(resultado, 1);
        tag.CopyTo(resultado, 1 + nonce.Length);
        cifrado.CopyTo(resultado, 1 + nonce.Length + tag.Length);
        return resultado;
    }

    public static byte[] Decifrar(AnelChavesCustodiaNFe55 anel, byte[] material)
    {
        if (material is not { Length: > 29 })
            throw new NFe55Exception("Não foi possível abrir o material do certificado.");

        try
        {
            var chave = anel.Obter(material[0]);
            var nonce = material.AsSpan(1, 12);
            var tag = material.AsSpan(13, 16);
            var cifrado = material.AsSpan(29);
            var claro = new byte[cifrado.Length];
            using var aes = new AesGcm(chave, tag.Length);
            aes.Decrypt(nonce, cifrado, tag, claro);
            return claro;
        }
        catch (Exception ex) when (ex is CryptographicException or NFe55Exception)
        {
            throw new NFe55Exception("Não foi possível abrir o material do certificado.");
        }
    }
}
