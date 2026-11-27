using AcaiPos.Domain.Common;

namespace AcaiPos.Domain.Entities;

public readonly record struct DadosFiscaisProduto(
    string Ncm,
    string Cfop,
    int Origem,
    string Csosn,
    string? Cest,
    string PisCst,
    string CofinsCst,
    string IbsCbsCst,
    string CClassTrib,
    string IcmsCst,
    decimal AliquotaIcms)
{
    public static DadosFiscaisProduto Padrao => Normalizar(null, null, 0, null, null, null, null, null, null);

    public static DadosFiscaisProduto Normalizar(
        string? ncm,
        string? cfop,
        int origem,
        string? csosn,
        string? cest,
        string? pisCst,
        string? cofinsCst,
        string? ibsCbsCst = null,
        string? cClassTrib = null,
        string? icmsCst = null,
        decimal aliquotaIcms = 0)
    {
        var ncmLimpo = Digitos(ncm);
        if (ncmLimpo.Length > 0 && ncmLimpo.Length != 8)
            throw new DomainException("NCM deve ter 8 dígitos.");

        var cfopLimpo = Digitos(string.IsNullOrWhiteSpace(cfop) ? "5102" : cfop);
        if (cfopLimpo.Length != 4)
            throw new DomainException("CFOP deve ter 4 dígitos.");

        if (origem is < 0 or > 8)
            throw new DomainException("Origem da mercadoria deve estar entre 0 e 8.");

        var csosnLimpo = Digitos(string.IsNullOrWhiteSpace(csosn) ? "102" : csosn);
        if (csosnLimpo.Length != 3)
            throw new DomainException("CSOSN deve ter 3 dígitos.");

        var cestLimpo = Digitos(cest);
        if (cestLimpo.Length > 0 && cestLimpo.Length != 7)
            throw new DomainException("CEST deve ter 7 dígitos.");

        var icmsLimpo = NormalizarCst(icmsCst, "40");
        var aliquota = decimal.Round(aliquotaIcms, 4);
        if (aliquota < 0)
            throw new DomainException("Alíquota de ICMS não pode ser negativa.");
        if (icmsLimpo == "00" && aliquota <= 0)
            throw new DomainException("CST 00 exige alíquota de ICMS maior que zero.");
        if (icmsLimpo == "40")
            aliquota = 0;

        return new DadosFiscaisProduto(
            ncmLimpo,
            cfopLimpo,
            origem,
            csosnLimpo,
            cestLimpo.Length == 0 ? null : cestLimpo,
            NormalizarCst(pisCst, "49"),
            NormalizarCst(cofinsCst, "49"),
            NormalizarCodigo(ibsCbsCst, "000", 3, "CST do IBS/CBS"),
            NormalizarCodigo(cClassTrib, "000001", 6, "cClassTrib"),
            icmsLimpo,
            aliquota);
    }

    private static string NormalizarCodigo(string? valor, string padrao, int tamanho, string nome)
    {
        if (string.IsNullOrWhiteSpace(valor))
            valor = padrao;

        var digitos = Digitos(valor);
        if (digitos.Length != tamanho)
            throw new DomainException($"{nome} deve ter {tamanho} dígitos.");

        return digitos;
    }

    private static string NormalizarCst(string? valor, string padrao)
    {
        var digitos = Digitos(string.IsNullOrWhiteSpace(valor) ? padrao : valor);
        if (digitos.Length == 1)
            digitos = "0" + digitos;
        if (digitos.Length != 2)
            throw new DomainException("CST de PIS/COFINS deve ter 2 dígitos.");

        return digitos;
    }

    private static string Digitos(string? texto)
        => new((texto ?? string.Empty).Where(char.IsDigit).ToArray());
}
