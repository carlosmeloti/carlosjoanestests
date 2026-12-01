using System.Globalization;
using System.Xml;
using Unimake.Business.DFe.Servicos;
using Unimake.Business.DFe.Xml.NFe;

namespace AcaiPos.NFe55;

public static class MontadorXmlNFe55
{
    public static string Montar(
        ComandoNFe55 comando,
        EmissaoNFe55 emissao,
        string cnf,
        ContextoMontagemNFe55? contexto = null)
    {
        if (emissao.Numero is null || emissao.Estado != EstadoEmissaoNFe55.NumeroReservado)
            throw new NFe55Exception("A montagem exige uma emissão com número reservado.");
        if (!string.Equals(CnpjFiscal.Normalizar(comando.Emitente.Cnpj), emissao.CnpjEmitente, StringComparison.Ordinal))
            throw new NFe55Exception("O CNPJ do comando não é o da emissão.");

        contexto ??= ContextoMontagemNFe55.Efetivo();
        var chave = ChaveAcessoNFe55.Montar(
            comando.Emitente.Endereco.CodigoUf,
            comando.DhEmi,
            emissao.CnpjEmitente,
            emissao.Serie,
            emissao.Numero.Value,
            cnf);
        var nota = new NFe
        {
            InfNFeField = new InfNFe
            {
                Versao = contexto.VersaoSchema,
                Id = "NFe" + chave,
                Ide = Ide(comando, emissao, cnf, chave, contexto),
                Emit = Emitente(comando),
                Dest = Destinatario(comando, contexto),
                Det = Itens(comando, contexto),
                Total = Total(comando, contexto),
                Transp = new Transp { ModFrete = Frete(contexto) },
                Pag = Pagamentos(comando)
            }
        };

        if (contexto.Modelo != 55)
            throw new NFe55Exception("O contexto de montagem precisa ser o modelo 55.");

        return Serializar(nota, contexto.VersaoSchema);
    }

    private static FormatoImpressaoDANFE Impressao(ContextoMontagemNFe55 contexto) =>
        Enum.IsDefined(typeof(FormatoImpressaoDANFE), contexto.TipoImpressao)
            ? (FormatoImpressaoDANFE)contexto.TipoImpressao
            : throw new NFe55Exception("Formato de impressão inválido para a NF-e 55.");

    private static TipoEmissao EmissaoFiscal(ContextoMontagemNFe55 contexto) =>
        Enum.IsDefined(typeof(TipoEmissao), contexto.TipoEmissao)
            ? (TipoEmissao)contexto.TipoEmissao
            : throw new NFe55Exception("Tipo de emissão inválido para a NF-e 55.");

    private static FinalidadeNFe Finalidade(ContextoMontagemNFe55 contexto) =>
        Enum.IsDefined(typeof(FinalidadeNFe), contexto.Finalidade)
            ? (FinalidadeNFe)contexto.Finalidade
            : throw new NFe55Exception("Finalidade inválida para a NF-e 55.");

    private static ModalidadeFrete Frete(ContextoMontagemNFe55 contexto) =>
        Enum.IsDefined(typeof(ModalidadeFrete), contexto.ModalidadeFrete)
            ? (ModalidadeFrete)contexto.ModalidadeFrete
            : throw new NFe55Exception("Modalidade de frete inválida para a NF-e 55.");

    private static Ide Ide(ComandoNFe55 comando, EmissaoNFe55 emissao, string cnf, string chave, ContextoMontagemNFe55 contexto)
    {
        var uf = Uf(comando.Emitente.Endereco.Uf);
        var ide = new Ide
        {
            CUF = uf,
            CNF = cnf,
            NatOp = Cortar(comando.NaturezaOperacao, 60),
            Mod = ModeloDFe.NFe,
            Serie = emissao.Serie,
            NNF = (int)emissao.Numero!.Value,
            DhEmi = comando.DhEmi,
            TpNF = comando.TipoOperacao == 0 ? TipoOperacao.Entrada : TipoOperacao.Saida,
            IdDest = (DestinoOperacao)comando.DestinoOperacao,
            CMunFG = int.Parse(comando.Emitente.Endereco.CodigoMunicipio, CultureInfo.InvariantCulture),
            TpImp = Impressao(contexto),
            TpEmis = EmissaoFiscal(contexto),
            CDV = int.Parse(chave[^1].ToString(), CultureInfo.InvariantCulture),
            TpAmb = comando.Ambiente == AmbienteNFe55.Homologacao ? TipoAmbiente.Homologacao : TipoAmbiente.Producao,
            FinNFe = Finalidade(contexto),
            IndFinal = comando.ConsumidorFinal == 1 ? SimNao.Sim : SimNao.Nao,
            IndPres = (IndicadorPresenca)comando.Presenca,
            ProcEmi = ProcessoEmissao.AplicativoContribuinte,
            VerProc = contexto.VerProc
        };
        ide.CUFField = comando.Emitente.Endereco.CodigoUf;
        return ide;
    }

