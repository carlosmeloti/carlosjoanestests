using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace AcaiPos.NFe55;

public sealed class ComandoNFe55
{
    public const string NomeDestinatarioHomologacao = "NF-E EMITIDA EM AMBIENTE DE HOMOLOGACAO - SEM VALOR FISCAL";

    public ComandoNFe55(
        DateTimeOffset dhEmi,
        string naturezaOperacao,
        int tipoOperacao,
        int destinoOperacao,
        int consumidorFinal,
        int presenca,
        AmbienteNFe55 ambiente,
        EmitenteComandoNFe55 emitente,
        DestinatarioComandoNFe55 destinatario,
        IReadOnlyList<ItemComandoNFe55> itens,
        IReadOnlyList<PagamentoComandoNFe55> pagamentos)
    {
        if (itens is not { Count: > 0 })
            throw new NFe55Exception("A NF-e 55 exige ao menos um item.");
        if (pagamentos is not { Count: > 0 })
            throw new NFe55Exception("A NF-e 55 exige ao menos um pagamento.");
        if (tipoOperacao is not (0 or 1))
            throw new NFe55Exception("O tipo da operação deve ser entrada ou saída.");
        if (destinoOperacao is not (1 or 2 or 3))
            throw new NFe55Exception("O destino da operação é inválido.");

        DhEmi = dhEmi;
        NaturezaOperacao = naturezaOperacao.Trim();
        TipoOperacao = tipoOperacao;
        DestinoOperacao = destinoOperacao;
        ConsumidorFinal = consumidorFinal;
        Presenca = presenca;
        Ambiente = ambiente;
        Emitente = emitente;
        Destinatario = destinatario;
        Itens = itens;
        Pagamentos = pagamentos;
    }

    public DateTimeOffset DhEmi { get; }
    public string NaturezaOperacao { get; }
    public int TipoOperacao { get; }
    public int DestinoOperacao { get; }
    public int ConsumidorFinal { get; }
    public int Presenca { get; }
    public AmbienteNFe55 Ambiente { get; }
    public EmitenteComandoNFe55 Emitente { get; }
    public DestinatarioComandoNFe55 Destinatario { get; }
    public IReadOnlyList<ItemComandoNFe55> Itens { get; }
    public IReadOnlyList<PagamentoComandoNFe55> Pagamentos { get; }

    public decimal TotalProdutos => Itens.Sum(item => ValorProduto(item));

    public decimal TotalNota => DinheiroNFe55.Moeda(TotalProdutos - Itens.Sum(item => DinheiroNFe55.Moeda(item.Desconto)));

