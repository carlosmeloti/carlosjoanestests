using System.Collections.ObjectModel;
using System.Globalization;
using AcaiPos.Management.Printing;
using AcaiPos.Management.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AcaiPos.Management.ViewModels;

public enum CriterioBuscaEtiqueta
{
    Nome,
    Sku,
    Codigo
}

public partial class LinhaImpressao : ObservableObject
{
    public required ProdutoGestao Produto { get; init; }

    public string Nome => Produto.Name;

    public string Sku => Produto.Sku;

    [ObservableProperty]
    private string _quantidade = "1";
}

public partial class ImpressaoEtiquetaViewModel : ObservableObject
{
    private const int TamanhoBusca = 50;
    private static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");
    private readonly ApiGestao _api;
    private readonly SessaoAtual _sessao;
    private readonly INavigationService _navigation;
    private byte[]? _logo;
    private string _nomeLoja = string.Empty;
    private bool _aplicandoAvanco;

    public ImpressaoEtiquetaViewModel(ApiGestao api, SessaoAtual sessao, INavigationService navigation)
    {
        _api = api;
        _sessao = sessao;
        _navigation = navigation;
    }

    public ObservableCollection<ModeloLinha> Modelos { get; } = [];

    public ObservableCollection<string> Impressoras { get; } = [];

    public ObservableCollection<ProdutoGestao> Resultados { get; } = [];

    public ObservableCollection<LinhaImpressao> Fila { get; } = [];

    [ObservableProperty]
    private ModeloLinha? _modeloSelecionado;

    [ObservableProperty]
    private string? _impressoraSelecionada;

    [ObservableProperty]
    private AvancoImpressora _avanco = AvancoImpressora.Etiqueta;

    [ObservableProperty]
    private string _termo = string.Empty;

    [ObservableProperty]
    private CriterioBuscaEtiqueta _criterio = CriterioBuscaEtiqueta.Nome;

    [ObservableProperty]
    private bool _buscou;

    [ObservableProperty]
    private string? _mensagem;

    [ObservableProperty]
    private bool _ocupado;

    public bool SemResultado => Buscou && Resultados.Count == 0;

    partial void OnBuscouChanged(bool value)
    {
        _ = value;
        OnPropertyChanged(nameof(SemResultado));
    }

    [RelayCommand]
    private async Task CarregarAsync()
    {
        if (Ocupado)
            return;
        Ocupado = true;
        Mensagem = null;
        try
        {
            var lista = await _api.ListarEtiquetasAsync(_sessao);
            _nomeLoja = lista.NomeLoja;
            var logo = await _api.ObterLogoAsync(_sessao);
            _logo = LerLogo(logo.Logo);
            Modelos.Clear();
            foreach (var item in lista.Itens)
                Modelos.Add(new ModeloLinha { Modelo = item });
            ModeloSelecionado = Modelos.FirstOrDefault(item => item.Modelo.Padrao) ?? Modelos.FirstOrDefault();
            Impressoras.Clear();
            foreach (var nome in ImpressoraEtiqueta.Instaladas())
                Impressoras.Add(nome);
            var salva = Preferences.Default.Get(ChaveImpressora(), string.Empty);
            ImpressoraSelecionada = Impressoras.Contains(salva) ? salva : Impressoras.FirstOrDefault();
            if (Modelos.Count == 0)
                Mensagem = "Grave um modelo em Configurações antes de imprimir.";
            else if (Impressoras.Count == 0)
                Mensagem = ImpressoraEtiqueta.SemImpressora;
        }
        catch (Exception ex)
        {
            Mensagem = ex.Message;
        }
        finally
        {
            Ocupado = false;
        }
    }

    [RelayCommand]
    private async Task BuscarAsync()
    {
        Mensagem = null;
        try
        {
            var pagina = await _api.ListarProdutosAsync(_sessao, 1, TamanhoBusca, Termo, CampoApi());
            Resultados.Clear();
            foreach (var item in pagina.Itens)
                Resultados.Add(item);
            Buscou = true;
            OnPropertyChanged(nameof(SemResultado));
        }
        catch (Exception ex)
        {
            Mensagem = ex.Message;
        }
    }

    [RelayCommand]
    private void Incluir(ProdutoGestao produto)
    {
        var existente = Fila.FirstOrDefault(item => item.Produto.Id == produto.Id);
        if (existente is not null)
        {
            if (int.TryParse(existente.Quantidade, NumberStyles.Integer, CultureInfo.InvariantCulture, out var atual)
                || int.TryParse(existente.Quantidade, NumberStyles.Integer, PtBr, out atual))
                existente.Quantidade = (atual + 1).ToString(CultureInfo.InvariantCulture);
            return;
        }

        Fila.Add(new LinhaImpressao { Produto = produto });
    }