    private static Emit Emitente(ComandoNFe55 comando)
    {
        var emitente = comando.Emitente;
        var endereco = emitente.Endereco;
        return new Emit
        {
            CNPJ = CnpjFiscal.Normalizar(emitente.Cnpj),
            XNome = Cortar(emitente.RazaoSocial, 60),
            XFant = Cortar(string.IsNullOrWhiteSpace(emitente.Fantasia) ? emitente.RazaoSocial : emitente.Fantasia, 60),
            IE = emitente.InscricaoEstadual.Trim(),
            CRT = Crt(emitente.Crt),
            EnderEmit = new EnderEmit
            {
                XLgr = Cortar(endereco.Logradouro, 60),
                Nro = Cortar(endereco.Numero, 60),
                XBairro = Cortar(endereco.Bairro, 60),
                CMun = int.Parse(endereco.CodigoMunicipio, CultureInfo.InvariantCulture),
                XMun = Cortar(endereco.Municipio, 60),
                UF = Uf(endereco.Uf),
                CEP = endereco.Cep
            }
        };
    }

    private static Dest Destinatario(ComandoNFe55 comando, ContextoMontagemNFe55 contexto)
    {
        var destinatario = comando.Destinatario;
        var nome = comando.Ambiente == AmbienteNFe55.Homologacao
            ? contexto.NomeHomologacao
            : destinatario.Nome;
        var dest = new Dest
        {
            XNome = Cortar(nome, 60),
            IndIEDest = (IndicadorIEDestinatario)(int)destinatario.IndicadorIe,
            IE = string.IsNullOrWhiteSpace(destinatario.InscricaoEstadual) ? null : destinatario.InscricaoEstadual.Trim(),
            EnderDest = new EnderDest
            {
                XLgr = Cortar(destinatario.Endereco.Logradouro, 60),
                Nro = Cortar(destinatario.Endereco.Numero, 60),
                XBairro = Cortar(destinatario.Endereco.Bairro, 60),
                CMun = int.Parse(destinatario.Endereco.CodigoMunicipio, CultureInfo.InvariantCulture),
                XMun = Cortar(destinatario.Endereco.Municipio, 60),
                UF = Uf(destinatario.Endereco.Uf),
                CEP = destinatario.Endereco.Cep
            }
        };
        var documento = destinatario.Documento.Trim().ToUpperInvariant();
        if (documento.Length == 11 && documento.All(char.IsDigit))
            dest.CPF = documento;
        else
            dest.CNPJ = CnpjFiscal.Normalizar(documento);
        return dest;
    }

