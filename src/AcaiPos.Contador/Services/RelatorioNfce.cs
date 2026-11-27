using System.Globalization;
using PdfSharp;
using PdfSharp.Drawing;
using PdfSharp.Fonts;
using PdfSharp.Pdf;

namespace AcaiPos.Contador.Services;

public static class RelatorioNfce
{
    public static byte[] Gerar(string empresa, string cnpj, DateTime desde, DateTime ate, string situacao, IReadOnlyList<VendaRemota> documentos)
    {
        GlobalFontSettings.UseWindowsFontsUnderWindows = true;
        var documento = new PdfDocument();
        documento.Info.Title = "NFC-e";
        var titulo = new XFont("Arial", 16, XFontStyleEx.Bold);
        var corpo = new XFont("Arial", 9, XFontStyleEx.Regular);
        var negrito = new XFont("Arial", 9, XFontStyleEx.Bold);
        var miudo = new XFont("Arial", 8, XFontStyleEx.Regular);
        var cultura = CultureInfo.GetCultureInfo("pt-BR");
        PdfPage? folha = null;
        XGraphics? desenho = null;
        var y = 0d;

        void NovaPagina()
        {
            desenho?.Dispose();
            folha = documento.AddPage();
            folha.Size = PageSize.A4;
            desenho = XGraphics.FromPdfPage(folha);
            y = 36;
            desenho.DrawString("NFC-e", titulo, XBrushes.Black, 36, y);
            y += 22;
            desenho.DrawString($"{empresa}  ·  {FormatarCnpj(cnpj)}", corpo, XBrushes.Black, 36, y);
            y += 14;
            desenho.DrawString($"Período {desde:dd/MM/yyyy} a {ate:dd/MM/yyyy}  ·  {situacao}", corpo, XBrushes.Black, 36, y);
            y += 18;
            Cabecalho(desenho, negrito, y);
            y += 16;
        }

        NovaPagina();
        foreach (var venda in documentos)
        {
            if (y > folha!.Height.Point - 48)
                NovaPagina();

            desenho!.DrawString(venda.VendidaEm.ToLocalTime().ToString("dd/MM/yyyy HH:mm", cultura), miudo, XBrushes.Black, 36, y);
            desenho.DrawString(venda.Numero.ToString(cultura), miudo, XBrushes.Black, 140, y);
            desenho.DrawString(venda.Serie.ToString(cultura), miudo, XBrushes.Black, 190, y);
            desenho.DrawString(venda.StatusFiscal, miudo, XBrushes.Black, 230, y);
            desenho.DrawString(venda.Total.ToString("C", cultura), miudo, XBrushes.Black, new XRect(310, y - 9, 70, 12), XStringFormats.TopRight);
            desenho.DrawString(venda.Chave ?? venda.Ticket, miudo, XBrushes.Black, new XRect(390, y - 9, 170, 12), XStringFormats.TopLeft);
            y += 14;
        }

        y += 10;
        if (y > folha!.Height.Point - 48)
            NovaPagina();
        desenho!.DrawString($"{documentos.Count} documento(s)  ·  {documentos.Sum(item => item.Total).ToString("C", cultura)}", negrito, XBrushes.Black, 36, y);
        desenho.Dispose();
        for (var indice = 0; indice < documento.PageCount; indice++)
        {
            var existente = documento.Pages[indice];
            using var rodape = XGraphics.FromPdfPage(existente);
            rodape.DrawString($"Página {indice + 1} de {documento.PageCount}", miudo, XBrushes.Gray, new XRect(36, existente.Height.Point - 28, existente.Width.Point - 72, 12), XStringFormats.TopRight);
        }

        using var memoria = new MemoryStream();
        documento.Save(memoria, false);
        return memoria.ToArray();
    }

    private static void Cabecalho(XGraphics desenho, XFont fonte, double y)
    {
        desenho.DrawString("Emissão", fonte, XBrushes.Black, 36, y);
        desenho.DrawString("Número", fonte, XBrushes.Black, 140, y);
        desenho.DrawString("Série", fonte, XBrushes.Black, 190, y);
        desenho.DrawString("Situação", fonte, XBrushes.Black, 230, y);
        desenho.DrawString("Total", fonte, XBrushes.Black, new XRect(310, y - 9, 70, 12), XStringFormats.TopRight);
        desenho.DrawString("Chave", fonte, XBrushes.Black, 390, y);
        desenho.DrawLine(XPens.Black, 36, y + 4, 559, y + 4);
    }

    private static string FormatarCnpj(string cnpj)
        => cnpj.Length == 14
            ? $"{cnpj[..2]}.{cnpj[2..5]}.{cnpj[5..8]}/{cnpj[8..12]}-{cnpj[12..]}"
            : cnpj;
}
