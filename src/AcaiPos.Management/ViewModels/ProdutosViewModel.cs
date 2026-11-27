using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Net.Http;
using AcaiPos.Management.Models;
using AcaiPos.Management.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AcaiPos.Management.ViewModels;

public partial class CategoriaMarcavel : ObservableObject
{
    public Guid Id { get; init; }

    public string Nome { get; init; } = string.Empty;

    public string? Descricao { get; init; }

    public int Ordem { get; init; }

    public bool Ativa { get; init; }

    public bool Padrao { get; init; }

    [ObservableProperty]
    private bool _marcada;
}

public partial class ProdutoLinha
{
    private static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");

    public required ProdutoGestao Produto { get; init; }

    public string Nome => Produto.Name;

    public string Sku => string.IsNullOrWhiteSpace(Produto.Sku) ? "—" : Produto.Sku;

    public string Preco => Produto.SalePrice.ToString("N2", PtBr);
}

public partial class ProdutosViewModel : ObservableObject
{
    private static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");
    private readonly ApiGestao _api;
    private readonly SessaoAtual _sessao;
    private readonly INavigationService _navigation;
    private readonly HashSet<Guid> _marcadas = [];
    private Guid? _editandoProduto;
    private Guid? _editandoCategoria;
    private int _consulta;

    public ProdutosViewModel(ApiGestao api, SessaoAtual sessao, INavigationService navigation)
    {
        _api = api;
        _sessao = sessao;
        _navigation = navigation;
        Grade = new GradeConsulta(ConsultarProdutosAsync);
        GradeCategorias = new GradeConsulta(ConsultarCategoriasAsync);
        LimparProduto();
        LimparCategoria();
    }

    public GradeConsulta Grade { get; }

    public GradeConsulta GradeCategorias { get; }

    public ObservableCollection<ProdutoLinha> Produtos { get; } = [];

    public ObservableCollection<CategoriaMarcavel> Categorias { get; } = [];

    public ObservableCollection<SituacaoOpcao> OpcoesCsosn { get; } = [];

    public ObservableCollection<SituacaoOpcao> OpcoesIcms { get; } = [];

    public ObservableCollection<SituacaoOpcao> OpcoesPis { get; } = [];

    public ObservableCollection<SituacaoOpcao> OpcoesCofins { get; } = [];

    [ObservableProperty]
    private string _termo = string.Empty;

    [ObservableProperty]
    private SearchField _campo = SearchField.Name;

    [ObservableProperty]
    private string _termoCategoria = string.Empty;

    [ObservableProperty]
    private SearchField _campoCategoria = SearchField.Name;

    [ObservableProperty]
    private string _nome = string.Empty;

    [ObservableProperty]
    private string _sku = string.Empty;

    [ObservableProperty]
    private string _codigoBarras = string.Empty;

    [ObservableProperty]
    private string _unidade = "UN";

    [ObservableProperty]
    private string _precoVenda = string.Empty;

    [ObservableProperty]
    private string _precoCusto = string.Empty;

    [ObservableProperty]
    private string _saldo = "0";

    [ObservableProperty]
    private bool _ativo = true;

    [ObservableProperty]
    private string _ncm = string.Empty;

    [ObservableProperty]
    private string _cfop = "5102";

    [ObservableProperty]
    private string _origem = "0";

    [ObservableProperty]
    private string _csosn = "102";

    [ObservableProperty]
    private string _cest = string.Empty;

    [ObservableProperty]
    private string _pisCst = "49";

    [ObservableProperty]
    private string _cofinsCst = "49";

    [ObservableProperty]
    private string _icmsCst = "40";

    [ObservableProperty]
    private string _aliquotaIcms = "0";

    [ObservableProperty]
    private bool _regimeNormal;

    [ObservableProperty]
    private bool _simples = true;

    [ObservableProperty]
    private bool _exigeAliquotaIcms;

    [ObservableProperty]
    private SituacaoOpcao? _csosnSelecionado;

    [ObservableProperty]
    private SituacaoOpcao? _icmsSelecionado;

    [ObservableProperty]
    private SituacaoOpcao? _pisSelecionado;

    [ObservableProperty]
    private SituacaoOpcao? _cofinsSelecionado;

    [ObservableProperty]
    private string _ibsCbsCst = "000";

    [ObservableProperty]
    private string _cClassTrib = "000001";

    [ObservableProperty]
    private string _nomeCategoria = string.Empty;

    [ObservableProperty]
    private string _descricaoCategoria = string.Empty;

    [ObservableProperty]
    private string _ordemCategoria = "0";

    [ObservableProperty]
    private bool _ativaCategoria = true;

    [ObservableProperty]
    private bool _padraoCategoria;

