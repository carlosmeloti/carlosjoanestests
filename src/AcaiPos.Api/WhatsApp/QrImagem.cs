using QRCoder;

namespace AcaiPos.Api.WhatsApp;

public static class QrImagem
{
    public static byte[] Png(string texto)
    {
        using var gerador = new QRCodeGenerator();
        using var dados = gerador.CreateQrCode(texto, QRCodeGenerator.ECCLevel.Q);
        var png = new PngByteQRCode(dados);
        return png.GetGraphic(8);
    }
}
