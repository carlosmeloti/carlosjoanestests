using System.Collections.ObjectModel;
using System.Windows.Media;
using AcaiPos.Application.Models;
using AcaiPos.Application.Services;
using AcaiPos.Desktop.Converters;
using AcaiPos.Desktop.Imagens;
using AcaiPos.Domain.Common;
using AcaiPos.Domain.Entities;
using AcaiPos.Domain.Enums;
using AcaiPos.Domain.Fiscal;
using Microsoft.Win32;

namespace AcaiPos.Desktop.ViewModels;

/// <summary>
/// Cadastro de produtos e categorias: abas, filtros, formulários, paginação e desativação.
/// </summary>
public sealed class CatalogManagementViewModel : ObservableObject
{
    private const int TamanhoPaginaProdutos = 8;

    private readonly CatalogService _catalogService;
    private readonly InscricaoTerminalService _inscricao;
    private readonly ConfiguracaoService _configuracao;
    private readonly NfceService _nfce;
    private readonly Action<string>? _notify;
    private readonly Func<Task>? _onCatalogChanged;
    private readonly List<ProductManageDto> _resultadosProdutos = [];

    private string _activeTab = "Products";
    private OrigemListaProdutos _origemLista = OrigemListaProdutos.Nenhuma;
    private int _paginaProdutos;
    private string _productSearch = string.Empty;
    private Guid? _filterCategoryId;
    private bool _includeInactive = true;
    private string _editorMessage = string.Empty;

    private Guid? _editingCategoryId;
    private string _categoryName = string.Empty;
    private string _categoryDescription = string.Empty;
    private int _categorySortOrder;
    private bool _categoryIsActive = true;
    private bool _categoryIsDefault;

    private Guid? _editingProductId;
    private string _productName = string.Empty;
    private string _productSku = string.Empty;
    private string _productBarcode = string.Empty;
    private decimal _productSalePrice;
    private decimal? _productCostPrice;
    private decimal _productStock;
    private string _productUnit = "UN";
    private bool _productIsActive = true;
    private string _productNcm = string.Empty;
    private string _productCfop = "5102";
    private int _productOrigem;
    private string _productCsosn = "102";
    private string _productIcmsCst = "40";
    private decimal _productAliquotaIcms;
    private string _productCest = string.Empty;
    private string _productPisCst = "49";
    private string _productCofinsCst = "49";
    private string _productIbsCbsCst = "000";
    private string _productCClassTrib = "000001";
    private DadosFiscaisProduto _padraoFiscal = DadosFiscaisProduto.Padrao;
    private string _ajusteVisivel = "Collapsed";
    private bool _entradaSelecionada = true;
    private bool _zeragemLigada;
    private string _ajusteMotivo = string.Empty;
    private string _ajusteObservacao = string.Empty;
    private decimal _ajusteQuantidade;
    private string _ajusteMensagem = string.Empty;
    private OpcaoSituacaoDto? _csosnSelecionado;
    private OpcaoSituacaoDto? _icmsSelecionado;
    private OpcaoSituacaoDto? _pisSelecionado;
    private OpcaoSituacaoDto? _cofinsSelecionado;

    /// <summary>
    /// Liga os comandos de abas, busca e edição de categorias e produtos.
    /// </summary>
    public CatalogManagementViewModel(
        CatalogService catalogService,
        InscricaoTerminalService inscricao,
        ConfiguracaoService configuracao,
        NfceService nfce,
        Action<string>? notify = null,
        Func<Task>? onCatalogChanged = null)
    {
        _catalogService = catalogService;
        _inscricao = inscricao;
        _configuracao = configuracao;
        _nfce = nfce;
        _notify = notify;
        _onCatalogChanged = onCatalogChanged;
        RecarregarSituacoes();

        ShowProductsTabCommand = new RelayCommand(_ => ActiveTab = "Products");
        ShowCategoriesTabCommand = new RelayCommand(_ => ActiveTab = "Categories");
        RefreshCommand = new RelayCommand(async _ => await LoadAsync());
        SearchProductsCommand = new RelayCommand(async _ => await BuscarProdutosAsync());
        ListAllProductsCommand = new RelayCommand(async _ => await ListarTodosProdutosAsync());
        ClearProductResultsCommand = new RelayCommand(_ => LimparResultadosProdutos());
        PreviousProductPageCommand = new RelayCommand(_ => MudarPaginaProdutos(-1), _ => _paginaProdutos > 0);
        NextProductPageCommand = new RelayCommand(_ => MudarPaginaProdutos(1), _ => _paginaProdutos + 1 < TotalPaginasProdutos);

        NewCategoryCommand = new RelayCommand(_ => ResetCategoryForm());
        EditCategoryCommand = new RelayCommand(p => BeginEditCategory(p as CategoryManageDto));
        SaveCategoryCommand = new RelayCommand(async _ => await SaveCategoryAsync());
        DeactivateCategoryCommand = new RelayCommand(async p => await DeactivateCategoryAsync(p as CategoryManageDto));

        NewProductCommand = new RelayCommand(_ => ResetProductForm());
        EditProductCommand = new RelayCommand(p => BeginEditProduct(p as ProductManageDto));
        SaveProductCommand = new RelayCommand(async _ => await SaveProductAsync());
        DeactivateProductCommand = new RelayCommand(async p => await DeactivateProductAsync(p as ProductManageDto));
        AbrirAjusteCommand = new RelayCommand(_ => AbrirAjuste(), _ => _editingProductId is not null);
        FecharAjusteCommand = new RelayCommand(_ => FecharAjuste());
        DefinirEntradaCommand = new RelayCommand(_ => EntradaSelecionada = true);
        DefinirSaidaCommand = new RelayCommand(_ => EntradaSelecionada = false);
        LigarZeragemCommand = new RelayCommand(_ => ZeragemLigada = true);
        DesligarZeragemCommand = new RelayCommand(_ => ZeragemLigada = false);
        ConfirmarAjusteCommand = new RelayCommand(async _ => await ConfirmarAjusteAsync());
        AdicionarImagemCommand = new RelayCommand(_ => AdicionarImagem(), _ => PodeIncluirImagem);
        RemoverImagemCommand = new RelayCommand(p => RemoverImagem(p as FotoProdutoItem), _ => PodeAlterarImagens);
        MarcarVitrineCommand = new RelayCommand(p => MarcarVitrine(p as FotoProdutoItem), _ => PodeAlterarImagens);
        SalvarImagensCommand = new RelayCommand(async _ => await SalvarImagensAsync(), _ => PodeAlterarImagens);
    }

