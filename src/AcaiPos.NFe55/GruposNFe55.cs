namespace AcaiPos.NFe55;

public enum FormaIcmsNFe55
{
    Sn102 = 1,
    Sn900 = 2,
    Cst00 = 3,
    Cst40 = 4
}

public enum FormaContribuicaoNFe55
{
    Aliquota = 1,
    Isenta = 2,
    Outras = 3
}

public enum IndicadorIeNFe55
{
    Contribuinte = 1,
    Isento = 2,
    NaoContribuinte = 9
}

public sealed record PoliticaVigenciaReforma(bool IbsCbsEmVigor, bool IsEmVigor)
{
    public static PoliticaVigenciaReforma Atual { get; } = new(false, false);
}

public sealed record EnderecoNFe55(
    string Logradouro,
    string Numero,
    string Bairro,
    string Municipio,
    string Uf,
    int CodigoUf,
    string CodigoMunicipio,
    string Cep);

public sealed record GrupoIcmsNFe55(
    FormaIcmsNFe55 Forma,
    int Origem,
    string Codigo,
    decimal? Base,
    decimal? Aliquota,
    decimal? Valor);

public sealed record ContribuicaoNFe55(
    FormaContribuicaoNFe55 Forma,
    string Cst,
    decimal? Base,
    decimal? Aliquota,
    decimal? Valor);

public sealed record ReformaItemNFe55(
    string? Cst,
    string? ClasseTributaria,
    decimal? Base,
    decimal? AliquotaIbsUf,
    decimal? ValorIbsUf,
    decimal? AliquotaIbsMunicipio,
    decimal? ValorIbsMunicipio,
    decimal? ValorIbs,
    decimal? AliquotaCbs,
    decimal? ValorCbs,
    decimal? AliquotaIs,
    decimal? ValorIs,
    string? CstIs = null,
    string? ClasseTributariaIs = null,
    decimal? BaseIs = null,
    decimal? ValorDiferimentoIbsUf = null,
    decimal? ValorDevolucaoIbsUf = null,
    decimal? ValorDiferimentoIbsMunicipio = null,
    decimal? ValorDevolucaoIbsMunicipio = null,
    decimal? ValorDiferimentoCbs = null,
    decimal? ValorDevolucaoCbs = null,
    decimal? ValorCreditoPresumidoIbs = null,
    decimal? ValorCreditoPresumidoSuspensoIbs = null,
    decimal? ValorCreditoPresumidoCbs = null,
    decimal? ValorCreditoPresumidoSuspensoCbs = null)
{
    public bool PossuiIbsCbs =>
        Cst is not null || ClasseTributaria is not null || Base is not null
        || AliquotaIbsUf is not null || ValorIbsUf is not null
        || AliquotaIbsMunicipio is not null || ValorIbsMunicipio is not null
        || ValorIbs is not null || AliquotaCbs is not null || ValorCbs is not null;

    public bool PossuiIs =>
        AliquotaIs is not null || ValorIs is not null || BaseIs is not null
        || CstIs is not null || ClasseTributariaIs is not null;

    public bool IbsCbsCompleto =>
        CodigoTributario(Cst, 3)
        && CodigoTributario(ClasseTributaria, 6)
        && Base is not null
        && AliquotaIbsUf is not null
        && ValorIbsUf is not null
        && AliquotaIbsMunicipio is not null
        && ValorIbsMunicipio is not null
        && ValorIbs is not null
        && AliquotaCbs is not null
        && ValorCbs is not null;

    public bool IsCompleto =>
        CodigoTributario(CstIs, 3)
        && CodigoTributario(ClasseTributariaIs, 6)
        && BaseIs is not null
        && AliquotaIs is not null
        && ValorIs is not null;

    private static bool CodigoTributario(string? codigo, int tamanho) =>
        codigo is { Length: > 0 } && codigo.Length == tamanho && codigo.All(char.IsDigit);
}

public sealed record ItemComandoNFe55(
    string Codigo,
    string Descricao,
    string Ncm,
    string Cfop,
    string Unidade,
    decimal Quantidade,
    decimal ValorUnitario,
    decimal Desconto,
    GrupoIcmsNFe55 Icms,
    ContribuicaoNFe55 Pis,
    ContribuicaoNFe55 Cofins,
    ReformaItemNFe55? Reforma,
    string Gtin = GtinNFe55.SemGtin);

public sealed record PagamentoComandoNFe55(string Meio, decimal Valor);

public sealed record EmitenteComandoNFe55(
    string Cnpj,
    string RazaoSocial,
    string? Fantasia,
    string InscricaoEstadual,
    int Crt,
    EnderecoNFe55 Endereco);

public sealed record DestinatarioComandoNFe55(
    string Documento,
    string Nome,
    IndicadorIeNFe55 IndicadorIe,
    string? InscricaoEstadual,
    EnderecoNFe55 Endereco);