    [ObservableProperty]
    private string? _mensagem;

    [ObservableProperty]
    private bool _ocupado;

    public string TituloEditor => _editandoProduto is null ? "Novo produto" : "Editar produto";

    public string TituloCategoria => _editandoCategoria is null ? "Nova categoria" : "Editar categoria";

    [RelayCommand]
    private Task Pesquisar() => Iniciar(Grade, Termo, Campo, ConsultarProdutosAsync);

    [RelayCommand]
    private Task ListarTodos()
    {
        Grade.Iniciar(null, null);
        return ConsultarProdutosAsync();
    }

    [RelayCommand]
    private Task PesquisarCategorias() => Iniciar(GradeCategorias, TermoCategoria, CampoCategoria, ConsultarCategoriasAsync);

    [RelayCommand]
    private Task ListarCategorias()
    {
        GradeCategorias.Iniciar(null, null);
        return ConsultarCategoriasAsync();
    }

    [RelayCommand]
    private void Voltar() => _navigation.ShowMain();

    [RelayCommand]
    private void Novo() => LimparProduto();

    [RelayCommand]
    private void Editar(ProdutoLinha? linha)
    {
        if (linha is null)
            return;

        var produto = linha.Produto;
        _editandoProduto = produto.Id;
        Nome = produto.Name;
        Sku = produto.Sku;
        CodigoBarras = produto.Barcode ?? string.Empty;
        Unidade = produto.UnitOfMeasure;
        PrecoVenda = produto.SalePrice.ToString("N2", PtBr);
        PrecoCusto = produto.CostPrice?.ToString("N2", PtBr) ?? string.Empty;
        Saldo = produto.StockQuantity.ToString("0.###", PtBr);
        Ativo = produto.IsActive;
        Ncm = produto.Ncm;
        Cfop = produto.Cfop;
        Origem = produto.Origem.ToString(PtBr);
        Csosn = produto.Csosn;
        IcmsCst = produto.IcmsCst;
        AliquotaIcms = produto.AliquotaIcms.ToString("0.####", PtBr);
        Cest = produto.Cest ?? string.Empty;
        PisCst = produto.PisCst;
        CofinsCst = produto.CofinsCst;
        IbsCbsCst = produto.IbsCbsCst;
        CClassTrib = produto.CClassTrib;
        SelecionarSituacoes();
        _marcadas.Clear();
        foreach (var id in produto.CategoryIds)
            _marcadas.Add(id);
        foreach (var categoria in Categorias)
            categoria.Marcada = _marcadas.Contains(categoria.Id);
        OnPropertyChanged(nameof(TituloEditor));
        Mensagem = null;
    }

    [RelayCommand]
    private async Task SalvarAsync()
    {
        if (Ocupado)
            return;

        if (!TentarMoeda(PrecoVenda, obrigatorio: true, out var venda, out var erroVenda))
        {
            Mensagem = erroVenda;
            return;
        }

        if (!TentarMoeda(PrecoCusto, obrigatorio: false, out var custo, out var erroCusto))
        {
            Mensagem = erroCusto;
            return;
        }

        if (!int.TryParse(Origem, NumberStyles.Integer, PtBr, out var origem))
            origem = 0;

        if (ExigeAliquotaIcms && !TentarAliquota(AliquotaIcms, out _))
        {
            Mensagem = "Informe a alíquota de ICMS.";
            return;
        }

        var consulta = ++_consulta;
        Ocupado = true;
        Mensagem = null;
        try
        {
            await _api.SalvarProdutoAsync(_sessao, _editandoProduto, new ProdutoGestao
            {
                Name = Nome,
                Sku = Sku,
                Barcode = CodigoBarras,
                CategoryIds = _marcadas.ToList(),
                SalePrice = venda!.Value,
                CostPrice = custo,
                UnitOfMeasure = Unidade,
                IsActive = Ativo,
                Ncm = Ncm,
                Cfop = Cfop,
                Origem = origem,
                Csosn = CsosnSelecionado?.Codigo ?? Csosn,
                Cest = Cest,
                PisCst = PisSelecionado?.Codigo ?? PisCst,
                CofinsCst = CofinsSelecionado?.Codigo ?? CofinsCst,
                IbsCbsCst = IbsCbsCst,
                CClassTrib = CClassTrib,
                IcmsCst = IcmsSelecionado?.Codigo ?? IcmsCst,
                AliquotaIcms = ExigeAliquotaIcms && TentarAliquota(AliquotaIcms, out var aliquota) ? aliquota : 0
            });
            LimparProduto();
            if (Grade.Ativa)
                await PreencherProdutosAsync();
            Mensagem = "Produto salvo.";
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or InvalidOperationException)
        {
            Mensagem = Falha(ex);
        }
        finally
        {
            if (consulta == _consulta)
                Ocupado = false;
        }
    }