    public bool CadastroMestreTravado { get; private set; }
    public bool CadastroMestreLivre => !CadastroMestreTravado;
    public string AvisoCadastro => CadastroMestreTravado
        ? "Cadastro mestre na central. Nome, preço de tabela, fisco e imagens ficam travados. O preço de venda muda no formulário e o estoque é ajustado à parte."
        : string.Empty;

    public ObservableCollection<CategoryManageDto> ManagedCategories { get; } = [];
    public ObservableCollection<CategoryManageDto> FilterCategoryOptions { get; } = [];
    public ObservableCollection<ProductManageDto> ManagedProducts { get; } = [];
    public ObservableCollection<ProductCategoryOption> ProductCategoryOptions { get; } = [];
    public ObservableCollection<FotoProdutoItem> FotosProduto { get; } = [];

    public RelayCommand ShowProductsTabCommand { get; }
    public RelayCommand ShowCategoriesTabCommand { get; }
    public RelayCommand RefreshCommand { get; }
    public RelayCommand SearchProductsCommand { get; }
    public RelayCommand ListAllProductsCommand { get; }
    public RelayCommand ClearProductResultsCommand { get; }
    public RelayCommand PreviousProductPageCommand { get; }
    public RelayCommand NextProductPageCommand { get; }

    public string ProductPageLabel => _resultadosProdutos.Count == 0
        ? "página 0 de 0"
        : $"página {_paginaProdutos + 1} de {TotalPaginasProdutos}";

    private int TotalPaginasProdutos => _resultadosProdutos.Count == 0
        ? 0
        : (_resultadosProdutos.Count + TamanhoPaginaProdutos - 1) / TamanhoPaginaProdutos;
    public RelayCommand NewCategoryCommand { get; }
    public RelayCommand EditCategoryCommand { get; }
    public RelayCommand SaveCategoryCommand { get; }
    public RelayCommand DeactivateCategoryCommand { get; }
    public RelayCommand NewProductCommand { get; }
    public RelayCommand EditProductCommand { get; }
    public RelayCommand SaveProductCommand { get; }
    public RelayCommand DeactivateProductCommand { get; }
    public RelayCommand AbrirAjusteCommand { get; }
    public RelayCommand FecharAjusteCommand { get; }
    public RelayCommand DefinirEntradaCommand { get; }
    public RelayCommand DefinirSaidaCommand { get; }
    public RelayCommand LigarZeragemCommand { get; }
    public RelayCommand DesligarZeragemCommand { get; }
    public RelayCommand ConfirmarAjusteCommand { get; }
    public RelayCommand AdicionarImagemCommand { get; }
    public RelayCommand RemoverImagemCommand { get; }
    public RelayCommand MarcarVitrineCommand { get; }
    public RelayCommand SalvarImagensCommand { get; }

    public bool PodeAjustarEstoque => _editingProductId is not null;
    public bool PodeEditarImagens => _editingProductId is not null;
    public bool PodeAlterarImagens => PodeEditarImagens && !CadastroMestreTravado;
    public bool AvisoSalvarImagemAntes => !PodeEditarImagens && !CadastroMestreTravado;
    public bool PodeIncluirImagem => PodeAlterarImagens && FotosProduto.Count < ProductImage.Maximo;

    public string AjusteVisivel
    {
        get => _ajusteVisivel;
        private set => SetProperty(ref _ajusteVisivel, value);
    }

