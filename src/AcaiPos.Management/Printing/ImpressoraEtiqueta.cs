using System.Drawing.Printing;
using AcaiPos.Domain.Etiquetas;
using AcaiPos.Management.Services;

namespace AcaiPos.Management.Printing;

public enum AvancoImpressora
{
    Etiqueta,
    Bobina
}

public static class ImpressoraEtiqueta
{
    public const string SemImpressora = "Nenhuma impressora configurada no Windows.";

    public static IReadOnlyList<string> Instaladas()
    {
        var nomes = new List<string>();
        foreach (string nome in PrinterSettings.InstalledPrinters)
        {
            if (!string.IsNullOrWhiteSpace(nome))
                nomes.Add(nome);
        }

        return nomes;
    }

    public static AvancoImpressora SugerirAvanco(string impressora)
    {
        var nome = impressora.ToUpperInvariant();
        if (nome.Contains("TM-T", StringComparison.Ordinal)
            || nome.Contains("TM-M", StringComparison.Ordinal)
            || nome.Contains("TM-U", StringComparison.Ordinal)
            || nome.Contains("BEMATECH", StringComparison.Ordinal)
            || nome.Contains("DARUMA", StringComparison.Ordinal)
            || nome.Contains("MP-4200", StringComparison.Ordinal)
            || nome.Contains("RECIBO", StringComparison.Ordinal)
            || nome.Contains("RECEIPT", StringComparison.Ordinal))
            return AvancoImpressora.Bobina;
        return AvancoImpressora.Etiqueta;
    }

    public static void Imprimir(
        string impressora,
        ModeloEtiquetaGestao modelo,
        IReadOnlyList<ConteudoEtiqueta> faces,
        AvancoImpressora avanco = AvancoImpressora.Etiqueta)
    {
        if (string.IsNullOrWhiteSpace(impressora))
            throw new InvalidOperationException(SemImpressora);
        if (faces.Count == 0)
            throw new InvalidOperationException("Informe a quantidade.");

        decimal limiteMm;
        using (var sonda = NovoDocumento(impressora, modelo.Nome))
        {
            if (!sonda.PrinterSettings.IsValid)
                throw new InvalidOperationException(SemImpressora);
            limiteMm = AlturaUtilMm(sonda);
        }

        var colunas = Math.Max(1, modelo.Colunas);
        var espacoColunas = modelo.EspacoEntreColunasMm < 0 ? 0 : modelo.EspacoEntreColunasMm;
        var fileira = GradeEtiqueta.LarguraPagina(modelo.LarguraMm, colunas, espacoColunas);
        var larguraMm = GradeEtiqueta.LarguraNoPapel(fileira, modelo.LarguraPapelMm);
        var origemX = GradeEtiqueta.OrigemNoPapel(fileira, modelo.LarguraPapelMm, modelo.PosicaoNoPapel);
        var espaco = modelo.EspacoEntreLinhasMm < 0 ? 0 : modelo.EspacoEntreLinhasMm;
        var passo = GradeEtiqueta.AvancoMm(modelo.AlturaMm, espaco);
        if (avanco == AvancoImpressora.Etiqueta)
        {
            ImprimirPorFileira(impressora, modelo, faces, colunas, espacoColunas, fileira, 0m);
            return;
        }

        // O driver da bobina troca um papel mais alto que o formulário (em geral 297 mm)
        // por esse formulário e corta o que sobra. A fila parava no fim do primeiro trecho.
        var fileirasPorTrecho = Math.Max(1, (int)Math.Floor((limiteMm + espaco) / passo));
        var capacidade = fileirasPorTrecho * colunas;

        for (var inicio = 0; inicio < faces.Count; inicio += capacidade)
        {
            var nesta = Math.Min(capacidade, faces.Count - inicio);
            var temProximo = inicio + nesta < faces.Count;
            ImprimirTrecho(
                impressora,
                modelo,
                faces,
                inicio,
                nesta,
                temProximo,
                colunas,
                espacoColunas,
                espaco,
                passo,
                larguraMm,
                origemX);
        }
    }

    private static void ImprimirPorFileira(
        string impressora,
        ModeloEtiquetaGestao modelo,
        IReadOnlyList<ConteudoEtiqueta> faces,
        int colunas,
        decimal espacoColunas,
        decimal larguraMm,
        decimal origemX)
    {
        var fileiras = Math.Max(1, (faces.Count + colunas - 1) / colunas);
        var papel = new PaperSize("Etiqueta", Centessimos(larguraMm), Centessimos(modelo.AlturaMm));
        using var documento = NovoDocumento(impressora, modelo.Nome);
        documento.DefaultPageSettings.PaperSize = papel;
        documento.PrinterSettings.DefaultPageSettings.PaperSize = papel;
        var fileira = 0;
        var facesPintadas = new List<System.Drawing.Bitmap>();
        PrintPageEventHandler desenhar = (_, e) =>
        {
            var grafico = e.Graphics ?? throw new InvalidOperationException("Impressora sem superfície de desenho.");
            grafico.PageUnit = System.Drawing.GraphicsUnit.Display;
            grafico.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.NearestNeighbor;
            grafico.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.Half;
            e.PageSettings.PaperSize = papel;
            var inicio = fileira * colunas;
            var nesta = Math.Min(colunas, faces.Count - inicio);
            var celulas = GradeEtiqueta.Encaixar(nesta, modelo.LarguraMm, modelo.AlturaMm, colunas, 1, espacoColunas, 0m);
            var unidades = 100f / 25.4f;
            foreach (var celula in celulas)
            {
                var face = DesenhoEtiqueta.RasterizarFace(modelo, faces[inicio + celula.Indice], grafico.DpiX);
                facesPintadas.Add(face);
                grafico.DrawImage(
                    face,
                    (float)(celula.OrigemXmm + origemX) * unidades,
                    (float)celula.OrigemYmm * unidades,
                    modelo.LarguraMm * unidades,
                    modelo.AlturaMm * unidades);
            }

            fileira++;
            e.HasMorePages = fileira < fileiras;
        };

        documento.PrintPage += desenhar;
        try
        {
            documento.Print();
        }
        finally
        {
            documento.PrintPage -= desenhar;
            foreach (var face in facesPintadas)
                face.Dispose();
        }
    }