    private static List<Det> Itens(ComandoNFe55 comando, ContextoMontagemNFe55 contexto)
    {
        var itens = new List<Det>(comando.Itens.Count);
        for (var i = 0; i < comando.Itens.Count; i++)
        {
            var item = comando.Itens[i];
            var quantidade = DinheiroNFe55.Quantidade(item.Quantidade);
            var unitario = DinheiroNFe55.Unitario(item.ValorUnitario);
            var produto = ComandoNFe55.ValorProduto(item);
            var desconto = DinheiroNFe55.Moeda(item.Desconto);
            var gtin = GtinNFe55.Emitir(item.Gtin);
            var prod = new Prod
            {
                CProd = Cortar(item.Codigo, 60),
                CEAN = gtin,
                XProd = Cortar(item.Descricao, 120),
                NCM = item.Ncm,
                CFOP = item.Cfop,
                UCom = Cortar(item.Unidade, 6),
                CEANTrib = gtin,
                UTrib = Cortar(item.Unidade, 6),
                IndTot = SimNao.Sim
            };
            prod.QCom = quantidade;
            prod.QTrib = quantidade;
            prod.VUnCom = unitario;
            prod.VUnTrib = unitario;
            DefinirMoeda(valor => prod.VProd = valor, texto => prod.VProdField = texto, produto);
            if (desconto > 0)
                DefinirMoeda(valor => prod.VDesc = valor, texto => prod.VDescField = texto, desconto);

            var det = new Det
            {
                NItem = i + 1,
                Prod = prod,
                Imposto = new Imposto
                {
                    ICMS = Icms(item.Icms),
                    PIS = Pis(item.Pis),
                    COFINS = Cofins(item.Cofins)
                }
            };
            EscreverReforma(det, item.Reforma, new PoliticaVigenciaReforma(contexto.IbsCbsEmVigor, contexto.IsEmVigor));
            itens.Add(det);
        }

        return itens;
    }

    private static void EscreverReforma(Det det, ReformaItemNFe55? reforma, PoliticaVigenciaReforma vigencia)
    {
        if (reforma is null)
            return;
        if (vigencia.IbsCbsEmVigor && reforma.PossuiIbsCbs && !reforma.IbsCbsCompleto)
            throw new NFe55Exception("O grupo IBS/CBS está em vigência e chegou incompleto.");
        if (vigencia.IsEmVigor && reforma.PossuiIs && !reforma.IsCompleto)
            throw new NFe55Exception("O grupo IS está em vigência e chegou incompleto.");
        if (DeclaraIbsCbs(reforma, vigencia.IbsCbsEmVigor))
            det.Imposto.IBSCBS = GrupoIbsCbs(reforma);
        if (vigencia.IsEmVigor && reforma.IsCompleto)
            det.Imposto.IS = GrupoIs(reforma);
    }

    private static IBSCBS GrupoIbsCbs(ReformaItemNFe55 reforma)
    {

        var grupo = new GIBSCBS();
        DefinirMoeda(valor => grupo.VBC = valor, texto => grupo.VBCField = texto, reforma.Base!.Value);
        DefinirMoeda(valor => grupo.VIBS = valor, texto => grupo.VIBSField = texto, reforma.ValorIbs!.Value);
        var ibsUf = new GIBSUF();
        DefinirAliquota(valor => ibsUf.PIBSUF = valor, texto => ibsUf.PIBSUFField = texto, reforma.AliquotaIbsUf!.Value);
        DefinirMoeda(valor => ibsUf.VIBSUF = valor, texto => ibsUf.VIBSUFField = texto, reforma.ValorIbsUf!.Value);
        var ibsMun = new GIBSMun();
        DefinirAliquota(valor => ibsMun.PIBSMun = valor, texto => ibsMun.PIBSMunField = texto, reforma.AliquotaIbsMunicipio!.Value);
        DefinirMoeda(valor => ibsMun.VIBSMun = valor, texto => ibsMun.VIBSMunField = texto, reforma.ValorIbsMunicipio!.Value);
        var cbs = new GCBS();
        DefinirAliquota(valor => cbs.PCBS = valor, texto => cbs.PCBSField = texto, reforma.AliquotaCbs!.Value);
        DefinirMoeda(valor => cbs.VCBS = valor, texto => cbs.VCBSField = texto, reforma.ValorCbs!.Value);
        grupo.GIBSUF = ibsUf;
        grupo.GIBSMun = ibsMun;
        grupo.GCBS = cbs;
        return new IBSCBS
        {
            CST = reforma.Cst,
            CClassTrib = reforma.ClasseTributaria,
            GIBSCBS = grupo
        };
    }

    private static IS GrupoIs(ReformaItemNFe55 reforma)
    {
        var seletivo = new IS
        {
            CSTIS = reforma.CstIs,
            CClassTribIS = reforma.ClasseTributariaIs
        };
        DefinirMoeda(valor => seletivo.VBCIS = valor, texto => seletivo.VBCISField = texto, reforma.BaseIs!.Value);
        DefinirAliquota(valor => seletivo.PIS = valor, texto => seletivo.PISField = texto, reforma.AliquotaIs!.Value);
        DefinirMoeda(valor => seletivo.VIS = valor, texto => seletivo.VISField = texto, reforma.ValorIs!.Value);
        return seletivo;
    }

