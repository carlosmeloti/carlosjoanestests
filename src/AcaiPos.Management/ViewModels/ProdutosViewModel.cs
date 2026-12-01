using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Net.Http;
using AcaiPos.Domain.Entities;
using AcaiPos.Management.Imagens;
using AcaiPos.Management.Models;
using AcaiPos.Management.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AcaiPos.Management.ViewModels;

public partial class CategoriaMarcavel : ObservableObject
{
    public Guid Id { get; init; }

    public string Nome { get; init; } = string.Empty;

    [ObservableProperty]
    private bool _marcada;
}

public partial class FotoProdutoGestao : ObservableObject
{
    public FotoProdutoGestao(Guid id, string conteudo, bool ehVitrine)
    {
        Id = id;
        Conteudo = conteudo;
        _ehVitrine = ehVitrine;
        Previa = ImagemLogo.DeBase64(conteudo);
    }

    public Guid Id { get; }

    public string Conteudo { get; }

    public ImageSource? Previa { get; }

    public ProdutosViewModel? Dono { get; set; }

    [ObservableProperty]
    private bool _ehVitrine;

    partial void OnEhVitrineChanged(bool value)
    {
        if (!value || Dono is null)
            return;

        foreach (var outra in Dono.Fotos)
        {
            if (!ReferenceEquals(outra, this) && outra.EhVitrine)
                outra.EhVitrine = false;
        }
    }
}

public partial class ProdutoLinha : ObservableObject
{
    private static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");

    public required ProdutoGestao Produto { get; init; }

    [ObservableProperty]
    private bool _selecionada;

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
    private readonly List<CategoriaGestao> _catalogo = [];
    private Guid? _editandoProduto;
    private int _consulta;
    private int _imagens;

    public ProdutosViewModel(ApiGestao api, SessaoAtual sessao, INavigationService navigation)
    {
        _api = api;
        _sessao = sessao;
        _navigation = navigation;
        Grade = new GradeConsulta(ConsultarProdutosAsync);
        TipoEan = TiposEan[0];
        LimparProduto();
    }

    public GradeConsulta Grade { get; }

    public ObservableCollection<ProdutoLinha> Produtos { get; } = [];

    public ObservableCollection<CategoriaMarcavel> Categorias { get; } = [];

    public ObservableCollection<FotoProdutoGestao> Fotos { get; } = [];

    public ObservableCollection<SituacaoOpcao> OpcoesCsosn { get; } = [];

    public ObservableCollection<SituacaoOpcao> OpcoesIcms { get; } = [];

    public ObservableCollection<SituacaoOpcao> OpcoesPis { get; } = [];

    public ObservableCollection<SituacaoOpcao> OpcoesCofins { get; } = [];

    public ObservableCollection<TipoEanOpcao> TiposEan { get; } = new()
    {
        new TipoEanOpcao { Tipo = 13, Rotulo = "EAN-13" },
        new TipoEanOpcao { Tipo = 8, Rotulo = "EAN-8" }
    };

    [ObservableProperty]
    private string _termo = string.Empty;

    [ObservableProperty]
    private SearchField _campo = SearchField.Name;

    [ObservableProperty]
    private string _nome = string.Empty;

    [ObservableProperty]
    private string _sku = string.Empty;

    [ObservableProperty]
    private string _codigoBarras = string.Empty;

    [ObservableProperty]
    private TipoEanOpcao? _tipoEan;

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
    private ProdutoLinha? _linhaAtual;

    [ObservableProperty]
    private string? _mensagem;

    [ObservableProperty]
    private bool _ocupado;

    public string TituloEditor => _editandoProduto is null ? "Novo produto" : "Editar produto";

    public bool PodeIncluirImagem => _editandoProduto is not null && Fotos.Count < ProductImage.Maximo;

    public string? AvisoImagens => _editandoProduto is null ? "Salve o produto antes de incluir imagens." : null;

    private bool PodeSalvarImagens() => _editandoProduto is not null && !Ocupado;

    [RelayCommand]
    private Task Pesquisar() => Iniciar(Grade, Termo, Campo, ConsultarProdutosAsync);