    private static void ImprimirTrecho(
        string impressora,
        ModeloEtiquetaGestao modelo,
        IReadOnlyList<ConteudoEtiqueta> faces,
        int inicio,
        int nesta,
        bool temProximo,
        int colunas,
        decimal espacoColunas,
        decimal espaco,
        decimal passo,
        decimal larguraMm,
        decimal origemX)
    {
        int Fileiras(int quantidade) => Math.Max(1, (quantidade + colunas - 1) / colunas);

        var altura = GradeEtiqueta.AlturaPagina(modelo.AlturaMm, Fileiras(nesta), espaco);
        if (temProximo && espaco > 0)
            altura += espaco;
        using var documento = NovoDocumento(impressora, modelo.Nome);
        var papel = new PaperSize("Etiqueta", Centessimos(larguraMm), Centessimos(altura));
        documento.DefaultPageSettings.PaperSize = papel;
        documento.PrinterSettings.DefaultPageSettings.PaperSize = papel;

        // O spooler grava a página e só desenha depois. Fonte solta no meio da página
        // repete o texto da primeira etiqueta, então cada face vira imagem antes.
        var facesPintadas = new List<System.Drawing.Bitmap>();
        PrintPageEventHandler desenhar = (_, e) =>
        {
            var grafico = e.Graphics ?? throw new InvalidOperationException("Impressora sem superfície de desenho.");
            grafico.PageUnit = System.Drawing.GraphicsUnit.Display;
            grafico.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.NearestNeighbor;
            grafico.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.Half;
            e.PageSettings.PaperSize = papel;
            var celulas = GradeEtiqueta.Encaixar(nesta, modelo.LarguraMm, modelo.AlturaMm, colunas, Fileiras(nesta), espacoColunas, espaco);
            var unidades = 100f / 25.4f;
            foreach (var celula in celulas)
            {
                var face = DesenhoEtiqueta.RasterizarFace(modelo, faces[inicio + celula.Indice], grafico.DpiX);
                facesPintadas.Add(face);
                grafico.DrawImage(
                    face,
                    (float)(celula.OrigemXmm + origemX) * unidades,
                    (float)celula.OrigemYmm * unidades,
                    modelo.LarguraMm * unidades,
                    modelo.AlturaMm * unidades);
            }

            // A TM-T20X avança só até o último ponto pintado e ignora o branco no fim da página.
            // O espaço fica entre duas faces na mesma tira. No corte do trecho, um ponto segura o vão.
            if (temProximo && espaco > 0)
            {
                var y = (Fileiras(nesta) - 1) * passo + modelo.AlturaMm + espaco - 0.3m;
                using var tinta = new System.Drawing.SolidBrush(System.Drawing.Color.Black);
                grafico.FillRectangle(tinta, (float)origemX * unidades, (float)y * unidades, 0.3f * unidades, 0.3f * unidades);
            }

            e.HasMorePages = false;
        };

        documento.PrintPage += desenhar;
        try
        {
            documento.Print();
        }
        finally
        {
            documento.PrintPage -= desenhar;
            foreach (var face in facesPintadas)
                face.Dispose();
        }
    }

    private static PrintDocument NovoDocumento(string impressora, string nome)
    {
        var documento = new PrintDocument();
        documento.PrinterSettings.PrinterName = impressora;
        documento.PrintController = new StandardPrintController();
        documento.DocumentName = "Etiqueta " + nome;
        documento.OriginAtMargins = false;
        documento.DefaultPageSettings.Margins = new Margins(0, 0, 0, 0);
        documento.DefaultPageSettings.Landscape = false;
        return documento;
    }

    private static decimal AlturaUtilMm(PrintDocument documento)
    {
        const decimal tetoMm = 250m;
        var maximo = 0;
        foreach (PaperSize tamanho in documento.PrinterSettings.PaperSizes)
        {
            if (tamanho.Height > maximo)
                maximo = tamanho.Height;
        }

        if (maximo <= 0)
            return tetoMm;

        var mm = maximo / 100m * 25.4m;
        if (mm > tetoMm)
            mm = tetoMm;
        return Math.Max(40m, mm - 10m);
    }

    private static int Centessimos(decimal mm)
        => Math.Max(1, (int)Math.Round(mm / 25.4m * 100m, MidpointRounding.AwayFromZero));
}