    public bool EntradaSelecionada
    {
        get => _entradaSelecionada;
        private set => SetProperty(ref _entradaSelecionada, value);
    }

    public bool ZeragemLigada
    {
        get => _zeragemLigada;
        private set => SetProperty(ref _zeragemLigada, value);
    }

    public string AjusteMotivo
    {
        get => _ajusteMotivo;
        set => SetProperty(ref _ajusteMotivo, value);
    }

    public string AjusteObservacao
    {
        get => _ajusteObservacao;
        set => SetProperty(ref _ajusteObservacao, value);
    }

    public decimal AjusteQuantidade
    {
        get => _ajusteQuantidade;
        set => SetProperty(ref _ajusteQuantidade, value);
    }

    public string AjusteMensagem
    {
        get => _ajusteMensagem;
        private set => SetProperty(ref _ajusteMensagem, value);
    }

    /// <summary>
    /// De onde veio a lista de produtos exibida na grade.
    /// </summary>
    private enum OrigemListaProdutos
    {
        Nenhuma,
        Filtro,
        Todos
    }

    public string ActiveTab
    {
        get => _activeTab;
        set
        {
            SetProperty(ref _activeTab, value);
            RaisePropertyChanged(nameof(IsProductsTab));
            RaisePropertyChanged(nameof(IsCategoriesTab));
            RaisePropertyChanged(nameof(ProductsTabVisibility));
            RaisePropertyChanged(nameof(CategoriesTabVisibility));
        }
    }

    public bool IsProductsTab => ActiveTab == "Products";
    public bool IsCategoriesTab => ActiveTab == "Categories";
    public string ProductsTabVisibility => IsProductsTab ? "Visible" : "Collapsed";
    public string CategoriesTabVisibility => IsCategoriesTab ? "Visible" : "Collapsed";

    public string ProductSearch
    {
        get => _productSearch;
        set => SetProperty(ref _productSearch, value);
    }

    public Guid? FilterCategoryId
    {
        get => _filterCategoryId;
        set => SetProperty(ref _filterCategoryId, value);
    }

    public bool IncludeInactive
    {
        get => _includeInactive;
        set => SetProperty(ref _includeInactive, value);
    }

    public string EditorMessage
    {
        get => _editorMessage;
        set => SetProperty(ref _editorMessage, value);
    }

    public string CategoryEditorTitle => _editingCategoryId is null ? "Nova categoria" : "Editar categoria";
    public string ProductEditorTitle => _editingProductId is null ? "Novo produto" : "Editar produto";

    public string CategoryName
    {
        get => _categoryName;
        set => SetProperty(ref _categoryName, value);
    }

    public string CategoryDescription
    {
        get => _categoryDescription;
        set => SetProperty(ref _categoryDescription, value);
    }

    public int CategorySortOrder
    {
        get => _categorySortOrder;
        set => SetProperty(ref _categorySortOrder, value);
    }

    public bool CategoryIsActive
    {
        get => _categoryIsActive;
        set => SetProperty(ref _categoryIsActive, value);
    }

    public bool CategoryIsDefault
    {
        get => _categoryIsDefault;
        set => SetProperty(ref _categoryIsDefault, value);
    }

    public string ProductName
    {
        get => _productName;
        set => SetProperty(ref _productName, value);
    }

    public string ProductSku
    {
        get => _productSku;
        set => SetProperty(ref _productSku, value);
    }

    public string ProductBarcode
    {
        get => _productBarcode;
        set => SetProperty(ref _productBarcode, value);
    }

    public decimal ProductSalePrice
    {
        get => _productSalePrice;
        set => SetProperty(ref _productSalePrice, value);
    }

    public decimal? ProductCostPrice
    {
        get => _productCostPrice;
        set => SetProperty(ref _productCostPrice, value);
    }

    public decimal ProductStock
    {
        get => _productStock;
        set => SetProperty(ref _productStock, value);
    }

    public string ProductUnit
    {
        get => _productUnit;
        set => SetProperty(ref _productUnit, value);
    }

    public string ProductNcm
    {
        get => _productNcm;
        set => SetProperty(ref _productNcm, value);
    }

    public string ProductCfop
    {
        get => _productCfop;
        set => SetProperty(ref _productCfop, value);
    }

    public int ProductOrigem
    {
        get => _productOrigem;
        set => SetProperty(ref _productOrigem, value);
    }

    public string ProductCsosn
    {
        get => _productCsosn;
        set => SetProperty(ref _productCsosn, value);
    }

    public string ProductIcmsCst
    {
        get => _productIcmsCst;
        set
        {
            if (SetProperty(ref _productIcmsCst, value))
                RaisePropertyChanged(nameof(ExigeAliquotaIcms));
        }
    }

    public decimal ProductAliquotaIcms
    {
        get => _productAliquotaIcms;
        set => SetProperty(ref _productAliquotaIcms, value);
    }