    [RelayCommand]
    private Task ListarTodos()
    {
        Grade.Iniciar(null, null);
        return ConsultarProdutosAsync();
    }

    [RelayCommand]
    private void Voltar() => _navigation.ShowMain();

    [RelayCommand]
    private void Novo() => LimparProduto();

    public void MoverLinha(int passo)
    {
        if (Produtos.Count == 0 || passo == 0)
            return;

        var indice = LinhaAtual is null ? -1 : Produtos.IndexOf(LinhaAtual);
        if (indice < 0)
            indice = passo > 0 ? -1 : 0;

        MarcarLinha(Produtos[Math.Clamp(indice + passo, 0, Produtos.Count - 1)]);
    }

    [RelayCommand]
    private void SelecionarLinha(ProdutoLinha? linha)
    {
        if (linha is null || !Produtos.Contains(linha))
            return;

        MarcarLinha(linha);
    }

    private void MarcarLinha(ProdutoLinha linha)
    {
        foreach (var item in Produtos)
            item.Selecionada = ReferenceEquals(item, linha);

        LinhaAtual = linha;
    }

    [RelayCommand]
    private async Task Editar(ProdutoLinha? linha)
    {
        if (linha is null)
            return;

        MarcarLinha(linha);
        AplicarProduto(linha.Produto);
        Mensagem = null;
        await CarregarImagensAsync(linha.Produto.Id);
    }

    private void AplicarProduto(ProdutoGestao produto)
    {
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
        MontarOpcoes();
        OnPropertyChanged(nameof(TituloEditor));
        NotificarImagens();
    }

    public async Task IncluirArquivosAsync(IReadOnlyList<Stream> arquivos)
    {
        if (_editandoProduto is null)
        {
            Mensagem = AvisoImagens;
            return;
        }

        var incluidas = 0;
        foreach (var arquivo in arquivos)
        {
            if (Fotos.Count >= ProductImage.Maximo)
                break;

            try
            {
                var conteudo = await RedutorDeImagem.ParaJpegAsync(arquivo);
                Fotos.Add(new FotoProdutoGestao(Guid.Empty, conteudo, false) { Dono = this });
                incluidas++;
            }
            catch (InvalidOperationException ex)
            {
                Mensagem = ex.Message;
                break;
            }
        }

        NotificarImagens();
        if (incluidas > 0)
            Mensagem = incluidas == 1 ? "Imagem incluída. Salve as imagens." : incluidas + " imagens incluídas. Salve as imagens.";
    }

    [RelayCommand]
    private void RemoverImagem(FotoProdutoGestao? foto)
    {
        if (foto is null)
            return;

        Fotos.Remove(foto);
        NotificarImagens();
    }