    [RelayCommand]
    private void Tirar(LinhaImpressao linha) => Fila.Remove(linha);

    [RelayCommand]
    private void Imprimir()
    {
        Mensagem = null;
        if (ModeloSelecionado is null)
        {
            Mensagem = "Grave um modelo em Configurações antes de imprimir.";
            return;
        }

        if (ModeloSelecionado.Modelo.Elementos.Count == 0)
        {
            Mensagem = "O modelo não tem campos.";
            return;
        }

        if (string.IsNullOrWhiteSpace(ImpressoraSelecionada))
        {
            Mensagem = ImpressoraEtiqueta.SemImpressora;
            return;
        }

        try
        {
            var linhas = Fila.ToList();
            var faces = new List<ConteudoEtiqueta>();
            foreach (var linha in linhas)
            {
                if (!int.TryParse(linha.Quantidade, NumberStyles.Integer, CultureInfo.InvariantCulture, out var quantidade)
                    && !int.TryParse(linha.Quantidade, NumberStyles.Integer, PtBr, out quantidade))
                    throw new InvalidOperationException("Informe a quantidade de " + linha.Nome + ".");
                if (quantidade < 1)
                    throw new InvalidOperationException("Informe a quantidade de " + linha.Nome + ".");
                if (quantidade > 500)
                    throw new InvalidOperationException("A quantidade máxima por produto é 500.");
                var conteudo = Conteudo(linha.Produto);
                for (var i = 0; i < quantidade; i++)
                    faces.Add(conteudo);
            }

            if (faces.Count == 0)
                throw new InvalidOperationException("Escolha ao menos um produto.");

            ImpressoraEtiqueta.Imprimir(ImpressoraSelecionada, ModeloSelecionado.Modelo, faces, Avanco);
            Preferences.Default.Set(ChaveImpressora(), ImpressoraSelecionada);
            Mensagem = linhas.Count + (linhas.Count == 1 ? " produto, " : " produtos, ")
                + faces.Count + " etiquetas enviadas para " + ImpressoraSelecionada + ".";
        }
        catch (Exception ex)
        {
            Mensagem = ex.Message;
        }
    }

    [RelayCommand]
    private void Voltar() => _navigation.ShowMain();

    private string CampoApi() => Criterio switch
    {
        CriterioBuscaEtiqueta.Sku => "sku",
        CriterioBuscaEtiqueta.Codigo => "codigo",
        _ => "produto"
    };

    private ConteudoEtiqueta Conteudo(ProdutoGestao produto) => new()
    {
        Nome = produto.Name,
        Preco = produto.SalePrice,
        Sku = produto.Sku,
        CodigoBarras = produto.Barcode,
        Unidade = produto.UnitOfMeasure,
        NomeLoja = string.IsNullOrWhiteSpace(_nomeLoja) ? "Loja" : _nomeLoja,
        Logo = _logo
    };

    private static byte[]? LerLogo(string? base64)
    {
        if (string.IsNullOrWhiteSpace(base64))
            return null;
        try
        {
            return Convert.FromBase64String(base64);
        }
        catch (FormatException)
        {
            return null;
        }
    }

    partial void OnImpressoraSelecionadaChanged(string? value) => AplicarAvancoSalvo(value);

    partial void OnAvancoChanged(AvancoImpressora value)
    {
        if (_aplicandoAvanco || string.IsNullOrWhiteSpace(ImpressoraSelecionada))
            return;
        Preferences.Default.Set(ChaveAvanco(ImpressoraSelecionada), value.ToString());
    }

    private void AplicarAvancoSalvo(string? impressora)
    {
        _aplicandoAvanco = true;
        try
        {
            if (string.IsNullOrWhiteSpace(impressora))
            {
                Avanco = AvancoImpressora.Etiqueta;
                return;
            }

            var salvo = Preferences.Default.Get(ChaveAvanco(impressora), string.Empty);
            Avanco = Enum.TryParse<AvancoImpressora>(salvo, out var modo)
                ? modo
                : ImpressoraEtiqueta.SugerirAvanco(impressora);
        }
        finally
        {
            _aplicandoAvanco = false;
        }
    }

    private string ChaveImpressora() => "etiqueta-impressora-" + _sessao.LojaId;

    private string ChaveAvanco(string impressora) => "etiqueta-avanco-" + _sessao.LojaId + "-" + impressora;
}