    public ObservableCollection<OpcaoSituacaoDto> OpcoesCsosn { get; } = [];
    public ObservableCollection<OpcaoSituacaoDto> OpcoesIcms { get; } = [];
    public ObservableCollection<OpcaoSituacaoDto> OpcoesPis { get; } = [];
    public ObservableCollection<OpcaoSituacaoDto> OpcoesCofins { get; } = [];
    public bool RegimeNormal { get; private set; }
    public bool Simples => !RegimeNormal;
    public bool ExigeAliquotaIcms => RegimeNormal && ProductIcmsCst == "00";

    public OpcaoSituacaoDto? CsosnSelecionado
    {
        get => _csosnSelecionado;
        set
        {
            if (SetProperty(ref _csosnSelecionado, value) && value is not null)
                ProductCsosn = value.Codigo;
        }
    }

    public OpcaoSituacaoDto? IcmsSelecionado
    {
        get => _icmsSelecionado;
        set
        {
            if (SetProperty(ref _icmsSelecionado, value) && value is not null)
                ProductIcmsCst = value.Codigo;
        }
    }

    public OpcaoSituacaoDto? PisSelecionado
    {
        get => _pisSelecionado;
        set
        {
            if (SetProperty(ref _pisSelecionado, value) && value is not null)
                ProductPisCst = value.Codigo;
        }
    }

    public OpcaoSituacaoDto? CofinsSelecionado
    {
        get => _cofinsSelecionado;
        set
        {
            if (SetProperty(ref _cofinsSelecionado, value) && value is not null)
                ProductCofinsCst = value.Codigo;
        }
    }

    public void RecarregarSituacoes()
    {
        var crt = _nfce.CrtAtual();
        RegimeNormal = TabelaFiscal.RegimeNormal(crt);
        Preencher(OpcoesCsosn, TabelaFiscal.Csosn, crt);
        Preencher(OpcoesIcms, TabelaFiscal.Icms, crt);
        Preencher(OpcoesPis, TabelaFiscal.Pis, crt);
        Preencher(OpcoesCofins, TabelaFiscal.Cofins, crt);
        CsosnSelecionado = OpcoesCsosn.FirstOrDefault(item => item.Codigo == ProductCsosn);
        IcmsSelecionado = OpcoesIcms.FirstOrDefault(item => item.Codigo == ProductIcmsCst);
        PisSelecionado = OpcoesPis.FirstOrDefault(item => item.Codigo == ProductPisCst);
        CofinsSelecionado = OpcoesCofins.FirstOrDefault(item => item.Codigo == ProductCofinsCst);
        RaisePropertyChanged(nameof(RegimeNormal));
        RaisePropertyChanged(nameof(Simples));
        RaisePropertyChanged(nameof(ExigeAliquotaIcms));
    }

    private void Preencher(ObservableCollection<OpcaoSituacaoDto> destino, string tipo, int crt)
    {
        destino.Clear();
        foreach (var item in _nfce.ListarSituacoes(crt, tipo))
            destino.Add(item);
    }

    public string ProductCest
    {
        get => _productCest;
        set => SetProperty(ref _productCest, value);
    }

    public string ProductPisCst
    {
        get => _productPisCst;
        set => SetProperty(ref _productPisCst, value);
    }

    public string ProductCofinsCst
    {
        get => _productCofinsCst;
        set => SetProperty(ref _productCofinsCst, value);
    }

    public string ProductIbsCbsCst
    {
        get => _productIbsCbsCst;
        set => SetProperty(ref _productIbsCbsCst, value);
    }

    public string ProductCClassTrib
    {
        get => _productCClassTrib;
        set => SetProperty(ref _productCClassTrib, value);
    }

    public bool ProductIsActive
    {
        get => _productIsActive;
        set => SetProperty(ref _productIsActive, value);
    }

    /// <summary>
    /// Carrega as categorias, esvazia a lista de produtos e limpa os dois formulários.
    /// </summary>
    public async Task LoadAsync()
    {
        var atual = await _inscricao.ObterAsync();
        CadastroMestreTravado = atual?.TemSegredo == true
            && !string.IsNullOrWhiteSpace(atual.EnderecoApi)
            && atual.LojaId != Guid.Empty
            && atual.TerminalId != Guid.Empty;
        RaisePropertyChanged(nameof(CadastroMestreTravado));
        RaisePropertyChanged(nameof(CadastroMestreLivre));
        RaisePropertyChanged(nameof(AvisoCadastro));
        AtualizarComandosImagem();
        await CarregarPadraoFiscalAsync();
        await LoadCategoriesAsync();
        LimparResultadosProdutos();
        ResetCategoryForm();
        ResetProductForm();
        EditorMessage = "Catálogo carregado.";
    }

    public async Task AtualizarListasAsync()
    {
        var editando = _editingProductId;
        await LoadCategoriesAsync();
        await LoadProductsAsync();
        if (editando is not Guid id)
            return;

        var produto = _resultadosProdutos.FirstOrDefault(item => item.Id == id);
        if (produto is null)
            return;

        ProductSalePrice = produto.SalePrice;
        ProductStock = produto.StockQuantity;
    }