    public string Hash(ContextoMontagemNFe55 contexto)
    {
        var texto = new StringBuilder();
        Linha(texto, "dhEmi", ChaveAcessoNFe55.TextoDhEmi(DhEmi));
        Linha(texto, "natOp", NaturezaOperacao);
        Linha(texto, "tpNF", TipoOperacao.ToString(CultureInfo.InvariantCulture));
        Linha(texto, "idDest", DestinoOperacao.ToString(CultureInfo.InvariantCulture));
        Linha(texto, "indFinal", ConsumidorFinal.ToString(CultureInfo.InvariantCulture));
        Linha(texto, "indPres", Presenca.ToString(CultureInfo.InvariantCulture));
        Linha(texto, "ambiente", ((int)Ambiente).ToString(CultureInfo.InvariantCulture));
        EscreverEmitente(texto);
        EscreverDestinatario(texto);
        for (var i = 0; i < Itens.Count; i++)
            EscreverItem(texto, "item" + i.ToString(CultureInfo.InvariantCulture), Itens[i]);
        for (var i = 0; i < Pagamentos.Count; i++)
        {
            var pagamento = Pagamentos[i];
            Linha(texto, "pag" + i.ToString(CultureInfo.InvariantCulture) + ".meio", pagamento.Meio);
            Linha(texto, "pag" + i.ToString(CultureInfo.InvariantCulture) + ".v", DinheiroNFe55.Texto(DinheiroNFe55.Moeda(pagamento.Valor), 2));
        }

        Linha(texto, "ctx.ibsCbs", contexto.IbsCbsEmVigor ? "1" : "0");
        Linha(texto, "ctx.is", contexto.IsEmVigor ? "1" : "0");
        Linha(texto, "ctx.schema", contexto.VersaoSchema);
        Linha(texto, "ctx.verProc", contexto.VerProc);
        Linha(texto, "ctx.mod", contexto.Modelo.ToString(CultureInfo.InvariantCulture));
        Linha(texto, "ctx.tpImp", contexto.TipoImpressao.ToString(CultureInfo.InvariantCulture));
        Linha(texto, "ctx.tpEmis", contexto.TipoEmissao.ToString(CultureInfo.InvariantCulture));
        Linha(texto, "ctx.finNFe", contexto.Finalidade.ToString(CultureInfo.InvariantCulture));
        Linha(texto, "ctx.modFrete", contexto.ModalidadeFrete.ToString(CultureInfo.InvariantCulture));
        Linha(texto, "ctx.nomeHomologacao", contexto.NomeHomologacao);

        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(texto.ToString()));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }

    private void EscreverEmitente(StringBuilder texto)
    {
        var endereco = Emitente.Endereco;
        Linha(texto, "emit.cnpj", CnpjFiscal.Normalizar(Emitente.Cnpj));
        Linha(texto, "emit.nome", Emitente.RazaoSocial);
        Linha(texto, "emit.fantasia", Emitente.Fantasia ?? string.Empty);
        Linha(texto, "emit.crt", Emitente.Crt.ToString(CultureInfo.InvariantCulture));
        Linha(texto, "emit.ie", Emitente.InscricaoEstadual);
        EscreverEndereco(texto, "emit", endereco);
    }

    private void EscreverDestinatario(StringBuilder texto)
    {
        Linha(texto, "dest.doc", Destinatario.Documento);
        Linha(texto, "dest.nome", Destinatario.Nome);
        Linha(texto, "dest.indIe", ((int)Destinatario.IndicadorIe).ToString(CultureInfo.InvariantCulture));
        Linha(texto, "dest.ie", Destinatario.InscricaoEstadual ?? string.Empty);
        EscreverEndereco(texto, "dest", Destinatario.Endereco);
    }

    private static void EscreverEndereco(StringBuilder texto, string prefixo, EnderecoNFe55 endereco)
    {
        Linha(texto, prefixo + ".lgr", endereco.Logradouro);
        Linha(texto, prefixo + ".nro", endereco.Numero);
        Linha(texto, prefixo + ".bairro", endereco.Bairro);
        Linha(texto, prefixo + ".xmun", endereco.Municipio);
        Linha(texto, prefixo + ".uf", endereco.Uf);
        Linha(texto, prefixo + ".cuf", endereco.CodigoUf.ToString(CultureInfo.InvariantCulture));
        Linha(texto, prefixo + ".cmun", endereco.CodigoMunicipio);
        Linha(texto, prefixo + ".cep", endereco.Cep);
    }

    private static void EscreverItem(StringBuilder texto, string prefixo, ItemComandoNFe55 item)
    {
        Linha(texto, prefixo + ".cod", item.Codigo);
        Linha(texto, prefixo + ".gtin", item.Gtin);
        Linha(texto, prefixo + ".x", item.Descricao);
        Linha(texto, prefixo + ".ncm", item.Ncm);
        Linha(texto, prefixo + ".cfop", item.Cfop);
        Linha(texto, prefixo + ".u", item.Unidade);
        Linha(texto, prefixo + ".q", DinheiroNFe55.Texto(DinheiroNFe55.Quantidade(item.Quantidade), 4));
        Linha(texto, prefixo + ".v", DinheiroNFe55.Texto(DinheiroNFe55.Unitario(item.ValorUnitario), 10));
        Linha(texto, prefixo + ".desconto", DinheiroNFe55.Texto(DinheiroNFe55.Moeda(item.Desconto), 2));
        Linha(texto, prefixo + ".icms.forma", item.Icms.Forma.ToString());
        Linha(texto, prefixo + ".icms.orig", item.Icms.Origem.ToString(CultureInfo.InvariantCulture));
        Linha(texto, prefixo + ".icms.cod", item.Icms.Codigo);
        Linha(texto, prefixo + ".icms.base", MoedaOpcional(item.Icms.Base));
        Linha(texto, prefixo + ".icms.aliq", AliquotaOpcional(item.Icms.Aliquota));
        Linha(texto, prefixo + ".icms.valor", MoedaOpcional(item.Icms.Valor));
        EscreverContribuicao(texto, prefixo + ".pis", item.Pis);
        EscreverContribuicao(texto, prefixo + ".cofins", item.Cofins);
        EscreverReforma(texto, prefixo + ".reforma", item.Reforma);
    }

    private static void EscreverContribuicao(StringBuilder texto, string prefixo, ContribuicaoNFe55 contribuicao)
    {
        Linha(texto, prefixo + ".forma", contribuicao.Forma.ToString());
        Linha(texto, prefixo + ".cst", contribuicao.Cst);
        Linha(texto, prefixo + ".base", MoedaOpcional(contribuicao.Base));
        Linha(texto, prefixo + ".aliq", AliquotaOpcional(contribuicao.Aliquota));
        Linha(texto, prefixo + ".valor", MoedaOpcional(contribuicao.Valor));
    }

    private static void EscreverReforma(StringBuilder texto, string prefixo, ReformaItemNFe55? reforma)
    {
        Linha(texto, prefixo + ".cst", reforma?.Cst ?? string.Empty);
        Linha(texto, prefixo + ".classe", reforma?.ClasseTributaria ?? string.Empty);
        Linha(texto, prefixo + ".base", MoedaOpcional(reforma?.Base));
        Linha(texto, prefixo + ".aliqUf", AliquotaOpcional(reforma?.AliquotaIbsUf));
        Linha(texto, prefixo + ".vUf", MoedaOpcional(reforma?.ValorIbsUf));
        Linha(texto, prefixo + ".aliqMun", AliquotaOpcional(reforma?.AliquotaIbsMunicipio));
        Linha(texto, prefixo + ".vMun", MoedaOpcional(reforma?.ValorIbsMunicipio));
        Linha(texto, prefixo + ".vIbs", MoedaOpcional(reforma?.ValorIbs));
        Linha(texto, prefixo + ".aliqCbs", AliquotaOpcional(reforma?.AliquotaCbs));
        Linha(texto, prefixo + ".vCbs", MoedaOpcional(reforma?.ValorCbs));
        Linha(texto, prefixo + ".difUf", MoedaOpcional(reforma?.ValorDiferimentoIbsUf));
        Linha(texto, prefixo + ".devUf", MoedaOpcional(reforma?.ValorDevolucaoIbsUf));
        Linha(texto, prefixo + ".difMun", MoedaOpcional(reforma?.ValorDiferimentoIbsMunicipio));
        Linha(texto, prefixo + ".devMun", MoedaOpcional(reforma?.ValorDevolucaoIbsMunicipio));
        Linha(texto, prefixo + ".difCbs", MoedaOpcional(reforma?.ValorDiferimentoCbs));
        Linha(texto, prefixo + ".devCbs", MoedaOpcional(reforma?.ValorDevolucaoCbs));
        Linha(texto, prefixo + ".credIbs", MoedaOpcional(reforma?.ValorCreditoPresumidoIbs));
        Linha(texto, prefixo + ".credSusIbs", MoedaOpcional(reforma?.ValorCreditoPresumidoSuspensoIbs));
        Linha(texto, prefixo + ".credCbs", MoedaOpcional(reforma?.ValorCreditoPresumidoCbs));
        Linha(texto, prefixo + ".credSusCbs", MoedaOpcional(reforma?.ValorCreditoPresumidoSuspensoCbs));
        Linha(texto, prefixo + ".cstIs", reforma?.CstIs ?? string.Empty);
        Linha(texto, prefixo + ".classeIs", reforma?.ClasseTributariaIs ?? string.Empty);
        Linha(texto, prefixo + ".baseIs", MoedaOpcional(reforma?.BaseIs));
        Linha(texto, prefixo + ".aliqIs", AliquotaOpcional(reforma?.AliquotaIs));
        Linha(texto, prefixo + ".vIs", MoedaOpcional(reforma?.ValorIs));
    }

    private static string MoedaOpcional(decimal? valor) =>
        valor is null ? string.Empty : DinheiroNFe55.Texto(DinheiroNFe55.Moeda(valor.Value), 2);

    private static string AliquotaOpcional(decimal? valor) =>
        valor is null ? string.Empty : DinheiroNFe55.Texto(DinheiroNFe55.Aliquota(valor.Value), 4);

    public static decimal ValorProduto(ItemComandoNFe55 item) =>
        DinheiroNFe55.Moeda(DinheiroNFe55.Quantidade(item.Quantidade) * DinheiroNFe55.Unitario(item.ValorUnitario));

    private static void Linha(StringBuilder texto, string nome, string valor) =>
        texto.Append(nome).Append('=').Append(valor.Trim()).Append('\n');
}
