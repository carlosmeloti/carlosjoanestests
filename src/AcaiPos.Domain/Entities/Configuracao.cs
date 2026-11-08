using AcaiPos.Domain.Common;
using AcaiPos.Domain.Enums;

namespace AcaiPos.Domain.Entities;

public class Configuracao : AuditableEntity
{
    public ModoInterface ModoInterface { get; private set; } = ModoInterface.Touchscreen;

    public bool ExibirBlocosProdutos { get; private set; } = true;

    public bool ExibirCategorias { get; private set; } = true;

    public bool ExibirPessoasEmLinhas { get; private set; }

    public bool PermitirPrecoItem { get; private set; } = true;

    public bool PermitirDescontoItem { get; private set; } = true;

    public bool ExibirSeletorCupomFiscal { get; private set; } = true;

    public bool CupomFiscalLigado { get; private set; }

    public string EnderecoHub { get; private set; } = string.Empty;

    public bool ModoDelivery { get; private set; }

    public string NcmPadrao { get; private set; } = string.Empty;

    public string CfopPadrao { get; private set; } = "5102";

    public int OrigemPadrao { get; private set; }

    public string CsosnPadrao { get; private set; } = "102";

    public string CestPadrao { get; private set; } = string.Empty;

    public string PisCstPadrao { get; private set; } = "49";

    public string CofinsCstPadrao { get; private set; } = "49";

    public string IbsCbsCstPadrao { get; private set; } = "000";

    public string CClassTribPadrao { get; private set; } = "000001";

    public void DefinirModoDelivery(bool ligado)
    {
        ModoDelivery = ligado;
        MarkUpdated();
    }

    public void DefinirEnderecoHub(string? endereco)
    {
        EnderecoHub = endereco?.Trim() ?? string.Empty;
        MarkUpdated();
    }

    private Configuracao()
    {
    }

    public static Configuracao Criar() => new();

    public void DefinirModoInterface(ModoInterface modo)
    {
        if (!Enum.IsDefined(modo))
            throw new DomainException("Modo de interface inválido.");

        ModoInterface = modo;
        MarkUpdated();
    }

    public void DefinirExibicaoVenda(bool blocosProdutos, bool categorias)
    {
        ExibirBlocosProdutos = blocosProdutos;
        ExibirCategorias = categorias;
        MarkUpdated();
    }

    public void DefinirPessoasEmLinhas(bool linhas)
    {
        ExibirPessoasEmLinhas = linhas;
        MarkUpdated();
    }

    public void DefinirPrecoDescontoItem(bool preco, bool desconto)
    {
        PermitirPrecoItem = preco;
        PermitirDescontoItem = desconto;
        MarkUpdated();
    }

    public void DefinirSeletorCupomFiscal(bool exibir, bool ligado)
    {
        ExibirSeletorCupomFiscal = exibir;
        CupomFiscalLigado = ligado;
        MarkUpdated();
    }

    public DadosFiscaisProduto LerPadraoFiscalProduto()
        => new(
            NcmPadrao,
            CfopPadrao,
            OrigemPadrao,
            CsosnPadrao,
            string.IsNullOrEmpty(CestPadrao) ? null : CestPadrao,
            PisCstPadrao,
            CofinsCstPadrao,
            IbsCbsCstPadrao,
            CClassTribPadrao);

    public DadosFiscaisProduto DefinirPadraoFiscalProduto(
        string? ncm,
        string? cfop,
        int origem,
        string? csosn,
        string? cest,
        string? pisCst,
        string? cofinsCst,
        string? ibsCbsCst,
        string? cClassTrib)
    {
        var dados = DadosFiscaisProduto.Normalizar(ncm, cfop, origem, csosn, cest, pisCst, cofinsCst, ibsCbsCst, cClassTrib);
        NcmPadrao = dados.Ncm;
        CfopPadrao = dados.Cfop;
        OrigemPadrao = dados.Origem;
        CsosnPadrao = dados.Csosn;
        CestPadrao = dados.Cest ?? string.Empty;
        PisCstPadrao = dados.PisCst;
        CofinsCstPadrao = dados.CofinsCst;
        IbsCbsCstPadrao = dados.IbsCbsCst;
        CClassTribPadrao = dados.CClassTrib;
        MarkUpdated();
        return dados;
    }
}