    private static Total Total(ComandoNFe55 comando, ContextoMontagemNFe55 contexto)
    {
        var produtos = comando.TotalProdutos;
        var desconto = comando.Itens.Sum(item => DinheiroNFe55.Moeda(item.Desconto));
        var nota = comando.TotalNota;
        var icms = comando.Itens.Sum(item => item.Icms.Valor ?? 0);
        var pis = comando.Itens.Sum(item => item.Pis.Valor ?? 0);
        var cofins = comando.Itens.Sum(item => item.Cofins.Valor ?? 0);
        var pagamento = comando.Pagamentos.Sum(item => DinheiroNFe55.Moeda(item.Valor));
        if (pagamento != nota)
            throw new NFe55Exception("A soma dos pagamentos difere do total da nota.");

        var icmsTot = new ICMSTot();
        DefinirMoeda(valor => icmsTot.VBC = valor, texto => icmsTot.VBCField = texto, comando.Itens.Sum(item => item.Icms.Base ?? 0));
        DefinirMoeda(valor => icmsTot.VICMS = valor, texto => icmsTot.VICMSField = texto, icms);
        DefinirMoeda(valor => icmsTot.VICMSDeson = valor, texto => icmsTot.VICMSDesonField = texto, 0);
        DefinirMoeda(valor => icmsTot.VFCP = valor, texto => icmsTot.VFCPField = texto, 0);
        DefinirMoeda(valor => icmsTot.VBCST = valor, texto => icmsTot.VBCSTField = texto, 0);
        DefinirMoeda(valor => icmsTot.VST = valor, texto => icmsTot.VSTField = texto, 0);
        DefinirMoeda(valor => icmsTot.VFCPST = valor, texto => icmsTot.VFCPSTField = texto, 0);
        DefinirMoeda(valor => icmsTot.VFCPSTRet = valor, texto => icmsTot.VFCPSTRetField = texto, 0);
        DefinirMoeda(valor => icmsTot.VProd = valor, texto => icmsTot.VProdField = texto, produtos);
        DefinirMoeda(valor => icmsTot.VFrete = valor, texto => icmsTot.VFreteField = texto, 0);
        DefinirMoeda(valor => icmsTot.VSeg = valor, texto => icmsTot.VSegField = texto, 0);
        DefinirMoeda(valor => icmsTot.VDesc = valor, texto => icmsTot.VDescField = texto, desconto);
        DefinirMoeda(valor => icmsTot.VII = valor, texto => icmsTot.VIIField = texto, 0);
        DefinirMoeda(valor => icmsTot.VIPI = valor, texto => icmsTot.VIPIField = texto, 0);
        DefinirMoeda(valor => icmsTot.VIPIDevol = valor, texto => icmsTot.VIPIDevolField = texto, 0);
        DefinirMoeda(valor => icmsTot.VPIS = valor, texto => icmsTot.VPISField = texto, pis);
        DefinirMoeda(valor => icmsTot.VCOFINS = valor, texto => icmsTot.VCOFINSField = texto, cofins);
        DefinirMoeda(valor => icmsTot.VOutro = valor, texto => icmsTot.VOutroField = texto, 0);
        DefinirMoeda(valor => icmsTot.VNF = valor, texto => icmsTot.VNFField = texto, nota);
        var total = new Total { ICMSTot = icmsTot };
        var declarados = comando.Itens
            .Select(item => item.Reforma)
            .Where(item => DeclaraIbsCbs(item, contexto.IbsCbsEmVigor))
            .Cast<ReformaItemNFe55>()
            .ToList();
        if (declarados.Count > 0)
            total.IBSCBSTot = TotalIbsCbs(declarados);

        return total;
    }

    private static bool DeclaraIbsCbs(ReformaItemNFe55? reforma, bool emVigor) =>
        emVigor && reforma is { IbsCbsCompleto: true };

