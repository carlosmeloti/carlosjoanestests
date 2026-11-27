using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using AcaiPos.Application.Abstractions;
using AcaiPos.Application.Formatting;
using AcaiPos.Application.Models;
using AcaiPos.Application.Services;
using AcaiPos.Application.Sync;
using AcaiPos.Application.Tickets;
using AcaiPos.Domain.Common;
using AcaiPos.Domain.Entities;
using System.Windows.Media.Imaging;
using AcaiPos.Desktop.Printing;
using AcaiPos.Desktop.Sync;
using AcaiPos.Domain.Enums;

namespace AcaiPos.Desktop.ViewModels;

/// <summary>
/// Parcela já lançada no pagamento da venda.
/// </summary>
public sealed class PaymentLineViewModel : ObservableObject
{
    public Guid FormaPagamentoId { get; init; }
    public string MethodLabel { get; init; } = string.Empty;
    public bool CalculaTroco { get; init; }
    public decimal Amount { get; init; }
    public decimal? AmountReceived { get; init; }
    public string? ExternalReference { get; init; }
    public bool IsCashback { get; init; }
    public string AmountLabel => Amount.ToString("C");
}

/// <summary>
/// Botão de categoria na tela de venda.
/// </summary>
public sealed class CategoryChipViewModel : ObservableObject
{
    public Guid Id { get; init; }
    public string Name { get; init; } = string.Empty;

    private bool _isSelected;

    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }
}

/// <summary>
/// Botão de forma de pagamento montado a partir da tabela FormasPagamento.
/// </summary>
public sealed class PaymentMethodButtonViewModel
{
    public const string DefaultButtonColor = "#2A3642";

    public Guid Id { get; init; }
    public string Descricao { get; init; } = string.Empty;
    public bool CalculaTroco { get; init; }
    public bool IsParcela { get; init; }
    public Brush ButtonBrush { get; init; } = FrozenBrush(DefaultButtonColor);

    public static PaymentMethodButtonViewModel From(FormaPagamentoDto forma) => new()
    {
        Id = forma.Id,
        Descricao = forma.Descricao,
        CalculaTroco = forma.CalculaTroco,
        IsParcela = forma.IsParcela,
        ButtonBrush = FrozenBrush(CorDoBotao(forma))
    };

    private static string CorDoBotao(FormaPagamentoDto forma)
    {
        var cor = forma.CorRgbBotao?.Trim();
        if (string.Equals(forma.Descricao?.Trim(), "PIX", StringComparison.OrdinalIgnoreCase)
            && string.Equals(cor, "#2F9E7A", StringComparison.OrdinalIgnoreCase))
            return DefaultButtonColor;

        return string.IsNullOrWhiteSpace(cor) ? DefaultButtonColor : cor;
    }

    private static SolidColorBrush FrozenBrush(string? color)
    {
        var brush = new SolidColorBrush(ParseColor(color));
        brush.Freeze();
        return brush;
    }

    private static Color ParseColor(string? color)
    {
        var text = color?.Trim();
        if (!string.IsNullOrEmpty(text)
            && text.Length == 7
            && text[0] == '#'
            && text[1..].All(Uri.IsHexDigit))
        {
            var converted = ColorConverter.ConvertFromString(text);
            if (converted is Color parsed)
                return parsed;
        }

        return (Color)ColorConverter.ConvertFromString(DefaultButtonColor)!;
    }
}

/// <summary>
/// Item do carrinho, com edição direta da quantidade.
/// </summary>
public sealed class CartLineViewModel : ObservableObject
{
    private decimal _quantity;
    private decimal _unitPrice;
    private decimal _discount;
    private bool _isEditingQuantity;
    private bool _isEditingPrice;
    private bool _isEditingDiscount;
    private bool _podeEditarPreco;
    private bool _podeEditarDesconto;
    private bool _descontoPercentual;
    private decimal _percentual;
    private string _quantityText = "1";
    private string _priceText = "0,00";
    private string _discountText = "0,00";

    public Guid ProductId { get; init; }
    public string ProductName { get; init; } = string.Empty;
    public string ProductSku { get; init; } = string.Empty;

    public decimal UnitPrice
    {
        get => _unitPrice;
        set
        {
            var preco = decimal.Round(value < 0 ? 0 : value, 2);
            if (!SetProperty(ref _unitPrice, preco))
                return;
            LimitarDesconto();
            RaisePropertyChanged(nameof(UnitPriceLabel));
            NotificarValores();
        }
    }

    public decimal DiscountAmount
    {
        get => _discount;
        set
        {
            var maximo = decimal.Round(Math.Max(0, Quantity * UnitPrice), 2);
            var valor = decimal.Round(value, 2);
            if (valor < 0)
                valor = 0;
            if (valor > maximo)
                valor = maximo;
            if (!SetProperty(ref _discount, valor))
                return;
            NotificarValores();
        }
    }

    public decimal Quantity
    {
        get => _quantity;
        set
        {
            if (!SetProperty(ref _quantity, value))
                return;
            LimitarDesconto();
            RaisePropertyChanged(nameof(QuantityLabel));
            NotificarValores();
        }
    }

    public bool PodeEditarPreco
    {
        get => _podeEditarPreco;
        set => SetProperty(ref _podeEditarPreco, value);
    }

    public bool PodeEditarDesconto
    {
        get => _podeEditarDesconto;
        set
        {
            if (SetProperty(ref _podeEditarDesconto, value))
            {
                RaisePropertyChanged(nameof(MostrarDescontoLeitura));
                RaisePropertyChanged(nameof(MostrarFaixaDesconto));
                RaisePropertyChanged(nameof(MostrarDescontoGradeToque));
            }
        }
    }

    public bool IsEditingQuantity
    {
        get => _isEditingQuantity;
        set
        {
            if (SetProperty(ref _isEditingQuantity, value))
                RaisePropertyChanged(nameof(EmEdicao));
        }
    }

    public bool IsEditingPrice
    {
        get => _isEditingPrice;
        set
        {
            if (SetProperty(ref _isEditingPrice, value))
                RaisePropertyChanged(nameof(EmEdicao));
        }
    }

    public bool IsEditingDiscount
    {
        get => _isEditingDiscount;
        set
        {
            if (SetProperty(ref _isEditingDiscount, value))
            {
                NotificarModoDesconto();
                RaisePropertyChanged(nameof(EmEdicao));
            }
        }
    }

    public bool EmEdicao => IsEditingQuantity || IsEditingPrice || IsEditingDiscount;

    public bool DescontoPercentual => _descontoPercentual;

    public bool DescontoEmReais => !_descontoPercentual;

    public decimal PercentualDesconto => _percentual;

    public bool MostrarCampoReais => IsEditingDiscount && !_descontoPercentual;

    public bool MostrarCampoPercentual => IsEditingDiscount && _descontoPercentual;

    public string QuantityText
    {
        get => _quantityText;
        set => SetProperty(ref _quantityText, value);
    }

    public string PriceText
    {
        get => _priceText;
        set => SetProperty(ref _priceText, value);
    }

    public string DiscountText
    {
        get => _discountText;
        set => SetProperty(ref _discountText, value);
    }

    public decimal Subtotal => Math.Round((Quantity * UnitPrice) - DiscountAmount, 2);
    public bool HasDiscount => DiscountAmount > 0;
    public string DiscountLabel => _descontoPercentual && HasDiscount
        ? $"Desconto {_percentual.ToString("0.##", CultureInfo.CurrentCulture)}% · {DiscountAmount:C}"
        : HasDiscount ? $"Desconto {DiscountAmount:C}" : "Desconto";
    public bool MostrarDescontoLeitura => HasDiscount && !PodeEditarDesconto;
    public bool MostrarFaixaDesconto => PodeEditarDesconto || MostrarDescontoLeitura;
    public string QuantityLabel => Quantity % 1 == 0 ? ((int)Quantity).ToString() : Quantity.ToString("0.###");
    public string UnitPriceLabel => UnitPrice.ToString("C");
    public string SubtotalLabel => Subtotal.ToString("C");
    public string UnitarioGrade => UnitPrice.ToString("N2", CultureInfo.CurrentCulture);
    public string TotalGrade => Subtotal.ToString("N2", CultureInfo.CurrentCulture);
    public string DescontoGradeTexto => _descontoPercentual && HasDiscount
        ? $"desconto {_percentual.ToString("0.##", CultureInfo.CurrentCulture)}%"
        : "desconto";
    public string DescontoGradeValor => HasDiscount
        ? (-DiscountAmount).ToString("N2", CultureInfo.CurrentCulture)
        : string.Empty;
    public bool MostrarDescontoGradeToque => PodeEditarDesconto && !MostrarCampoPercentual;

    public void BeginQuantityEdit()
    {
        QuantityText = QuantityLabel;
        IsEditingQuantity = true;
    }

    public void BeginPriceEdit()
    {
        PriceText = MascaraMonetaria.Formatar(UnitPrice);
        IsEditingPrice = true;
    }

    public void BeginDiscountEdit()
    {
        DiscountText = _descontoPercentual
            ? _percentual.ToString("0.##", CultureInfo.CurrentCulture)
            : MascaraMonetaria.Formatar(DiscountAmount);
        IsEditingDiscount = true;
    }

    public void DefinirModoPercentual(bool percentual)
    {
        if (_descontoPercentual == percentual)
            return;

        var bruto = Bruto();
        if (percentual)
        {
            _percentual = bruto == 0 ? 0 : decimal.Round(_discount / bruto * 100m, 2);
            if (_percentual > 100)
                _percentual = 100;
            _descontoPercentual = true;
            AplicarPercentual();
        }
        else
        {
            _descontoPercentual = false;
            _percentual = 0;
        }

        if (IsEditingDiscount)
        {
            DiscountText = _descontoPercentual
                ? _percentual.ToString("0.##", CultureInfo.CurrentCulture)
                : MascaraMonetaria.Formatar(_discount);
        }

        NotificarModoDesconto();
        NotificarValores();
    }

    public void AplicarPercentualInformado(decimal percentual)
    {
        if (percentual < 0)
            percentual = 0;
        if (percentual > 100)
            percentual = 100;
        _percentual = decimal.Round(percentual, 2);
        _descontoPercentual = true;
        AplicarPercentual();
        NotificarModoDesconto();
        NotificarValores();
    }

    public void DefinirValor(decimal valor)
    {
        _descontoPercentual = false;
        _percentual = 0;
        NotificarModoDesconto();
        DiscountAmount = valor;
        NotificarValores();
    }

    private void LimitarDesconto()
    {
        var maximo = Bruto();
        if (_descontoPercentual)
        {
            var valor = decimal.Round(maximo * _percentual / 100m, 2);
            if (_discount == valor)
                return;
            _discount = valor;
            RaisePropertyChanged(nameof(DiscountAmount));
            NotificarValores();
            return;
        }

        if (_discount <= maximo)
            return;

        _discount = maximo;
        RaisePropertyChanged(nameof(DiscountAmount));
        NotificarValores();
    }

    private decimal Bruto() => decimal.Round(Math.Max(0, Quantity * UnitPrice), 2);

    private void AplicarPercentual()
    {
        _discount = decimal.Round(Bruto() * _percentual / 100m, 2);
        RaisePropertyChanged(nameof(DiscountAmount));
        RaisePropertyChanged(nameof(PercentualDesconto));
    }

    private void NotificarModoDesconto()
    {
        RaisePropertyChanged(nameof(DescontoPercentual));
        RaisePropertyChanged(nameof(DescontoEmReais));
        RaisePropertyChanged(nameof(PercentualDesconto));
        RaisePropertyChanged(nameof(MostrarCampoReais));
        RaisePropertyChanged(nameof(MostrarCampoPercentual));
        RaisePropertyChanged(nameof(DescontoGradeTexto));
        RaisePropertyChanged(nameof(MostrarDescontoGradeToque));
    }

    private void NotificarValores()
    {
        RaisePropertyChanged(nameof(DiscountLabel));
        RaisePropertyChanged(nameof(HasDiscount));
        RaisePropertyChanged(nameof(MostrarDescontoLeitura));
        RaisePropertyChanged(nameof(MostrarFaixaDesconto));
        RaisePropertyChanged(nameof(Subtotal));
        RaisePropertyChanged(nameof(SubtotalLabel));
        RaisePropertyChanged(nameof(UnitarioGrade));
        RaisePropertyChanged(nameof(TotalGrade));
        RaisePropertyChanged(nameof(DescontoGradeTexto));
        RaisePropertyChanged(nameof(DescontoGradeValor));
    }
}

/// <summary>
/// Tela principal: login, venda, caixa, navegação e os painéis de pagamento e ticket.
/// </summary>
public sealed class MainViewModel : ObservableObject
{
    private readonly AuthService _authService;
    private readonly CatalogService _catalogService;
    private readonly IAvisoCatalogo _avisoCatalogo;
    private readonly CashRegisterService _cashRegisterService;
    private readonly SaleService _saleService;
    private readonly TicketService _ticketService;
    private readonly UserService _userService;
    private readonly NfceService _nfceService;
    private readonly ConfiguracaoService _configuracaoService;
    private readonly SpoolerTextPrinter _bobina;
    private readonly PessoaService _pessoaService;
    private readonly CashbackRemoto _cashback;
    private readonly OrcamentosHub _orcamentosHub;
    private readonly FilaOrcamentoCaixa _filaOrcamentos;
    private readonly PedidosQuadro _pedidosQuadro;
    private readonly ICurrentSession _session;

    private bool _isAuthenticated;
    private bool _isCashOpen;
    private string _username = "operador";
    private string _pin = string.Empty;
    private string _statusMessage = "Entre com seu usuário e PIN para começar.";
    private string _operatorName = string.Empty;
    private string _terminalLabel = string.Empty;
    private string _connectionStatus = "OFFLINE-LOCAL";
    private string _clockText = DateTime.Now.ToString("HH:mm");
    private string _searchText = string.Empty;
    private int _productSearchGeneration;
    private bool _suppressSearchSchedule;
    private bool _suggestionsDismissed;
    private bool _suggestionsOpen;
    private int _suggestionIndex = -1;
    private bool _exibirBlocosProdutos = true;
    private PosicaoFotoBloco _posicaoFoto = PosicaoFotoBloco.Acima;
    private int _blocosPorLinha = 4;
    private bool _permitirPrecoItem = true;
    private bool _permitirDescontoItem = true;
    private bool _carrinhoEmGrade;
    private bool _exibirCategorias = true;
    private Guid? _clienteId;
    private string? _clienteNome;
    private Guid? _vendedorId;
    private string? _vendedorNome;
    private bool _exibirCashback;
    private decimal _cashbackValor;
    private Guid? _cashbackReservaId;
    private TratamentoFiscalCashback? _cashbackTratamento;
    private string _cashbackTexto = "Cashback indisponível";
    private string _cashbackPrevisao = string.Empty;
    private string _cashbackInformadoTexto = string.Empty;
    private Guid? _formaSugeridaId;
    private bool _modoDelivery;
    private bool _pedidoPainelVisivel;
    private bool _gravandoPedido;
    private string _pedidoPainelAviso = string.Empty;
    private bool _pedidoEntrega = true;
    private bool _concluirComoPedido;
    private string _pedidoEndereco = string.Empty;
    private OpcaoEnderecoPedido? _enderecoPedidoSelecionado;
    private bool _preenchendoEndereco;
    private string _pedidoTelefone = string.Empty;
    private string _pedidoClienteNome = string.Empty;
    private string _pedidoObservacao = string.Empty;
    private FormaEntregaOpcao? _formaEntrega;
    private PedidoRemoto? _pedidoEfetivando;
    private PedidoRemoto? _alterandoPedido;
    private bool _orcamentosVisiveis;
    private DateTime _orcamentoDe = DateTime.Today;
    private DateTime _orcamentoAte = DateTime.Today;
    private Guid? _selectedCategoryId;
    private decimal _openingAmount;
    private bool _openingCash;
    private string _cashDrawerBalanceLabel = "—";
    private string _paymentPanelVisibility = "Collapsed";
    private string _paymentMethodPanelVisibility = "Collapsed";
    private bool _isEnteringPaymentAmount;
    private decimal _paymentEntryAmount;
    private decimal _paymentReceivedAmount;
    private string _paymentEntryMessage = string.Empty;
    private decimal _discountAmount;
    private decimal _surchargeAmount;
    private string _discountAuthorizerUsername = "gerente";
    private string _discountAuthorizerPin = string.Empty;
    private bool _discountAuthorized;
    private string _discountAuthMessage = "Informe usuário e PIN do gerente ou administrador.";
    private PaymentMethodButtonViewModel? _selectedPaymentMethod;
    private string _lastTicketInfo = string.Empty;
    private bool _showCashOpenPanel;
    private bool _showCashClosePanel;
    private bool _showCashMovementPanel;
    private bool _showTicketPanel;
    private bool _showReprintPanel;
    private bool _showCashMenu;
    private string _ticketPreviewText = string.Empty;
    private Guid? _currentTicketSaleId;
    private string _ticketPanelTitle = "Ticket";
    private string _cashMovementTitle = "Movimentação de caixa";
    private CashMovementType _cashMovementType = CashMovementType.Withdrawal;
    private decimal _cashMovementAmount;
    private string _cashMovementReason = string.Empty;
    private string _cashSummaryText = string.Empty;
    private string _currentScreen = "Sale";
    private bool _canManageCatalog;
    private bool _canManageUsers;
    private bool _canViewDashboard;
    private bool _isNavCollapsed;
    private bool _emitirCupomFiscal;
    private bool _exibirSeletorCupomFiscal = true;
    private string _cpfConsumidor = string.Empty;
    private bool _nfceEnvioEmAndamento;
    private string _nfceEnvioMensagem = "Comunicando com a SEFAZ";
    private BitmapImage? _ticketQrImage;