    [RelayCommand]
    private void NovaCategoria() => LimparCategoria();

    [RelayCommand]
    private void EditarCategoria(CategoriaMarcavel? categoria)
    {
        if (categoria is null)
            return;

        _editandoCategoria = categoria.Id;
        NomeCategoria = categoria.Nome;
        DescricaoCategoria = categoria.Descricao ?? string.Empty;
        OrdemCategoria = categoria.Ordem.ToString(PtBr);
        AtivaCategoria = categoria.Ativa;
        PadraoCategoria = categoria.Padrao;
        OnPropertyChanged(nameof(TituloCategoria));
        Mensagem = null;
    }

    [RelayCommand]
    private async Task SalvarCategoriaAsync()
    {
        if (Ocupado)
            return;

        if (!int.TryParse(OrdemCategoria, NumberStyles.Integer, PtBr, out var ordem))
            ordem = 0;

        var consulta = ++_consulta;
        Ocupado = true;
        Mensagem = null;
        try
        {
            await _api.SalvarCategoriaAsync(_sessao, _editandoCategoria, new CategoriaGestao
            {
                Name = NomeCategoria,
                Description = DescricaoCategoria,
                SortOrder = ordem,
                IsActive = AtivaCategoria,
                IsDefault = PadraoCategoria
            });
            LimparCategoria();
            if (GradeCategorias.Ativa)
                await PreencherCategoriasAsync();
            Mensagem = "Categoria salva.";
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or InvalidOperationException)
        {
            Mensagem = Falha(ex);
        }
        finally
        {
            if (consulta == _consulta)
                Ocupado = false;
        }
    }

    private Task Iniciar(GradeConsulta grade, string termo, SearchField campo, Func<Task> consultar)
    {
        if (string.IsNullOrWhiteSpace(termo))
        {
            Mensagem = "Informe o termo da pesquisa.";
            return Task.CompletedTask;
        }

        grade.Iniciar(termo, CampoConsulta.ParaApi(campo));
        return consultar();
    }

    private async Task ConsultarProdutosAsync()
    {
        if (!Grade.Ativa)
            return;

        var consulta = ++_consulta;
        Ocupado = true;
        Mensagem = null;
        try
        {
            await PreencherProdutosAsync();
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or InvalidOperationException)
        {
            if (consulta == _consulta)
            {
                Produtos.Clear();
                Mensagem = Falha(ex);
            }
        }
        finally
        {
            if (consulta == _consulta)
                Ocupado = false;
        }
    }

    private async Task ConsultarCategoriasAsync()
    {
        if (!GradeCategorias.Ativa)
            return;

        var consulta = ++_consulta;
        Ocupado = true;
        Mensagem = null;
        try
        {
            await PreencherCategoriasAsync();
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or InvalidOperationException)
        {
            if (consulta == _consulta)
            {
                Categorias.Clear();
                Mensagem = Falha(ex);
            }
        }
        finally
        {
            if (consulta == _consulta)
                Ocupado = false;
        }
    }

    private async Task PreencherProdutosAsync()
    {
        var pagina = await _api.ListarProdutosAsync(_sessao, Grade.Pagina, GradeConsulta.Tamanho, Grade.Termo, Grade.Campo);
        Produtos.Clear();
        foreach (var produto in pagina.Itens)
            Produtos.Add(new ProdutoLinha { Produto = produto });
        Grade.Aplicar(pagina.Total, pagina.Pagina);
    }

    private async Task PreencherCategoriasAsync()
    {
        var pagina = await _api.ListarCategoriasAsync(
            _sessao,
            GradeCategorias.Pagina,
            GradeConsulta.Tamanho,
            GradeCategorias.Termo,
            GradeCategorias.Campo);
        Categorias.Clear();
        foreach (var categoria in pagina.Itens)
        {
            var item = new CategoriaMarcavel
            {
                Id = categoria.Id,
                Nome = categoria.Name,
                Descricao = categoria.Description,
                Ordem = categoria.SortOrder,
                Ativa = categoria.IsActive,
                Padrao = categoria.IsDefault,
                Marcada = _marcadas.Contains(categoria.Id)
            };
            item.PropertyChanged += OnCategoriaMarcada;
            Categorias.Add(item);
        }

        GradeCategorias.Aplicar(pagina.Total, pagina.Pagina);
    }

    private void OnCategoriaMarcada(object? sender, PropertyChangedEventArgs args)
    {
        if (args.PropertyName != nameof(CategoriaMarcavel.Marcada) || sender is not CategoriaMarcavel categoria)
            return;

        if (categoria.Marcada)
            _marcadas.Add(categoria.Id);
        else
            _marcadas.Remove(categoria.Id);
    }

