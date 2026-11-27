namespace AcaiPos.Domain.Fiscal;

public static class TabelaFiscal
{
    public const string Csosn = "Csosn";
    public const string Icms = "Icms";
    public const string Pis = "Pis";
    public const string Cofins = "Cofins";

    public static readonly (int Codigo, string Descricao)[] Crts =
    [
        (1, "Simples Nacional"),
        (2, "Simples Nacional, excesso de sublimite"),
        (3, "Regime Normal"),
        (4, "Simples Nacional, MEI")
    ];

    public static readonly (string Tipo, string Codigo, int Crt, string Descricao)[] Situacoes = Montar();

    public static bool RegimeNormal(int crt) => crt is 2 or 3;

    private static (string Tipo, string Codigo, int Crt, string Descricao)[] Montar()
    {
        var itens = new List<(string, string, int, string)>();
        foreach (var crt in new[] { 1, 4 })
        {
            itens.Add((Csosn, "102", crt, "Tributada pelo Simples sem permissão de crédito"));
            itens.Add((Csosn, "103", crt, "Isenção do ICMS no Simples para faixa de receita bruta"));
            itens.Add((Csosn, "300", crt, "Imune"));
            itens.Add((Csosn, "400", crt, "Não tributada pelo Simples Nacional"));
            itens.Add((Pis, "49", crt, "Outras operações de saída"));
            itens.Add((Cofins, "49", crt, "Outras operações de saída"));
            AdicionarSemValor(itens, crt);
        }

        foreach (var crt in new[] { 2, 3 })
        {
            itens.Add((Icms, "00", crt, "Tributada integralmente"));
            itens.Add((Icms, "40", crt, "Isenta"));
            itens.Add((Pis, "01", crt, "Operação tributável com alíquota básica"));
            itens.Add((Cofins, "01", crt, "Operação tributável com alíquota básica"));
            AdicionarSemValor(itens, crt);
        }

        return itens.ToArray();
    }

    private static void AdicionarSemValor(List<(string Tipo, string Codigo, int Crt, string Descricao)> itens, int crt)
    {
        (string Codigo, string Descricao)[] contribuicoes =
        [
            ("04", "Operação tributável monofásica, revenda a alíquota zero"),
            ("05", "Operação tributável por substituição tributária"),
            ("06", "Operação tributável a alíquota zero"),
            ("07", "Operação isenta da contribuição"),
            ("08", "Operação sem incidência da contribuição"),
            ("09", "Operação com suspensão da contribuição")
        ];
        foreach (var (codigo, descricao) in contribuicoes)
        {
            itens.Add((Pis, codigo, crt, descricao));
            itens.Add((Cofins, codigo, crt, descricao));
        }
    }
}