    [RelayCommand(CanExecute = nameof(PodeSalvarImagens))]
    private async Task SalvarImagens()
    {
        if (Ocupado || _editandoProduto is not Guid produtoId)
            return;

        var consulta = ++_consulta;
        Ocupado = true;
        Mensagem = null;
        try
        {
            var gravadas = await _api.SalvarImagensAsync(_sessao, produtoId, new ImagensProdutoGestao
            {
                Imagens = Fotos.Select(item => new ImagemProdutoGestao
                {
                    Id = item.Id,
                    Conteudo = item.Conteudo,
                    EhVitrine = item.EhVitrine
                }).ToList()
            });
            if (consulta != _consulta || _editandoProduto != produtoId)
                return;

            AplicarImagens(gravadas);
            Mensagem = "Imagens salvas.";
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

    private async Task CarregarImagensAsync(Guid produtoId)
    {
        var consulta = ++_imagens;
        try
        {
            var lidas = await _api.ObterImagensAsync(_sessao, produtoId);
            if (consulta != _imagens || _editandoProduto != produtoId)
                return;

            AplicarImagens(lidas);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or InvalidOperationException)
        {
            if (consulta == _imagens)
                Mensagem = Falha(ex);
        }
    }

    private void AplicarImagens(ImagensProdutoGestao conjunto)
    {
        Fotos.Clear();
        foreach (var imagem in conjunto.Imagens.OrderBy(item => item.Ordem))
            Fotos.Add(new FotoProdutoGestao(imagem.Id, imagem.Conteudo, imagem.EhVitrine) { Dono = this });
        NotificarImagens();
    }

    private void NotificarImagens()
    {
        OnPropertyChanged(nameof(PodeIncluirImagem));
        OnPropertyChanged(nameof(AvisoImagens));
        SalvarImagensCommand.NotifyCanExecuteChanged();
    }

    partial void OnOcupadoChanged(bool value) => SalvarImagensCommand.NotifyCanExecuteChanged();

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
            if (_editandoProduto is null && string.IsNullOrWhiteSpace(CodigoBarras))
            {
                var gerado = await _api.ReservarEanAsync(_sessao, null);
                CodigoBarras = gerado.Codigo;
                TipoEan = TiposEan.FirstOrDefault(item => item.Tipo == gerado.Tipo) ?? TipoEan;
            }

            var salvo = await _api.SalvarProdutoAsync(_sessao, _editandoProduto, new ProdutoGestao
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
            AplicarProduto(salvo);
            if (Grade.Ativa)
                await PreencherProdutosAsync(salvo.Id);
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
    private async Task GerarEanAsync()
    {
        if (Ocupado)
            return;
        if (TipoEan is null)
        {
            Mensagem = "Escolha o tipo de EAN.";
            return;
        }

        var consulta = ++_consulta;
        Ocupado = true;
        Mensagem = null;
        try
        {
            var gerado = await _api.ReservarEanAsync(_sessao, TipoEan.Tipo);
            CodigoBarras = gerado.Codigo;
            Mensagem = "Código gerado. Salve o produto para gravar.";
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
                LinhaAtual = null;
                Mensagem = Falha(ex);
            }
        }
        finally
        {
            if (consulta == _consulta)
                Ocupado = false;
        }
    }

    private async Task PreencherProdutosAsync(Guid? manter = null)
    {
        var pagina = await _api.ListarProdutosAsync(_sessao, Grade.Pagina, GradeConsulta.Tamanho, Grade.Termo, Grade.Campo);
        Produtos.Clear();
        foreach (var produto in pagina.Itens)
            Produtos.Add(new ProdutoLinha { Produto = produto });
        Grade.Aplicar(pagina.Total, pagina.Pagina);
        var linha = manter is Guid id ? Produtos.FirstOrDefault(item => item.Produto.Id == id) : null;
        if (linha is not null)
            MarcarLinha(linha);
        else if (manter is null && Produtos.Count > 0)
            MarcarLinha(Produtos[0]);
        else
            LinhaAtual = null;
    }

    public async Task CarregarCategoriasAsync()
    {
        try
        {
            var todas = new List<CategoriaGestao>();
            var numero = 1;
            while (numero <= 50)
            {
                var pagina = await _api.ListarCategoriasAsync(_sessao, numero, 100, null, null);
                todas.AddRange(pagina.Itens);
                if (todas.Count >= pagina.Total || pagina.Itens.Count == 0)
                    break;

                numero++;
            }

            _catalogo.Clear();
            _catalogo.AddRange(todas);
            MontarOpcoes();
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or InvalidOperationException)
        {
            Mensagem = Falha(ex);
        }
    }

    private void MontarOpcoes()
    {
        foreach (var categoria in Categorias)
            categoria.PropertyChanged -= OnCategoriaMarcada;

        Categorias.Clear();
        foreach (var categoria in _catalogo.Where(item => item.IsActive || _marcadas.Contains(item.Id)))
        {
            var item = new CategoriaMarcavel
            {
                Id = categoria.Id,
                Nome = categoria.Name,
                Marcada = _marcadas.Contains(categoria.Id)
            };
            item.PropertyChanged += OnCategoriaMarcada;
            Categorias.Add(item);
        }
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
            TipoEan = TiposEan.FirstOrDefault(item => item.Tipo == fiscal.EanPadrao) ?? TiposEan[0];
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
        MontarOpcoes();
        Fotos.Clear();
        _imagens++;
        OnPropertyChanged(nameof(TituloEditor));
        NotificarImagens();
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