    private static IBSCBSTot TotalIbsCbs(IReadOnlyList<ReformaItemNFe55> itens)
    {
        var uf = new GIBSUFTot();
        DefinirMoeda(valor => uf.VDif = valor, texto => uf.VDifField = texto, Somar(itens, item => item.ValorDiferimentoIbsUf));
        DefinirMoeda(valor => uf.VDevTrib = valor, texto => uf.VDevTribField = texto, Somar(itens, item => item.ValorDevolucaoIbsUf));
        DefinirMoeda(valor => uf.VIBSUF = valor, texto => uf.VIBSUFField = texto, Somar(itens, item => item.ValorIbsUf));

        var municipio = new GIBSMunTot();
        DefinirMoeda(valor => municipio.VDif = valor, texto => municipio.VDifField = texto, Somar(itens, item => item.ValorDiferimentoIbsMunicipio));
        DefinirMoeda(valor => municipio.VDevTrib = valor, texto => municipio.VDevTribField = texto, Somar(itens, item => item.ValorDevolucaoIbsMunicipio));
        DefinirMoeda(valor => municipio.VIBSMun = valor, texto => municipio.VIBSMunField = texto, Somar(itens, item => item.ValorIbsMunicipio));

        var ibs = new GIBSTot { GIBSUF = uf, GIBSMun = municipio };
        DefinirMoeda(valor => ibs.VIBS = valor, texto => ibs.VIBSField = texto, Somar(itens, item => item.ValorIbs));
        DefinirMoeda(valor => ibs.VCredPres = valor, texto => ibs.VCredPresField = texto, Somar(itens, item => item.ValorCreditoPresumidoIbs));
        DefinirMoeda(valor => ibs.VCredPresCondSus = valor, texto => ibs.VCredPresCondSusField = texto, Somar(itens, item => item.ValorCreditoPresumidoSuspensoIbs));

        var cbs = new GCBSTot();
        DefinirMoeda(valor => cbs.VDif = valor, texto => cbs.VDifField = texto, Somar(itens, item => item.ValorDiferimentoCbs));
        DefinirMoeda(valor => cbs.VDevTrib = valor, texto => cbs.VDevTribField = texto, Somar(itens, item => item.ValorDevolucaoCbs));
        DefinirMoeda(valor => cbs.VCBS = valor, texto => cbs.VCBSField = texto, Somar(itens, item => item.ValorCbs));
        DefinirMoeda(valor => cbs.VCredPres = valor, texto => cbs.VCredPresField = texto, Somar(itens, item => item.ValorCreditoPresumidoCbs));
        DefinirMoeda(valor => cbs.VCredPresCondSus = valor, texto => cbs.VCredPresCondSusField = texto, Somar(itens, item => item.ValorCreditoPresumidoSuspensoCbs));

        var total = new IBSCBSTot { GIBS = ibs, GCBS = cbs };
        DefinirMoeda(valor => total.VBCIBSCBS = valor, texto => total.VBCIBSCBSField = texto, Somar(itens, item => item.Base));
        return total;
    }

    private static decimal Somar(IReadOnlyList<ReformaItemNFe55> itens, Func<ReformaItemNFe55, decimal?> campo) =>
        itens.Sum(item => DinheiroNFe55.Moeda(campo(item) ?? 0m));

    private static Pag Pagamentos(ComandoNFe55 comando)
    {
        var detalhes = comando.Pagamentos.Select(pagamento =>
        {
            var detalhe = new DetPag { TPag = Meio(pagamento.Meio) };
            DefinirMoeda(valor => detalhe.VPag = valor, texto => detalhe.VPagField = texto, DinheiroNFe55.Moeda(pagamento.Valor));
            return detalhe;
        }).ToList();
        return new Pag { DetPag = detalhes };
    }

    private static ICMS Icms(GrupoIcmsNFe55 grupo)
    {
        var origem = (OrigemMercadoria)grupo.Origem;
        return grupo.Forma switch
        {
            FormaIcmsNFe55.Sn102 => new ICMS
            {
                ICMSSN102 = new ICMSSN102 { Orig = origem, CSOSN = grupo.Codigo }
            },
            FormaIcmsNFe55.Sn900 => new ICMS
            {
                ICMSSN900 = new ICMSSN900 { Orig = origem, CSOSN = grupo.Codigo }
            },
            FormaIcmsNFe55.Cst40 => new ICMS
            {
                ICMS40 = new ICMS40 { Orig = origem, CST = grupo.Codigo }
            },
            FormaIcmsNFe55.Cst00 => GrupoCst00(origem, grupo),
            _ => throw new NFe55Exception("Grupo de ICMS não determinado.")
        };
    }

