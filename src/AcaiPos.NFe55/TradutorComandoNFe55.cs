namespace AcaiPos.NFe55;

public sealed record CadastroItemNFe55(
    string Codigo,
    string Descricao,
    string Ncm,
    string Cfop,
    string Unidade,
    decimal Quantidade,
    decimal ValorUnitario,
    int Origem,
    string Csosn,
    string IcmsCst,
    decimal AliquotaIcms,
    string PisCst,
    string CofinsCst,
    string? CodigoBarras = null);

public sealed record CadastroEmissaoNFe55(
    int Crt,
    decimal AliquotaPis,
    decimal AliquotaCofins,
    AmbienteNFe55 Ambiente,
    DateTimeOffset DhEmi,
    string NaturezaOperacao,
    int Presenca,
    string MeioPagamento,
    EmitenteComandoNFe55 Emitente,
    DestinatarioComandoNFe55 Destinatario,
    IReadOnlyList<CadastroItemNFe55> Itens);

public static class TradutorComandoNFe55
{
    public static ComandoNFe55 Traduzir(CadastroEmissaoNFe55 cadastro)
    {
        if (cadastro.Itens.Count == 0)
            throw new NFe55Exception("A NF-e 55 exige ao menos um item.");
        if (string.IsNullOrWhiteSpace(cadastro.Emitente.InscricaoEstadual))
            throw new NFe55Exception("A inscrição estadual do emitente é obrigatória.");

        var destino = Destino(cadastro.Emitente.Endereco.Uf, cadastro.Destinatario.Endereco.Uf);
        var itens = cadastro.Itens.Select(item => TraduzirItem(cadastro, item, destino)).ToList();
        var comandoParcial = new ComandoNFe55(
            cadastro.DhEmi,
            cadastro.NaturezaOperacao,
            tipoOperacao: 1,
            destino,
            consumidorFinal: cadastro.Destinatario.IndicadorIe == IndicadorIeNFe55.NaoContribuinte ? 1 : 0,
            cadastro.Presenca,
            cadastro.Ambiente,
            cadastro.Emitente,
            cadastro.Destinatario,
            itens,
            [new PagamentoComandoNFe55("01", 0)]);
        var total = comandoParcial.TotalNota;
        return new ComandoNFe55(
            comandoParcial.DhEmi,
            comandoParcial.NaturezaOperacao,
            comandoParcial.TipoOperacao,
            comandoParcial.DestinoOperacao,
            comandoParcial.ConsumidorFinal,
            comandoParcial.Presenca,
            comandoParcial.Ambiente,
            comandoParcial.Emitente,
            comandoParcial.Destinatario,
            itens,
            [new PagamentoComandoNFe55(cadastro.MeioPagamento, total)]);
    }

    private static ItemComandoNFe55 TraduzirItem(CadastroEmissaoNFe55 cadastro, CadastroItemNFe55 item, int destino)
    {
        if (string.IsNullOrWhiteSpace(item.Ncm) || item.Ncm.Length != 8)
            throw new NFe55Exception("O item exige NCM com 8 dígitos.");

        var produto = ComandoNFe55.ValorProduto(new ItemComandoNFe55(
            item.Codigo, item.Descricao, item.Ncm, item.Cfop, item.Unidade,
            item.Quantidade, item.ValorUnitario, 0,
            new GrupoIcmsNFe55(FormaIcmsNFe55.Cst40, item.Origem, "40", null, null, null),
            Contribuicao("49", 0, 0),
            Contribuicao("49", 0, 0),
            null));
        var icms = GrupoIcms(cadastro.Crt, destino, item, produto, cadastro.Destinatario.IndicadorIe);
        return new ItemComandoNFe55(
            item.Codigo.Trim(),
            item.Descricao.Trim(),
            item.Ncm,
            item.Cfop,
            item.Unidade.Trim(),
            item.Quantidade,
            item.ValorUnitario,
            0,
            icms,
            Contribuicao(item.PisCst, cadastro.AliquotaPis, produto),
            Contribuicao(item.CofinsCst, cadastro.AliquotaCofins, produto),
            null,
            GtinNFe55.Emitir(item.CodigoBarras));
    }

    private static GrupoIcmsNFe55 GrupoIcms(
        int crt,
        int destino,
        CadastroItemNFe55 item,
        decimal valorProduto,
        IndicadorIeNFe55 indicador)
    {
        if (crt is 1 or 4)
        {
            RegrasCrt4NFe55.Validar(crt, destino, item.Csosn, item.Cfop, indicador);
            if (item.Csosn is "102" or "103" or "300" or "400")
                return new GrupoIcmsNFe55(FormaIcmsNFe55.Sn102, item.Origem, item.Csosn, null, null, null);
            if (item.Csosn == "900")
                return new GrupoIcmsNFe55(FormaIcmsNFe55.Sn900, item.Origem, "900", null, null, null);

            throw new NFe55Exception("CSOSN não determinado para o Simples Nacional.");
        }

        if (crt is not (2 or 3))
            throw new NFe55Exception("CRT do emitente inválido.");

        if (item.IcmsCst == "00")
        {
            if (item.AliquotaIcms <= 0)
                throw new NFe55Exception("CST 00 exige alíquota de ICMS informada no cadastro.");
            var aliquota = DinheiroNFe55.Aliquota(item.AliquotaIcms);
            var valor = DinheiroNFe55.Moeda(valorProduto * aliquota / 100m);
            return new GrupoIcmsNFe55(FormaIcmsNFe55.Cst00, item.Origem, "00", valorProduto, aliquota, valor);
        }

        if (item.IcmsCst is "40" or "41" or "50")
            return new GrupoIcmsNFe55(FormaIcmsNFe55.Cst40, item.Origem, item.IcmsCst, null, null, null);

        throw new NFe55Exception("CST de ICMS não determinado para este regime.");
    }

    private static ContribuicaoNFe55 Contribuicao(string cst, decimal aliquotaCadastro, decimal baseOperacao)
    {
        if (cst is "04" or "05" or "06" or "07" or "08" or "09")
            return new ContribuicaoNFe55(FormaContribuicaoNFe55.Isenta, cst, null, null, null);
        if (cst is "01" or "02")
        {
            if (aliquotaCadastro <= 0)
                throw new NFe55Exception("CST 01 ou 02 exige alíquota informada na empresa.");
            var aliquota = DinheiroNFe55.Aliquota(aliquotaCadastro);
            var valor = DinheiroNFe55.Moeda(baseOperacao * aliquota / 100m);
            return new ContribuicaoNFe55(FormaContribuicaoNFe55.Aliquota, cst, baseOperacao, aliquota, valor);
        }

        if (cst == "49")
            return new ContribuicaoNFe55(FormaContribuicaoNFe55.Outras, cst, 0, 0, 0);

        throw new NFe55Exception("CST de PIS ou COFINS não determinado para a montagem.");
    }

    private static int Destino(string ufEmitente, string ufDestinatario)
    {
        if (ufDestinatario == "EX")
            return 3;
        return string.Equals(ufEmitente, ufDestinatario, StringComparison.OrdinalIgnoreCase) ? 1 : 2;
    }
}