    /// <summary>
    /// Recarrega a lista de categorias e as opções do filtro, incluindo "Todas".
    /// </summary>
    private async Task LoadCategoriesAsync()
    {
        ManagedCategories.Clear();
        FilterCategoryOptions.Clear();
        FilterCategoryOptions.Add(new CategoryManageDto(Guid.Empty, "Todas", null, 0, true));

        foreach (var category in await _catalogService.GetManagedCategoriesAsync())
        {
            ManagedCategories.Add(category);
            FilterCategoryOptions.Add(category);
        }

        FilterCategoryId ??= Guid.Empty;
    }

    /// <summary>
    /// Repete a última consulta. Com a lista limpa, continua vazia.
    /// </summary>
    private async Task LoadProductsAsync()
    {
        if (_origemLista == OrigemListaProdutos.Nenhuma)
        {
            LimparResultadosProdutos();
            return;
        }

        await CarregarResultadosProdutosAsync();
    }

    /// <summary>
    /// Aplica texto, categoria e inativos e mostra a primeira página.
    /// </summary>
    private async Task BuscarProdutosAsync()
    {
        _origemLista = OrigemListaProdutos.Filtro;
        _paginaProdutos = 0;
        await CarregarResultadosProdutosAsync();
    }

    /// <summary>
    /// Carrega todos os produtos não excluídos, sem usar os filtros da busca.
    /// </summary>
    private async Task ListarTodosProdutosAsync()
    {
        _origemLista = OrigemListaProdutos.Todos;
        _paginaProdutos = 0;
        await CarregarResultadosProdutosAsync();
    }

    /// <summary>
    /// Esvazia a grade e a paginação. O formulário e os campos de busca permanecem.
    /// </summary>
    private void LimparResultadosProdutos()
    {
        _origemLista = OrigemListaProdutos.Nenhuma;
        _resultadosProdutos.Clear();
        _paginaProdutos = 0;
        ManagedProducts.Clear();
        NotificarPaginaProdutos();
    }

    private async Task CarregarResultadosProdutosAsync()
    {
        var items = _origemLista == OrigemListaProdutos.Todos
            ? await _catalogService.GetManagedProductsAsync(null, null, true)
            : await _catalogService.GetManagedProductsAsync(FilterCategoryId, ProductSearch, IncludeInactive);

        _resultadosProdutos.Clear();
        _resultadosProdutos.AddRange(items);
        var ultima = Math.Max(0, TotalPaginasProdutos - 1);
        if (_paginaProdutos > ultima)
            _paginaProdutos = ultima;

        PublicarPaginaProdutos();
    }

    private void MudarPaginaProdutos(int delta)
    {
        var destino = _paginaProdutos + delta;
        if (destino < 0 || destino >= TotalPaginasProdutos)
            return;

        _paginaProdutos = destino;
        PublicarPaginaProdutos();
    }

    private void PublicarPaginaProdutos()
    {
        ManagedProducts.Clear();
        foreach (var item in _resultadosProdutos.Skip(_paginaProdutos * TamanhoPaginaProdutos).Take(TamanhoPaginaProdutos))
            ManagedProducts.Add(item);

        NotificarPaginaProdutos();
    }

    private void NotificarPaginaProdutos()
    {
        RaisePropertyChanged(nameof(ProductPageLabel));
        PreviousProductPageCommand.RaiseCanExecuteChanged();
        NextProductPageCommand.RaiseCanExecuteChanged();
    }

    /// <summary>
    /// Limpa o formulário para uma categoria nova, sugerindo a próxima ordem.
    /// </summary>
    private void ResetCategoryForm()
    {
        _editingCategoryId = null;
        CategoryName = string.Empty;
        CategoryDescription = string.Empty;
        CategorySortOrder = (ManagedCategories.Count == 0 ? 0 : ManagedCategories.Max(c => c.SortOrder)) + 1;
        CategoryIsActive = true;
        CategoryIsDefault = false;
        RaisePropertyChanged(nameof(CategoryEditorTitle));
        EditorMessage = "Preencha os dados da categoria.";
    }

    /// <summary>
    /// Preenche o formulário com a categoria selecionada.
    /// </summary>
    private void BeginEditCategory(CategoryManageDto? category)
    {
        if (category is null)
            return;

        _editingCategoryId = category.Id;
        CategoryName = category.Name;
        CategoryDescription = category.Description ?? string.Empty;
        CategorySortOrder = category.SortOrder;
        CategoryIsActive = category.IsActive;
        CategoryIsDefault = category.IsDefault;
        RaisePropertyChanged(nameof(CategoryEditorTitle));
        EditorMessage = $"Editando categoria {category.Name}.";
    }

