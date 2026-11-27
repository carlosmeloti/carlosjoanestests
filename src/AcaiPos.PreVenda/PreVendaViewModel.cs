using System.Collections.ObjectModel;
using System.Globalization;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Windows;
using System.Windows.Threading;
using AcaiPos.Application.Formatting;
using AcaiPos.Application.Sync;
using AcaiPos.Desktop.Behaviors;
using AcaiPos.Desktop.Printing;
using AcaiPos.Domain.Autorizacao;
using AcaiPos.Domain.Common;
using AcaiPos.Domain.Entities;
using AcaiPos.Domain.Enums;

namespace AcaiPos.PreVenda;

public sealed partial class PreVendaViewModel : ObservableObject
{
    private readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(15) };
    private readonly AjustesLocais _ajustes;
    private readonly List<ProdutoHub> _catalogo = [];
    private readonly HashSet<string> _permissoes = new(StringComparer.Ordinal);
    private readonly SpoolerTextPrinter _impressora = new();
    private Guid? _orcamentoId;
    private Guid? _clienteId;
    private string? _clienteNome;
    private Guid? _vendedorId;
    private string? _vendedorNome;
    private Guid? _formaId;
    private string? _formaNome;
    private Guid? _categoriaId;
    private bool _autenticado;
    private string _username = string.Empty;
    private string _pin = string.Empty;
    private string _operador = string.Empty;
    private string _statusMessage = "Entre com seu usuário e PIN para começar.";
    private string _tela = "Sale";
    private string _busca = string.Empty;
    private bool _sugestoesAbertas;
    private int _sugestaoIndice = -1;
    private bool _fechamentoAberto;
    private bool _cupomAberto;
    private string _cupomTexto = string.Empty;
    private CotacaoLinha? _cotacaoSelecionada;
    private bool _navRecolhida;
    private DateTime _dataDe = DateTime.Today;
    private DateTime _dataAte = DateTime.Today;

    public PreVendaViewModel()
    {
        _ajustes = AjustesLocais.Ler();
        FloatingKeyboards.SetEnabled(_ajustes.Touchscreen);
        Pessoas = new PessoaPainel(this);
        Categories = [];
        Products = [];
        Sugestoes = [];
        Cart = [];
        Formas = [];
        Cotacoes = [];

        LoginCommand = new RelayCommand(async _ => await EntrarAsync(), _ => !IsAuthenticated);
        LogoutCommand = new RelayCommand(_ => Sair(), _ => IsAuthenticated);
        AppendPinCommand = new RelayCommand(p => AppendPin(p as string));
        BackspacePinCommand = new RelayCommand(_ => { if (Pin.Length > 0) Pin = Pin[..^1]; });
        ClearPinCommand = new RelayCommand(_ => Pin = string.Empty);
        GoToSaleCommand = new RelayCommand(_ => Tela = "Sale");
        GoToQuotesCommand = new RelayCommand(async _ => await AbrirCotacoesAsync());
        GoToOrdersCommand = new RelayCommand(async _ => await AbrirPedidosAsync());
        GoToSettingsCommand = new RelayCommand(_ => Tela = "Settings");
        ToggleNavCommand = new RelayCommand(_ => NavRecolhida = !NavRecolhida);
        SelectCategoryCommand = new RelayCommand(p => SelecionarCategoria(p is Guid id ? id : Guid.Empty));
        AddProductCommand = new RelayCommand(p => Adicionar(p as ProdutoHub));
        SearchOrBarcodeCommand = new RelayCommand(_ => BuscarOuCodigo());
        AcceptSuggestionCommand = new RelayCommand(p => Adicionar(p as ProdutoHub));
        MoveSuggestionCommand = new RelayCommand(MoverSugestao);
        DismissSuggestionsCommand = new RelayCommand(_ => SugestoesAbertas = false);
        IncreaseItemCommand = new RelayCommand(p => AlterarQuantidade(p as LinhaCarrinho, 1));
        DecreaseItemCommand = new RelayCommand(p => AlterarQuantidade(p as LinhaCarrinho, -1));
        RemoveItemCommand = new RelayCommand(p => Remover(p as LinhaCarrinho));
        BeginEditQuantityCommand = new RelayCommand(p => ComecarQuantidade(p as LinhaCarrinho));
        CommitQuantityCommand = new RelayCommand(p => ConfirmarQuantidade(p as LinhaCarrinho));
        CancelQuantityEditCommand = new RelayCommand(p => CancelarQuantidade(p as LinhaCarrinho));
        BeginEditPriceCommand = new RelayCommand(p => ComecarPreco(p as LinhaCarrinho));
        CommitPriceCommand = new RelayCommand(p => ConfirmarPreco(p as LinhaCarrinho));
        CancelPriceEditCommand = new RelayCommand(p => CancelarPreco(p as LinhaCarrinho));
        BeginEditDiscountCommand = new RelayCommand(p => ComecarDesconto(p as LinhaCarrinho));
        CommitDiscountCommand = new RelayCommand(p => ConfirmarDesconto(p as LinhaCarrinho));
        CancelDiscountEditCommand = new RelayCommand(p => CancelarDesconto(p as LinhaCarrinho));
        DiscountMoneyModeCommand = new RelayCommand(p => DefinirModoDesconto(p as LinhaCarrinho, false));
        DiscountPercentModeCommand = new RelayCommand(p => DefinirModoDesconto(p as LinhaCarrinho, true));
        ClearCartCommand = new RelayCommand(_ => LimparCarrinho(), _ => Cart.Count > 0 || _clienteId is not null || _vendedorId is not null);
        AbrirClienteCommand = new RelayCommand(_ => Pessoas.AbrirCliente());
        AbrirVendedorCommand = new RelayCommand(_ => Pessoas.AbrirVendedor());
        FinalizarCommand = new RelayCommand(_ => AbrirFechamento(), _ => Cart.Count > 0);
        SelectFormaCommand = new RelayCommand(p =>
        {
            if (p is FormaHub forma)
            {
                _formaId = forma.Id;
                _formaNome = forma.Descricao;
                RaisePropertyChanged(nameof(FormaSelecionadaId));
                RaisePropertyChanged(nameof(FormaSelecionadaTexto));
                RaisePropertyChanged(nameof(FormaSelecionadaTexto));
            }
        });
        GravarCommand = new RelayCommand(async _ => await GravarAsync());
        GravarPedidoCommand = new RelayCommand(_ => AbrirPainelPedido(), _ => Cart.Count > 0);
        CancelarPainelPedidoCommand = new RelayCommand(_ => PedidoPainelAberto = false);
        ConfirmarPedidoPreVendaCommand = new RelayCommand(async _ => await GravarPedidoAsync());
        AtualizarPedidosCommand = new RelayCommand(async _ => await CarregarPedidosAsync());
        PaginaPedidoAnteriorCommand = new RelayCommand(_ => MudarPaginaPedido(-1), _ => _paginaPedido > 0);
        PaginaPedidoProximaCommand = new RelayCommand(_ => MudarPaginaPedido(1), _ => (_paginaPedido + 1) * 20 < _pedidosFiltrados.Count);
        IrPedidoCommand = new RelayCommand(async _ => await IrPedidoAsync(), _ => PodeConfirmarDestinoPedido());
        CancelarPedidoCommand = new RelayCommand(async _ => await CancelarPedidoAsync(), _ => PodeCancelarPedido());
        RecolherFiltrosPedidoCommand = new RelayCommand(_ => FiltrosPedidoVisiveis = !FiltrosPedidoVisiveis);
        LimparFiltrosPedidoCommand = new RelayCommand(_ => LimparFiltrosPedido());
        FecharDetalhePedidoCommand = new RelayCommand(_ => PedidoSelecionado = null);
        DetalhePedidoCommand = new RelayCommand(p => AbrirDetalhePedido(p as LinhaPedidoPreVenda));
        AlterarPedidoCommand = new RelayCommand(
            p => AlterarPedido(p as LinhaPedidoPreVenda),
            p => p is LinhaPedidoPreVenda linha ? linha.PodeAlterar : PedidoSelecionado is { PodeAlterar: true });
        GravarAlteracoesPedidoCommand = new RelayCommand(async _ => await GravarAlteracoesPedidoAsync(), _ => _pedidoEmAlteracao is not null && Cart.Count > 0);
        CancelarAlteracaoPedidoCommand = new RelayCommand(async _ => await CancelarAlteracaoPedidoAsync(), _ => _pedidoEmAlteracao is not null);
        InformarFormaPedidoCommand = new RelayCommand(async _ => await InformarFormaPedidoAsync(), _ => PedidoSelecionado is not null);
        CancelarFechamentoCommand = new RelayCommand(_ => FechamentoAberto = false);
        ImprimirCommand = new RelayCommand(_ => Imprimir(CupomTexto));
        FecharCupomCommand = new RelayCommand(_ => CupomAberto = false);
        ResgatarCommand = new RelayCommand(_ => Resgatar(), _ => CotacaoSelecionada is not null);
        ImprimirCotacaoCommand = new RelayCommand(_ =>
        {
            if (CotacaoSelecionada is null)
                return;
            CupomTexto = OrcamentoTexto.Montar(CotacaoSelecionada.Origem);
            CupomAberto = true;
        }, _ => CotacaoSelecionada is not null);
        _pedidosRelogio.Tick += async (_, _) => await CarregarPedidosAsync();
        AtualizarTrilha();
    }

    public PessoaPainel Pessoas { get; }
    public ObservableCollection<ChipCategoria> Categories { get; }
    public ObservableCollection<ProdutoHub> Products { get; }
    public ObservableCollection<ProdutoHub> Sugestoes { get; }
    public ObservableCollection<LinhaCarrinho> Cart { get; }
    public ObservableCollection<FormaHub> Formas { get; }
    public ObservableCollection<CotacaoLinha> Cotacoes { get; }

    public RelayCommand LoginCommand { get; }
    public RelayCommand LogoutCommand { get; }
    public RelayCommand AppendPinCommand { get; }
    public RelayCommand BackspacePinCommand { get; }
    public RelayCommand ClearPinCommand { get; }
    public RelayCommand GoToSaleCommand { get; }
    public RelayCommand GoToQuotesCommand { get; }
    public RelayCommand GoToOrdersCommand { get; }
    public RelayCommand GoToSettingsCommand { get; }
    public RelayCommand ToggleNavCommand { get; }
    public RelayCommand SelectCategoryCommand { get; }
    public RelayCommand AddProductCommand { get; }
    public RelayCommand SearchOrBarcodeCommand { get; }
    public RelayCommand AcceptSuggestionCommand { get; }
    public RelayCommand MoveSuggestionCommand { get; }
    public RelayCommand DismissSuggestionsCommand { get; }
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
    public RelayCommand AbrirClienteCommand { get; }
    public RelayCommand AbrirVendedorCommand { get; }
    public RelayCommand FinalizarCommand { get; }
    public RelayCommand SelectFormaCommand { get; }
    public RelayCommand GravarCommand { get; }
    public RelayCommand GravarPedidoCommand { get; }
    public RelayCommand CancelarPainelPedidoCommand { get; }
    public RelayCommand ConfirmarPedidoPreVendaCommand { get; }
    public RelayCommand AtualizarPedidosCommand { get; }
    public RelayCommand PaginaPedidoAnteriorCommand { get; }
    public RelayCommand PaginaPedidoProximaCommand { get; }
    public RelayCommand IrPedidoCommand { get; }
    public RelayCommand RecolherFiltrosPedidoCommand { get; }
    public RelayCommand LimparFiltrosPedidoCommand { get; }
    public RelayCommand FecharDetalhePedidoCommand { get; }
    public RelayCommand DetalhePedidoCommand { get; }
    public RelayCommand AlterarPedidoCommand { get; }
    public RelayCommand GravarAlteracoesPedidoCommand { get; }
    public RelayCommand CancelarAlteracaoPedidoCommand { get; }
    public RelayCommand CancelarPedidoCommand { get; }
    public RelayCommand InformarFormaPedidoCommand { get; }
    public RelayCommand CancelarFechamentoCommand { get; }
    public RelayCommand ImprimirCommand { get; }
    public RelayCommand FecharCupomCommand { get; }
    public RelayCommand ResgatarCommand { get; }
    public RelayCommand ImprimirCotacaoCommand { get; }

    public bool IsAuthenticated
    {
        get => _autenticado;
        private set
        {
            if (!SetProperty(ref _autenticado, value))
                return;
            RaisePropertyChanged(nameof(LoginVisibility));
            RaisePropertyChanged(nameof(WorkspaceVisibility));
            LoginCommand.RaiseCanExecuteChanged();
            LogoutCommand.RaiseCanExecuteChanged();
        }
    }

    public string LoginVisibility => IsAuthenticated ? "Collapsed" : "Visible";
    public string WorkspaceVisibility => IsAuthenticated ? "Visible" : "Collapsed";
    public bool IsSaleScreen => Tela == "Sale";
    public bool IsQuotesScreen => Tela == "Quotes";
    public bool IsOrdersScreen => Tela == "Orders";
    public bool IsSettingsScreen => Tela == "Settings";
    public string SaleScreenVisibility => IsSaleScreen ? "Visible" : "Collapsed";
    public string QuotesScreenVisibility => IsQuotesScreen ? "Visible" : "Collapsed";
    public string OrdersScreenVisibility => IsOrdersScreen ? "Visible" : "Collapsed";
    public string SettingsScreenVisibility => IsSettingsScreen ? "Visible" : "Collapsed";
    public double NavRailWidth => NavRecolhida ? 84 : 240;
    public string NavLabelVisibility => NavRecolhida ? "Collapsed" : "Visible";
    public string NavToggleGlyph => NavRecolhida ? "\uE76C" : "\uE76B";
    public string ClienteBotao => string.IsNullOrWhiteSpace(_clienteNome) ? "Cliente" : _clienteNome!;
    public string VendedorBotao => string.IsNullOrWhiteSpace(_vendedorNome) ? "Vendedor" : _vendedorNome!;
    public string CartCountLabel => Cart.Count == 1 ? "1 item" : $"{Cart.Count} itens";
    public string CartTotalLabel => Cart.Sum(item => item.Subtotal).ToString("C");
    public Guid FormaSelecionadaId => _formaId ?? Guid.Empty;
    public string FormaSelecionadaTexto => string.IsNullOrWhiteSpace(_formaNome) ? "Nenhuma forma selecionada" : _formaNome!;
    public string OperadorLabel => string.IsNullOrWhiteSpace(_operador) ? "Cotação" : _operador;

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

    public DateTime DataDe
    {
        get => _dataDe;
        set => DefinirPeriodo(ref _dataDe, value, nameof(DataDe));
    }

    public DateTime DataAte
    {
        get => _dataAte;
        set => DefinirPeriodo(ref _dataAte, value, nameof(DataAte));
    }

    public string Tela
    {
        get => _tela;
        private set
        {
            if (!SetProperty(ref _tela, value))
                return;
            RaisePropertyChanged(nameof(IsSaleScreen));
            RaisePropertyChanged(nameof(IsQuotesScreen));
            RaisePropertyChanged(nameof(IsOrdersScreen));
            RaisePropertyChanged(nameof(IsSettingsScreen));
            RaisePropertyChanged(nameof(SaleScreenVisibility));
            RaisePropertyChanged(nameof(QuotesScreenVisibility));
            RaisePropertyChanged(nameof(OrdersScreenVisibility));
            RaisePropertyChanged(nameof(SettingsScreenVisibility));
            if (value == "Orders" && !_pedidosRelogio.IsEnabled)
                _pedidosRelogio.Start();
        }
    }

    public bool NavRecolhida
    {
        get => _navRecolhida;
        set
        {
            if (!SetProperty(ref _navRecolhida, value))
                return;
            RaisePropertyChanged(nameof(NavRailWidth));
            RaisePropertyChanged(nameof(NavLabelVisibility));
            RaisePropertyChanged(nameof(NavToggleGlyph));
        }
    }

    public string SearchText
    {
        get => _busca;
        set
        {
            if (!SetProperty(ref _busca, value))
                return;
            AtualizarBusca();
        }
    }

    public bool SugestoesAbertas
    {
        get => _sugestoesAbertas;
        private set => SetProperty(ref _sugestoesAbertas, value);
    }

    public int SuggestionIndex
    {
        get => _sugestaoIndice;
        set => SetProperty(ref _sugestaoIndice, value);
    }

    public bool FechamentoAberto
    {
        get => _fechamentoAberto;
        private set => SetProperty(ref _fechamentoAberto, value);
    }

    public bool CupomAberto
    {
        get => _cupomAberto;
        private set => SetProperty(ref _cupomAberto, value);
    }

    public string CupomTexto
    {
        get => _cupomTexto;
        private set => SetProperty(ref _cupomTexto, value);
    }

    public CotacaoLinha? CotacaoSelecionada
    {
        get => _cotacaoSelecionada;
        set
        {
            if (!SetProperty(ref _cotacaoSelecionada, value))
                return;
            ResgatarCommand.RaiseCanExecuteChanged();
            ImprimirCotacaoCommand.RaiseCanExecuteChanged();
            RaisePropertyChanged(nameof(TemCotacaoSelecionada));
        }
    }

    public bool TemCotacaoSelecionada => CotacaoSelecionada is not null;

    public string EnderecoHub
    {
        get => _ajustes.Endereco;
        set
        {
            if (_ajustes.Endereco == value)
                return;
            _ajustes.Endereco = value;
            _ajustes.Gravar();
            RaisePropertyChanged();
        }
    }

    public bool ExibirBlocosProdutos
    {
        get => _ajustes.ExibirBlocosProdutos;
        set
        {
            if (_ajustes.ExibirBlocosProdutos == value)
                return;
            _ajustes.ExibirBlocosProdutos = value;
            _ajustes.Gravar();
            RaisePropertyChanged();
            AplicarCatalogo();
        }
    }

    public IReadOnlyList<int> OpcoesBlocosPorLinha { get; } = [1, 2, 3, 4, 5, 6, 7, 8];

    public bool FotoEsquerda
    {
        get => _ajustes.LerPosicao() == PosicaoFotoBloco.Esquerda;
        set
        {
            if (value)
                DefinirPosicaoFoto(PosicaoFotoBloco.Esquerda);
        }
    }

    public bool FotoAcima
    {
        get => _ajustes.LerPosicao() == PosicaoFotoBloco.Acima;
        set
        {
            if (value)
                DefinirPosicaoFoto(PosicaoFotoBloco.Acima);
        }
    }

    public bool FotoDireita
    {
        get => _ajustes.LerPosicao() == PosicaoFotoBloco.Direita;
        set
        {
            if (value)
                DefinirPosicaoFoto(PosicaoFotoBloco.Direita);
        }
    }

    public int BlocosPorLinha
    {
        get => _ajustes.BlocosPorLinha is < 1 or > 8 ? 4 : _ajustes.BlocosPorLinha;
        set
        {
            var colunas = value is < 1 or > 8 ? 4 : value;
            if (_ajustes.BlocosPorLinha == colunas)
                return;
            _ajustes.BlocosPorLinha = colunas;
            _ajustes.Gravar();
            RaisePropertyChanged();
            RaisePropertyChanged(nameof(BlocoAlto));
        }
    }

    public bool BlocoAlto =>
        BlocosPorLinha == 1 && _ajustes.LerPosicao() is PosicaoFotoBloco.Esquerda or PosicaoFotoBloco.Direita;

    private void DefinirPosicaoFoto(PosicaoFotoBloco posicao)
    {
        if (_ajustes.LerPosicao() == posicao && _ajustes.PosicaoFoto is not null)
            return;

        _ajustes.GravarPosicao(posicao);
        _ajustes.Gravar();
        RaisePropertyChanged(nameof(FotoEsquerda));
        RaisePropertyChanged(nameof(FotoAcima));
        RaisePropertyChanged(nameof(FotoDireita));
        RaisePropertyChanged(nameof(BlocoAlto));
    }

    public bool ExibirListaCompleta
    {
        get => _ajustes.ExibirListaCompleta;
        set
        {
            if (_ajustes.ExibirListaCompleta == value)
                return;
            _ajustes.ExibirListaCompleta = value;
            _ajustes.Gravar();
            RaisePropertyChanged();
            if (!ExibirBlocosProdutos)
                AplicarLista();
        }
    }

    public bool ExibirCategorias
    {
        get => _ajustes.ExibirCategorias;
        set
        {
            if (_ajustes.ExibirCategorias == value)
                return;
            _ajustes.ExibirCategorias = value;
            _ajustes.Gravar();
            RaisePropertyChanged();
            if (!value)
                _categoriaId = null;
            AplicarCatalogo();
        }
    }

    public bool ExibirPessoasEmLinhas
    {
        get => _ajustes.ExibirPessoasEmLinhas;
        set
        {
            if (_ajustes.ExibirPessoasEmLinhas == value)
                return;
            _ajustes.ExibirPessoasEmLinhas = value;
            _ajustes.Gravar();
            RaisePropertyChanged();
        }
    }

    public bool ExibirFormaPagamento
    {
        get => _ajustes.ExibirFormaPagamento;
        set
        {
            if (_ajustes.ExibirFormaPagamento == value)
                return;
            _ajustes.ExibirFormaPagamento = value;
            _ajustes.Gravar();
            RaisePropertyChanged();
        }
    }

    public bool CarrinhoEmGrade
    {
        get => _ajustes.CarrinhoEmGrade;
        set
        {
            if (_ajustes.CarrinhoEmGrade == value)
                return;
            _ajustes.CarrinhoEmGrade = value;
            _ajustes.Gravar();
            RaisePropertyChanged();
        }
    }

    public bool PermitirPrecoItem
    {
        get => _ajustes.PermitirPrecoItem;
        set
        {
            if (_ajustes.PermitirPrecoItem == value)
                return;
            _ajustes.PermitirPrecoItem = value;
            _ajustes.Gravar();
            RaisePropertyChanged();
            AplicarEdicaoLinhas();
        }
    }

    public bool PermitirDescontoItem
    {
        get => _ajustes.PermitirDescontoItem;
        set
        {
            if (_ajustes.PermitirDescontoItem == value)
                return;
            _ajustes.PermitirDescontoItem = value;
            _ajustes.Gravar();
            RaisePropertyChanged();
            AplicarEdicaoLinhas();
        }
    }

    public bool Touchscreen
    {
        get => _ajustes.Touchscreen;
        set
        {
            if (_ajustes.Touchscreen == value)
                return;
            _ajustes.Touchscreen = value;
            _ajustes.Gravar();
            FloatingKeyboards.SetEnabled(value);
            RaisePropertyChanged();
            RaisePropertyChanged(nameof(DispositivosPadrao));
        }
    }

    public bool DispositivosPadrao
    {
        get => !Touchscreen;
        set
        {
            if (value)
                Touchscreen = false;
        }
    }

    public void DefinirPessoa(bool cliente, Guid? id, string? nome)
    {
        if (cliente)
        {
            _clienteId = id;
            _clienteNome = nome;
            RaisePropertyChanged(nameof(ClienteBotao));
        }
        else
        {
            _vendedorId = id;
            _vendedorNome = nome;
            RaisePropertyChanged(nameof(VendedorBotao));
        }

        ClearCartCommand.RaiseCanExecuteChanged();
    }

    public async Task<PessoaRemota> GravarClienteAsync(PessoaRemota pedido)
    {
        using var resposta = await _http.PostAsJsonAsync($"{BaseUrl()}/api/clientes", pedido, JsonLote.Opcoes);
        if (!resposta.IsSuccessStatusCode)
            throw new InvalidOperationException(await LerMensagemAsync(resposta));

        var salva = await resposta.Content.ReadFromJsonAsync<PessoaRemota>(JsonLote.Opcoes)
            ?? throw new InvalidOperationException("Cliente não voltou do hub.");
        await CarregarPessoasAsync();
        return salva;
    }

    private async Task EntrarAsync()
    {
        try
        {
            using var resposta = await _http.PostAsJsonAsync(
                $"{BaseUrl()}/api/sessao",
                new SessaoPedido { Username = Username, Pin = Pin },
                JsonLote.Opcoes);
            if (!resposta.IsSuccessStatusCode)
            {
                StatusMessage = await LerMensagemAsync(resposta);
                return;
            }

            var sessao = await resposta.Content.ReadFromJsonAsync<SessaoHub>(JsonLote.Opcoes);
            _permissoes.Clear();
            foreach (var permissao in sessao?.Permissoes ?? [])
                _permissoes.Add(permissao);
            AplicarEdicaoLinhas();
            _operador = sessao?.Nome ?? Username;
            RaisePropertyChanged(nameof(OperadorLabel));
            Pin = string.Empty;
            IsAuthenticated = true;
            Tela = "Sale";
            await CarregarTudoAsync();
            if (!_pedidosRelogio.IsEnabled)
                _pedidosRelogio.Start();
            StatusMessage = "Catálogo pronto.";
        }
        catch (Exception ex)
        {
            StatusMessage = ex.Message;
        }
    }

    private void Sair()
    {
        _pedidosRelogio.Stop();
        IsAuthenticated = false;
        _permissoes.Clear();
        LimparCarrinho();
        Products.Clear();
        Categories.Clear();
        Cotacoes.Clear();
        StatusMessage = "Sessão encerrada.";
    }

    private void AppendPin(string? digito)
    {
        if (string.IsNullOrEmpty(digito) || Pin.Length >= 8)
            return;
        Pin += digito;
    }

    private async Task CarregarTudoAsync()
    {
        var baseUrl = BaseUrl();
        var catalogo = await _http.GetFromJsonAsync<CatalogoHub>($"{baseUrl}/api/catalogo", JsonLote.Opcoes);
        var clientes = await _http.GetFromJsonAsync<PessoasRecebidas>($"{baseUrl}/api/clientes", JsonLote.Opcoes);
        var vendedores = await _http.GetFromJsonAsync<PessoasRecebidas>($"{baseUrl}/api/vendedores", JsonLote.Opcoes);
        _catalogo.Clear();
        _catalogo.AddRange(catalogo?.Produtos ?? []);
        Formas.Clear();
        foreach (var forma in catalogo?.FormasPagamento ?? [])
            Formas.Add(forma);
        MontarCategorias(catalogo?.Categorias ?? []);
        Pessoas.DefinirFontes(clientes?.Pessoas ?? [], vendedores?.Pessoas ?? []);
        _pessoasCliente = clientes?.Pessoas ?? [];
        _pessoasVendedor = vendedores?.Pessoas ?? [];
        AplicarCatalogo();
    }

    private List<PessoaRemota> _pessoasCliente = [];
    private List<PessoaRemota> _pessoasVendedor = [];

    private async Task CarregarPessoasAsync()
    {
        var baseUrl = BaseUrl();
        var clientes = await _http.GetFromJsonAsync<PessoasRecebidas>($"{baseUrl}/api/clientes", JsonLote.Opcoes);
        var vendedores = await _http.GetFromJsonAsync<PessoasRecebidas>($"{baseUrl}/api/vendedores", JsonLote.Opcoes);
        _pessoasCliente = clientes?.Pessoas ?? [];
        _pessoasVendedor = vendedores?.Pessoas ?? [];
        Pessoas.DefinirFontes(_pessoasCliente, _pessoasVendedor);
    }

    private void MontarCategorias(List<CategoriaHub> categorias)
    {
        Categories.Clear();
        Categories.Add(new ChipCategoria { Id = Guid.Empty, Name = "Todos", IsSelected = true });
        foreach (var categoria in categorias.Where(item => item.IsActive).OrderBy(item => item.SortOrder).ThenBy(item => item.Name))
            Categories.Add(new ChipCategoria { Id = categoria.Id, Name = categoria.Name });

        _categoriaId = null;
        if (ExibirCategorias)
        {
            var padrao = categorias.FirstOrDefault(item => item.IsDefault && item.IsActive);
            if (padrao is not null)
                SelecionarCategoria(padrao.Id);
        }
    }

    private void SelecionarCategoria(Guid id)
    {
        _categoriaId = id == Guid.Empty ? null : id;
        foreach (var chip in Categories)
            chip.IsSelected = chip.Id == id;
        AplicarCatalogo();
    }

    private void AplicarCatalogo()
    {
        var consulta = Filtrar(_categoriaId, ExibirBlocosProdutos ? null : SearchText);
        Products.Clear();
        foreach (var produto in consulta)
            Products.Add(produto);
        AtualizarBusca();
    }

    private void AtualizarBusca()
    {
        if (!ExibirBlocosProdutos)
        {
            SugestoesAbertas = false;
            AplicarLista();
            return;
        }

        if (SearchText.Trim().Length < 3)
        {
            Sugestoes.Clear();
            SugestoesAbertas = false;
            return;
        }

        Sugestoes.Clear();
        foreach (var produto in Filtrar(_categoriaId, SearchText).Take(12))
            Sugestoes.Add(produto);
        SuggestionIndex = Sugestoes.Count == 0 ? -1 : 0;
        SugestoesAbertas = true;
    }

    private void AplicarLista()
    {
        var termo = SearchText.Trim();
        var consulta = ExibirListaCompleta || termo.Length >= 3
            ? Filtrar(ExibirCategorias ? _categoriaId : null, termo)
            : [];
        Products.Clear();
        foreach (var produto in consulta)
            Products.Add(produto);
        SuggestionIndex = -1;
    }

    private void MoverSugestao(object? parameter)
    {
        if (parameter is not string texto || !int.TryParse(texto, out var delta) || delta == 0)
            return;

        if (!ExibirBlocosProdutos)
        {
            if (Products.Count == 0 || (delta < 0 && SuggestionIndex < 0))
                return;

            if (SuggestionIndex < 0)
            {
                SuggestionIndex = 0;
                return;
            }

            var proximo = SuggestionIndex + (delta > 0 ? 1 : -1);
            if (proximo < 0)
                SuggestionIndex = -1;
            else if (proximo >= Products.Count)
                SuggestionIndex = Products.Count - 1;
            else
                SuggestionIndex = proximo;
            return;
        }

        if (!SugestoesAbertas || Sugestoes.Count == 0)
            return;

        SuggestionIndex = Math.Clamp(SuggestionIndex + delta, 0, Sugestoes.Count - 1);
    }

    private IEnumerable<ProdutoHub> Filtrar(Guid? categoria, string? termo)
    {
        IEnumerable<ProdutoHub> consulta = _catalogo.Where(item => item.IsActive);
        if (ExibirCategorias && categoria is Guid id && id != Guid.Empty)
            consulta = consulta.Where(item => item.CategoryIds.Contains(id));
        if (!string.IsNullOrWhiteSpace(termo))
        {
            var texto = termo.Trim();
            consulta = consulta.Where(item =>
                item.Name.Contains(texto, StringComparison.CurrentCultureIgnoreCase)
                || item.Sku.Contains(texto, StringComparison.CurrentCultureIgnoreCase)
                || (item.Barcode?.Contains(texto, StringComparison.OrdinalIgnoreCase) ?? false));
        }

        return consulta.OrderBy(item => item.Name);
    }

    private void BuscarOuCodigo()
    {
        if (!ExibirBlocosProdutos && SuggestionIndex >= 0 && SuggestionIndex < Products.Count)
        {
            Adicionar(Products[SuggestionIndex]);
            return;
        }

        if (SugestoesAbertas && SuggestionIndex >= 0 && SuggestionIndex < Sugestoes.Count)
        {
            Adicionar(Sugestoes[SuggestionIndex]);
            return;
        }

        var texto = SearchText.Trim();
        var codigo = _catalogo.FirstOrDefault(item =>
            !string.IsNullOrWhiteSpace(item.Barcode)
            && string.Equals(item.Barcode, texto, StringComparison.OrdinalIgnoreCase));
        if (codigo is not null)
        {
            Adicionar(codigo);
            return;
        }

        if (!ExibirBlocosProdutos)
            AplicarLista();
        else
            StatusMessage = "Nenhum código de barras encontrado.";
    }

    private void Adicionar(ProdutoHub? produto)
    {
        if (produto is null)
            return;

        var existente = Cart.FirstOrDefault(item =>
            item.ProductId == produto.Id &&
            item.UnitPrice == produto.SalePrice &&
            !item.DescontoPercentual &&
            item.DiscountAmount == 0);
        if (existente is not null)
            existente.Quantity += 1;
        else
        {
            var linha = new LinhaCarrinho
            {
                ProductId = produto.Id,
                ProductName = produto.Name,
                ProductSku = produto.Sku,
                UnitPrice = produto.SalePrice,
                Quantity = 1
            };
            Marcar(linha);
            Cart.Add(linha);
        }

        SearchText = string.Empty;
        SugestoesAbertas = false;
        AtualizarCarrinho();
        StatusMessage = $"{produto.Name} adicionado.";
    }

    private void AlterarQuantidade(LinhaCarrinho? linha, decimal delta)
    {
        if (linha is null)
            return;
        if (linha.IsEditingQuantity)
            ConfirmarQuantidade(linha);
        if (linha.IsEditingPrice)
            ConfirmarPreco(linha);
        if (linha.IsEditingDiscount)
            ConfirmarDesconto(linha);
        if (!Cart.Contains(linha))
            return;

        var proxima = linha.Quantity + delta;
        if (proxima <= 0)
            Cart.Remove(linha);
        else
            linha.Quantity = proxima;
        AtualizarCarrinho();
    }

    private void ComecarQuantidade(LinhaCarrinho? linha)
    {
        if (linha is null)
            return;
        if (linha.IsEditingPrice)
            ConfirmarPreco(linha);
        if (linha.IsEditingDiscount)
            ConfirmarDesconto(linha);
        EncerrarEdicoes(linha);
        if (!Cart.Contains(linha))
            return;
        linha.BeginEdit();
    }

    private void ComecarPreco(LinhaCarrinho? linha)
    {
        if (linha is null || !linha.PodeEditarPreco)
            return;
        if (linha.IsEditingDiscount)
            ConfirmarDesconto(linha);
        EncerrarEdicoes(linha);
        if (!Cart.Contains(linha))
            return;
        linha.BeginPriceEdit();
    }

    private void ConfirmarPreco(LinhaCarrinho? linha)
    {
        if (linha is null || !linha.IsEditingPrice)
            return;
        linha.IsEditingPrice = false;
        if (!MascaraMonetaria.TentarInterpretar(linha.PriceText, out var preco) || preco < 0)
        {
            StatusMessage = "Preço inválido.";
            return;
        }

        linha.UnitPrice = decimal.Round(preco, 2);
        AtualizarCarrinho();
    }

    private void CancelarPreco(LinhaCarrinho? linha)
    {
        if (linha is null)
            return;
        linha.IsEditingPrice = false;
        linha.PriceText = MascaraMonetaria.Formatar(linha.UnitPrice);
    }

    private void ComecarDesconto(LinhaCarrinho? linha)
    {
        if (linha is null || !linha.PodeEditarDesconto)
            return;
        if (linha.IsEditingPrice)
            ConfirmarPreco(linha);
        EncerrarEdicoes(linha);
        if (!Cart.Contains(linha))
            return;
        linha.BeginDiscountEdit();
    }

    private void ConfirmarDesconto(LinhaCarrinho? linha)
    {
        if (linha is null || !linha.IsEditingDiscount)
            return;
        linha.IsEditingDiscount = false;
        if (linha.DescontoPercentual)
        {
            if (!TentarPercentual(linha.DiscountText, out var percentual) || percentual < 0)
            {
                StatusMessage = "Percentual inválido.";
                return;
            }

            if (percentual > 100)
            {
                percentual = 100;
                StatusMessage = "Desconto limitado a 100%.";
            }

            linha.AplicarPercentualInformado(percentual);
            AtualizarCarrinho();
            return;
        }

        if (!MascaraMonetaria.TentarInterpretar(linha.DiscountText, out var desconto) || desconto < 0)
        {
            StatusMessage = "Desconto inválido.";
            return;
        }

        var maximo = decimal.Round(linha.Quantity * linha.UnitPrice, 2);
        if (desconto > maximo)
        {
            desconto = maximo;
            StatusMessage = "Desconto limitado ao valor da linha.";
        }

        linha.DefinirValor(decimal.Round(desconto, 2));
        AtualizarCarrinho();
    }

    private void CancelarDesconto(LinhaCarrinho? linha)
    {
        if (linha is null)
            return;
        linha.IsEditingDiscount = false;
        linha.DiscountText = linha.DescontoPercentual
            ? linha.PercentualDesconto.ToString("0.##", CultureInfo.CurrentCulture)
            : MascaraMonetaria.Formatar(linha.DiscountAmount);
    }

    private void DefinirModoDesconto(LinhaCarrinho? linha, bool percentual)
    {
        if (linha is null || !linha.PodeEditarDesconto)
            return;

        if (linha.IsEditingDiscount && linha.DescontoPercentual != percentual)
            ConfirmarDesconto(linha);
        if (!Cart.Contains(linha))
            return;

        linha.DefinirModoPercentual(percentual);
        if (!linha.IsEditingDiscount)
            linha.BeginDiscountEdit();
    }

    private static bool TentarPercentual(string? texto, out decimal valor)
    {
        valor = 0;
        if (string.IsNullOrWhiteSpace(texto))
            return false;

        var limpo = texto.Trim().TrimEnd('%').Trim();
        return decimal.TryParse(limpo, NumberStyles.Number, CultureInfo.CurrentCulture, out valor)
            || decimal.TryParse(limpo, NumberStyles.Number, CultureInfo.InvariantCulture, out valor);
    }

    private void EncerrarEdicoes(LinhaCarrinho atual)
    {
        foreach (var outra in Cart.ToList())
        {
            if (outra.IsEditingQuantity)
                ConfirmarQuantidade(outra);
            if (outra.IsEditingPrice && !ReferenceEquals(outra, atual))
                ConfirmarPreco(outra);
            if (outra.IsEditingDiscount && !ReferenceEquals(outra, atual))
                ConfirmarDesconto(outra);
        }
    }

    private bool PodePreco => _ajustes.PermitirPrecoItem && _permissoes.Contains(Permissao.VendaPrecoItem);

    private bool PodeDesconto => _ajustes.PermitirDescontoItem && _permissoes.Contains(Permissao.VendaDescontoItem);

    private void Marcar(LinhaCarrinho linha)
    {
        linha.PodeEditarPreco = PodePreco;
        linha.PodeEditarDesconto = PodeDesconto;
    }

    private void AplicarEdicaoLinhas()
    {
        foreach (var linha in Cart)
        {
            if (!PodePreco)
                linha.IsEditingPrice = false;
            if (!PodeDesconto)
                linha.IsEditingDiscount = false;
            Marcar(linha);
        }
    }

    private void ConfirmarQuantidade(LinhaCarrinho? linha)
    {
        if (linha is null || !linha.IsEditingQuantity)
            return;
        linha.IsEditingQuantity = false;
        if (!decimal.TryParse(linha.QuantityText, NumberStyles.Number, CultureInfo.CurrentCulture, out var quantidade)
            && !decimal.TryParse(linha.QuantityText, NumberStyles.Number, CultureInfo.InvariantCulture, out quantidade))
        {
            StatusMessage = "Quantidade inválida.";
            return;
        }

        quantidade = decimal.Round(quantidade, 3);
        if (quantidade <= 0)
            Cart.Remove(linha);
        else
            linha.Quantity = quantidade;
        AtualizarCarrinho();
    }

    private void CancelarQuantidade(LinhaCarrinho? linha)
    {
        if (linha is null)
            return;
        linha.IsEditingQuantity = false;
        linha.QuantityText = linha.QuantityLabel;
    }

    private void Remover(LinhaCarrinho? linha)
    {
        if (linha is null)
            return;
        Cart.Remove(linha);
        AtualizarCarrinho();
    }

    private void LimparCarrinho()
    {
        Cart.Clear();
        _orcamentoId = null;
        _pedidoEmAlteracao = null;
        _descontoExtraPedido = 0;
        _acrescimoPedido = 0;
        NotificarAlteracaoPedido();
        _clienteId = null;
        _clienteNome = null;
        _vendedorId = null;
        _vendedorNome = null;
        _formaId = null;
        _formaNome = null;
        FechamentoAberto = false;
        AtualizarCarrinho();
        RaisePropertyChanged(nameof(ClienteBotao));
        RaisePropertyChanged(nameof(VendedorBotao));
        RaisePropertyChanged(nameof(FormaSelecionadaId));
                RaisePropertyChanged(nameof(FormaSelecionadaTexto));
        ClearCartCommand.RaiseCanExecuteChanged();
        FinalizarCommand.RaiseCanExecuteChanged();
        GravarPedidoCommand.RaiseCanExecuteChanged();
    }

    private void AtualizarCarrinho()
    {
        RaisePropertyChanged(nameof(CartCountLabel));
        RaisePropertyChanged(nameof(CartTotalLabel));
        ClearCartCommand.RaiseCanExecuteChanged();
        FinalizarCommand.RaiseCanExecuteChanged();
        GravarPedidoCommand.RaiseCanExecuteChanged();
        GravarAlteracoesPedidoCommand.RaiseCanExecuteChanged();
    }

    private void AbrirFechamento()
    {
        FechamentoAberto = true;
    }

    private async Task GravarAsync()
    {
        if (Cart.Count == 0)
        {
            StatusMessage = "Inclua um produto no orçamento.";
            return;
        }

        if (_ajustes.ExibirFormaPagamento && _formaId is null)
        {
            StatusMessage = "Escolha a forma de pagamento.";
            return;
        }

        var pedido = new OrcamentoRemoto
        {
            Id = _orcamentoId ?? Guid.Empty,
            ClienteId = _clienteId,
            ClienteNome = _clienteNome,
            VendedorId = _vendedorId,
            VendedorNome = _vendedorNome,
            FormaPagamentoId = _formaId,
            FormaPagamentoDescricao = _formaNome,
            Itens = Cart.Select(item => new ItemOrcamentoRemoto
            {
                ProductId = item.ProductId,
                ProductName = item.ProductName,
                ProductSku = item.ProductSku,
                Quantity = item.Quantity,
                UnitPrice = item.UnitPrice,
                DiscountAmount = item.DiscountAmount
            }).ToList()
        };

        try
        {
            var baseUrl = BaseUrl();
            HttpResponseMessage resposta;
            if (_orcamentoId is Guid id && id != Guid.Empty)
                resposta = await _http.PutAsJsonAsync($"{baseUrl}/api/orcamentos/{id}", pedido, JsonLote.Opcoes);
            else
                resposta = await _http.PostAsJsonAsync($"{baseUrl}/api/orcamentos", pedido, JsonLote.Opcoes);

            if (!resposta.IsSuccessStatusCode)
            {
                StatusMessage = await LerMensagemAsync(resposta);
                return;
            }

            var gravado = await resposta.Content.ReadFromJsonAsync<OrcamentoRemoto>(JsonLote.Opcoes);
            FechamentoAberto = false;
            CupomTexto = gravado is null
                ? OrcamentoTexto.Montar(pedido)
                : OrcamentoTexto.Montar(gravado);
            CupomAberto = true;
            LimparCarrinho();
            StatusMessage = "Orçamento gravado.";
        }
        catch (Exception ex)
        {
            StatusMessage = ex.Message;
        }
    }

    private void DefinirPeriodo(ref DateTime campo, DateTime valor, string nome)
    {
        var data = valor.Date;
        if (campo == data)
            return;

        campo = data;
        RaisePropertyChanged(nome);
        if (Tela == "Quotes")
            _ = AbrirCotacoesAsync();
    }

    private async Task AbrirCotacoesAsync()
    {
        Tela = "Quotes";
        if (_dataAte.Date < _dataDe.Date)
        {
            StatusMessage = "A data final não pode ser menor que a inicial.";
            return;
        }

        try
        {
            var de = _dataDe.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            var ate = _dataAte.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            var lista = await _http.GetFromJsonAsync<List<OrcamentoRemoto>>(
                $"{BaseUrl()}/api/orcamentos?de={de}&ate={ate}",
                JsonLote.Opcoes);
            Cotacoes.Clear();
            foreach (var item in lista ?? [])
                Cotacoes.Add(new CotacaoLinha(item));
            CotacaoSelecionada = Cotacoes.FirstOrDefault();
            StatusMessage = Cotacoes.Count == 0 ? "Nenhuma cotação em aberto." : $"{Cotacoes.Count} cotação(ões) em aberto.";
        }
        catch (Exception ex)
        {
            StatusMessage = ex.Message;
        }
    }

    private void Resgatar()
    {
        if (CotacaoSelecionada is null)
            return;

        var origem = CotacaoSelecionada.Origem;
        Cart.Clear();
        _orcamentoId = origem.Id;
        DefinirPessoa(true, origem.ClienteId, origem.ClienteNome);
        DefinirPessoa(false, origem.VendedorId, origem.VendedorNome);
        _formaId = origem.FormaPagamentoId;
        _formaNome = origem.FormaPagamentoDescricao;
        RaisePropertyChanged(nameof(FormaSelecionadaId));
                RaisePropertyChanged(nameof(FormaSelecionadaTexto));
        foreach (var item in origem.Itens)
        {
            var linha = new LinhaCarrinho
            {
                ProductId = item.ProductId,
                ProductName = item.ProductName,
                ProductSku = item.ProductSku,
                Quantity = item.Quantity,
                UnitPrice = item.UnitPrice,
                DiscountAmount = item.DiscountAmount
            };
            Marcar(linha);
            Cart.Add(linha);
        }

        AtualizarCarrinho();
        Tela = "Sale";
        StatusMessage = "Cotação carregada para edição.";
    }

    private void Imprimir(string texto)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(texto))
                return;
            _impressora.Print("Orcamento", texto);
            StatusMessage = "Orçamento enviado à impressora deste computador.";
        }
        catch (Exception ex) when (ex is DomainException or InvalidOperationException)
        {
            StatusMessage = ex.Message;
            MessageBox.Show(ex.Message, "Cotação", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private string BaseUrl()
    {
        var texto = string.IsNullOrWhiteSpace(_ajustes.Endereco) ? "http://localhost:5080" : _ajustes.Endereco.Trim();
        if (!Uri.TryCreate(texto, UriKind.Absolute, out var uri))
            throw new InvalidOperationException("Informe o endereço do hub nas configurações.");
        return uri.ToString().TrimEnd('/');
    }

    private static async Task<string> LerMensagemAsync(HttpResponseMessage resposta)
    {
        try
        {
            using var documento = await JsonDocument.ParseAsync(await resposta.Content.ReadAsStreamAsync());
            if (documento.RootElement.TryGetProperty("mensagem", out var mensagem))
                return mensagem.GetString() ?? resposta.StatusCode.ToString();
        }
        catch (Exception)
        {
        }

        return resposta.StatusCode.ToString();
    }
}