    private static ICMS GrupoCst00(OrigemMercadoria origem, GrupoIcmsNFe55 grupo)
    {
        if (grupo.Base is null || grupo.Aliquota is null || grupo.Valor is null)
            throw new NFe55Exception("O CST 00 chegou sem base, alíquota ou valor.");

        var icms = new ICMS00
        {
            Orig = origem,
            CST = "00",
            ModBC = ModalidadeBaseCalculoICMS.ValorOperacao
        };
        DefinirMoeda(valor => icms.VBC = valor, texto => icms.VBCField = texto, grupo.Base.Value);
        DefinirAliquota(valor => icms.PICMS = valor, texto => icms.PICMSField = texto, grupo.Aliquota.Value);
        DefinirMoeda(valor => icms.VICMS = valor, texto => icms.VICMSField = texto, grupo.Valor.Value);
        return new ICMS { ICMS00 = icms };
    }

    private static PIS Pis(ContribuicaoNFe55 contribuicao) => contribuicao.Forma switch
    {
        FormaContribuicaoNFe55.Isenta => new PIS { PISNT = new PISNT { CST = contribuicao.Cst } },
        FormaContribuicaoNFe55.Aliquota => PisAliquota(contribuicao),
        FormaContribuicaoNFe55.Outras => PisOutras(contribuicao),
        _ => throw new NFe55Exception("Grupo de PIS não determinado.")
    };

    private static PIS PisAliquota(ContribuicaoNFe55 contribuicao)
    {
        var grupo = new PISAliq { CST = contribuicao.Cst };
        DefinirMoeda(valor => grupo.VBC = valor, texto => grupo.VBCField = texto, contribuicao.Base ?? 0);
        DefinirAliquota(valor => grupo.PPIS = valor, texto => grupo.PPISField = texto, contribuicao.Aliquota ?? 0);
        DefinirMoeda(valor => grupo.VPIS = valor, texto => grupo.VPISField = texto, contribuicao.Valor ?? 0);
        return new PIS { PISAliq = grupo };
    }

    private static PIS PisOutras(ContribuicaoNFe55 contribuicao)
    {
        var grupo = new PISOutr { CST = contribuicao.Cst };
        DefinirMoedaOpcional(valor => grupo.VBC = valor, texto => grupo.VBCField = texto, contribuicao.Base ?? 0);
        DefinirAliquotaOpcional(valor => grupo.PPIS = valor, texto => grupo.PPISField = texto, contribuicao.Aliquota ?? 0);
        DefinirMoedaOpcional(valor => grupo.VPIS = valor, texto => grupo.VPISField = texto, contribuicao.Valor ?? 0);
        return new PIS { PISOutr = grupo };
    }

    private static COFINS Cofins(ContribuicaoNFe55 contribuicao) => contribuicao.Forma switch
    {
        FormaContribuicaoNFe55.Isenta => new COFINS { COFINSNT = new COFINSNT { CST = contribuicao.Cst } },
        FormaContribuicaoNFe55.Aliquota => CofinsAliquota(contribuicao),
        FormaContribuicaoNFe55.Outras => CofinsOutras(contribuicao),
        _ => throw new NFe55Exception("Grupo de COFINS não determinado.")
    };

    private static COFINS CofinsAliquota(ContribuicaoNFe55 contribuicao)
    {
        var grupo = new COFINSAliq { CST = contribuicao.Cst };
        DefinirMoeda(valor => grupo.VBC = valor, texto => grupo.VBCField = texto, contribuicao.Base ?? 0);
        DefinirAliquota(valor => grupo.PCOFINS = valor, texto => grupo.PCOFINSField = texto, contribuicao.Aliquota ?? 0);
        DefinirMoeda(valor => grupo.VCOFINS = valor, texto => grupo.VCOFINSField = texto, contribuicao.Valor ?? 0);
        return new COFINS { COFINSAliq = grupo };
    }