    /// <summary>
    /// Cria ou atualiza a categoria e avisa a tela de venda para recarregar o catálogo.
    /// </summary>
    private async Task SaveCategoryAsync()
    {
        try
        {
            var request = new SaveCategoryRequest(
                CategoryName,
                CategoryDescription,
                CategorySortOrder,
                CategoryIsActive,
                CategoryIsDefault);

            if (_editingCategoryId is null)
                await _catalogService.CreateCategoryAsync(request);
            else
                await _catalogService.UpdateCategoryAsync(_editingCategoryId.Value, request);

            await LoadCategoriesAsync();
            await LoadProductsAsync();
            ResetCategoryForm();
            EditorMessage = "Categoria salva.";
            _notify?.Invoke("Categoria salva.");
            if (_onCatalogChanged is not null)
                await _onCatalogChanged();
        }
        catch (DomainException ex)
        {
            EditorMessage = ex.Message;
        }
        catch (Exception ex)
        {
            EditorMessage = $"Erro: {ex.Message}";
        }
    }

    /// <summary>
    /// Desativa a categoria e recarrega listas e tela de venda.
    /// </summary>
    private async Task DeactivateCategoryAsync(CategoryManageDto? category)
    {
        if (category is null)
            return;

        try
        {
            await _catalogService.DeactivateCategoryAsync(category.Id);
            await LoadCategoriesAsync();
            await LoadProductsAsync();
            if (_editingCategoryId == category.Id)
                ResetCategoryForm();
            EditorMessage = $"Categoria {category.Name} desativada.";
            _notify?.Invoke(EditorMessage);
            if (_onCatalogChanged is not null)
                await _onCatalogChanged();
        }
        catch (DomainException ex)
        {
            EditorMessage = ex.Message;
        }
    }

    /// <summary>
    /// Recarrega o padrão fiscal e, se nenhum produto cadastrado estiver no formulário, preenche os nove campos.
    /// </summary>
    public async Task AplicarPadraoFiscalSeNovoAsync()
    {
        await CarregarPadraoFiscalAsync();
        if (_editingProductId is not null)
            return;

        AplicarCamposFiscais(_padraoFiscal);
    }

    private async Task CarregarPadraoFiscalAsync()
    {
        _padraoFiscal = await _configuracao.ObterPadraoFiscalProdutoAsync();
    }

    private void AplicarCamposFiscais(DadosFiscaisProduto dados)
    {
        ProductNcm = dados.Ncm;
        ProductCfop = dados.Cfop;
        ProductOrigem = dados.Origem;
        ProductCsosn = dados.Csosn;
        ProductIcmsCst = dados.IcmsCst;
        ProductAliquotaIcms = dados.AliquotaIcms;
        ProductCest = dados.Cest ?? string.Empty;
        ProductPisCst = dados.PisCst;
        ProductCofinsCst = dados.CofinsCst;
        ProductIbsCbsCst = dados.IbsCbsCst;
        ProductCClassTrib = dados.CClassTrib;
        RecarregarSituacoes();
    }

    /// <summary>
    /// Limpa o formulário para um produto novo e reconstrói as categorias marcáveis.
    /// </summary>
    private void ResetProductForm()
    {
        _editingProductId = null;
        ProductName = string.Empty;
        ProductSku = string.Empty;
        ProductBarcode = string.Empty;
        RebuildProductCategoryOptions();
        ProductSalePrice = 0;
        ProductCostPrice = null;
        ProductStock = 0;
        ProductUnit = "UN";
        ProductIsActive = true;
        AplicarCamposFiscais(_padraoFiscal);
        FecharAjuste();
        FotosProduto.Clear();
        AtualizarComandosImagem();
        RaisePropertyChanged(nameof(ProductEditorTitle));
        RaisePropertyChanged(nameof(PodeAjustarEstoque));
        AbrirAjusteCommand.RaiseCanExecuteChanged();
        EditorMessage = "Preencha os dados do produto.";
    }

    /// <summary>
    /// Preenche o formulário com o produto selecionado e marca as categorias dele.
    /// </summary>
    private void BeginEditProduct(ProductManageDto? product)
    {
        if (product is null)
            return;

        _editingProductId = product.Id;
        FotosProduto.Clear();
        AtualizarComandosImagem();
        FecharAjuste();
        RaisePropertyChanged(nameof(PodeAjustarEstoque));
        AbrirAjusteCommand.RaiseCanExecuteChanged();
        ProductName = product.Name;
        ProductSku = product.Sku;
        ProductBarcode = product.Barcode ?? string.Empty;
        RebuildProductCategoryOptions(product.CategoryIds);
        ProductSalePrice = product.SalePrice;
        ProductCostPrice = product.CostPrice;
        ProductStock = product.StockQuantity;
        ProductUnit = product.UnitOfMeasure;
        ProductIsActive = product.IsActive;
        ProductNcm = product.Ncm;
        ProductCfop = product.Cfop;
        ProductOrigem = product.Origem;
        ProductCsosn = product.Csosn;
        ProductIcmsCst = product.IcmsCst;
        ProductAliquotaIcms = product.AliquotaIcms;
        ProductCest = product.Cest ?? string.Empty;
        ProductPisCst = product.PisCst;
        ProductCofinsCst = product.CofinsCst;
        ProductIbsCbsCst = product.IbsCbsCst;
        ProductCClassTrib = product.CClassTrib;
        RecarregarSituacoes();

        RaisePropertyChanged(nameof(ProductEditorTitle));
        EditorMessage = $"Editando produto {product.Name}.";
        _ = CarregarImagensAsync(product.Id);
    }