    public async Task CarregarFiscalAsync()
    {
        try
        {
            var fiscal = await _api.ObterFiscalAsync(_sessao);
            RegimeNormal = fiscal.Crt is 2 or 3;
            Simples = !RegimeNormal;
            Preencher(OpcoesCsosn, fiscal, "Csosn");
            Preencher(OpcoesIcms, fiscal, "Icms");
            Preencher(OpcoesPis, fiscal, "Pis");
            Preencher(OpcoesCofins, fiscal, "Cofins");
            SelecionarSituacoes();
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or InvalidOperationException)
        {
            Mensagem = Falha(ex);
        }
    }

    partial void OnCsosnSelecionadoChanged(SituacaoOpcao? value)
    {
        if (value is not null)
            Csosn = value.Codigo;
    }

    partial void OnIcmsSelecionadoChanged(SituacaoOpcao? value)
    {
        if (value is not null)
            IcmsCst = value.Codigo;
        ExigeAliquotaIcms = RegimeNormal && IcmsCst == "00";
    }

    partial void OnPisSelecionadoChanged(SituacaoOpcao? value)
    {
        if (value is not null)
            PisCst = value.Codigo;
    }

    partial void OnCofinsSelecionadoChanged(SituacaoOpcao? value)
    {
        if (value is not null)
            CofinsCst = value.Codigo;
    }

    private static void Preencher(ObservableCollection<SituacaoOpcao> destino, FiscalGestao fiscal, string tipo)
    {
        destino.Clear();
        foreach (var item in fiscal.Situacoes.Where(item => item.Tipo == tipo))
            destino.Add(item);
    }

    private void SelecionarSituacoes()
    {
        CsosnSelecionado = Escolher(OpcoesCsosn, Csosn);
        IcmsSelecionado = Escolher(OpcoesIcms, IcmsCst);
        PisSelecionado = Escolher(OpcoesPis, PisCst);
        CofinsSelecionado = Escolher(OpcoesCofins, CofinsCst);
        ExigeAliquotaIcms = RegimeNormal && (IcmsSelecionado?.Codigo ?? IcmsCst) == "00";
    }

    private static SituacaoOpcao? Escolher(IEnumerable<SituacaoOpcao> opcoes, string codigo)
        => opcoes.FirstOrDefault(item => item.Codigo == codigo) ?? opcoes.FirstOrDefault();

    private static bool TentarAliquota(string? texto, out decimal valor)
    {
        valor = 0;
        if (string.IsNullOrWhiteSpace(texto))
            return false;
        return decimal.TryParse(texto.Trim(), NumberStyles.Number, PtBr, out valor) && valor > 0;
    }

    private void LimparProduto()
    {
        _marcadas.Clear();
        foreach (var categoria in Categorias)
            categoria.Marcada = false;
        _editandoProduto = null;
        Nome = string.Empty;
        Sku = string.Empty;
        CodigoBarras = string.Empty;
        Unidade = "UN";
        PrecoVenda = string.Empty;
        PrecoCusto = string.Empty;
        Saldo = "0";
        Ativo = true;
        Ncm = string.Empty;
        Cfop = "5102";
        Origem = "0";
        Csosn = "102";
        IcmsCst = "40";
        AliquotaIcms = "0";
        Cest = string.Empty;
        PisCst = "49";
        CofinsCst = "49";
        IbsCbsCst = "000";
        CClassTrib = "000001";
        SelecionarSituacoes();
        foreach (var categoria in Categorias)
            categoria.Marcada = false;
        OnPropertyChanged(nameof(TituloEditor));
    }

    private void LimparCategoria()
    {
        _editandoCategoria = null;
        NomeCategoria = string.Empty;
        DescricaoCategoria = string.Empty;
        OrdemCategoria = "0";
        AtivaCategoria = true;
        PadraoCategoria = false;
        OnPropertyChanged(nameof(TituloCategoria));
    }

    private static bool TentarMoeda(string? texto, bool obrigatorio, out decimal? valor, out string? erro)
    {
        valor = null;
        erro = null;
        if (string.IsNullOrWhiteSpace(texto))
        {
            if (!obrigatorio)
                return true;
            erro = "Informe o preço de venda.";
            return false;
        }

        if (!decimal.TryParse(texto.Trim(), NumberStyles.Number, PtBr, out var lido))
        {
            erro = obrigatorio ? "Preço de venda inválido." : "Preço de custo inválido.";
            return false;
        }

        valor = lido;
        return true;
    }

    private static string Falha(Exception ex)
        => ex is HttpRequestException or TaskCanceledException
            ? "Não foi possível falar com a API."
            : ex.Message;
}