    private static COFINS CofinsOutras(ContribuicaoNFe55 contribuicao)
    {
        var grupo = new COFINSOutr { CST = contribuicao.Cst };
        DefinirMoedaOpcional(valor => grupo.VBC = valor, texto => grupo.VBCField = texto, contribuicao.Base ?? 0);
        DefinirAliquotaOpcional(valor => grupo.PCOFINS = valor, texto => grupo.PCOFINSField = texto, contribuicao.Aliquota ?? 0);
        DefinirMoedaOpcional(valor => grupo.VCOFINS = valor, texto => grupo.VCOFINSField = texto, contribuicao.Valor ?? 0);
        return new COFINS { COFINSOutr = grupo };
    }

    private static string Serializar(NFe nota, string versao)
    {
        var lote = new EnviNFe
        {
            Versao = versao,
            IdLote = "1",
            IndSinc = SimNao.Sim,
            NFe = [nota]
        };
        var cultura = CultureInfo.CurrentCulture;
        var culturaUi = CultureInfo.CurrentUICulture;
        XmlDocument gerado;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            CultureInfo.CurrentUICulture = CultureInfo.InvariantCulture;
            gerado = lote.GerarXML() ?? throw new NFe55Exception("Não foi possível serializar a NF-e 55.");
        }
        finally
        {
            CultureInfo.CurrentCulture = cultura;
            CultureInfo.CurrentUICulture = culturaUi;
        }

        var nos = gerado.GetElementsByTagName("NFe");
        if (nos.Count == 0)
            throw new NFe55Exception("O XML gerado não contém a tag NFe.");

        var documento = new XmlDocument { PreserveWhitespace = true };
        var declarado = documento.CreateXmlDeclaration("1.0", "UTF-8", null);
        documento.AppendChild(declarado);
        documento.AppendChild(documento.ImportNode(nos[0]!, true));
        return documento.OuterXml;
    }

    private static CRT Crt(int crt) => crt switch
    {
        1 => CRT.SimplesNacional,
        2 => CRT.SimplesNacionalExcessoSublimite,
        3 => CRT.RegimeNormal,
        4 => CRT.SimplesNacionalMEI,
        _ => throw new NFe55Exception("CRT do emitente inválido.")
    };

    private static UFBrasil Uf(string uf) =>
        Enum.TryParse<UFBrasil>(uf, true, out var valor)
            ? valor
            : throw new NFe55Exception("UF inválida para a NF-e 55.");

    private static MeioPagamento Meio(string codigo) =>
        Enum.IsDefined(typeof(MeioPagamento), int.Parse(codigo, CultureInfo.InvariantCulture))
            ? (MeioPagamento)int.Parse(codigo, CultureInfo.InvariantCulture)
            : throw new NFe55Exception("Meio de pagamento inválido.");

    private static string Cortar(string texto, int limite)
    {
        var limpo = texto.Trim();
        return limpo.Length <= limite ? limpo : limpo[..limite];
    }

    private static void DefinirMoeda(Action<double> numero, Action<string> campo, decimal valor)
    {
        var arredondado = DinheiroNFe55.Moeda(valor);
        numero((double)arredondado);
        campo(DinheiroNFe55.Texto(arredondado, 2));
    }

    private static void DefinirAliquota(Action<double> numero, Action<string> campo, decimal valor)
    {
        var arredondado = DinheiroNFe55.Aliquota(valor);
        numero((double)arredondado);
        campo(DinheiroNFe55.Texto(arredondado, 4));
    }

    private static void DefinirMoedaOpcional(Action<double?> numero, Action<string> campo, decimal valor)
    {
        var arredondado = DinheiroNFe55.Moeda(valor);
        numero((double)arredondado);
        campo(DinheiroNFe55.Texto(arredondado, 2));
    }

    private static void DefinirAliquotaOpcional(Action<double?> numero, Action<string> campo, decimal valor)
    {
        var arredondado = DinheiroNFe55.Aliquota(valor);
        numero((double)arredondado);
        campo(DinheiroNFe55.Texto(arredondado, 4));
    }
}