    /// <summary>
    /// Cria ou atualiza o produto com as categorias marcadas e avisa a tela de venda.
    /// </summary>
    private async Task SaveProductAsync()
    {
        try
        {
            var request = new SaveProductRequest(
                ProductName,
                ProductSku,
                string.IsNullOrWhiteSpace(ProductBarcode) ? null : ProductBarcode,
                ProductCategoryOptions.Where(option => option.IsSelected).Select(option => option.Id).ToList(),
                ProductSalePrice,
                ProductCostPrice,
                ProductStock,
                ProductUnit,
                ProductIsActive,
                ProductNcm,
                ProductCfop,
                ProductOrigem,
                ProductCsosn,
                string.IsNullOrWhiteSpace(ProductCest) ? null : ProductCest,
                ProductPisCst,
                ProductCofinsCst,
                ProductIbsCbsCst,
                ProductCClassTrib,
                ProductIcmsCst,
                ProductAliquotaIcms);

            if (_editingProductId is null)
                await _catalogService.CreateProductAsync(request);
            else
                await _catalogService.UpdateProductAsync(_editingProductId.Value, request);

            await LoadProductsAsync();
            ResetProductForm();
            EditorMessage = "Produto salvo.";
            _notify?.Invoke("Produto salvo.");
            if (_onCatalogChanged is not null)
                await _onCatalogChanged();
        }
        catch (DomainException ex)
        {
            EditorMessage = ex.Message;
        }
        catch (Exception ex)
        {
            EditorMessage = $"Erro: {ex.Message}";
        }
    }

    /// <summary>
    /// Desativa o produto e recarrega a lista e a tela de venda.
    /// </summary>
    private async Task DeactivateProductAsync(ProductManageDto? product)
    {
        if (product is null)
            return;

        try
        {
            await _catalogService.DeactivateProductAsync(product.Id);
            await LoadProductsAsync();
            if (_editingProductId == product.Id)
                ResetProductForm();
            EditorMessage = $"Produto {product.Name} desativado.";
            _notify?.Invoke(EditorMessage);
            if (_onCatalogChanged is not null)
                await _onCatalogChanged();
        }
        catch (DomainException ex)
        {
            EditorMessage = ex.Message;
        }
    }

    /// <summary>
    /// Remonta as categorias do produto. Inativas só aparecem se já estiverem ligadas a ele.
    /// </summary>
    private void AbrirAjuste()
    {
        if (_editingProductId is null)
        {
            AjusteMensagem = "Grave o produto antes de ajustar o estoque.";
            return;
        }

        EntradaSelecionada = true;
        ZeragemLigada = false;
        AjusteMotivo = string.Empty;
        AjusteObservacao = string.Empty;
        AjusteQuantidade = 0;
        AjusteMensagem = string.Empty;
        AjusteVisivel = "Visible";
    }

    private void FecharAjuste() => AjusteVisivel = "Collapsed";

    private async Task ConfirmarAjusteAsync()
    {
        if (_editingProductId is not Guid produtoId)
        {
            AjusteMensagem = "Grave o produto antes de ajustar o estoque.";
            return;
        }

        try
        {
            var saldos = await _catalogService.AjustarEstoqueAsync(new AjusteEstoquePedido(
                EntradaSelecionada ? StockMovementType.Entry : StockMovementType.Exit,
                AjusteMotivo,
                AjusteObservacao,
                ZeragemLigada,
                [new AjusteEstoqueLinha(produtoId, AjusteQuantidade)]));

            if (saldos.TryGetValue(produtoId, out var saldo))
                ProductStock = saldo;

            await LoadProductsAsync();
            FecharAjuste();
            EditorMessage = "Estoque ajustado.";
            _notify?.Invoke(EditorMessage);
            if (_onCatalogChanged is not null)
                await _onCatalogChanged();
        }
        catch (DomainException ex)
        {
            AjusteMensagem = ex.Message;
        }
        catch (Exception ex)
        {
            AjusteMensagem = $"Erro: {ex.Message}";
        }
    }

    private void RebuildProductCategoryOptions(IReadOnlyCollection<Guid>? selectedIds = null)
    {
        var selected = selectedIds?.ToHashSet() ?? [];
        ProductCategoryOptions.Clear();

        foreach (var category in ManagedCategories
            .Where(category => category.IsActive || selected.Contains(category.Id))
            .OrderBy(category => category.SortOrder)
            .ThenBy(category => category.Name))
        {
            ProductCategoryOptions.Add(new ProductCategoryOption(
                category.Id,
                category.Name,
                selected.Contains(category.Id)));
        }
    }

