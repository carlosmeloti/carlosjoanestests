using AcaiPos.Domain.Common;
using AcaiPos.Domain.Enums;

namespace AcaiPos.Domain.Entities;

public class Configuracao : AuditableEntity
{
    public ModoInterface ModoInterface { get; private set; } = ModoInterface.Touchscreen;

    public bool ExibirBlocosProdutos { get; private set; } = true;

    public bool BlocosHorizontais { get; private set; }

    public PosicaoFotoBloco PosicaoFotoBloco { get; private set; } = PosicaoFotoBloco.Acima;

    public int BlocosPorLinha { get; private set; } = 4;

    public bool ExibirCategorias { get; private set; } = true;

    public bool ExibirPessoasEmLinhas { get; private set; }

    public bool CarrinhoEmGrade { get; private set; }

    public bool PermitirPrecoItem { get; private set; } = true;

    public bool PermitirDescontoItem { get; private set; } = true;

    public bool ExibirSeletorCupomFiscal { get; private set; } = true;

    public bool CupomFiscalLigado { get; private set; }

    public string EnderecoHub { get; private set; } = string.Empty;

    public bool ModoDelivery { get; private set; }

    public bool? ExibirCashback { get; private set; }

    public bool ImprimirGuiaEntrega { get; private set; }

    public bool AtualizarGradePedidos { get; private set; } = true;

    public StatusPedido? AlteracaoPedidoApartirDe { get; private set; }

    public string NcmPadrao { get; private set; } = string.Empty;

    public string CfopPadrao { get; private set; } = "5102";

    public int OrigemPadrao { get; private set; }

    public string CsosnPadrao { get; private set; } = "102";

    public string CestPadrao { get; private set; } = string.Empty;

    public string PisCstPadrao { get; private set; } = "49";

    public string CofinsCstPadrao { get; private set; } = "49";

    public string IbsCbsCstPadrao { get; private set; } = "000";

    public string CClassTribPadrao { get; private set; } = "000001";

    public string IcmsCstPadrao { get; private set; } = "40";

    public decimal AliquotaIcmsPadrao { get; private set; }

    public void DefinirModoDelivery(bool ligado)
    {
        ModoDelivery = ligado;
        MarkUpdated();
    }

    public void DefinirExibirCashback(bool exibir)
    {
        ExibirCashback = exibir;
        MarkUpdated();
    }

    public void DefinirImprimirGuiaEntrega(bool imprimir)
    {
        ImprimirGuiaEntrega = imprimir;
        MarkUpdated();
    }

    public void DefinirAtualizarGradePedidos(bool atualizar)
    {
        AtualizarGradePedidos = atualizar;
        MarkUpdated();
    }

    public void DefinirAlteracaoPedido(StatusPedido? apartirDe)
    {
        if (apartirDe is not null && Pedido.CorteAlteracao(apartirDe) is null)
            throw new DomainException("O status de bloqueio do pedido é inválido.");

        AlteracaoPedidoApartirDe = Pedido.CorteAlteracao(apartirDe);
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

    public void DefinirLayoutBlocos(PosicaoFotoBloco posicao, int porLinha)
    {
        if (!Enum.IsDefined(posicao))
            throw new DomainException("Posição da foto inválida.");

        PosicaoFotoBloco = posicao;
        BlocosHorizontais = posicao == PosicaoFotoBloco.Esquerda;
        BlocosPorLinha = porLinha < 1 ? 1 : porLinha > 8 ? 8 : porLinha;
        MarkUpdated();
    }

    public void DefinirPessoasEmLinhas(bool linhas)
    {
        ExibirPessoasEmLinhas = linhas;
        MarkUpdated();
    }

    public void DefinirCarrinhoEmGrade(bool grade)
    {
        CarrinhoEmGrade = grade;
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
            CClassTribPadrao,
            IcmsCstPadrao,
            AliquotaIcmsPadrao);

    public DadosFiscaisProduto DefinirPadraoFiscalProduto(
        string? ncm,
        string? cfop,
        int origem,
        string? csosn,
        string? cest,
        string? pisCst,
        string? cofinsCst,
        string? ibsCbsCst,
        string? cClassTrib,
        string? icmsCst = null,
        decimal aliquotaIcms = 0)
    {
        var dados = DadosFiscaisProduto.Normalizar(ncm, cfop, origem, csosn, cest, pisCst, cofinsCst, ibsCbsCst, cClassTrib, icmsCst, aliquotaIcms);
        NcmPadrao = dados.Ncm;
        CfopPadrao = dados.Cfop;
        OrigemPadrao = dados.Origem;
        CsosnPadrao = dados.Csosn;
        CestPadrao = dados.Cest ?? string.Empty;
        PisCstPadrao = dados.PisCst;
        CofinsCstPadrao = dados.CofinsCst;
        IbsCbsCstPadrao = dados.IbsCbsCst;
        CClassTribPadrao = dados.CClassTrib;
        IcmsCstPadrao = dados.IcmsCst;
        AliquotaIcmsPadrao = dados.AliquotaIcms;
        MarkUpdated();
        return dados;
    }
}