    /// <summary>
    /// Monta as telas filhas, os comandos e o relógio da barra de status.
    /// </summary>
    public MainViewModel(
        AuthService authService,
        CatalogService catalogService,
        CashRegisterService cashRegisterService,
        SaleService saleService,
        DashboardService dashboardService,
        TicketService ticketService,
        UserService userService,
        NfceService nfceService,
        ConfiguracaoService configuracaoService,
        PessoaService pessoaService,
        InscricaoTerminalService inscricaoService,
        OrcamentosHub orcamentosHub,
        FilaOrcamentoCaixa filaOrcamentos,
        PedidosQuadro pedidosQuadro,
        ICurrentSession session,
        ICashMovementPrinter cashMovementPrinter,
        SpoolerTextPrinter spoolerTextPrinter,
        IAvisoCatalogo avisoCatalogo)
    {
        _authService = authService;
        _catalogService = catalogService;
        _cashRegisterService = cashRegisterService;
        _saleService = saleService;
        _ticketService = ticketService;
        _userService = userService;
        _nfceService = nfceService;
        _configuracaoService = configuracaoService;
        _bobina = spoolerTextPrinter;
        _pessoaService = pessoaService;
        _cashback = new CashbackRemoto(inscricaoService);
        _orcamentosHub = orcamentosHub;
        _filaOrcamentos = filaOrcamentos;
        _pedidosQuadro = pedidosQuadro;
        _session = session;
        _avisoCatalogo = avisoCatalogo;
        _avisoCatalogo.Aplicado += AoCatalogoAplicado;
        _avisoCatalogo.PessoasAplicadas += AoPessoasAplicadas;
        _avisoCatalogo.UsuariosAplicados += AoUsuariosAplicados;

        Pessoas = new PessoaPainelViewModel(
            pessoaService,
            () => _configuracaoService.ObterPessoasEmLinhasAsync().GetAwaiter().GetResult(),
            msg => StatusMessage = msg,
            (cliente, id, nome) => DefinirPessoa(cliente, id, nome),
            cliente => LimparPessoa(cliente));

        Catalog = new CatalogManagementViewModel(
            catalogService,
            inscricaoService,
            configuracaoService,
            nfceService,
            msg => StatusMessage = msg,
            async () => await LoadCatalogAsync());

        Estoque = new AjusteEstoqueViewModel(
            catalogService,
            session,
            spoolerTextPrinter,
            msg => StatusMessage = msg,
            async () => await LoadCatalogAsync());

        Users = new UserManagementViewModel(
            userService,
            msg => StatusMessage = msg);

        Fiscal = new FiscalConfigViewModel(
            nfceService,
            msg => StatusMessage = msg,
            () =>
            {
                Catalog.RecarregarSituacoes();
                Configuracoes?.RecarregarSituacoes();
            });

        Pedidos = new PedidosViewModel(
            pedidosQuadro,
            saleService,
            cashRegisterService,
            msg => StatusMessage = msg,
            AbrirPedidoNoPdvAsync,
            blocos => _userService.DefinirPedidosEmBlocosAsync(blocos),
            LimiteAlteracaoAsync,
            AlterarPedidoAsync,
            ReimprimirPedidoAsync);

        Configuracoes = new ConfiguracoesViewModel(
            configuracaoService,
            inscricaoService,
            msg => StatusMessage = msg,
            (blocos, categorias) => AplicarExibicaoVenda(blocos, categorias),
            (preco, desconto) => AplicarPrecoDesconto(preco, desconto),
            () => Catalog.AplicarPadraoFiscalSeNovoAsync(),
            DefinirModoDelivery,
            Pedidos.DefinirAtualizacaoAutomatica,
            AplicarLayoutBlocos,
            limite => Pedidos.DefinirLimite(limite),
            pedidosQuadro,
            _cashback,
            DefinirExibirCashback,
            AplicarCarrinhoEmGrade,
            nfceService);

        History = new SalesHistoryViewModel(
            saleService,
            nfceService,
            cashRegisterService,
            msg => StatusMessage = msg,
            async id => await ShowTicketAsync(id, isReprint: true),
            async id =>
            {
                await ShowTicketAsync(id, isReprint: true);
                await PrintCurrentTicketAsync();
            });

        NfceGestao = new NfceGestaoViewModel(
            nfceService,
            saleService,
            session,
            msg => StatusMessage = msg);

        CashSession = new CashSessionViewModel(
            cashRegisterService,
            cashMovementPrinter,
            session,
            msg => StatusMessage = msg);

        Dashboard = new DashboardViewModel(
            dashboardService,
            msg => StatusMessage = msg);

        LoginCommand = new RelayCommand(async _ => await LoginAsync(), _ => !IsAuthenticated);
        LogoutCommand = new RelayCommand(async _ => await LogoutAsync(), _ => IsAuthenticated);
        OpenCashCommand = new RelayCommand(async _ => await BeginOpenCashAsync(), _ => IsAuthenticated && !IsCashOpen);
        ConfirmOpenCashCommand = new RelayCommand(async _ => await OpenCashAsync(), _ => IsAuthenticated && !IsCashOpen);
        CancelOpenCashCommand = new RelayCommand(_ => ShowCashOpenPanel = false);
        CloseCashCommand = new RelayCommand(_ => BeginCloseCash(), _ => IsAuthenticated && IsCashOpen);
        ConfirmCloseCashCommand = new RelayCommand(async _ => await ConfirmCloseCashAsync(), _ => IsCashOpen);
        CancelCloseCashCommand = new RelayCommand(_ => ShowCashClosePanel = false);
        SelectCategoryCommand = new RelayCommand(async p =>
        {
            Guid? id = p is Guid guid ? guid : null;
            await SelectCategoryAsync(id);
        });
        AddProductCommand = new RelayCommand(p => AddProduct(p as ProductDto), _ => IsCashOpen);
        IncreaseItemCommand = new RelayCommand(p => ChangeQty(p as CartLineViewModel, 1), _ => IsCashOpen);
        DecreaseItemCommand = new RelayCommand(p => ChangeQty(p as CartLineViewModel, -1), _ => IsCashOpen);
        RemoveItemCommand = new RelayCommand(p => RemoveItem(p as CartLineViewModel), _ => IsCashOpen);
        BeginEditQuantityCommand = new RelayCommand(p => BeginEditQuantity(p as CartLineViewModel), _ => IsCashOpen);
        CommitQuantityCommand = new RelayCommand(p => CommitQuantity(p as CartLineViewModel));
        CancelQuantityEditCommand = new RelayCommand(p => CancelQuantityEdit(p as CartLineViewModel));
        BeginEditPriceCommand = new RelayCommand(p => BeginEditPrice(p as CartLineViewModel), _ => IsCashOpen);
        CommitPriceCommand = new RelayCommand(p => CommitPrice(p as CartLineViewModel));
        CancelPriceEditCommand = new RelayCommand(p => CancelPriceEdit(p as CartLineViewModel));
        BeginEditDiscountCommand = new RelayCommand(p => BeginEditDiscount(p as CartLineViewModel), _ => IsCashOpen);
        CommitDiscountCommand = new RelayCommand(p => CommitDiscount(p as CartLineViewModel));
        CancelDiscountEditCommand = new RelayCommand(p => CancelDiscountEdit(p as CartLineViewModel));
        DiscountMoneyModeCommand = new RelayCommand(p => DefinirModoDesconto(p as CartLineViewModel, false), _ => IsCashOpen);
        DiscountPercentModeCommand = new RelayCommand(p => DefinirModoDesconto(p as CartLineViewModel, true), _ => IsCashOpen);
        ClearCartCommand = new RelayCommand(async _ => await ClearCartAsync(), _ => PodeLimparVenda());
        AbrirOrcamentosCommand = new RelayCommand(async _ => await AbrirOrcamentosAsync(), _ => IsCashOpen);
        FecharOrcamentosCommand = new RelayCommand(_ => OrcamentosVisiveis = false);
        ImportarOrcamentoCommand = new RelayCommand(async p => await ImportarOrcamentoAsync(p as OrcamentoLinha), _ => IsCashOpen);
        SearchCommand = new RelayCommand(async _ => await ReloadProductsNowAsync());
        SearchOrBarcodeCommand = new RelayCommand(async _ => await SearchOrBarcodeAsync());
        MoveSuggestionCommand = new RelayCommand(MoveSuggestion);
        DismissSuggestionsCommand = new RelayCommand(_ => DismissSuggestions());
        AcceptSuggestionCommand = new RelayCommand(async p => await AcceptSuggestionAsync(p as ProductDto), _ => IsCashOpen);
        StartPaymentCommand = new RelayCommand(_ => StartPayment(), _ => IsCashOpen && Cart.Count > 0);
        CancelPaymentCommand = new RelayCommand(async _ => await CancelarPagamentoAsync());
        AuthorizeDiscountCommand = new RelayCommand(_ => AuthorizeDiscount());
        OpenPaymentMethodCommand = new RelayCommand(_ => OpenPaymentMethodPanel(), _ => CanOpenPaymentMethod());
        SelectPaymentMethodCommand = new RelayCommand(p => SelectPaymentMethod(p));
        AcceptPaymentAmountCommand = new RelayCommand(_ => AcceptPaymentAmount());
        ClosePaymentMethodCommand = new RelayCommand(_ => ClosePaymentMethodPanel());
        BackToPaymentMethodsCommand = new RelayCommand(_ => BackToPaymentMethods());
        RemovePaymentLineCommand = new RelayCommand(p => RemovePaymentLine(p as PaymentLineViewModel));
        UsarCashbackCommand = new RelayCommand(async _ => await UsarCashbackAsync(), _ => PodeUsarCashback());
        RemoverCashbackCommand = new RelayCommand(async _ => await LiberarCashbackAsync(cancelarRemoto: true), _ => _cashbackReservaId is not null);
        SavePaymentCommand = new RelayCommand(async _ => await CompleteSaleAsync(PaymentLines.Select(ToDraft).ToList()), _ => CanSavePayment());
        GravarAlteracoesCommand = new RelayCommand(_ => AbrirPainelAlteracao(), _ => _alterandoPedido is not null && Cart.Count > 0);
        CancelarAlteracaoCommand = new RelayCommand(async _ => await CancelarAlteracaoAsync(), _ => _alterandoPedido is not null);
        SaveAsOrderCommand = new RelayCommand(_ => AbrirPainelPedido(), _ => CanSaveAsOrder());
        CancelarPedidoPainelCommand = new RelayCommand(_ => PedidoPainelVisivel = false);
        SelecionarFormaEntregaCommand = new RelayCommand(p => SelecionarFormaEntrega(p as FormaEntregaOpcao));
        ConfirmarPedidoCommand = new RelayCommand(
            async _ => await ConfirmarPedidoAsync(),
            _ => CanSaveAsOrder() || (_alterandoPedido is not null && Cart.Count > 0));
        GoToOrdersCommand = new RelayCommand(async _ => await NavigateToOrdersAsync(), _ => IsAuthenticated && _modoDelivery);
        AbrirClienteCommand = new RelayCommand(_ => Pessoas.AbrirCliente());
        AbrirVendedorCommand = new RelayCommand(_ => Pessoas.AbrirVendedor());
        AppendPinCommand = new RelayCommand(p => AppendPin(p?.ToString()));
        ClearPinCommand = new RelayCommand(_ => Pin = string.Empty);
        BackspacePinCommand = new RelayCommand(_ =>
        {
            if (Pin.Length > 0)
                Pin = Pin[..^1];
        });
        GoToDashboardCommand = new RelayCommand(async _ => await NavigateToDashboardAsync(), _ => IsAuthenticated && CanViewDashboard);
        GoToSaleCommand = new RelayCommand(async _ => await NavigateToSaleAsync(), _ => IsAuthenticated);
        GoToCatalogCommand = new RelayCommand(async _ => await NavigateToCatalogAsync(), _ => IsAuthenticated && CanManageCatalog);
        GoToStockCommand = new RelayCommand(async _ => await NavigateToStockAsync(), _ => IsAuthenticated && CanManageCatalog);
        GoToFiscalCommand = new RelayCommand(async _ => await NavigateToFiscalAsync(), _ => IsAuthenticated && CanManageCatalog);
        GoToSettingsCommand = new RelayCommand(async _ => await NavigateToSettingsAsync(), _ => IsAuthenticated && CanManageCatalog);
        ToggleCupomFiscalCommand = new RelayCommand(_ => EmitirCupomFiscal = !EmitirCupomFiscal);
        GoToUsersCommand = new RelayCommand(async _ => await NavigateToUsersAsync(), _ => IsAuthenticated && CanManageUsers);
        GoToHistoryCommand = new RelayCommand(async _ => await NavigateToHistoryAsync(), _ => IsAuthenticated);
        GoToNfceCommand = new RelayCommand(async _ => await NavigateToNfceAsync(), _ => IsAuthenticated);
        GoToCashSessionCommand = new RelayCommand(async _ => await NavigateToCashSessionAsync(), _ => IsAuthenticated);
        OpenSupplyCommand = new RelayCommand(async _ => await OpenMovementPanelAsync(CashMovementType.Supply), _ => IsCashOpen);
        OpenWithdrawalCommand = new RelayCommand(async _ => await OpenMovementPanelAsync(CashMovementType.Withdrawal), _ => IsCashOpen);
        CancelCashMovementCommand = new RelayCommand(_ => ShowCashMovementPanel = false);
        ConfirmCashMovementCommand = new RelayCommand(async _ => await ConfirmCashMovementAsync(), _ => IsCashOpen);
        CloseTicketCommand = new RelayCommand(_ => CloseTicketPanel());
        PrintTicketCommand = new RelayCommand(async _ => await PrintCurrentTicketAsync(), _ => _currentTicketSaleId.HasValue);
        OpenReprintCommand = new RelayCommand(async _ => await OpenReprintPanelAsync(), _ => IsAuthenticated);
        ToggleCashMenuCommand = new RelayCommand(_ => ShowCashMenu = !ShowCashMenu, _ => IsAuthenticated);
        ToggleNavCommand = new RelayCommand(_ => IsNavCollapsed = !IsNavCollapsed);
        CloseReprintCommand = new RelayCommand(_ => ShowReprintPanel = false);
        ViewTicketCommand = new RelayCommand(async p => await ViewTicketAsync(p as TicketDto), _ => IsAuthenticated);
        ReprintSelectedCommand = new RelayCommand(async p => await ReprintTicketAsync(p as TicketDto), _ => IsAuthenticated);

        PaymentLines.CollectionChanged += (_, _) =>
        {
            RaisePropertyChanged(nameof(PaymentLinesEmptyVisibility));
            RaisePaymentFacts();
        };

        var timer = new System.Windows.Threading.DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(1)
        };
        timer.Tick += (_, _) => ClockText = DateTime.Now.ToString("HH:mm:ss");
        timer.Start();
    }

    public CatalogManagementViewModel Catalog { get; }
    public AjusteEstoqueViewModel Estoque { get; }
    public PessoaPainelViewModel Pessoas { get; }
    public string ClienteBotao => string.IsNullOrWhiteSpace(_clienteNome) ? "Cliente" : _clienteNome!;
    public string VendedorBotao => string.IsNullOrWhiteSpace(_vendedorNome) ? "Vendedor" : _vendedorNome!;
    public FiscalConfigViewModel Fiscal { get; }
    public ConfiguracoesViewModel Configuracoes { get; }
    public UserManagementViewModel Users { get; }
    public SalesHistoryViewModel History { get; }
    public NfceGestaoViewModel NfceGestao { get; }
    public CashSessionViewModel CashSession { get; }
    public DashboardViewModel Dashboard { get; }
    public PedidosViewModel Pedidos { get; }

    public ObservableCollection<CategoryChipViewModel> Categories { get; } = [];
    public ObservableCollection<ProductDto> Products { get; } = [];
    public ObservableCollection<CartLineViewModel> Cart { get; } = [];
    public ObservableCollection<OrcamentoLinha> OrcamentosAbertos { get; } = [];

    public bool OrcamentosVisiveis
    {
        get => _orcamentosVisiveis;
        private set => SetProperty(ref _orcamentosVisiveis, value);
    }

    public DateTime OrcamentoDe
    {
        get => _orcamentoDe;
        set => DefinirPeriodoOrcamento(ref _orcamentoDe, value, nameof(OrcamentoDe), ate: false);
    }

    public DateTime OrcamentoAte
    {
        get => _orcamentoAte;
        set => DefinirPeriodoOrcamento(ref _orcamentoAte, value, nameof(OrcamentoAte), ate: true);
    }

    public RelayCommand AbrirOrcamentosCommand { get; }
    public RelayCommand FecharOrcamentosCommand { get; }
    public RelayCommand ImportarOrcamentoCommand { get; }
    public ObservableCollection<CashMovementDto> CashMovements { get; } = [];
    public ObservableCollection<TicketDto> TodayTickets { get; } = [];
    public ObservableCollection<PaymentLineViewModel> PaymentLines { get; } = [];
    public ObservableCollection<PaymentMethodButtonViewModel> PaymentMethods { get; } = [];

    public RelayCommand LoginCommand { get; }
    public RelayCommand LogoutCommand { get; }
    public RelayCommand OpenCashCommand { get; }
    public RelayCommand ConfirmOpenCashCommand { get; }
    public RelayCommand CancelOpenCashCommand { get; }
    public RelayCommand CloseCashCommand { get; }
    public RelayCommand ConfirmCloseCashCommand { get; }
    public RelayCommand CancelCloseCashCommand { get; }
    public RelayCommand SelectCategoryCommand { get; }
    public RelayCommand AddProductCommand { get; }
    public RelayCommand IncreaseItemCommand { get; }
    public RelayCommand DecreaseItemCommand { get; }
    public RelayCommand RemoveItemCommand { get; }
    public RelayCommand BeginEditQuantityCommand { get; }
    public RelayCommand CommitQuantityCommand { get; }
    public RelayCommand CancelQuantityEditCommand { get; }
    public RelayCommand BeginEditPriceCommand { get; }
    public RelayCommand CommitPriceCommand { get; }
    public RelayCommand CancelPriceEditCommand { get; }
    public RelayCommand BeginEditDiscountCommand { get; }
    public RelayCommand CommitDiscountCommand { get; }
    public RelayCommand CancelDiscountEditCommand { get; }
    public RelayCommand DiscountMoneyModeCommand { get; }
    public RelayCommand DiscountPercentModeCommand { get; }
    public RelayCommand ClearCartCommand { get; }
    public RelayCommand SearchCommand { get; }
    public RelayCommand SearchOrBarcodeCommand { get; }
    public RelayCommand MoveSuggestionCommand { get; }
    public RelayCommand DismissSuggestionsCommand { get; }
    public RelayCommand AcceptSuggestionCommand { get; }
    public RelayCommand StartPaymentCommand { get; }
    public RelayCommand CancelPaymentCommand { get; }
    public RelayCommand AuthorizeDiscountCommand { get; }
    public RelayCommand OpenPaymentMethodCommand { get; }
    public RelayCommand SelectPaymentMethodCommand { get; }
    public RelayCommand AcceptPaymentAmountCommand { get; }
    public RelayCommand ClosePaymentMethodCommand { get; }
    public RelayCommand BackToPaymentMethodsCommand { get; }
    public RelayCommand RemovePaymentLineCommand { get; }
    public RelayCommand UsarCashbackCommand { get; }
    public RelayCommand RemoverCashbackCommand { get; }
    public RelayCommand SavePaymentCommand { get; }
    public RelayCommand GravarAlteracoesCommand { get; }
    public RelayCommand CancelarAlteracaoCommand { get; }
    public RelayCommand SaveAsOrderCommand { get; }
    public RelayCommand CancelarPedidoPainelCommand { get; }
    public RelayCommand SelecionarFormaEntregaCommand { get; }
    public RelayCommand ConfirmarPedidoCommand { get; }
    public RelayCommand AbrirClienteCommand { get; }
    public RelayCommand AbrirVendedorCommand { get; }
    public RelayCommand AppendPinCommand { get; }
    public RelayCommand ClearPinCommand { get; }
    public RelayCommand BackspacePinCommand { get; }
    public RelayCommand GoToDashboardCommand { get; }
    public RelayCommand GoToSaleCommand { get; }
    public RelayCommand GoToCatalogCommand { get; }
    public RelayCommand GoToStockCommand { get; }
    public RelayCommand GoToFiscalCommand { get; }
    public RelayCommand GoToSettingsCommand { get; }
    public RelayCommand ToggleCupomFiscalCommand { get; }
    public RelayCommand GoToUsersCommand { get; }
    public RelayCommand GoToHistoryCommand { get; }
    public RelayCommand GoToOrdersCommand { get; }
    public RelayCommand GoToNfceCommand { get; }
    public RelayCommand GoToCashSessionCommand { get; }
    public RelayCommand OpenSupplyCommand { get; }
    public RelayCommand OpenWithdrawalCommand { get; }
    public RelayCommand CancelCashMovementCommand { get; }
    public RelayCommand ConfirmCashMovementCommand { get; }
    public RelayCommand CloseTicketCommand { get; }
    public RelayCommand PrintTicketCommand { get; }
    public RelayCommand OpenReprintCommand { get; }
    public RelayCommand ToggleCashMenuCommand { get; }
    public RelayCommand ToggleNavCommand { get; }
    public RelayCommand CloseReprintCommand { get; }
    public RelayCommand ViewTicketCommand { get; }
    public RelayCommand ReprintSelectedCommand { get; }

    public bool IsAuthenticated
    {
        get => _isAuthenticated;
        set
        {
            SetProperty(ref _isAuthenticated, value);
            RaisePropertyChanged(nameof(LoginVisibility));
            RaisePropertyChanged(nameof(WorkspaceVisibility));
            LoginCommand.RaiseCanExecuteChanged();
            LogoutCommand.RaiseCanExecuteChanged();
            OpenCashCommand.RaiseCanExecuteChanged();
            ConfirmOpenCashCommand.RaiseCanExecuteChanged();
            CloseCashCommand.RaiseCanExecuteChanged();
            GoToDashboardCommand.RaiseCanExecuteChanged();
            GoToSaleCommand.RaiseCanExecuteChanged();
            GoToCatalogCommand.RaiseCanExecuteChanged();
            GoToStockCommand.RaiseCanExecuteChanged();
            GoToFiscalCommand.RaiseCanExecuteChanged();
            GoToSettingsCommand.RaiseCanExecuteChanged();
            GoToUsersCommand.RaiseCanExecuteChanged();
            GoToHistoryCommand.RaiseCanExecuteChanged();
            GoToNfceCommand.RaiseCanExecuteChanged();
            GoToCashSessionCommand.RaiseCanExecuteChanged();
            OpenReprintCommand.RaiseCanExecuteChanged();
            ToggleCashMenuCommand.RaiseCanExecuteChanged();
            RaisePropertyChanged(nameof(CatalogButtonVisibility));
            RaisePropertyChanged(nameof(UsersButtonVisibility));
        }
    }

    public bool IsCashOpen
    {
        get => _isCashOpen;
        set
        {
            SetProperty(ref _isCashOpen, value);
            RaisePropertyChanged(nameof(CashStatusText));
            OpenCashCommand.RaiseCanExecuteChanged();
            ConfirmOpenCashCommand.RaiseCanExecuteChanged();
            CloseCashCommand.RaiseCanExecuteChanged();
            ConfirmCloseCashCommand.RaiseCanExecuteChanged();
            OpenSupplyCommand.RaiseCanExecuteChanged();
            OpenWithdrawalCommand.RaiseCanExecuteChanged();
            ConfirmCashMovementCommand.RaiseCanExecuteChanged();
            AddProductCommand.RaiseCanExecuteChanged();
            AbrirOrcamentosCommand.RaiseCanExecuteChanged();
            ImportarOrcamentoCommand.RaiseCanExecuteChanged();
            AcceptSuggestionCommand.RaiseCanExecuteChanged();
            BeginEditQuantityCommand.RaiseCanExecuteChanged();
            BeginEditPriceCommand.RaiseCanExecuteChanged();
            BeginEditDiscountCommand.RaiseCanExecuteChanged();
            DiscountMoneyModeCommand.RaiseCanExecuteChanged();
            DiscountPercentModeCommand.RaiseCanExecuteChanged();
            StartPaymentCommand.RaiseCanExecuteChanged();
            RaisePropertyChanged(nameof(CashMovementButtonsVisibility));
        }
    }

    public string LoginVisibility => IsAuthenticated ? "Collapsed" : "Visible";
    public string WorkspaceVisibility => IsAuthenticated ? "Visible" : "Collapsed";
    public string CashStatusText => IsCashOpen ? "CAIXA ABERTO" : "CAIXA FECHADO";
    public string DashboardScreenVisibility => CurrentScreen == "Dashboard" ? "Visible" : "Collapsed";
    public string SaleScreenVisibility => CurrentScreen == "Sale" ? "Visible" : "Collapsed";
    public string ProductBlocksVisibility => _exibirBlocosProdutos ? "Visible" : "Collapsed";
    public bool FotoEsquerda => _posicaoFoto == PosicaoFotoBloco.Esquerda;
    public bool FotoAcima => _posicaoFoto == PosicaoFotoBloco.Acima;
    public bool FotoDireita => _posicaoFoto == PosicaoFotoBloco.Direita;
    public int BlocosPorLinha => _blocosPorLinha;
    public bool BlocoAlto => _blocosPorLinha == 1 && _posicaoFoto is PosicaoFotoBloco.Esquerda or PosicaoFotoBloco.Direita;
    public string CategoryCarouselVisibility => _exibirCategorias ? "Visible" : "Collapsed";
    public string CatalogScreenVisibility => CurrentScreen == "Catalog" ? "Visible" : "Collapsed";
    public string StockScreenVisibility => CurrentScreen == "Stock" ? "Visible" : "Collapsed";
    public string FiscalScreenVisibility => CurrentScreen == "Fiscal" ? "Visible" : "Collapsed";
    public string SettingsScreenVisibility => CurrentScreen == "Settings" ? "Visible" : "Collapsed";
    public string UsersScreenVisibility => CurrentScreen == "Users" ? "Visible" : "Collapsed";
    public string HistoryScreenVisibility => CurrentScreen == "History" ? "Visible" : "Collapsed";
    public string OrdersScreenVisibility => CurrentScreen == "Orders" ? "Visible" : "Collapsed";
    public string NfceScreenVisibility => CurrentScreen == "Nfce" ? "Visible" : "Collapsed";
    public string CashSessionScreenVisibility => CurrentScreen == "CashSession" ? "Visible" : "Collapsed";
    public bool IsDashboardScreen => CurrentScreen == "Dashboard";
    public bool IsSaleScreen => CurrentScreen == "Sale";
    public bool IsHistoryScreen => CurrentScreen == "History";
    public bool IsOrdersScreen => CurrentScreen == "Orders";
    public bool ModoDelivery => _modoDelivery;
    public bool GravarComoPedidoVisivel => _modoDelivery && _pedidoEfetivando is null && _alterandoPedido is null;
    public bool GravarAlteracaoVisivel => _alterandoPedido is not null;
    public string FaixaAlteracao => _alterandoPedido is null ? string.Empty : $"Alterando o pedido {_alterandoPedido.Numero}";
    public bool IsNfceScreen => CurrentScreen == "Nfce";
    public bool IsCashSessionScreen => CurrentScreen == "CashSession";
    public bool IsCatalogScreen => CurrentScreen == "Catalog";
    public bool IsStockScreen => CurrentScreen == "Stock";
    public bool IsFiscalScreen => CurrentScreen == "Fiscal";
    public bool IsSettingsScreen => CurrentScreen == "Settings";
    public bool IsUsersScreen => CurrentScreen == "Users";

    public string CurrentScreen
    {
        get => _currentScreen;
        set
        {
        ShowCashMenu = false;
        if (!string.Equals(value, "CashSession", StringComparison.Ordinal))
            CashSession.ClosePreview();
        if (!string.Equals(value, "Nfce", StringComparison.Ordinal))
            NfceGestao.ClosePreview();
        if (!string.Equals(value, "Orders", StringComparison.Ordinal))
            Pedidos.Desligar();
        SetProperty(ref _currentScreen, value);
            RaisePropertyChanged(nameof(DashboardScreenVisibility));
            RaisePropertyChanged(nameof(SaleScreenVisibility));
            RaisePropertyChanged(nameof(CatalogScreenVisibility));
            RaisePropertyChanged(nameof(StockScreenVisibility));
            RaisePropertyChanged(nameof(FiscalScreenVisibility));
            RaisePropertyChanged(nameof(SettingsScreenVisibility));
            RaisePropertyChanged(nameof(UsersScreenVisibility));
            RaisePropertyChanged(nameof(HistoryScreenVisibility));
            RaisePropertyChanged(nameof(OrdersScreenVisibility));
            RaisePropertyChanged(nameof(NfceScreenVisibility));
            RaisePropertyChanged(nameof(CashSessionScreenVisibility));
            RaisePropertyChanged(nameof(IsDashboardScreen));
            RaisePropertyChanged(nameof(IsSaleScreen));
            RaisePropertyChanged(nameof(IsHistoryScreen));
            RaisePropertyChanged(nameof(IsOrdersScreen));
            RaisePropertyChanged(nameof(IsNfceScreen));
            RaisePropertyChanged(nameof(IsCashSessionScreen));
            RaisePropertyChanged(nameof(IsCatalogScreen));
            RaisePropertyChanged(nameof(IsStockScreen));
            RaisePropertyChanged(nameof(IsFiscalScreen));
            RaisePropertyChanged(nameof(IsSettingsScreen));
            RaisePropertyChanged(nameof(IsUsersScreen));
        }
    }

    public bool CarrinhoEmGrade
    {
        get => _carrinhoEmGrade;
        private set => SetProperty(ref _carrinhoEmGrade, value);
    }

    public bool CanManageCatalog
    {
        get => _canManageCatalog;
        set
        {
            SetProperty(ref _canManageCatalog, value);
            GoToCatalogCommand.RaiseCanExecuteChanged();
            GoToStockCommand.RaiseCanExecuteChanged();
            GoToFiscalCommand.RaiseCanExecuteChanged();
            GoToSettingsCommand.RaiseCanExecuteChanged();
            RaisePropertyChanged(nameof(CatalogButtonVisibility));
            RaisePropertyChanged(nameof(AdminSectionVisibility));
        }
    }

    public bool CanManageUsers
    {
        get => _canManageUsers;
        set
        {
            SetProperty(ref _canManageUsers, value);
            GoToUsersCommand.RaiseCanExecuteChanged();
            RaisePropertyChanged(nameof(UsersButtonVisibility));
            RaisePropertyChanged(nameof(AdminSectionVisibility));
        }
    }

    public bool CanViewDashboard
    {
        get => _canViewDashboard;
        set
        {
            SetProperty(ref _canViewDashboard, value);
            GoToDashboardCommand.RaiseCanExecuteChanged();
            RaisePropertyChanged(nameof(DashboardButtonVisibility));
        }
    }

    public bool EmitirCupomFiscal
    {
        get => _emitirCupomFiscal;
        set
        {
            SetProperty(ref _emitirCupomFiscal, value);
            RaisePropertyChanged(nameof(CupomFiscalLabel));
            RaisePropertyChanged(nameof(CpfConsumidorVisibility));
        }
    }

    public string CpfConsumidor
    {
        get => _cpfConsumidor;
        set => SetProperty(ref _cpfConsumidor, value);
    }

    public string CupomFiscalLabel => EmitirCupomFiscal ? "Cupom fiscal: LIGADO" : "Cupom fiscal: DESLIGADO";
    public string CupomFiscalSeletorVisibility => _exibirSeletorCupomFiscal ? "Visible" : "Collapsed";
    public string CpfConsumidorVisibility => EmitirCupomFiscal ? "Visible" : "Collapsed";
    public string NfceEnvioVisivel => _nfceEnvioEmAndamento ? "Visible" : "Collapsed";

    public string NfceEnvioMensagem
    {
        get => _nfceEnvioMensagem;
        private set => SetProperty(ref _nfceEnvioMensagem, value);
    }
    public BitmapImage? TicketQrImage
    {
        get => _ticketQrImage;
        private set
        {
            SetProperty(ref _ticketQrImage, value);
            RaisePropertyChanged(nameof(TicketQrVisibility));
        }
    }

    public string TicketQrVisibility => TicketQrImage is null ? "Collapsed" : "Visible";

    public string DashboardButtonVisibility => CanViewDashboard ? "Visible" : "Collapsed";
    public string CatalogButtonVisibility => CanManageCatalog ? "Visible" : "Collapsed";
    public string UsersButtonVisibility => CanManageUsers ? "Visible" : "Collapsed";
    public string AdminSectionVisibility => CanManageCatalog || CanManageUsers ? "Visible" : "Collapsed";

    public bool IsNavCollapsed
    {
        get => _isNavCollapsed;
        set
        {
            SetProperty(ref _isNavCollapsed, value);
            RaisePropertyChanged(nameof(NavLabelVisibility));
            RaisePropertyChanged(nameof(NavRailWidth));
            RaisePropertyChanged(nameof(NavToggleGlyph));
            RaisePropertyChanged(nameof(NavToggleHorizontalAlignment));
            RaisePropertyChanged(nameof(NavToggleToolTip));
        }
    }

    public string NavLabelVisibility => IsNavCollapsed ? "Collapsed" : "Visible";
    public double NavRailWidth => IsNavCollapsed ? 84 : 240;
    public string NavToggleGlyph => IsNavCollapsed ? "\uE76C" : "\uE76B";
    public string NavToggleHorizontalAlignment => IsNavCollapsed ? "Center" : "Right";
    public string NavToggleToolTip => IsNavCollapsed ? "Expandir menu" : "Recolher menu";

    public bool ShowCashMenu
    {
        get => _showCashMenu;
        set => SetProperty(ref _showCashMenu, value);
    }
    public string CashMovementButtonsVisibility => IsCashOpen ? "Visible" : "Collapsed";
    public string DiscountAuthVisibility =>
        DiscountAmount > 0 && !_saleService.CurrentUserCanApplyDiscount ? "Visible" : "Collapsed";

    public bool ShowCashMovementPanel
    {
        get => _showCashMovementPanel;
        set => SetProperty(ref _showCashMovementPanel, value);
    }

    public string CashMovementTitle
    {
        get => _cashMovementTitle;
        set => SetProperty(ref _cashMovementTitle, value);
    }

    public decimal CashMovementAmount
    {
        get => _cashMovementAmount;
        set => SetProperty(ref _cashMovementAmount, value);
    }

    public string CashMovementReason
    {
        get => _cashMovementReason;
        set => SetProperty(ref _cashMovementReason, value);
    }

    public string CashSummaryText
    {
        get => _cashSummaryText;
        set => SetProperty(ref _cashSummaryText, value);
    }

    public bool ShowTicketPanel
    {
        get => _showTicketPanel;
        set => SetProperty(ref _showTicketPanel, value);
    }

    public bool ShowReprintPanel
    {
        get => _showReprintPanel;
        set => SetProperty(ref _showReprintPanel, value);
    }

    public string TicketPreviewText
    {
        get => _ticketPreviewText;
        set => SetProperty(ref _ticketPreviewText, value);
    }

    public string TicketPanelTitle
    {
        get => _ticketPanelTitle;
        set => SetProperty(ref _ticketPanelTitle, value);
    }

    public string Username
    {
        get => _username;
        set => SetProperty(ref _username, value);
    }

    public string Pin
    {
        get => _pin;
        set => SetProperty(ref _pin, value);
    }

    public string StatusMessage
    {
        get => _statusMessage;
        set => SetProperty(ref _statusMessage, value);
    }

    public string OperatorName
    {
        get => _operatorName;
        set => SetProperty(ref _operatorName, value);
    }

    public string TerminalLabel
    {
        get => _terminalLabel;
        set => SetProperty(ref _terminalLabel, value);
    }

    public string ConnectionStatus
    {
        get => _connectionStatus;
        set => SetProperty(ref _connectionStatus, value);
    }

    public string ClockText
    {
        get => _clockText;
        set => SetProperty(ref _clockText, value);
    }

    public string SearchText
    {
        get => _searchText;
        set
        {
            if (_searchText == value)
                return;

            _searchText = value;
            RaisePropertyChanged();
            _suggestionsDismissed = false;
            SuggestionIndex = -1;
            if (!_suppressSearchSchedule)
                ScheduleProductSearch();

            if (_suppressSearchSchedule || value.Trim().Length < 3)
                SyncSuggestionsOpen();
        }
    }

    /// <summary>
    /// Lista de sugestões visível. Abre a partir do terceiro caractere, sem destacar item.
    /// </summary>
    public bool SuggestionsOpen => _suggestionsOpen;

    /// <summary>
    /// Índice do item destacado na lista. -1 significa que Enter não lança sugestão.
    /// </summary>
    public int SuggestionIndex
    {
        get => _suggestionIndex;
        private set => SetProperty(ref _suggestionIndex, value);
    }

    public string SuggestionsListVisibility =>
        _suggestionsOpen && Products.Count > 0 ? "Visible" : "Collapsed";

    public string SuggestionsEmptyVisibility =>
        _suggestionsOpen && Products.Count == 0 ? "Visible" : "Collapsed";

    public decimal OpeningAmount
    {
        get => _openingAmount;
        set => SetProperty(ref _openingAmount, value);
    }

    public string CashDrawerBalanceLabel
    {
        get => _cashDrawerBalanceLabel;
        private set => SetProperty(ref _cashDrawerBalanceLabel, value);
    }

    public string PaymentPanelVisibility
    {
        get => _paymentPanelVisibility;
        set => SetProperty(ref _paymentPanelVisibility, value);
    }

    public string PaymentMethodPanelVisibility
    {
        get => _paymentMethodPanelVisibility;
        set
        {
            SetProperty(ref _paymentMethodPanelVisibility, value);
            RaisePropertyChanged(nameof(PaymentMethodListVisibility));
            RaisePropertyChanged(nameof(PaymentAmountEntryVisibility));
        }
    }

    public string PaymentMethodListVisibility =>
        _paymentMethodPanelVisibility == "Visible" && !_isEnteringPaymentAmount ? "Visible" : "Collapsed";

    public string PaymentAmountEntryVisibility =>
        _paymentMethodPanelVisibility == "Visible" && _isEnteringPaymentAmount ? "Visible" : "Collapsed";

    public string PaymentLinesEmptyVisibility => PaymentLines.Count == 0 ? "Visible" : "Collapsed";

    public string SelectedPaymentMethodLabel => SelectedPaymentMethod?.Descricao ?? string.Empty;

    public string AsksReceivedAmountVisibility =>
        SelectedPaymentMethod?.CalculaTroco == true ? "Visible" : "Collapsed";

    public string PaymentChangeLabel =>
        (SelectedPaymentMethod?.CalculaTroco == true
            ? Math.Max(0, decimal.Round(PaymentReceivedAmount - PaymentEntryAmount, 2))
            : 0m).ToString("C");

    public decimal PaymentEntryAmount
    {
        get => _paymentEntryAmount;
        set
        {
            var rounded = decimal.Round(Math.Max(0, value), 2);
            if (_paymentEntryAmount == rounded)
                return;

            _paymentEntryAmount = rounded;
            RaisePropertyChanged();
            RaisePropertyChanged(nameof(PaymentChangeLabel));
            DeferMoneyTextRefresh(nameof(PaymentEntryAmountText));
        }
    }

    public string PaymentEntryAmountText
    {
        get => MascaraMonetaria.Formatar(_paymentEntryAmount);
        set => ApplyMoneyText(value, amount => PaymentEntryAmount = amount, nameof(PaymentEntryAmountText));
    }

    public decimal PaymentReceivedAmount
    {
        get => _paymentReceivedAmount;
        set
        {
            var rounded = decimal.Round(Math.Max(0, value), 2);
            if (_paymentReceivedAmount == rounded)
                return;

            _paymentReceivedAmount = rounded;
            RaisePropertyChanged();
            RaisePropertyChanged(nameof(PaymentChangeLabel));
            DeferMoneyTextRefresh(nameof(PaymentReceivedAmountText));
        }
    }

    public string PaymentReceivedAmountText
    {
        get => MascaraMonetaria.Formatar(_paymentReceivedAmount);
        set => ApplyMoneyText(value, amount => PaymentReceivedAmount = amount, nameof(PaymentReceivedAmountText));
    }

    public string PaymentEntryMessage
    {
        get => _paymentEntryMessage;
        private set
        {
            SetProperty(ref _paymentEntryMessage, value);
            RaisePropertyChanged(nameof(PaymentEntryMessageVisibility));
        }
    }

    public string PaymentEntryMessageVisibility =>
        string.IsNullOrEmpty(_paymentEntryMessage) ? "Collapsed" : "Visible";

    public decimal DiscountAmount
    {
        get => _discountAmount;
        set
        {
            var capped = Math.Max(0, Math.Min(value, CartTotal));
            var rounded = decimal.Round(capped, 2);
            var changed = _discountAmount != rounded;
            SetProperty(ref _discountAmount, rounded);
            if (changed)
            {
                InvalidateDiscountAuthorization();
                NotifyAllocationDrift();
            }
            RaisePaymentFacts();
            RaisePropertyChanged(nameof(DiscountAuthVisibility));
            DeferMoneyTextRefresh(nameof(DiscountAmountText));
        }
    }

    public string DiscountAmountText
    {
        get => MascaraMonetaria.Formatar(_discountAmount);
        set => ApplyMoneyText(value, amount => DiscountAmount = amount, nameof(DiscountAmountText));
    }

    public decimal SurchargeAmount
    {
        get => _surchargeAmount;
        set
        {
            var rounded = decimal.Round(Math.Max(0, value), 2);
            var changed = _surchargeAmount != rounded;
            SetProperty(ref _surchargeAmount, rounded);
            if (changed)
                NotifyAllocationDrift();
            RaisePaymentFacts();
            DeferMoneyTextRefresh(nameof(SurchargeAmountText));
        }
    }

    public string SurchargeAmountText
    {
        get => MascaraMonetaria.Formatar(_surchargeAmount);
        set => ApplyMoneyText(value, amount => SurchargeAmount = amount, nameof(SurchargeAmountText));
    }

    /// <summary>
    /// Interpreta um valor no formato brasileiro e, se preciso, no formato invariante.
    /// </summary>
    private static bool TryParseMoney(string? text, out decimal value)
        => MascaraMonetaria.TentarInterpretar(text, out value);

    /// <summary>
    /// Aplica o texto digitado ao valor e reagenda a formatação do campo.
    /// </summary>
    private void ApplyMoneyText(string? text, Action<decimal> assign, string textPropertyName)
    {
        if (TryParseMoney(text, out var parsed))
            assign(decimal.Round(parsed, 2));

        DeferMoneyTextRefresh(textPropertyName);
    }

    /// <summary>
    /// Reaplica a máscara do campo depois do ciclo de binding, para não brigar com a digitação.
    /// </summary>
    private void DeferMoneyTextRefresh(string propertyName)
    {
        var dispatcher = System.Windows.Application.Current?.Dispatcher;
        if (dispatcher is null || dispatcher.CheckAccess() == false)
        {
            RaisePropertyChanged(propertyName);
            return;
        }

        dispatcher.BeginInvoke(() => RaisePropertyChanged(propertyName));
    }

    public string DiscountAuthorizerUsername
    {
        get => _discountAuthorizerUsername;
        set
        {
            if (_discountAuthorizerUsername == value)
                return;

            SetProperty(ref _discountAuthorizerUsername, value);
            InvalidateDiscountAuthorization();
        }
    }

    public string DiscountAuthorizerPin
    {
        get => _discountAuthorizerPin;
        set
        {
            if (_discountAuthorizerPin == value)
                return;

            SetProperty(ref _discountAuthorizerPin, value);
            InvalidateDiscountAuthorization();
        }
    }

    public bool DiscountAuthorized
    {
        get => _discountAuthorized;
        private set
        {
            if (_discountAuthorized == value)
                return;

            _discountAuthorized = value;
            RaisePropertyChanged(nameof(DiscountAuthorized));
            RaisePaymentCommandStates();
        }
    }

    public string DiscountAuthMessage
    {
        get => _discountAuthMessage;
        private set => SetProperty(ref _discountAuthMessage, value);
    }

    public PaymentMethodButtonViewModel? SelectedPaymentMethod
    {
        get => _selectedPaymentMethod;
        private set
        {
            SetProperty(ref _selectedPaymentMethod, value);
            RaisePropertyChanged(nameof(SelectedPaymentMethodLabel));
            RaisePropertyChanged(nameof(AsksReceivedAmountVisibility));
            RaisePropertyChanged(nameof(PaymentChangeLabel));
        }
    }

    public decimal PayableTotal => Math.Max(0, decimal.Round(CartTotal - DiscountAmount + SurchargeAmount - CashbackAbatido, 2));
    private decimal CashbackAbatido => _cashbackTratamento == TratamentoFiscalCashback.Desconto ? _cashbackValor : 0;
    public string CashbackTexto => _cashbackTexto;
    public string CashbackPrevisao => _cashbackPrevisao;
    public string CashbackInformadoTexto
    {
        get => _cashbackInformadoTexto;
        set => SetProperty(ref _cashbackInformadoTexto, value);
    }
    public string CashbackPainelVisivel => _exibirCashback && _clienteId is not null ? "Visible" : "Collapsed";
    public decimal PaymentPaid => PaymentLines.Sum(p => p.Amount);
    public decimal PaymentRemaining => Math.Max(0, PayableTotal - PaymentPaid);
    public string PayableTotalLabel => PayableTotal.ToString("C");
    public string PaymentPaidLabel => PaymentPaid.ToString("C");
    public string PaymentRemainingLabel => PaymentRemaining.ToString("C");
    public string PaymentBalanceLabel
    {
        get
        {
            var balance = decimal.Round(PayableTotal - PaymentPaid, 2);
            return balance < -0.009m
                ? $"Excedente: {Math.Abs(balance):C}"
                : $"Restante: {balance:C}";
        }
    }
    public string CartTotalLabel => CartTotal.ToString("C");
    public string CartCountLabel => $"{Cart.Sum(i => i.Quantity):0.###} itens";
    public decimal CartTotal => Cart.Sum(i => i.Subtotal);

    public string LastTicketInfo
    {
        get => _lastTicketInfo;
        set => SetProperty(ref _lastTicketInfo, value);
    }

    public bool ShowCashOpenPanel
    {
        get => _showCashOpenPanel;
        set => SetProperty(ref _showCashOpenPanel, value);
    }

    public bool ShowCashClosePanel
    {
        get => _showCashClosePanel;
        set => SetProperty(ref _showCashClosePanel, value);
    }

    /// <summary>
    /// Autentica o operador, libera as telas conforme o papel e abre o painel ou a venda.
    /// </summary>
    private async Task LoginAsync()
    {
        try
        {
            var result = await _authService.LoginAsync(Username, Pin);
            IsAuthenticated = true;
            IsCashOpen = result.HasOpenCashRegister;
            CanManageCatalog = result.Role is UserRole.Manager or UserRole.Administrator;
            CanManageUsers = result.Role is UserRole.Administrator;
            CanViewDashboard = result.Role is UserRole.Manager or UserRole.Administrator;
            OperatorName = result.Name;
            TerminalLabel = $"{result.StoreName} · {result.TerminalCode}";
            Pin = string.Empty;
            CurrentScreen = CanViewDashboard ? "Dashboard" : "Sale";
            StatusMessage = IsCashOpen
                ? "Caixa já estava aberto. Pronto para vender."
                : "Login ok. Caixa fechado. A abertura é opcional; vendas exigem caixa aberto.";
            ShowCashOpenPanel = false;
            _modoDelivery = await _configuracaoService.ObterModoDeliveryAsync();
            RaisePropertyChanged(nameof(ModoDelivery));
            await AplicarExibicaoCashbackAsync();
            Pedidos.DefinirAtualizacaoAutomatica(await _configuracaoService.ObterAtualizarGradePedidosAsync());
            Pedidos.Acompanhar(_modoDelivery);
            NotificarPedidoEmEdicao();
            GoToOrdersCommand.RaiseCanExecuteChanged();
            Pedidos.AplicarPreferencia(_session.CurrentUser?.PedidosEmBlocos == true);
            await LoadCatalogAsync();
            await TransmitirContingenciasAsync();
            if (CanViewDashboard)
                await Dashboard.CarregarAsync();
        }
        catch (DomainException ex)
        {
            StatusMessage = ex.Message;
        }
        catch (Exception ex)
        {
            StatusMessage = $"Erro ao entrar: {ex.Message}";
        }
    }

    /// <summary>
    /// Encerra a sessão e limpa carrinho, painéis e permissões.
    /// </summary>
    private async Task LogoutAsync()
    {
        await _authService.LogoutAsync();
        await LiberarOrcamentosAsync();
        _formaSugeridaId = null;
        _pedidoEfetivando = null;
        _alterandoPedido = null;
        _concluirComoPedido = false;
        NotificarPedidoEmEdicao();
        IsAuthenticated = false;
        IsCashOpen = false;
        CanManageCatalog = false;
        CanManageUsers = false;
        CanViewDashboard = false;
        CurrentScreen = "Sale";
        Dashboard.Limpar();
        Pedidos.AplicarPreferencia(false);
        Cart.Clear();
        PaymentLines.Clear();
        DiscountAmount = 0;
        SurchargeAmount = 0;
        Categories.Clear();
        Products.Clear();
        OperatorName = string.Empty;
        TerminalLabel = string.Empty;
        StatusMessage = "Sessão encerrada.";
        ClosePaymentMethodPanel();
        PaymentPanelVisibility = "Collapsed";
        ShowCashOpenPanel = false;
        ShowCashClosePanel = false;
        ShowCashMovementPanel = false;
        ShowTicketPanel = false;
        ShowReprintPanel = false;
        ShowCashMenu = false;
        TodayTickets.Clear();
        CashMovements.Clear();
        RefreshCartTotals();
    }

    /// <summary>
    /// Abre o painel do terminal, se o papel for gerente ou administrador.
    /// </summary>
    private async Task NavigateToDashboardAsync()
    {
        if (!CanViewDashboard)
        {
            StatusMessage = "Painel disponível só para gerente e administrador.";
            return;
        }

        CurrentScreen = "Dashboard";
        ShowCashOpenPanel = false;
        ShowCashClosePanel = false;
        ShowCashMovementPanel = false;
        ShowTicketPanel = false;
        ShowReprintPanel = false;
        PaymentPanelVisibility = "Collapsed";
        if (await Dashboard.CarregarAsync())
            StatusMessage = "Painel do caixa.";
    }

    /// <summary>
    /// Volta para a tela de venda e recarrega o catálogo.
    /// </summary>
    private async Task NavigateToSaleAsync()
    {
        CurrentScreen = "Sale";
        await LoadCatalogAsync();
        StatusMessage = "Tela de venda.";
    }

    /// <summary>
    /// Abre o cadastro de produtos e categorias, se o papel permitir.
    /// </summary>
    private async Task NavigateToCatalogAsync()
    {
        if (!CanManageCatalog)
        {
            StatusMessage = "Sem permissão para gerenciar o catálogo.";
            return;
        }

        CurrentScreen = "Catalog";
        ShowCashOpenPanel = false;
        ShowCashClosePanel = false;
        ShowCashMovementPanel = false;
        PaymentPanelVisibility = "Collapsed";
        await Catalog.LoadAsync();
        StatusMessage = "Cadastro de produtos e categorias.";
    }

    private async Task NavigateToStockAsync()
    {
        if (!CanManageCatalog)
        {
            StatusMessage = "Sem permissão para gerenciar o catálogo.";
            return;
        }

        CurrentScreen = "Stock";
        ShowCashOpenPanel = false;
        ShowCashClosePanel = false;
        ShowCashMovementPanel = false;
        PaymentPanelVisibility = "Collapsed";
        await Estoque.CarregarAsync();
        StatusMessage = "Ajuste de estoque.";
    }

    private async Task NavigateToFiscalAsync()
    {
        if (!CanManageCatalog)
        {
            StatusMessage = "Sem permissão para a configuração fiscal.";
            return;
        }

        CurrentScreen = "Fiscal";
        ShowCashOpenPanel = false;
        ShowCashClosePanel = false;
        ShowCashMovementPanel = false;
        PaymentPanelVisibility = "Collapsed";
        await Fiscal.LoadAsync();
        StatusMessage = "Configuração fiscal.";
    }

    private async Task NavigateToSettingsAsync()
    {
        if (!CanManageCatalog)
        {
            StatusMessage = "Sem permissão para as configurações.";
            return;
        }

        CurrentScreen = "Settings";
        ShowCashOpenPanel = false;
        ShowCashClosePanel = false;
        ShowCashMovementPanel = false;
        PaymentPanelVisibility = "Collapsed";
        await Configuracoes.LoadAsync();
        StatusMessage = "Configurações.";
    }

    private async Task TransmitirContingenciasAsync()
    {
        try
        {
            var resultado = await _nfceService.TransmitirPendentesAsync();
            if (resultado.Autorizadas > 0 || resultado.Rejeitadas > 0 || resultado.Pendentes > 0)
                StatusMessage = resultado.Mensagem;
        }
        catch (DomainException)
        {
        }
        catch (Exception ex)
        {
            StatusMessage = $"Contingências não transmitidas: {ex.Message}";
        }
    }

    /// <summary>
    /// Abre o cadastro de usuários, se o papel for administrador.
    /// </summary>
    private async Task NavigateToUsersAsync()
    {
        if (!CanManageUsers)
        {
            StatusMessage = "Sem permissão para gerenciar usuários.";
            return;
        }

        CurrentScreen = "Users";
        ShowCashOpenPanel = false;
        ShowCashClosePanel = false;
        ShowCashMovementPanel = false;
        ShowTicketPanel = false;
        ShowReprintPanel = false;
        PaymentPanelVisibility = "Collapsed";
        await Users.LoadAsync();
        StatusMessage = "Cadastro de usuários.";
    }

    /// <summary>
    /// Abre o histórico e carrega as vendas do ciclo atual.
    /// </summary>
    private async Task NavigateToHistoryAsync()
    {
        CurrentScreen = "History";
        ShowCashOpenPanel = false;
        ShowCashClosePanel = false;
        ShowCashMovementPanel = false;
        ShowTicketPanel = false;
        ShowReprintPanel = false;
        PaymentPanelVisibility = "Collapsed";
        await History.InitializeAsync();
        StatusMessage = "Histórico de vendas.";
    }

    private Task NavigateToOrdersAsync(Guid? pedidoId = null)
    {
        CurrentScreen = "Orders";
        ShowCashOpenPanel = false;
        ShowCashClosePanel = false;
        ShowCashMovementPanel = false;
        ShowTicketPanel = false;
        ShowReprintPanel = false;
        PaymentPanelVisibility = "Collapsed";
        if (pedidoId is Guid id)
            Pedidos.Focar(id);
        Pedidos.Ligar();
        StatusMessage = "Pedidos do dia.";
        return Task.CompletedTask;
    }

    /// <summary>
    /// Abre a gestão de NFC-e no caixa em operação.
    /// </summary>
    private async Task NavigateToNfceAsync()
    {
        CurrentScreen = "Nfce";
        ShowCashOpenPanel = false;
        ShowCashClosePanel = false;
        ShowCashMovementPanel = false;
        ShowTicketPanel = false;
        ShowReprintPanel = false;
        PaymentPanelVisibility = "Collapsed";
        await NfceGestao.InitializeAsync();
        StatusMessage = NfceGestao.Message;
    }

    /// <summary>
    /// Abre os ciclos de caixa no mês corrente.
    /// </summary>
    private async Task NavigateToCashSessionAsync()
    {
        CurrentScreen = "CashSession";
        ShowCashOpenPanel = false;
        ShowCashClosePanel = false;
        ShowCashMovementPanel = false;
        ShowTicketPanel = false;
        ShowReprintPanel = false;
        PaymentPanelVisibility = "Collapsed";
        await CashSession.LoadAsync(resetToCurrentMonth: true);
        StatusMessage = CashSession.Message;
    }

    /// <summary>
    /// Atualiza os ciclos se essa tela estiver visível.
    /// </summary>
    private async Task RefreshCashSessionIfVisibleAsync()
    {
        if (CurrentScreen == "CashSession")
            await CashSession.LoadAsync();
    }

    /// <summary>
    /// Abre o painel de sangria ou suprimento do caixa aberto.
    /// </summary>
    private async Task OpenMovementPanelAsync(CashMovementType type)
    {
        ShowCashMenu = false;
        if (!IsCashOpen)
        {
            StatusMessage = "Abra o caixa antes de movimentar.";
            return;
        }

        _cashMovementType = type;
        CashMovementTitle = type == CashMovementType.Supply ? "Suprimento" : "Sangria";
        CashMovementAmount = 0;
        CashMovementReason = type == CashMovementType.Supply
            ? "Reforço de troco"
            : "Retirada de numerário";
        ShowCashClosePanel = false;
        ShowCashOpenPanel = false;
        PaymentPanelVisibility = "Collapsed";
        ShowCashMovementPanel = true;
        await RefreshCashMovementContextAsync();
    }

    /// <summary>
    /// Registra a movimentação e atualiza o resumo do caixa aberto.
    /// </summary>
    private async Task ConfirmCashMovementAsync()
    {
        try
        {
            await _cashRegisterService.AddMovementAsync(
                _cashMovementType,
                CashMovementAmount,
                CashMovementReason);

            var label = _cashMovementType == CashMovementType.Supply ? "Suprimento" : "Sangria";
            StatusMessage = $"{label} de {CashMovementAmount:C} registrada.";
            ShowCashMovementPanel = false;
            await RefreshCashMovementContextAsync();
            await RefreshCashSessionIfVisibleAsync();
        }
        catch (DomainException ex)
        {
            StatusMessage = ex.Message;
        }
        catch (Exception ex)
        {
            StatusMessage = $"Erro na movimentação: {ex.Message}";
        }
    }

    /// <summary>
    /// Recarrega as movimentações e o texto de saldo esperado do caixa aberto.
    /// </summary>
    private async Task RefreshCashMovementContextAsync()
    {
        CashMovements.Clear();
        foreach (var movement in await _cashRegisterService.GetOpenMovementsAsync())
            CashMovements.Add(movement);

        var summary = await _cashRegisterService.GetOpenSummaryAsync();
        if (summary is null)
        {
            CashSummaryText = string.Empty;
            return;
        }

        CashSummaryText =
            $"Abertura {summary.OpeningAmount:C} · Suprimentos {summary.Supplies:C} · " +
            $"Sangrias {summary.Withdrawals:C} · Esperado em dinheiro {summary.ExpectedCash:C}";
    }

    /// <summary>
    /// Abre o caixa com o saldo deixado no ciclo anterior. Só pede valor quando a gaveta está zerada.
    /// </summary>
    private async Task BeginOpenCashAsync()
    {
        if (_openingCash || IsCashOpen)
            return;

        ShowCashMenu = false;
        _openingCash = true;
        try
        {
            var carryOver = await _cashRegisterService.GetCarryOverAmountAsync();
            if (carryOver > 0)
            {
                await OpenWithAmountAsync(carryOver, inherited: true);
                return;
            }

            OpeningAmount = 0;
            ShowCashOpenPanel = true;
            StatusMessage = "A gaveta está zerada. Informe o fundo de troco para abrir o caixa.";
        }
        catch (DomainException ex)
        {
            StatusMessage = ex.Message;
        }
        finally
        {
            _openingCash = false;
        }
    }

    /// <summary>
    /// Abre o caixa com o fundo informado no prompt, usado apenas quando a gaveta está zerada.
    /// </summary>
    private async Task OpenCashAsync()
    {
        if (OpeningAmount < 0)
        {
            StatusMessage = "Valor de abertura não pode ser negativo.";
            return;
        }

        try
        {
            await OpenWithAmountAsync(OpeningAmount, inherited: false);
        }
        catch (DomainException ex)
        {
            StatusMessage = ex.Message;
        }
    }

    private async Task OpenWithAmountAsync(decimal amount, bool inherited)
    {
        await _cashRegisterService.OpenAsync(amount);
        IsCashOpen = true;
        ShowCashOpenPanel = false;
        StatusMessage = inherited
            ? $"Caixa aberto com {amount:C}, saldo deixado no ciclo anterior."
            : $"Caixa aberto com fundo de {amount:C}.";
        await RefreshCashSessionIfVisibleAsync();
    }

    /// <summary>
    /// Abre o painel de fechamento exibindo o saldo da gaveta, sem edição.
    /// </summary>
    private async void BeginCloseCash()
    {
        ShowCashMenu = false;
        try
        {
            var summary = await _cashRegisterService.GetOpenSummaryAsync();
            if (summary is null)
                return;

            CashDrawerBalanceLabel = summary.ExpectedCash.ToString("C");
            CashSummaryText =
                $"Abertura {summary.OpeningAmount:C} · Vendas com troco {summary.CashSales:C} · " +
                $"Suprimentos {summary.Supplies:C} · Sangrias {summary.Withdrawals:C}";
            ShowCashMovementPanel = false;
            ShowCashClosePanel = true;
            StatusMessage = $"Saldo em dinheiro (gaveta): {summary.ExpectedCash:C}";
        }
        catch (DomainException ex)
        {
            System.Diagnostics.Debug.WriteLine(ex.Message);
            StatusMessage = ex.Message;
        }
    }

    /// <summary>
    /// Fecha o caixa com o saldo atual da gaveta. Sangria e suprimento ajustam esse valor antes.
    /// </summary>
    private async Task ConfirmCloseCashAsync()
    {
        try
        {
            var result = await _cashRegisterService.CloseAsync();
            IsCashOpen = false;
            ShowCashClosePanel = false;
            Cart.Clear();
            RefreshCartTotals();
            StatusMessage = $"Caixa fechado. Saldo em dinheiro deixado na gaveta: {result.CountedAmount:C}.";
            await RefreshCashSessionIfVisibleAsync();
        }
        catch (DomainException ex)
        {
            StatusMessage = ex.Message;
        }
    }

    /// <summary>
    /// Carrega categorias ativas. Com o carrossel ligado e uma categoria padrão, ela já vem selecionada.
    /// </summary>
    private async Task LoadCatalogAsync()
    {
        await LoadSaleLayoutAsync();
        Categories.Clear();
        Categories.Add(new CategoryChipViewModel { Id = Guid.Empty, Name = "Todos" });
        var categories = await _catalogService.GetActiveCategoriesAsync();
        foreach (var category in categories)
            Categories.Add(new CategoryChipViewModel { Id = category.Id, Name = category.Name });

        var padrao = categories.FirstOrDefault(category => category.IsDefault);
        _selectedCategoryId = _exibirCategorias && padrao is not null ? padrao.Id : null;
        MarcarCategoriaSelecionada();
        await LoadProductsAsync();
        await LoadPaymentMethodsAsync();
    }

    private void AoCatalogoAplicado()
    {
        var dispatcher = System.Windows.Application.Current?.Dispatcher;
        if (dispatcher is null || dispatcher.CheckAccess())
        {
            _ = AtualizarCatalogoNaTelaAsync();
            return;
        }

        dispatcher.InvokeAsync(AtualizarCatalogoNaTelaAsync);
    }

    private void AoPessoasAplicadas()
    {
        var dispatcher = System.Windows.Application.Current?.Dispatcher;
        if (dispatcher is null || dispatcher.CheckAccess())
        {
            _ = AtualizarPessoasNaTelaAsync();
            return;
        }

        dispatcher.InvokeAsync(AtualizarPessoasNaTelaAsync);
    }

    private void AoUsuariosAplicados()
    {
        var dispatcher = System.Windows.Application.Current?.Dispatcher;
        if (dispatcher is null || dispatcher.CheckAccess())
        {
            _ = AtualizarUsuariosNaTelaAsync();
            return;
        }

        dispatcher.InvokeAsync(AtualizarUsuariosNaTelaAsync);
    }

    private async Task AtualizarUsuariosNaTelaAsync()
    {
        _userService.Recarregar();
        if (IsAuthenticated && CanManageUsers)
            await Users.LoadAsync();
    }

    private async Task AtualizarPessoasNaTelaAsync()
    {
        _pessoaService.Recarregar();
        await Pessoas.RecarregarAsync();
    }

    private void DefinirPessoa(bool cliente, Guid id, string nome)
    {
        if (cliente)
        {
            _clienteId = id;
            _clienteNome = nome;
            RaisePropertyChanged(nameof(ClienteBotao));
            RaisePropertyChanged(nameof(CashbackPainelVisivel));
            _ = ConsultarCashbackAsync();
        }
        else
        {
            _vendedorId = id;
            _vendedorNome = nome;
            RaisePropertyChanged(nameof(VendedorBotao));
        }

        ClearCartCommand.RaiseCanExecuteChanged();
    }

    private void LimparPessoa(bool cliente)
    {
        if (cliente)
        {
            _clienteId = null;
            _clienteNome = null;
            RaisePropertyChanged(nameof(ClienteBotao));
            RaisePropertyChanged(nameof(PedidoSemCliente));
            RaisePropertyChanged(nameof(CashbackPainelVisivel));
            _ = LiberarCashbackAsync(cancelarRemoto: true);
        }
        else
        {
            _vendedorId = null;
            _vendedorNome = null;
            RaisePropertyChanged(nameof(VendedorBotao));
        }

        ClearCartCommand.RaiseCanExecuteChanged();
    }

    private void LimparPessoasDaVenda()
    {
        LimparPessoa(true);
        LimparPessoa(false);
    }

    private bool PodeLimparVenda()
        => Cart.Count > 0 || _clienteId is not null || _vendedorId is not null;

    private async Task AtualizarCatalogoNaTelaAsync()
    {
        _catalogService.RecarregarAcompanhados();
        if (!IsAuthenticated)
            return;

        await AtualizarGradeVendaAsync();
        if (CanManageCatalog)
            await Catalog.AtualizarListasAsync();
    }

    private async Task AtualizarGradeVendaAsync()
    {
        var categorias = await _catalogService.GetActiveCategoriesAsync();
        var selecionada = _selectedCategoryId;
        Categories.Clear();
        Categories.Add(new CategoryChipViewModel { Id = Guid.Empty, Name = "Todos" });
        foreach (var category in categorias)
            Categories.Add(new CategoryChipViewModel { Id = category.Id, Name = category.Name });

        if (selecionada is Guid id && categorias.All(category => category.Id != id))
            _selectedCategoryId = null;

        MarcarCategoriaSelecionada();
        await LoadProductsAsync();
        await LoadPaymentMethodsAsync();
    }

    /// <summary>
    /// Lê se a venda mostra os blocos de produto e o carrossel de categorias.
    /// </summary>
    private async Task LoadSaleLayoutAsync()
    {
        var exibicao = await _configuracaoService.ObterExibicaoVendaAsync();
        AplicarExibicaoVenda(exibicao.BlocosProdutos, exibicao.Categorias, recarregarProdutos: false);
        var blocos = await _configuracaoService.ObterLayoutBlocosAsync();
        AplicarLayoutBlocos(blocos.Posicao, blocos.PorLinha);
        var precoDesconto = await _configuracaoService.ObterPrecoDescontoItemAsync();
        AplicarPrecoDesconto(precoDesconto.Preco, precoDesconto.Desconto);
        AplicarCarrinhoEmGrade(await _configuracaoService.ObterCarrinhoEmGradeAsync());
    }

    private void AplicarCarrinhoEmGrade(bool grade) => CarrinhoEmGrade = grade;

    /// <summary>
    /// Aplica a exibição da venda. Sem categorias, a busca deixa de filtrar pela categoria padrão.
    /// </summary>
    private void AplicarExibicaoVenda(bool blocosProdutos, bool categorias, bool recarregarProdutos = true)
    {
        var mudou = _exibirBlocosProdutos != blocosProdutos || _exibirCategorias != categorias;
        _exibirBlocosProdutos = blocosProdutos;
        _exibirCategorias = categorias;
        if (!categorias)
            _selectedCategoryId = null;

        if (mudou)
        {
            RaisePropertyChanged(nameof(ProductBlocksVisibility));
            RaisePropertyChanged(nameof(CategoryCarouselVisibility));
        }

        if (recarregarProdutos)
            _ = ReloadProductsNowAsync();
    }

    private void AplicarLayoutBlocos(PosicaoFotoBloco posicao, int porLinha)
    {
        var colunas = porLinha < 1 ? 1 : porLinha > 8 ? 8 : porLinha;
        if (!Enum.IsDefined(posicao))
            posicao = PosicaoFotoBloco.Acima;
        if (_posicaoFoto == posicao && _blocosPorLinha == colunas)
            return;

        _posicaoFoto = posicao;
        _blocosPorLinha = colunas;
        RaisePropertyChanged(nameof(FotoEsquerda));
        RaisePropertyChanged(nameof(FotoAcima));
        RaisePropertyChanged(nameof(FotoDireita));
        RaisePropertyChanged(nameof(BlocosPorLinha));
        RaisePropertyChanged(nameof(BlocoAlto));
    }

    /// <summary>
    /// Carrega as formas de pagamento habilitadas, na ordem da tabela.
    /// </summary>
    private async Task LoadPaymentMethodsAsync()
    {
        var formas = await _saleService.ListPaymentMethodsAsync(enabledOnly: true);
        PaymentMethods.Clear();
        foreach (var forma in formas)
        {
            if (forma.Id == FormaPagamento.IdCashback)
                continue;
            PaymentMethods.Add(PaymentMethodButtonViewModel.From(forma));
        }
    }

    /// <summary>
    /// Filtra os produtos pela categoria. Guid vazio volta para todos.
    /// </summary>
    private async Task SelectCategoryAsync(Guid? categoryId)
    {
        _selectedCategoryId = categoryId is null || categoryId == Guid.Empty ? null : categoryId;
        MarcarCategoriaSelecionada();
        SuggestionIndex = -1;
        await ReloadProductsNowAsync();
    }

    private void MarcarCategoriaSelecionada()
    {
        var selecionada = _selectedCategoryId ?? Guid.Empty;
        foreach (var category in Categories)
            category.IsSelected = category.Id == selecionada;
    }

    /// <summary>
    /// Lista os produtos vendáveis da categoria e do texto de busca atuais.
    /// </summary>
    private async Task LoadProductsAsync()
    {
        var categoria = _exibirCategorias ? _selectedCategoryId : null;
        var items = await _catalogService.GetSellableProductsAsync(categoria, SearchText);
        var selected = _suggestionIndex;
        Products.Clear();
        foreach (var item in items)
            Products.Add(item);

        if (selected >= Products.Count)
            SuggestionIndex = -1;
        else if (_suggestionIndex != selected)
            SuggestionIndex = selected;

        SyncSuggestionsOpen();
        if (_suggestionsOpen && _suggestionIndex >= 0)
            RaisePropertyChanged(nameof(SuggestionIndex));
    }

    /// <summary>
    /// Recarrega a grade e cancela uma busca ainda aguardando o intervalo da digitação.
    /// </summary>
    private Task ReloadProductsNowAsync()
    {
        _productSearchGeneration++;
        return LoadProductsAsync();
    }

    /// <summary>
    /// Espera um instante para não consultar o catálogo a cada tecla.
    /// </summary>
    private void ScheduleProductSearch()
    {
        var generation = ++_productSearchGeneration;
        _ = DelayedProductSearchAsync(generation);
    }

    private async Task DelayedProductSearchAsync(int generation)
    {
        await Task.Delay(200);
        if (generation != _productSearchGeneration)
            return;

        await LoadProductsAsync();
    }

    /// <summary>
    /// Abre a lista a partir do terceiro caractere, salvo quando o operador a dispensou.
    /// </summary>
    private void SyncSuggestionsOpen()
    {
        var open = !_suggestionsDismissed && SearchText.Trim().Length >= 3;
        if (_suggestionsOpen != open)
        {
            _suggestionsOpen = open;
            RaisePropertyChanged(nameof(SuggestionsOpen));
        }

        if (!open)
            SuggestionIndex = -1;

        RaisePropertyChanged(nameof(SuggestionsListVisibility));
        RaisePropertyChanged(nameof(SuggestionsEmptyVisibility));
    }

    /// <summary>
    /// Move o destaque. Para baixo entra no primeiro item; para cima, no primeiro, tira o destaque.
    /// </summary>
    private void MoveSuggestion(object? parameter)
    {
        var step = SuggestionStep(parameter);
        if (step == 0 || SearchText.Trim().Length < 3 || Products.Count == 0)
            return;

        _suggestionsDismissed = false;
        if (!_suggestionsOpen)
        {
            _suggestionsOpen = true;
            RaisePropertyChanged(nameof(SuggestionsOpen));
            RaisePropertyChanged(nameof(SuggestionsListVisibility));
            RaisePropertyChanged(nameof(SuggestionsEmptyVisibility));
        }

        var down = step > 0;
        if (!down && _suggestionIndex < 0)
            return;

        if (_suggestionIndex < 0)
        {
            SuggestionIndex = 0;
            return;
        }

        var next = _suggestionIndex + (down ? 1 : -1);
        if (next < 0)
            SuggestionIndex = -1;
        else if (next >= Products.Count)
            SuggestionIndex = Products.Count - 1;
        else
            SuggestionIndex = next;
    }

    private static int SuggestionStep(object? parameter)
    {
        return parameter switch
        {
            int value => value,
            string text when int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed) => parsed,
            _ => 0
        };
    }

    /// <summary>
    /// Fecha a lista e tira o destaque. O texto e o filtro da grade permanecem.
    /// </summary>
    private void DismissSuggestions()
    {
        if (!_suggestionsOpen)
            return;

        _suggestionsDismissed = true;
        SyncSuggestionsOpen();
    }

    /// <summary>
    /// Lança o produto da lista e limpa a busca para a próxima leitura.
    /// </summary>
    private async Task AcceptSuggestionAsync(ProductDto? product)
    {
        if (product is null || !IsCashOpen)
            return;

        AddProduct(product);
        await ClearSearchAsync();
    }

    private async Task ClearSearchAsync()
    {
        _suppressSearchSchedule = true;
        try
        {
            SearchText = string.Empty;
        }
        finally
        {
            _suppressSearchSchedule = false;
        }

        await ReloadProductsNowAsync();
    }

    /// <summary>
    /// Soma uma unidade ao item já no carrinho ou inclui uma linha nova. Exige caixa aberto.
    /// </summary>
    private void AddProduct(ProductDto? product)
    {
        if (product is null)
            return;

        if (!IsCashOpen)
        {
            _ = BeginOpenCashAsync();
            return;
        }

        var existing = Cart.FirstOrDefault(c =>
            c.ProductId == product.Id &&
            c.UnitPrice == product.SalePrice &&
            !c.DescontoPercentual &&
            c.DiscountAmount == 0);
        if (existing is not null)
        {
            existing.Quantity += 1;
        }
        else
        {
            var linha = new CartLineViewModel
            {
                ProductId = product.Id,
                ProductName = product.Name,
                ProductSku = product.Sku,
                UnitPrice = product.SalePrice,
                Quantity = 1
            };
            MarcarLinha(linha);
            Cart.Add(linha);
        }

        RefreshCartTotals();
        StatusMessage = $"{product.Name} adicionado.";
    }

    private async Task AbrirOrcamentosAsync()
    {
        _orcamentoDe = DateTime.Today;
        _orcamentoAte = DateTime.Today;
        RaisePropertyChanged(nameof(OrcamentoDe));
        RaisePropertyChanged(nameof(OrcamentoAte));
        if (await CarregarOrcamentosAsync())
            OrcamentosVisiveis = true;
    }

    private async Task<bool> CarregarOrcamentosAsync()
    {
        try
        {
            var endereco = await _configuracaoService.ObterEnderecoHubAsync();
            var lista = await _orcamentosHub.AbertosAsync(endereco, _orcamentoDe, _orcamentoAte);
            OrcamentosAbertos.Clear();
            foreach (var item in lista)
                OrcamentosAbertos.Add(new OrcamentoLinha(item));
            StatusMessage = lista.Count == 0
                ? "Nenhum orçamento no período."
                : $"{lista.Count} orçamento(s) no período.";
            return true;
        }
        catch (Exception ex)
        {
            StatusMessage = ex.Message;
            return false;
        }
    }

    private void DefinirPeriodoOrcamento(ref DateTime campo, DateTime valor, string nome, bool ate)
    {
        var data = valor.Date;
        if (campo.Date == data)
            return;
        var de = ate ? _orcamentoDe : data;
        var fim = ate ? data : _orcamentoAte;
        if (fim < de)
        {
            StatusMessage = "A data final não pode ser menor que a inicial.";
            RaisePropertyChanged(nome);
            return;
        }

        campo = data;
        RaisePropertyChanged(nome);
        if (OrcamentosVisiveis)
            _ = CarregarOrcamentosAsync();
    }

    private async Task ImportarOrcamentoAsync(OrcamentoLinha? linha)
    {
        if (linha is null)
            return;
        if (!IsCashOpen)
        {
            StatusMessage = "Abra o caixa antes de assumir o orçamento.";
            return;
        }

        try
        {
            var endereco = await _configuracaoService.ObterEnderecoHubAsync();
            await _orcamentosHub.AssumirAsync(endereco, linha.Origem.Id);
            _filaOrcamentos.AnotarAssumido(linha.Origem.Id);
            if (linha.Origem.FormaPagamentoId is Guid forma && forma != Guid.Empty)
                _formaSugeridaId = forma;
            foreach (var item in linha.Origem.Itens)
            {
                var existente = Cart.FirstOrDefault(c =>
                    c.ProductId == item.ProductId &&
                    c.UnitPrice == item.UnitPrice &&
                    !c.DescontoPercentual &&
                    c.DiscountAmount == item.DiscountAmount);
                if (existente is not null)
                {
                    existente.Quantity += item.Quantity;
                    existente.DefinirValor(existente.DiscountAmount + item.DiscountAmount);
                }
                else
                {
                    var nova = new CartLineViewModel
                    {
                        ProductId = item.ProductId,
                        ProductName = item.ProductName,
                        ProductSku = item.ProductSku,
                        Quantity = item.Quantity,
                        UnitPrice = item.UnitPrice,
                        DiscountAmount = item.DiscountAmount
                    };
                    MarcarLinha(nova);
                    Cart.Add(nova);
                }
            }

            if (linha.Origem.ClienteId is Guid cliente && cliente != Guid.Empty)
                DefinirPessoa(true, cliente, linha.Origem.ClienteNome ?? string.Empty);
            if (linha.Origem.VendedorId is Guid vendedor && vendedor != Guid.Empty)
                DefinirPessoa(false, vendedor, linha.Origem.VendedorNome ?? string.Empty);

            OrcamentosAbertos.Remove(linha);
            RefreshCartTotals();
            OrcamentosVisiveis = false;
            StatusMessage = "Orçamento assumido. Conclua a venda no caixa.";
        }
        catch (Exception ex)
        {
            StatusMessage = ex.Message;
        }
    }

    /// <summary>
    /// Altera a quantidade do item. Zero ou menos remove a linha. Confirma edição em andamento.
    /// </summary>
    private void ChangeQty(CartLineViewModel? item, decimal delta)
    {
        if (item is null)
            return;

        if (item.IsEditingQuantity)
            CommitQuantity(item);

        if (!Cart.Contains(item))
            return;

        var next = item.Quantity + delta;
        if (next <= 0)
            Cart.Remove(item);
        else
            item.Quantity = next;

        RefreshCartTotals();
    }

    /// <summary>
    /// Começa a edição da quantidade e confirma qualquer outra linha que ainda esteja em edição.
    /// </summary>
    private void BeginEditQuantity(CartLineViewModel? item)
    {
        if (item is null || !IsCashOpen)
            return;

        if (item.IsEditingPrice)
            CommitPrice(item);
        if (item.IsEditingDiscount)
            CommitDiscount(item);
        EncerrarEdicoes(item);

        if (!Cart.Contains(item))
            return;

        item.BeginQuantityEdit();
    }

    /// <summary>
    /// Grava a quantidade digitada. Valor inválido é ignorado; zero ou menos remove o item.
    /// </summary>
    private void CommitQuantity(CartLineViewModel? item)
    {
        if (item is null || !item.IsEditingQuantity)
            return;

        item.IsEditingQuantity = false;

        if (!TryParseMoney(item.QuantityText, out var quantity))
        {
            StatusMessage = "Quantidade inválida.";
            return;
        }

        quantity = decimal.Round(quantity, 3);
        if (quantity <= 0)
        {
            var dispatcher = System.Windows.Application.Current?.Dispatcher;
            if (dispatcher is null)
            {
                Cart.Remove(item);
                RefreshCartTotals();
                return;
            }

            dispatcher.BeginInvoke(() =>
            {
                Cart.Remove(item);
                RefreshCartTotals();
            });
            return;
        }

        item.Quantity = quantity;
        RefreshCartTotals();
    }

    /// <summary>
    /// Sai da edição e restaura o texto da quantidade original.
    /// </summary>
    private void CancelQuantityEdit(CartLineViewModel? item)
    {
        if (item is null)
            return;

        item.IsEditingQuantity = false;
        item.QuantityText = item.QuantityLabel;
    }

    private void BeginEditPrice(CartLineViewModel? item)
    {
        if (item is null || !IsCashOpen || !item.PodeEditarPreco)
            return;

        if (item.IsEditingDiscount)
            CommitDiscount(item);
        EncerrarEdicoes(item);
        if (!Cart.Contains(item))
            return;

        item.BeginPriceEdit();
    }

    private void CommitPrice(CartLineViewModel? item)
    {
        if (item is null || !item.IsEditingPrice)
            return;

        item.IsEditingPrice = false;
        if (!TryParseMoney(item.PriceText, out var preco) || preco < 0)
        {
            StatusMessage = "Preço inválido.";
            return;
        }

        item.UnitPrice = decimal.Round(preco, 2);
        RefreshCartTotals();
    }

    private void CancelPriceEdit(CartLineViewModel? item)
    {
        if (item is null)
            return;

        item.IsEditingPrice = false;
        item.PriceText = MascaraMonetaria.Formatar(item.UnitPrice);
    }

    private void BeginEditDiscount(CartLineViewModel? item)
    {
        if (item is null || !IsCashOpen || !item.PodeEditarDesconto)
            return;

        if (item.IsEditingPrice)
            CommitPrice(item);
        EncerrarEdicoes(item);
        if (!Cart.Contains(item))
            return;

        item.BeginDiscountEdit();
    }

    private void CommitDiscount(CartLineViewModel? item)
    {
        if (item is null || !item.IsEditingDiscount)
            return;

        item.IsEditingDiscount = false;
        if (item.DescontoPercentual)
        {
            if (!TryParsePercent(item.DiscountText, out var percentual) || percentual < 0)
            {
                StatusMessage = "Percentual inválido.";
                return;
            }

            if (percentual > 100)
            {
                percentual = 100;
                StatusMessage = "Desconto limitado a 100%.";
            }

            item.AplicarPercentualInformado(percentual);
            RefreshCartTotals();
            return;
        }

        if (!TryParseMoney(item.DiscountText, out var desconto) || desconto < 0)
        {
            StatusMessage = "Desconto inválido.";
            return;
        }

        var maximo = decimal.Round(item.Quantity * item.UnitPrice, 2);
        if (desconto > maximo)
        {
            desconto = maximo;
            StatusMessage = "Desconto limitado ao valor da linha.";
        }

        item.DefinirValor(decimal.Round(desconto, 2));
        RefreshCartTotals();
    }

    private void CancelDiscountEdit(CartLineViewModel? item)
    {
        if (item is null)
            return;

        item.IsEditingDiscount = false;
        item.DiscountText = item.DescontoPercentual
            ? item.PercentualDesconto.ToString("0.##", CultureInfo.CurrentCulture)
            : MascaraMonetaria.Formatar(item.DiscountAmount);
    }

    private void DefinirModoDesconto(CartLineViewModel? item, bool percentual)
    {
        if (item is null || !IsCashOpen || !item.PodeEditarDesconto)
            return;

        if (item.IsEditingDiscount && item.DescontoPercentual != percentual)
            CommitDiscount(item);
        if (!Cart.Contains(item))
            return;

        item.DefinirModoPercentual(percentual);
        if (!item.IsEditingDiscount)
            item.BeginDiscountEdit();
    }

    private static bool TryParsePercent(string? text, out decimal value)
    {
        value = 0;
        if (string.IsNullOrWhiteSpace(text))
            return false;

        var texto = text.Trim().TrimEnd('%').Trim();
        return decimal.TryParse(texto, NumberStyles.Number, CultureInfo.CurrentCulture, out value)
            || decimal.TryParse(texto, NumberStyles.Number, CultureInfo.InvariantCulture, out value);
    }

    private void EncerrarEdicoes(CartLineViewModel atual)
    {
        foreach (var outra in Cart.ToList())
        {
            if (outra.IsEditingQuantity)
                CommitQuantity(outra);
            if (outra.IsEditingPrice && !ReferenceEquals(outra, atual))
                CommitPrice(outra);
            if (outra.IsEditingDiscount && !ReferenceEquals(outra, atual))
                CommitDiscount(outra);
        }
    }

    private void AplicarPrecoDesconto(bool preco, bool desconto)
    {
        _permitirPrecoItem = preco;
        _permitirDescontoItem = desconto;
        foreach (var linha in Cart)
        {
            if (!preco)
                linha.IsEditingPrice = false;
            if (!desconto)
                linha.IsEditingDiscount = false;
            MarcarLinha(linha);
        }
    }

    private void MarcarLinha(CartLineViewModel linha)
    {
        linha.PodeEditarPreco = _permitirPrecoItem && _saleService.CurrentUserCanChangeItemPrice;
        linha.PodeEditarDesconto = _permitirDescontoItem && _saleService.CurrentUserCanDiscountItem;
    }

    /// <summary>
    /// Remove o item do carrinho e atualiza os totais.
    /// </summary>
    private void RemoveItem(CartLineViewModel? item)
    {
        if (item is null)
            return;

        Cart.Remove(item);
        RefreshCartTotals();
    }

    /// <summary>
    /// Esvazia o carrinho e devolve ao hub as cotações que ainda não viraram venda.
    /// </summary>
    private async Task ClearCartAsync()
    {
        await LiberarOrcamentosAsync();
        await LiberarCashbackAsync(cancelarRemoto: true);
        Cart.Clear();
        DiscountAmount = 0;
        SurchargeAmount = 0;
        PaymentLines.Clear();
        _formaSugeridaId = null;
        _pedidoEfetivando = null;
        _alterandoPedido = null;
        _concluirComoPedido = false;
        NotificarPedidoEmEdicao();
        LimparPessoasDaVenda();
        RefreshCartTotals();
        ClosePaymentMethodPanel();
        PaymentPanelVisibility = "Collapsed";
    }

    /// <summary>
    /// Na abertura, devolve cotação que ficou assumida porque o caixa fechou sem vender e tenta o que o hub não recebeu.
    /// </summary>
    public async Task RetomarOrcamentosAsync()
    {
        _filaOrcamentos.PrepararLiberacao();
        await ProcessarFilaOrcamentosAsync();
    }

    /// <summary>
    /// Devolve as cotações deste carrinho. Usado ao limpar, sair ou fechar a janela.
    /// </summary>
    public Task LiberarOrcamentosAsync()
    {
        _filaOrcamentos.PrepararLiberacao();
        return ProcessarFilaOrcamentosAsync();
    }

    private async Task ProcessarFilaOrcamentosAsync()
    {
        try
        {
            var endereco = await _configuracaoService.ObterEnderecoHubAsync();
            await _filaOrcamentos.ProcessarAsync(_orcamentosHub, endereco);
        }
        catch (Exception)
        {
            // A fila fica no disco e a próxima abertura tenta de novo.
        }
    }

    /// <summary>
    /// Descarta as formas lançadas e fecha a efetivação.
    /// </summary>
    private async Task CancelarPagamentoAsync()
    {
        var veioDePedido = _pedidoEfetivando is not null;
        await LiberarCashbackAsync(cancelarRemoto: true);
        PaymentLines.Clear();
        ClosePaymentMethodPanel();
        PaymentPanelVisibility = "Collapsed";
        RaisePaymentFacts();
        if (!veioDePedido)
            return;

        await ClearCartAsync();
        StatusMessage = "Pagamento cancelado.";
        await NavigateToOrdersAsync();
    }

    /// <summary>
    /// Abre a efetivação com desconto, acréscimo e a lista de formas ainda vazia.
    /// </summary>
    private void StartPayment()
    {
        PaymentLines.Clear();
        DiscountAmount = Math.Min(DiscountAmount, CartTotal);
        CpfConsumidor = string.Empty;
        try
        {
            var seletor = _configuracaoService.ObterSeletorCupomFiscalAsync().GetAwaiter().GetResult();
            _exibirSeletorCupomFiscal = seletor.Exibir;
            EmitirCupomFiscal = seletor.Exibir
                ? _nfceService.EmitirPorPadraoAsync().GetAwaiter().GetResult()
                : seletor.Ligado;
        }
        catch (Exception)
        {
            _exibirSeletorCupomFiscal = true;
            EmitirCupomFiscal = false;
        }

        RaisePropertyChanged(nameof(CupomFiscalSeletorVisibility));

        ClosePaymentMethodPanel();
        PaymentPanelVisibility = "Visible";
        if (_formaSugeridaId is Guid sugerida)
        {
            if (PaymentMethods.Count == 0)
            {
                try
                {
                    LoadPaymentMethodsAsync().GetAwaiter().GetResult();
                }
                catch (Exception)
                {
                }
            }

            var method = PaymentMethods.FirstOrDefault(item => item.Id == sugerida);
            if (method is not null && PayableTotal > 0)
            {
                PaymentLines.Add(new PaymentLineViewModel
                {
                    FormaPagamentoId = method.Id,
                    MethodLabel = method.Descricao,
                    CalculaTroco = method.CalculaTroco,
                    Amount = PayableTotal,
                    AmountReceived = method.CalculaTroco ? PayableTotal : null
                });
            }
        }

        RaisePaymentFacts();
    }

    /// <summary>
    /// Abre a escolha da forma de pagamento enquanto ainda houver saldo.
    /// </summary>
    private void OpenPaymentMethodPanel()
    {
        if (!IsDiscountClearedForPayment)
        {
            StatusMessage = "Autorize o desconto antes de lançar o pagamento.";
            DiscountAuthMessage = StatusMessage;
            return;
        }

        if (PaymentRemaining <= 0.009m)
        {
            StatusMessage = "Não há saldo restante. Clique em Gravar para concluir.";
            return;
        }

        _isEnteringPaymentAmount = false;
        PaymentMethodPanelVisibility = "Visible";
    }

    /// <summary>
    /// Preenche o valor da forma escolhida com o saldo restante.
    /// </summary>
    private void SelectPaymentMethod(object? parameter)
    {
        if (parameter is not PaymentMethodButtonViewModel method)
            return;

        SelectedPaymentMethod = method;
        PaymentEntryAmount = PaymentRemaining;
        PaymentReceivedAmount = PaymentRemaining;
        PaymentEntryMessage = string.Empty;
        _isEnteringPaymentAmount = true;
        RaisePropertyChanged(nameof(PaymentMethodListVisibility));
        RaisePropertyChanged(nameof(PaymentAmountEntryVisibility));
    }

    /// <summary>
    /// Confirma o valor da forma e volta para a lista da efetivação.
    /// </summary>
    private void AcceptPaymentAmount()
    {
        if (!IsDiscountClearedForPayment)
        {
            StatusMessage = "Autorize o desconto antes de lançar o pagamento.";
            DiscountAuthMessage = StatusMessage;
            return;
        }

        var amount = decimal.Round(PaymentEntryAmount, 2);
        if (amount <= 0)
        {
            PaymentEntryMessage = "Informe um valor maior que zero.";
            return;
        }

        if (amount - PaymentRemaining > 0.009m)
        {
            PaymentEntryMessage = "O valor não pode ser maior que o saldo restante.";
            return;
        }

        if (SelectedPaymentMethod is not { } method)
            return;

        decimal? received = null;
        if (method.CalculaTroco)
        {
            received = decimal.Round(PaymentReceivedAmount, 2);
            if (received < amount)
            {
                PaymentEntryMessage = "O valor recebido não pode ser menor que o valor pago.";
                return;
            }
        }

        PaymentLines.Add(new PaymentLineViewModel
        {
            FormaPagamentoId = method.Id,
            MethodLabel = method.Descricao,
            CalculaTroco = method.CalculaTroco,
            Amount = amount,
            AmountReceived = received
        });

        ClosePaymentMethodPanel();
        StatusMessage = PaymentRemaining <= 0.009m
            ? "Valor distribuído. Clique em Gravar para concluir."
            : $"Restam {PaymentRemaining:C} para distribuir.";
    }

    /// <summary>
    /// Fecha a escolha da forma sem lançar valor.
    /// </summary>
    private void ClosePaymentMethodPanel()
    {
        _isEnteringPaymentAmount = false;
        PaymentEntryMessage = string.Empty;
        PaymentMethodPanelVisibility = "Collapsed";
    }

    /// <summary>
    /// Volta da digitação do valor para a lista de formas disponíveis.
    /// </summary>
    private void BackToPaymentMethods()
    {
        _isEnteringPaymentAmount = false;
        RaisePropertyChanged(nameof(PaymentMethodListVisibility));
        RaisePropertyChanged(nameof(PaymentAmountEntryVisibility));
    }

    /// <summary>
    /// Remove uma forma lançada e devolve o valor ao saldo restante.
    /// </summary>
    private void RemovePaymentLine(PaymentLineViewModel? line)
    {
        if (line is null)
            return;

        if (line.IsCashback)
        {
            _ = LiberarCashbackAsync(cancelarRemoto: true);
            return;
        }

        PaymentLines.Remove(line);
        StatusMessage = PaymentRemaining <= 0.009m
            ? "Valor distribuído. Clique em Gravar para concluir."
            : $"Restam {PaymentRemaining:C} para distribuir.";
    }

    /// <summary>
    /// Converte a parcela da tela para o rascunho aceito pelo serviço de venda.
    /// </summary>
    private static PaymentDraftDto ToDraft(PaymentLineViewModel line)
        => new(line.FormaPagamentoId, line.MethodLabel, line.CalculaTroco, line.Amount, line.AmountReceived, line.ExternalReference);

    private IReadOnlyList<PaymentDraftDto> AnexarPix(IReadOnlyList<PaymentDraftDto> payments)
    {
        if (_pedidoEfetivando is not { CobrancaPix: EstadoCobrancaPix.Recebido, ReferenciaPix: { Length: > 0 } referencia } pedido)
            return payments;
        if (pedido.FormaPagamentoId is not Guid forma)
            return payments;
        return payments.Select(item =>
            item.ExternalReference is null && item.FormaPagamentoId == forma
                ? item with { ExternalReference = referencia }
                : item).ToList();
    }

    /// <summary>
    /// Valida o desconto ao sair do campo, se usuário e PIN já estiverem preenchidos.
    /// </summary>
    public void TryAuthorizeDiscountFromFocus()
    {
        if (string.IsNullOrWhiteSpace(DiscountAuthorizerUsername) || string.IsNullOrWhiteSpace(DiscountAuthorizerPin))
            return;

        AuthorizeDiscount();
    }

    /// <summary>
    /// Confere usuário e PIN de gerente ou administrador antes de aceitar o desconto.
    /// </summary>
    private void AuthorizeDiscount()
    {
        if (DiscountAmount <= 0 || _saleService.CurrentUserCanApplyDiscount)
            return;

        if (string.IsNullOrWhiteSpace(DiscountAuthorizerUsername) || string.IsNullOrWhiteSpace(DiscountAuthorizerPin))
        {
            DiscountAuthorized = false;
            DiscountAuthMessage = "Informe o usuário e o PIN do gerente ou administrador.";
            StatusMessage = DiscountAuthMessage;
            return;
        }

        try
        {
            _saleService.ValidateDiscountAuthorization(DiscountAuthorizerUsername, DiscountAuthorizerPin);
            DiscountAuthorized = true;
            DiscountAuthMessage = $"Desconto autorizado por {DiscountAuthorizerUsername.Trim()}.";
            StatusMessage = DiscountAuthMessage;
        }
        catch (DomainException ex)
        {
            DiscountAuthorized = false;
            DiscountAuthMessage = ex.Message;
            StatusMessage = ex.Message;
        }
    }

    /// <summary>
    /// Invalida a autorização quando o valor, o usuário ou o PIN mudam.
    /// </summary>
    private void InvalidateDiscountAuthorization()
    {
        DiscountAuthorized = false;
        if (DiscountAmount > 0 && !_saleService.CurrentUserCanApplyDiscount)
            DiscountAuthMessage = "Informe usuário e PIN. A validação ocorre ao sair do campo ou em Autorizar.";
    }

    /// <summary>
    /// Indica se o pagamento pode seguir: sem desconto, operador autorizado ou desconto já validado.
    /// </summary>
    private bool IsDiscountClearedForPayment =>
        DiscountAmount <= 0 || _saleService.CurrentUserCanApplyDiscount || DiscountAuthorized;

    /// <summary>
    /// Indica se ainda há saldo e o desconto já está liberado para escolher uma forma.
    /// </summary>
    private bool CanOpenPaymentMethod() => PaymentRemaining > 0.009m && IsDiscountClearedForPayment;

    /// <summary>
    /// Indica se as formas lançadas fecham o total e o desconto já está liberado.
    /// </summary>
    private bool CanSavePayment() =>
        !_nfceEnvioEmAndamento
        && (PaymentLines.Count > 0 || (_cashbackValor > 0 && PayableTotal <= 0.009m))
        && Math.Abs(PayableTotal - PaymentPaid) <= 0.009m
        && IsDiscountClearedForPayment;

    /// <summary>
    /// Libera gravar como pedido sem forma, ou com as formas que já fecham o total.
    /// </summary>
    private bool CanSaveAsOrder() =>
        !_nfceEnvioEmAndamento
        && _pedidoEfetivando is null
        && _alterandoPedido is null
        && Cart.Count > 0
        && IsDiscountClearedForPayment
        && (PaymentLines.Count == 0 || CanSavePayment());

    /// <summary>
    /// Avisa quando as formas já lançadas passam do total depois de um ajuste.
    /// </summary>
    private void NotifyAllocationDrift()
    {
        if (PaymentLines.Count > 0 && PaymentPaid - PayableTotal > 0.009m)
            StatusMessage = "As formas lançadas passam do total. Remova alguma para continuar.";
    }

    /// <summary>
    /// Reavalia os comandos de pagamento depois de mudança de desconto, acréscimo ou autorização.
    /// </summary>
    private void RaisePaymentCommandStates()
    {
        OpenPaymentMethodCommand.RaiseCanExecuteChanged();
        UsarCashbackCommand.RaiseCanExecuteChanged();
        RemoverCashbackCommand.RaiseCanExecuteChanged();
        SavePaymentCommand.RaiseCanExecuteChanged();
        GravarAlteracoesCommand.RaiseCanExecuteChanged();
        SaveAsOrderCommand.RaiseCanExecuteChanged();
        ConfirmarPedidoCommand.RaiseCanExecuteChanged();
        RaisePropertyChanged(nameof(PedidoPainelLegenda));
    }

    private void NotificarPedidoEmEdicao()
    {
        RaisePropertyChanged(nameof(GravarComoPedidoVisivel));
        RaisePropertyChanged(nameof(GravarAlteracaoVisivel));
        RaisePropertyChanged(nameof(FaixaAlteracao));
        GravarAlteracoesCommand.RaiseCanExecuteChanged();
        CancelarAlteracaoCommand.RaiseCanExecuteChanged();
        ConfirmarPedidoCommand.RaiseCanExecuteChanged();
    }

    private Task<StatusPedido?> LimiteAlteracaoAsync()
        => _pedidosQuadro.LerAjusteAsync();

    private void DefinirModoDelivery(bool ligado)
    {
        Pedidos.Acompanhar(ligado);
        _modoDelivery = ligado;
        RaisePropertyChanged(nameof(ModoDelivery));
        NotificarPedidoEmEdicao();
        GoToOrdersCommand.RaiseCanExecuteChanged();
        if (!ligado && CurrentScreen == "Orders")
            CurrentScreen = "Sale";
    }

    public bool PedidoPainelVisivel
    {
        get => _pedidoPainelVisivel;
        set => SetProperty(ref _pedidoPainelVisivel, value);
    }

    public string PedidoPainelAviso
    {
        get => _pedidoPainelAviso;
        private set
        {
            if (!SetProperty(ref _pedidoPainelAviso, value))
                return;
            RaisePropertyChanged(nameof(TemAvisoPedido));
        }
    }

    public bool TemAvisoPedido => !string.IsNullOrWhiteSpace(_pedidoPainelAviso);

    public string PedidoBotaoTexto => _gravandoPedido ? "Enviando..." : "Gravar pedido";

    public bool PedidoEntrega
    {
        get => _pedidoEntrega;
        set
        {
            if (!SetProperty(ref _pedidoEntrega, value))
                return;
            RaisePropertyChanged(nameof(PedidoRetirada));
        }
    }

    public bool PedidoRetirada
    {
        get => !_pedidoEntrega;
        set
        {
            if (value)
                PedidoEntrega = false;
        }
    }

    public string PedidoEndereco
    {
        get => _pedidoEndereco;
        set => SetProperty(ref _pedidoEndereco, value);
    }

    public string PedidoTelefone
    {
        get => _pedidoTelefone;
        set => SetProperty(ref _pedidoTelefone, value);
    }

    public bool PedidoSemCliente => _clienteId is null;

    public string PedidoClienteNome
    {
        get => _pedidoClienteNome;
        set => SetProperty(ref _pedidoClienteNome, value);
    }

    public string PedidoObservacao
    {
        get => _pedidoObservacao;
        set => SetProperty(ref _pedidoObservacao, value);
    }

    public ObservableCollection<OpcaoEnderecoPedido> EnderecosPedido { get; } = [];

    public bool TemEnderecosPedido => EnderecosPedido.Count > 0;

    public OpcaoEnderecoPedido? EnderecoPedidoSelecionado
    {
        get => _enderecoPedidoSelecionado;
        set
        {
            if (!SetProperty(ref _enderecoPedidoSelecionado, value) || _preenchendoEndereco || value is null)
                return;
            PedidoEndereco = value.Texto;
        }
    }

    public string PedidoPainelLegenda => _alterandoPedido is not null
        ? _alterandoPedido.Pagamento == SituacaoPagamentoPedido.Pendente
            ? $"Alterando o pedido {_alterandoPedido.Numero}. A forma e o endereço entram nesta gravação."
            : $"Alterando o pedido {_alterandoPedido.Numero}. O pagamento já foi concluído."
        : CanSavePayment()
            ? "A venda conclui agora. O pedido nasce recebido e pago."
            : "O pedido nasce recebido e pendente. A venda fica para quando o pagamento fechar.";

    public bool PagamentoEntregaVisivel =>
        (_alterandoPedido is null || _alterandoPedido.Pagamento == SituacaoPagamentoPedido.Pendente)
        && !CanSavePayment();

    public double LarguraPainelPedido => PagamentoEntregaVisivel ? 860 : 520;

    public ObservableCollection<FormaEntregaOpcao> FormasEntrega { get; } = [];

    private void AbrirPainelPedido()
    {
        if (!CanSaveAsOrder())
        {
            StatusMessage = PaymentLines.Count > 0
                ? "Complete o pagamento ou remova a forma antes de gravar o pedido."
                : "Autorize o desconto antes de gravar o pedido.";
            return;
        }

        PedidoEntrega = true;
        PedidoObservacao = string.Empty;
        PedidoClienteNome = string.Empty;
        PedidoPainelAviso = string.Empty;
        _formaEntrega = null;
        PreencherPedidoDoCliente();
        PreencherFormasEntrega();
        RaisePropertyChanged(nameof(PedidoSemCliente));
        RaisePropertyChanged(nameof(PedidoPainelLegenda));
        RaisePropertyChanged(nameof(PagamentoEntregaVisivel));
        RaisePropertyChanged(nameof(LarguraPainelPedido));
        PedidoPainelVisivel = true;
    }

    private void PreencherFormasEntrega()
    {
        FormasEntrega.Clear();
        if (!PagamentoEntregaVisivel)
            return;

        if (PaymentMethods.Count == 0)
        {
            try
            {
                LoadPaymentMethodsAsync().GetAwaiter().GetResult();
            }
            catch (Exception)
            {
            }
        }

        foreach (var forma in PaymentMethods)
            FormasEntrega.Add(new FormaEntregaOpcao(forma));
    }

    private void SelecionarFormaEntrega(FormaEntregaOpcao? opcao)
    {
        if (opcao is null)
            return;

        foreach (var forma in FormasEntrega)
            forma.Selecionada = ReferenceEquals(forma, opcao);
        _formaEntrega = opcao;
    }

    private void PreencherPedidoDoCliente()
    {
        _preenchendoEndereco = true;
        EnderecosPedido.Clear();
        PedidoEndereco = string.Empty;
        PedidoTelefone = string.Empty;
        if (_clienteId is Guid clienteId)
        {
            var cliente = _pessoaService.ObterCliente(clienteId);
            PedidoTelefone = cliente?.Telefone ?? string.Empty;
            var enderecos = (cliente?.Enderecos ?? []).ToList();
            foreach (var endereco in enderecos)
                EnderecosPedido.Add(new OpcaoEnderecoPedido(endereco.Rotulo, endereco.Texto, endereco.Entrega));
            var escolhido = EscolhaEndereco.ParaPedido(enderecos, item => item.Entrega, item => item.Apelido);
            if (escolhido is not null)
                _enderecoPedidoSelecionado = EnderecosPedido[enderecos.IndexOf(escolhido)];
            if (_enderecoPedidoSelecionado is not null)
                PedidoEndereco = _enderecoPedidoSelecionado.Texto;
        }
        else
        {
            _enderecoPedidoSelecionado = null;
        }

        _preenchendoEndereco = false;
        RaisePropertyChanged(nameof(EnderecoPedidoSelecionado));
        RaisePropertyChanged(nameof(TemEnderecosPedido));
    }

    private async Task ConfirmarPedidoAsync()
    {
        var aviso = AvisoDoPedido();
        if (aviso is not null)
        {
            PedidoPainelAviso = aviso;
            return;
        }

        if (_alterandoPedido is not null)
        {
            await GravarPainelDaAlteracaoAsync();
            return;
        }

        if (CanSavePayment())
        {
            PedidoPainelAviso = string.Empty;
            PedidoPainelVisivel = false;
            _concluirComoPedido = true;
            await CompleteSaleAsync(PaymentLines.Select(ToDraft).ToList());
            return;
        }

        if (!CanSaveAsOrder())
            return;

        PedidoPainelAviso = string.Empty;
        DefinirGravandoPedido(true);
        try
        {
            var pedidoRemoto = MontarPedidoPendente();
            await AplicarCicloAsync(pedidoRemoto);
            var pedido = await _pedidosQuadro.CriarAsync(pedidoRemoto);
            PedidoPainelVisivel = false;
            await ClearCartAsync();
            DiscountAuthorizerPin = string.Empty;
            CpfConsumidor = string.Empty;
            await NavigateToOrdersAsync(pedido.Id);
            StatusMessage = pedido.PendenteHub
                ? $"Pedido {pedido.Numero} gravado neste caixa. Entra no hub quando ele voltar."
                : $"Pedido {pedido.Numero} gravado. Pagamento pendente.";
            await ImprimirGuiaEntregaAsync(pedido, ticketNaoFiscal: true);
        }
        catch (Exception ex)
        {
            PedidoPainelAviso = ex.Message;
            StatusMessage = ex.Message;
        }
        finally
        {
            DefinirGravandoPedido(false);
        }
    }

    private void DefinirGravandoPedido(bool gravando)
    {
        if (_gravandoPedido == gravando)
            return;
        _gravandoPedido = gravando;
        RaisePropertyChanged(nameof(PedidoBotaoTexto));
    }

    private string? AvisoDoPedido()
    {
        if (_clienteId is null)
        {
            if (string.IsNullOrWhiteSpace(PedidoClienteNome))
                return "Informe o nome do cliente.";
            if (PedidoClienteNome.Trim().Length > 120)
                return "Nome deve ter no máximo 120 caracteres.";
            try
            {
                if (PessoaRegras.Telefone(PedidoTelefone) is null)
                    return "Informe o telefone.";
            }
            catch (DomainException ex)
            {
                return ex.Message;
            }
        }

        if (PedidoEntrega && string.IsNullOrWhiteSpace(PedidoEndereco))
            return "Entrega exige endereço.";
        if (PagamentoEntregaVisivel && _formaEntrega is null)
            return "Informe o pagamento na entrega.";
        return null;
    }

    private string? NomeDoPedido()
        => _clienteId is null ? PedidoClienteNome.Trim() : _clienteNome;

    private string? TelefoneDoPedido()
    {
        if (_clienteId is null)
            return PessoaRegras.Telefone(PedidoTelefone);
        return string.IsNullOrWhiteSpace(PedidoTelefone) ? null : PedidoTelefone.Trim();
    }

    private PedidoRemoto MontarPedidoPendente()
    {
        var cart = Cart.ToList();
        return new PedidoRemoto
        {
            LojaId = _session.CurrentStore?.Id ?? Guid.Empty,
            Canal = CanalPedido.Loja,
            TipoEntrega = PedidoEntrega ? TipoEntregaPedido.Entrega : TipoEntregaPedido.Retirada,
            Pagamento = SituacaoPagamentoPedido.Pendente,
            ClienteId = _clienteId,
            ClienteNome = NomeDoPedido(),
            VendedorId = _vendedorId,
            VendedorNome = _vendedorNome,
            Telefone = TelefoneDoPedido(),
            Endereco = string.IsNullOrWhiteSpace(PedidoEndereco) ? null : PedidoEndereco.Trim(),
            Observacao = string.IsNullOrWhiteSpace(PedidoObservacao) ? null : PedidoObservacao.Trim(),
            Desconto = DiscountAmount + cart.Sum(item => item.DiscountAmount),
            Acrescimo = SurchargeAmount,
            FormaPagamentoId = _formaEntrega?.Id,
            FormaPagamentoDescricao = _formaEntrega?.Descricao,
            Itens = cart.Select(item => new PedidoItemRemoto
            {
                ProductId = item.ProductId,
                ProductName = item.ProductName,
                ProductSku = item.ProductSku,
                Quantity = item.Quantity,
                UnitPrice = item.UnitPrice,
                DiscountAmount = item.DiscountAmount
            }).ToList()
        };
    }

    private async Task<PedidoRemoto?> RegistrarPedidoDaVendaAsync(SaleSummaryDto sale, IReadOnlyList<CartItemDto> cart)
    {
        var efetivar = _pedidoEfetivando;
        var criar = _concluirComoPedido;
        if (efetivar is null && !criar)
            return null;

        var formaId = PaymentLines.FirstOrDefault()?.FormaPagamentoId;
        var forma = string.Join(" · ", PaymentLines.Select(item => item.MethodLabel).Distinct());
        var caixa = _session.OpenCashRegister?.Id;
        if (efetivar is not null)
        {
            return await _pedidosQuadro.EfetivarAsync(efetivar, new PagamentoPedido
            {
                SaleId = sale.Id,
                Ticket = sale.TicketNumber,
                FormaPagamentoId = formaId,
                FormaPagamentoDescricao = forma,
                CashRegisterId = caixa
            });
        }

        var loja = _session.CurrentStore?.Id ?? Guid.Empty;
        var novo = new PedidoRemoto
        {
            LojaId = loja,
            Canal = CanalPedido.Loja,
            TipoEntrega = PedidoEntrega ? TipoEntregaPedido.Entrega : TipoEntregaPedido.Retirada,
            Pagamento = SituacaoPagamentoPedido.Pago,
            ClienteId = _clienteId,
            ClienteNome = NomeDoPedido(),
            VendedorId = _vendedorId,
            VendedorNome = _vendedorNome,
            Telefone = TelefoneDoPedido(),
            Endereco = string.IsNullOrWhiteSpace(PedidoEndereco) ? null : PedidoEndereco.Trim(),
            Observacao = string.IsNullOrWhiteSpace(PedidoObservacao) ? null : PedidoObservacao.Trim(),
            Desconto = DiscountAmount + cart.Sum(item => item.DiscountAmount),
            Acrescimo = SurchargeAmount,
            FormaPagamentoId = formaId,
            FormaPagamentoDescricao = forma,
            SaleId = sale.Id,
            Ticket = sale.TicketNumber,
            CashRegisterId = caixa,
            Itens = cart.Select(item => new PedidoItemRemoto
            {
                ProductId = item.ProductId,
                ProductName = item.ProductName,
                ProductSku = item.ProductSku,
                Quantity = item.Quantity,
                UnitPrice = item.UnitPrice,
                DiscountAmount = item.DiscountAmount
            }).ToList()
        };
        await AplicarCicloAsync(novo);
        return await _pedidosQuadro.CriarAsync(novo);
    }

    private async Task AplicarCicloAsync(PedidoRemoto pedido)
    {
        var caixa = _session.OpenCashRegister;
        if (caixa is null)
            return;

        pedido.CashRegisterId = caixa.Id;
        var sessoes = await _cashRegisterService.ListSessionsAsync();
        var abertura = caixa.OpenedAt.ToLocalTime().Date;
        var doDia = sessoes
            .Where(item => item.OpenedAt.ToLocalTime().Date == abertura)
            .OrderBy(item => item.OpenedAt)
            .ToList();
        var posicao = 0;
        for (var i = 0; i < doDia.Count; i++)
        {
            if (doDia[i].Id == caixa.Id)
            {
                posicao = i + 1;
                break;
            }
        }

        pedido.IndiceCiclo = posicao == 0 ? 1 : posicao;
        pedido.DiaCiclo = Math.Max(1, (DateTime.Today - abertura).Days + 1);
    }

    private async Task AbrirPedidoNoPdvAsync(PedidoRemoto pedido)
    {
        if (!IsCashOpen)
        {
            await BeginOpenCashAsync();
            return;
        }

        CarregarPedidoNoCarrinho(pedido);
        _alterandoPedido = null;
        _pedidoEfetivando = pedido;
        NotificarPedidoEmEdicao();
        SaveAsOrderCommand.RaiseCanExecuteChanged();
        CurrentScreen = "Sale";
        StartPayment();
        StatusMessage = $"Pedido {pedido.Numero} na efetivação.";
        await Task.CompletedTask;
    }

    private async Task AlterarPedidoAsync(PedidoRemoto pedido)
    {
        if (!IsCashOpen)
        {
            await BeginOpenCashAsync();
            return;
        }

        if (!Pedido.AceitaItens(pedido.Pagamento, pedido.Status, await LimiteAlteracaoAsync()))
        {
            StatusMessage = "Este pedido não pode ser alterado.";
            return;
        }

        CarregarPedidoNoCarrinho(pedido);
        _pedidoEfetivando = null;
        _alterandoPedido = pedido;
        NotificarPedidoEmEdicao();
        SaveAsOrderCommand.RaiseCanExecuteChanged();
        ClosePaymentMethodPanel();
        PaymentPanelVisibility = "Collapsed";
        CurrentScreen = "Sale";
        StatusMessage = $"Pedido {pedido.Numero} em alteração.";
    }

    private void CarregarPedidoNoCarrinho(PedidoRemoto pedido)
    {
        Cart.Clear();
        foreach (var item in pedido.Itens)
        {
            var linha = new CartLineViewModel
            {
                ProductId = item.ProductId,
                ProductName = item.ProductName,
                ProductSku = item.ProductSku,
                UnitPrice = item.UnitPrice,
                Quantity = item.Quantity,
                DiscountAmount = item.DiscountAmount
            };
            MarcarLinha(linha);
            Cart.Add(linha);
        }

        _clienteId = pedido.ClienteId;
        _clienteNome = pedido.ClienteNome;
        _vendedorId = pedido.VendedorId;
        _vendedorNome = pedido.VendedorNome;
        RaisePropertyChanged(nameof(ClienteBotao));
        RaisePropertyChanged(nameof(VendedorBotao));
        var descontoItens = pedido.Itens.Sum(item => item.DiscountAmount);
        DiscountAmount = Math.Max(0, pedido.Desconto - descontoItens);
        SurchargeAmount = pedido.Acrescimo;
        _formaSugeridaId = pedido.FormaPagamentoId;
        RefreshCartTotals();
    }

    private bool CarrinhoMudou(PedidoRemoto pedido)
    {
        var cart = Cart.ToList();
        if (cart.Count != pedido.Itens.Count)
            return true;

        for (var i = 0; i < cart.Count; i++)
        {
            var linha = cart[i];
            var item = pedido.Itens[i];
            if (linha.ProductId != item.ProductId
                || linha.ProductName != item.ProductName
                || linha.ProductSku != item.ProductSku
                || linha.Quantity != item.Quantity
                || linha.UnitPrice != item.UnitPrice
                || decimal.Round(linha.DiscountAmount, 2) != decimal.Round(item.DiscountAmount, 2))
                return true;
        }

        var desconto = decimal.Round(DiscountAmount + cart.Sum(item => item.DiscountAmount), 2);
        var acrescimo = decimal.Round(SurchargeAmount, 2);
        return desconto != decimal.Round(pedido.Desconto, 2)
            || acrescimo != decimal.Round(pedido.Acrescimo, 2);
    }

    private ItensPedido MontarItensPedido(PedidoRemoto pedido)
    {
        var cart = Cart.ToList();
        return new ItensPedido
        {
            UpdatedAt = pedido.UpdatedAt,
            Desconto = decimal.Round(DiscountAmount + cart.Sum(item => item.DiscountAmount), 2),
            Acrescimo = decimal.Round(SurchargeAmount, 2),
            Itens = cart.Select(item => new PedidoItemRemoto
            {
                ProductId = item.ProductId,
                ProductName = item.ProductName,
                ProductSku = item.ProductSku,
                Quantity = item.Quantity,
                UnitPrice = item.UnitPrice,
                DiscountAmount = item.DiscountAmount
            }).ToList()
        };
    }

    private async Task CancelarAlteracaoAsync()
    {
        if (_alterandoPedido is null)
            return;

        await ClearCartAsync();
        await NavigateToOrdersAsync();
    }

    private void AbrirPainelAlteracao()
    {
        if (_alterandoPedido is null)
            return;
        if (Cart.Count == 0)
        {
            StatusMessage = "Pedido exige itens.";
            return;
        }

        var pedido = _alterandoPedido;
        PedidoEntrega = pedido.TipoEntrega != TipoEntregaPedido.Retirada;
        PedidoObservacao = pedido.Observacao ?? string.Empty;
        PedidoClienteNome = pedido.ClienteNome ?? string.Empty;
        PedidoPainelAviso = string.Empty;
        _formaEntrega = null;
        PreencherPedidoDoCliente();
        _preenchendoEndereco = true;
        PedidoEndereco = pedido.Endereco ?? string.Empty;
        PedidoTelefone = pedido.Telefone ?? string.Empty;
        _enderecoPedidoSelecionado = EnderecosPedido.FirstOrDefault(item => item.Texto == PedidoEndereco);
        _preenchendoEndereco = false;
        RaisePropertyChanged(nameof(EnderecoPedidoSelecionado));
        PreencherFormasEntrega();
        var forma = FormasEntrega.FirstOrDefault(item => item.Id == pedido.FormaPagamentoId);
        if (forma is not null)
            SelecionarFormaEntrega(forma);
        RaisePropertyChanged(nameof(PedidoSemCliente));
        RaisePropertyChanged(nameof(PedidoPainelLegenda));
        RaisePropertyChanged(nameof(PagamentoEntregaVisivel));
        RaisePropertyChanged(nameof(LarguraPainelPedido));
        ConfirmarPedidoCommand.RaiseCanExecuteChanged();
        PedidoPainelVisivel = true;
    }

    private async Task GravarPainelDaAlteracaoAsync()
    {
        if (_alterandoPedido is null)
            return;

        PedidoPainelAviso = string.Empty;
        DefinirGravandoPedido(true);
        try
        {
            var corpo = MontarItensPedido(_alterandoPedido);
            corpo.AtualizarEntrega = true;
            corpo.TipoEntrega = PedidoEntrega ? TipoEntregaPedido.Entrega : TipoEntregaPedido.Retirada;
            corpo.Endereco = string.IsNullOrWhiteSpace(PedidoEndereco) ? null : PedidoEndereco.Trim();
            corpo.Telefone = TelefoneDoPedido();
            corpo.Observacao = string.IsNullOrWhiteSpace(PedidoObservacao) ? null : PedidoObservacao.Trim();
            corpo.ClienteNome = NomeDoPedido();
            if (PagamentoEntregaVisivel)
            {
                corpo.AtualizarForma = true;
                corpo.FormaPagamentoId = _formaEntrega?.Id;
                corpo.FormaPagamentoDescricao = _formaEntrega?.Descricao;
            }

            var atualizado = await _pedidosQuadro.SubstituirItensAsync(_alterandoPedido, corpo);
            if (corpo.AtualizarForma)
                atualizado = await _pedidosQuadro.InformarFormaAsync(atualizado, corpo.FormaPagamentoId, corpo.FormaPagamentoDescricao);
            var numero = atualizado.Numero;
            var pendente = atualizado.PendenteHub;
            PedidoPainelVisivel = false;
            await ClearCartAsync();
            StatusMessage = pendente
                ? $"Pedido {numero} gravado neste caixa. Entra no hub quando ele voltar."
                : $"Pedido {numero} atualizado.";
            await NavigateToOrdersAsync(atualizado.Id);
        }
        catch (Exception ex)
        {
            PedidoPainelAviso = ex.Message;
            StatusMessage = ex.Message;
        }
        finally
        {
            DefinirGravandoPedido(false);
        }
    }

    /// <summary>
    /// Conclui a venda, limpa o carrinho, atualiza o estoque visível e abre o ticket.
    /// </summary>
    private async Task CompleteSaleAsync(IReadOnlyList<PaymentDraftDto> payments)
    {
        if (!IsDiscountClearedForPayment)
        {
            StatusMessage = "Autorize o desconto antes de concluir a venda.";
            DiscountAuthMessage = StatusMessage;
            return;
        }

        payments = AnexarPix(payments);
        var emitirCupom = EmitirCupomFiscal;
        IReadOnlyList<Guid> assumidos = [];
        if (emitirCupom)
            DefinirEnvioNfce(true, "Preparando a NFC-e");

        try
        {
            var alvo = _pedidoEfetivando ?? _alterandoPedido;
            if (alvo is not null)
            {
                if (Cart.Count == 0)
                    throw new DomainException("Pedido exige itens.");

                if (CarrinhoMudou(alvo))
                {
                    var atualizado = await _pedidosQuadro.SubstituirItensAsync(alvo, MontarItensPedido(alvo));
                    _pedidoEfetivando = atualizado;
                    _alterandoPedido = null;
                    NotificarPedidoEmEdicao();
                }
            }

            assumidos = _filaOrcamentos.PrepararEfetivacao();
            var cart = Cart.Select(c => new CartItemDto(
                c.ProductId,
                c.ProductName,
                c.ProductSku,
                c.Quantity,
                c.UnitPrice,
                c.Subtotal,
                c.DiscountAmount)).ToList();

            var descontoUsuario = DiscountAmount > 0 && !_saleService.CurrentUserCanApplyDiscount ? DiscountAuthorizerUsername : null;
            var descontoPin = DiscountAmount > 0 && !_saleService.CurrentUserCanApplyDiscount ? DiscountAuthorizerPin : null;
            var progresso = new Progress<string>(mensagem => NfceEnvioMensagem = mensagem);
            var sale = emitirCupom
                ? await _nfceService.ConcluirVendaAsync(
                    cart,
                    payments,
                    DiscountAmount,
                    descontoUsuario,
                    descontoPin,
                    SurchargeAmount,
                    CpfConsumidor,
                    progresso,
                    clienteId: _clienteId,
                    clienteNome: _clienteNome,
                    vendedorId: _vendedorId,
                    vendedorNome: _vendedorNome,
                    cashbackValor: _cashbackValor,
                    cashbackReservaId: _cashbackReservaId,
                    cashbackTratamento: _cashbackTratamento)
                : await _saleService.CompleteSaleAsync(
                    cart,
                    payments,
                    DiscountAmount,
                    descontoUsuario,
                    descontoPin,
                    SurchargeAmount,
                    clienteId: _clienteId,
                    clienteNome: _clienteNome,
                    vendedorId: _vendedorId,
                    vendedorNome: _vendedorNome,
                    cashbackValor: _cashbackValor,
                    cashbackReservaId: _cashbackReservaId,
                    cashbackTratamento: _cashbackTratamento);

            if (_cashbackReservaId is Guid reservaConfirmada)
            {
                try
                {
                    await _cashback.ConfirmarAsync(reservaConfirmada, sale.Id);
                }
                catch (Exception)
                {
                    StatusMessage = "Venda gravada. O cashback confirma quando a venda subir.";
                }

                _cashbackReservaId = null;
                _cashbackValor = 0;
                _cashbackTratamento = null;
            }

            LastTicketInfo =
                $"Ticket {sale.TicketNumber} · {sale.Total:C}" +
                (sale.ChangeAmount > 0 ? $" · Troco {sale.ChangeAmount:C}" : string.Empty);

            PedidoRemoto? pedidoQuadro = null;
            string? avisoPedido = null;
            try
            {
                pedidoQuadro = await RegistrarPedidoDaVendaAsync(sale, cart);
            }
            catch (Exception ex)
            {
                avisoPedido = $"Venda concluída. O pedido não entrou no quadro: {ex.Message}";
            }

            _formaSugeridaId = null;
            var guiaDoPedidoAberto = _pedidoEfetivando is not null;
            _pedidoEfetivando = null;
            _alterandoPedido = null;
            _concluirComoPedido = false;
            NotificarPedidoEmEdicao();
            await ProcessarFilaOrcamentosAsync();
            Cart.Clear();
            PaymentLines.Clear();
            DiscountAmount = 0;
            SurchargeAmount = 0;
            DiscountAuthorizerPin = string.Empty;
            CpfConsumidor = string.Empty;
            LimparPessoasDaVenda();
            RefreshCartTotals();
            ClosePaymentMethodPanel();
            PaymentPanelVisibility = "Collapsed";
            StatusMessage = avisoPedido
                ?? (pedidoQuadro is { PendenteHub: true }
                    ? $"Venda concluída: {LastTicketInfo}. Pedido {pedidoQuadro.Numero} ficou neste caixa até o hub voltar."
                    : $"Venda concluída: {LastTicketInfo}");
            await ReloadProductsNowAsync();
            await ShowTicketAsync(sale.Id, isReprint: false);
            if (pedidoQuadro is not null)
                await NavigateToOrdersAsync(pedidoQuadro.Id);
            if (emitirCupom)
            {
                NfceEnvioMensagem = "Imprimindo o cupom";
                await PrintCurrentTicketAsync();
            }

            var guia = pedidoQuadro is not null && guiaDoPedidoAberto
                ? CadastroNaImpressao(pedidoQuadro)
                : pedidoQuadro;
            await ImprimirGuiaEntregaAsync(guia, ticketNaoFiscal: !emitirCupom);
        }
        catch (DomainException ex)
        {
            _concluirComoPedido = false;
            _filaOrcamentos.DevolverAssumidos(assumidos);
            DefinirEnvioNfce(false);
            StatusMessage = ex.Message;
            MessageBox.Show(ex.Message, "AcaiPos", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        catch (Exception ex)
        {
            _concluirComoPedido = false;
            _filaOrcamentos.DevolverAssumidos(assumidos);
            DefinirEnvioNfce(false);
            StatusMessage = ex.Message;
            MessageBox.Show(ex.Message, "AcaiPos", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            DefinirEnvioNfce(false);
        }
    }

    private void DefinirEnvioNfce(bool emAndamento, string? mensagem = null)
    {
        _nfceEnvioEmAndamento = emAndamento;
        if (mensagem is not null)
            NfceEnvioMensagem = mensagem;
        RaisePropertyChanged(nameof(NfceEnvioVisivel));
        SavePaymentCommand.RaiseCanExecuteChanged();
        GravarAlteracoesCommand.RaiseCanExecuteChanged();
        SaveAsOrderCommand.RaiseCanExecuteChanged();
        ConfirmarPedidoCommand.RaiseCanExecuteChanged();
    }

    /// <summary>
    /// Lança o item destacado. Sem destaque, um código de barras exato entra no carrinho; o resto só filtra a grade.
    /// </summary>
    private async Task SearchOrBarcodeAsync()
    {
        if (_suggestionsOpen && _suggestionIndex >= 0 && _suggestionIndex < Products.Count)
        {
            await AcceptSuggestionAsync(Products[_suggestionIndex]);
            return;
        }

        if (string.IsNullOrWhiteSpace(SearchText))
        {
            await ReloadProductsNowAsync();
            return;
        }

        var byBarcode = await _catalogService.FindByBarcodeAsync(SearchText.Trim());
        if (byBarcode is not null)
        {
            AddProduct(byBarcode);
            await ClearSearchAsync();
            return;
        }

        await ReloadProductsNowAsync();
    }

    /// <summary>
    /// Acrescenta um dígito ao PIN, até o limite de oito caracteres.
    /// </summary>
    private void AppendPin(string? digit)
    {
        if (string.IsNullOrWhiteSpace(digit) || Pin.Length >= 8)
            return;

        Pin += digit;
    }

    private bool PodeUsarCashback() => _exibirCashback && _clienteId is not null && _cashbackReservaId is null && Cart.Count > 0;

    private async Task AplicarExibicaoCashbackAsync()
    {
        var ativo = await _cashback.ProgramaAtivoAsync();
        var escolha = await _configuracaoService.ObterExibirCashbackAsync();
        DefinirExibirCashback(ativo && escolha != false);
    }

    private void DefinirExibirCashback(bool exibir)
    {
        var mudou = _exibirCashback != exibir;
        _exibirCashback = exibir;
        RaisePropertyChanged(nameof(CashbackPainelVisivel));
        UsarCashbackCommand.RaiseCanExecuteChanged();
        RemoverCashbackCommand.RaiseCanExecuteChanged();
        if (mudou && !exibir && _cashbackReservaId is not null)
            _ = LiberarCashbackAsync(cancelarRemoto: true);
    }

    private async Task ConsultarCashbackAsync()
    {
        if (!_exibirCashback || _clienteId is not Guid cliente)
            return;

        try
        {
            var simulacao = await _cashback.SimularAsync(cliente, CartTotal, DiscountAmount, SurchargeAmount, 0);
            var carteira = await _cashback.ConsultarAsync(cliente);
            if (carteira is null || simulacao is null)
            {
                DefinirCashbackTexto("Cashback indisponível", string.Empty);
                return;
            }

            var hora = carteira.ConsultadoEmUtc.ToLocalTime().ToString("HH:mm");
            var modo = simulacao.TratamentoFiscal == TratamentoFiscalCashback.Desconto
                ? "abate como desconto"
                : "compõe o total";
            DefinirCashbackTexto(
                $"Disponível {carteira.Disponivel:C} · pendente {carteira.Pendente:C} · {hora} · {modo}",
                simulacao.Previsto > 0 ? $"Previsão de cashback nesta compra: {simulacao.Previsto:C}" : string.Empty);
        }
        catch (Exception)
        {
            DefinirCashbackTexto("Cashback indisponível", string.Empty);
        }
    }

    private async Task UsarCashbackAsync()
    {
        if (_clienteId is not Guid cliente || _cashbackReservaId is not null)
            return;

        try
        {
            var simulacao = await _cashback.SimularAsync(cliente, CartTotal, DiscountAmount, SurchargeAmount, 0);
            if (simulacao is null)
            {
                StatusMessage = "Cashback indisponível.";
                return;
            }

            var pedido = decimal.TryParse(CashbackInformadoTexto, NumberStyles.Number, CultureInfo.CurrentCulture, out var informado)
                ? informado
                : simulacao.MaximoResgatavel;
            if (pedido <= 0)
            {
                StatusMessage = "Não há cashback disponível para esta venda.";
                return;
            }

            var reserva = await _cashback.ReservarAsync(Guid.NewGuid().ToString("N"), cliente, pedido, CartTotal, DiscountAmount, SurchargeAmount);
            if (reserva is null)
            {
                StatusMessage = "Cashback indisponível.";
                return;
            }

            _cashbackValor = reserva.Valor;
            _cashbackReservaId = reserva.Id;
            _cashbackTratamento = reserva.TratamentoFiscal;
            if (reserva.TratamentoFiscal == TratamentoFiscalCashback.Pagamento)
            {
                PaymentLines.Add(new PaymentLineViewModel
                {
                    FormaPagamentoId = FormaPagamento.IdCashback,
                    MethodLabel = "Cashback",
                    Amount = reserva.Valor,
                    ExternalReference = reserva.Id.ToString(),
                    IsCashback = true
                });
            }

            DefinirCashbackTexto($"Cashback reservado: {reserva.Valor:C}", string.Empty);
            var prevista = await _cashback.SimularAsync(cliente, CartTotal, DiscountAmount, SurchargeAmount, reserva.Valor);
            if (prevista is { Previsto: > 0 })
                DefinirCashbackTexto($"Cashback reservado: {reserva.Valor:C}", $"Previsão de cashback nesta compra: {prevista.Previsto:C}");
            RefreshCartTotals();
        }
        catch (Exception ex)
        {
            StatusMessage = ex.Message;
        }
    }

    private async Task LiberarCashbackAsync(bool cancelarRemoto)
    {
        var reserva = _cashbackReservaId;
        _cashbackReservaId = null;
        _cashbackValor = 0;
        _cashbackTratamento = null;
        var linha = PaymentLines.FirstOrDefault(item => item.IsCashback);
        if (linha is not null)
            PaymentLines.Remove(linha);
        RefreshCartTotals();
        UsarCashbackCommand.RaiseCanExecuteChanged();
        RemoverCashbackCommand.RaiseCanExecuteChanged();
        if (!cancelarRemoto || reserva is not Guid id)
            return;

        try
        {
            await _cashback.CancelarAsync(id);
        }
        catch (Exception)
        {
        }
    }

    private void DefinirCashbackTexto(string texto, string previsao)
    {
        _cashbackTexto = texto;
        _cashbackPrevisao = previsao;
        RaisePropertyChanged(nameof(CashbackTexto));
        RaisePropertyChanged(nameof(CashbackPrevisao));
        UsarCashbackCommand.RaiseCanExecuteChanged();
        RemoverCashbackCommand.RaiseCanExecuteChanged();
    }

    /// <summary>
    /// Notifica totais, restante, troco e o estado dos comandos de pagamento.
    /// </summary>
    private void RaisePaymentFacts()
    {
        RaisePropertyChanged(nameof(PayableTotal));
        RaisePropertyChanged(nameof(PayableTotalLabel));
        RaisePropertyChanged(nameof(PaymentPaid));
        RaisePropertyChanged(nameof(PaymentPaidLabel));
        RaisePropertyChanged(nameof(PaymentRemaining));
        RaisePropertyChanged(nameof(PaymentRemainingLabel));
        RaisePropertyChanged(nameof(PaymentBalanceLabel));
        RaisePropertyChanged(nameof(CashbackTexto));
        RaisePropertyChanged(nameof(CashbackPrevisao));
        RaisePropertyChanged(nameof(DiscountAuthVisibility));
        RaisePaymentCommandStates();
    }

    /// <summary>
    /// Recalcula o total do carrinho e os valores derivados do pagamento.
    /// </summary>
    private void RefreshCartTotals()
    {
        if (_discountAmount > CartTotal)
            DiscountAmount = CartTotal;
        RaisePropertyChanged(nameof(CartTotal));
        RaisePropertyChanged(nameof(CartTotalLabel));
        RaisePropertyChanged(nameof(CartCountLabel));
        RaisePaymentFacts();
        StartPaymentCommand.RaiseCanExecuteChanged();
        ClearCartCommand.RaiseCanExecuteChanged();
    }

    /// <summary>
    /// Carrega o texto do ticket e abre o painel de visualização.
    /// </summary>
    private async Task ShowTicketAsync(Guid saleId, bool isReprint)
    {
        var ticket = await _ticketService.GetTicketAsync(saleId, isReprint);
        _currentTicketSaleId = ticket.SaleId;
        var titulo = ticket.TemCupomFiscal ? "NFC-e" : "Ticket";
        TicketPanelTitle = isReprint ? $"Reimpressão · {titulo} {ticket.TicketNumber}" : $"{titulo} · {ticket.TicketNumber}";
        TicketPreviewText = _ticketService.Format(ticket);
        TicketQrImage = string.IsNullOrWhiteSpace(ticket.QrCode) ? null : QrCodeImagem.ParaTela(ticket.QrCode);
        ShowReprintPanel = false;
        ShowTicketPanel = true;
        PrintTicketCommand.RaiseCanExecuteChanged();
        LastTicketInfo = $"Ticket {ticket.TicketNumber} · {ticket.Total:C}";
    }

    /// <summary>
    /// Fecha o painel do ticket e libera a impressão.
    /// </summary>
    private void CloseTicketPanel()
    {
        ShowTicketPanel = false;
        _currentTicketSaleId = null;
        TicketPreviewText = string.Empty;
        TicketQrImage = null;
        PrintTicketCommand.RaiseCanExecuteChanged();
    }

    /// <summary>
    /// Imprime a guia na mesma bobina quando a entrega foi gravada e a opção está ligada.
    /// Sem NFC-e, o ticket não fiscal sai antes.
    /// </summary>
    private async Task ImprimirGuiaEntregaAsync(PedidoRemoto? pedido, bool ticketNaoFiscal)
    {
        if (pedido is null || pedido.TipoEntrega != TipoEntregaPedido.Entrega)
            return;
        if (!await _configuracaoService.ObterImprimirGuiaEntregaAsync())
            return;

        try
        {
            if (ticketNaoFiscal && pedido.SaleId is Guid)
                await PrintCurrentTicketAsync();

            var dispatcher = System.Windows.Application.Current?.Dispatcher
                ?? throw new InvalidOperationException("A impressão precisa da interface do PDV.");
            if (ticketNaoFiscal && pedido.SaleId is null)
            {
                var ticket = TextoTicketNaoFiscal(pedido);
                await dispatcher.InvokeAsync(() => _bobina.Print($"Ticket {pedido.Numero}", ticket));
            }

            await ImprimirGuiaNaBobinaAsync(pedido);
        }
        catch (Exception ex)
        {
            StatusMessage = ex is DomainException
                ? ex.Message
                : $"A guia de entrega não saiu: {ex.Message}";
        }
    }

    private async Task ReimprimirPedidoAsync(PedidoRemoto pedido)
    {
        try
        {
            var atual = CadastroNaImpressao(pedido);
            if (pedido.Pagamento == SituacaoPagamentoPedido.Pago && pedido.SaleId is Guid venda)
                await _ticketService.PrintAsync(venda, isReprint: true);
            else
            {
                var texto = TextoTicketNaoFiscal(atual, reimpressao: true);
                var dispatcher = System.Windows.Application.Current?.Dispatcher
                    ?? throw new InvalidOperationException("A impressão precisa da interface do PDV.");
                await dispatcher.InvokeAsync(() => _bobina.Print($"Ticket {pedido.Numero}", texto));
            }

            if (pedido.TipoEntrega == TipoEntregaPedido.Entrega)
                await ImprimirGuiaNaBobinaAsync(atual);

            StatusMessage = $"Pedido {pedido.Numero} reimpresso.";
        }
        catch (Exception ex)
        {
            StatusMessage = ex is DomainException
                ? ex.Message
                : $"O pedido não foi reimpresso: {ex.Message}";
        }
    }

    private PedidoRemoto CadastroNaImpressao(PedidoRemoto pedido)
    {
        if (pedido.ClienteId is not Guid clienteId)
            return pedido;

        var cliente = _pessoaService.ObterCliente(clienteId);
        if (cliente is null)
            return pedido;

        var enderecos = (cliente.Enderecos ?? []).ToList();
        var escolhido = EscolhaEndereco.ParaPedido(enderecos, item => item.Entrega, item => item.Apelido);
        return new PedidoRemoto
        {
            Id = pedido.Id,
            LojaId = pedido.LojaId,
            Canal = pedido.Canal,
            NomePlataforma = pedido.NomePlataforma,
            IdExterno = pedido.IdExterno,
            Numero = pedido.Numero,
            Status = pedido.Status,
            TipoEntrega = pedido.TipoEntrega,
            ClienteId = pedido.ClienteId,
            ClienteNome = cliente.Nome,
            VendedorId = pedido.VendedorId,
            VendedorNome = pedido.VendedorNome,
            Telefone = cliente.Telefone,
            Endereco = escolhido?.Texto ?? pedido.Endereco,
            Observacao = pedido.Observacao,
            Subtotal = pedido.Subtotal,
            Desconto = pedido.Desconto,
            Acrescimo = pedido.Acrescimo,
            Total = pedido.Total,
            FormaPagamentoId = pedido.FormaPagamentoId,
            FormaPagamentoDescricao = pedido.FormaPagamentoDescricao,
            Pagamento = pedido.Pagamento,
            SaleId = pedido.SaleId,
            Ticket = pedido.Ticket,
            CashRegisterId = pedido.CashRegisterId,
            IndiceCiclo = pedido.IndiceCiclo,
            DiaCiclo = pedido.DiaCiclo,
            EnvioPendente = pedido.EnvioPendente,
            PendenteHub = pedido.PendenteHub,
            MotivoCancelamento = pedido.MotivoCancelamento,
            LevaMaquineta = pedido.LevaMaquineta,
            MomentoPix = pedido.MomentoPix,
            CobrancaPix = pedido.CobrancaPix,
            ReferenciaPix = pedido.ReferenciaPix,
            CriadoEm = pedido.CriadoEm,
            FinalizadoEm = pedido.FinalizadoEm,
            UpdatedAt = pedido.UpdatedAt,
            Itens = pedido.Itens
        };
    }

    private async Task ImprimirGuiaNaBobinaAsync(PedidoRemoto pedido)
    {
        var guia = GuiaEntrega.Formatar(pedido);
        var dispatcher = System.Windows.Application.Current?.Dispatcher
            ?? throw new InvalidOperationException("A impressão precisa da interface do PDV.");
        await dispatcher.InvokeAsync(() =>
            _bobina.Print($"Guia {pedido.Numero}", guia, colunas: GuiaEntrega.Largura, fonteMaximaPt: 16f));
    }

    private string TextoTicketNaoFiscal(PedidoRemoto pedido, bool reimpressao = false)
    {
        var loja = _session.CurrentStore;
        var itens = pedido.Itens.Select(item => new TicketItemDto(
            item.ProductName,
            item.ProductSku,
            item.Quantity,
            item.UnitPrice,
            item.DiscountAmount,
            decimal.Round(item.Quantity * item.UnitPrice - item.DiscountAmount, 2))).ToList();
        var descontoItens = pedido.Itens.Sum(item => item.DiscountAmount);
        var ticket = new TicketDto(
            Guid.Empty,
            string.IsNullOrWhiteSpace(pedido.Numero) ? "—" : pedido.Numero.Trim(),
            loja?.Name ?? "AcaiPos",
            loja?.Code ?? "LOJA",
            loja?.Name ?? "Loja",
            _session.CurrentTerminal?.Code ?? "PDV",
            string.IsNullOrWhiteSpace(OperatorName) ? "—" : OperatorName,
            pedido.CriadoEm == default ? DateTime.UtcNow : pedido.CriadoEm,
            SaleStatus.Completed,
            itens.Sum(item => item.Subtotal),
            Math.Max(0, pedido.Desconto - descontoItens),
            pedido.Acrescimo,
            pedido.Total,
            0m,
            itens,
            [],
            reimpressao,
            ClienteNome: pedido.ClienteNome,
            VendedorNome: pedido.VendedorNome);
        return new TextTicketFormatter().Format(ticket);
    }

    /// <summary>
    /// Envia o ticket aberto para a impressora, como original ou reimpressão.
    /// </summary>
    private async Task PrintCurrentTicketAsync()
    {
        if (!_currentTicketSaleId.HasValue)
            return;

        try
        {
            var isReprint = TicketPanelTitle.StartsWith("Reimpressão", StringComparison.OrdinalIgnoreCase);
            await _ticketService.PrintAsync(_currentTicketSaleId.Value, isReprint);
            StatusMessage = isReprint
                ? "Ticket reimpresso."
                : "Ticket enviado para impressão.";
        }
        catch (DomainException ex)
        {
            StatusMessage = ex.Message;
        }
        catch (Exception ex)
        {
            StatusMessage = $"Falha na impressão: {ex.Message}";
        }
    }

    /// <summary>
    /// Lista os tickets de hoje e abre o painel de reimpressão.
    /// </summary>
    private async Task OpenReprintPanelAsync()
    {
        ShowCashMenu = false;
        TodayTickets.Clear();
        foreach (var ticket in await _ticketService.GetTodayTicketsAsync())
            TodayTickets.Add(ticket);

        ShowTicketPanel = false;
        ShowCashMovementPanel = false;
        ShowCashClosePanel = false;
        ShowCashOpenPanel = false;
        PaymentPanelVisibility = "Collapsed";
        ShowReprintPanel = true;
        StatusMessage = TodayTickets.Count == 0
            ? "Nenhuma venda hoje para reimprimir."
            : $"{TodayTickets.Count} ticket(s) de hoje.";
    }

    /// <summary>
    /// Abre o ticket selecionado no modo de reimpressão.
    /// </summary>
    private async Task ViewTicketAsync(TicketDto? ticket)
    {
        if (ticket is null)
            return;

        await ShowTicketAsync(ticket.SaleId, isReprint: true);
    }

    /// <summary>
    /// Abre o ticket selecionado e envia a reimpressão.
    /// </summary>
    private async Task ReprintTicketAsync(TicketDto? ticket)
    {
        if (ticket is null)
            return;

        await ShowTicketAsync(ticket.SaleId, isReprint: true);
        await PrintCurrentTicketAsync();
    }
}

public sealed class FormaEntregaOpcao : ObservableObject
{
    private bool _selecionada;

    public FormaEntregaOpcao(PaymentMethodButtonViewModel forma)
    {
        Id = forma.Id;
        Descricao = forma.Descricao;
        ButtonBrush = forma.ButtonBrush;
    }

    public Guid Id { get; }
    public string Descricao { get; }
    public Brush ButtonBrush { get; }

    public bool Selecionada
    {
        get => _selecionada;
        set => SetProperty(ref _selecionada, value);
    }
}

public sealed class OpcaoEnderecoPedido
{
    public OpcaoEnderecoPedido(string rotulo, string texto, bool entrega)
    {
        Rotulo = rotulo;
        Texto = texto;
        Entrega = entrega;
    }

    public string Rotulo { get; }
    public string Texto { get; }
    public bool Entrega { get; }
}