    private async Task CarregarImagensAsync(Guid productId)
    {
        try
        {
            var imagens = await _catalogService.ListarImagensAsync(productId);
            if (_editingProductId != productId)
                return;

            FotosProduto.Clear();
            foreach (var imagem in imagens)
                FotosProduto.Add(new FotoProdutoItem(imagem.Conteudo, imagem.EhVitrine));
            AtualizarComandosImagem();
        }
        catch (DomainException ex)
        {
            EditorMessage = ex.Message;
        }
    }

    private void AdicionarImagem()
    {
        if (!PodeIncluirImagem)
            return;

        var dialogo = new OpenFileDialog
        {
            Filter = "Imagens|*.jpg;*.jpeg;*.png;*.bmp",
            Multiselect = true,
            Title = "Imagens do produto"
        };
        if (dialogo.ShowDialog() != true)
            return;

        var incluidas = 0;
        foreach (var caminho in dialogo.FileNames)
        {
            if (FotosProduto.Count >= ProductImage.Maximo)
                break;

            try
            {
                FotosProduto.Add(new FotoProdutoItem(RedutorDeImagem.ParaJpeg(caminho), ehVitrine: false));
                incluidas++;
            }
            catch (DomainException ex)
            {
                EditorMessage = ex.Message;
            }
        }

        AtualizarComandosImagem();
        if (incluidas > 0)
            EditorMessage = incluidas == 1 ? "Imagem incluída. Salve as imagens." : $"{incluidas} imagens incluídas. Salve as imagens.";
    }

    private void RemoverImagem(FotoProdutoItem? foto)
    {
        if (foto is null || !PodeAlterarImagens)
        {
            AvisarImagemCentral();
            return;
        }

        FotosProduto.Remove(foto);
        AtualizarComandosImagem();
    }

    private void MarcarVitrine(FotoProdutoItem? foto)
    {
        if (foto is null || !PodeAlterarImagens)
        {
            AvisarImagemCentral();
            return;
        }

        foreach (var item in FotosProduto)
            item.EhVitrine = ReferenceEquals(item, foto);
    }

    private void AvisarImagemCentral()
    {
        if (CadastroMestreTravado)
            EditorMessage = "As imagens vêm da central. Este caixa não altera a foto.";
    }

    private async Task SalvarImagensAsync()
    {
        if (CadastroMestreTravado)
        {
            AvisarImagemCentral();
            return;
        }

        if (_editingProductId is not Guid productId)
        {
            EditorMessage = "Salve o produto antes de incluir imagens.";
            return;
        }

        try
        {
            await _catalogService.SalvarImagensAsync(
                productId,
                FotosProduto.Select(item => new ImagemProdutoPedido(item.Conteudo, item.EhVitrine)).ToList());
            EditorMessage = "Imagens salvas.";
            _notify?.Invoke("Imagens salvas.");
            if (_onCatalogChanged is not null)
                await _onCatalogChanged();
        }
        catch (DomainException ex)
        {
            EditorMessage = ex.Message;
        }
        catch (Exception ex)
        {
            EditorMessage = $"Erro ao salvar imagens: {ex.Message}";
        }
    }

    private void AtualizarComandosImagem()
    {
        RaisePropertyChanged(nameof(PodeEditarImagens));
        RaisePropertyChanged(nameof(PodeAlterarImagens));
        RaisePropertyChanged(nameof(AvisoSalvarImagemAntes));
        RaisePropertyChanged(nameof(PodeIncluirImagem));
        AdicionarImagemCommand.RaiseCanExecuteChanged();
        RemoverImagemCommand.RaiseCanExecuteChanged();
        MarcarVitrineCommand.RaiseCanExecuteChanged();
        SalvarImagensCommand.RaiseCanExecuteChanged();
    }
}

/// <summary>
/// Categoria marcável no formulário de produto.
/// </summary>
public sealed class FotoProdutoItem : ObservableObject
{
    private bool _ehVitrine;

    public FotoProdutoItem(string conteudo, bool ehVitrine)
    {
        Conteudo = conteudo;
        _ehVitrine = ehVitrine;
        Previa = Base64ImagemConverter.Criar(conteudo, 160);
    }

    public string Conteudo { get; }
    public ImageSource? Previa { get; }

    public bool EhVitrine
    {
        get => _ehVitrine;
        set => SetProperty(ref _ehVitrine, value);
    }
}

public sealed class ProductCategoryOption : ObservableObject
{
    private bool _isSelected;

    /// <summary>
    /// Cria a opção com o estado inicial de seleção.
    /// </summary>
    public ProductCategoryOption(Guid id, string name, bool isSelected)
    {
        Id = id;
        Name = name;
        _isSelected = isSelected;
    }

    public Guid Id { get; }
    public string Name { get; }

    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }
}
