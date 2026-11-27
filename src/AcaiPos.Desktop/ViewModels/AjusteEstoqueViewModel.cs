using System.Collections.ObjectModel;
using System.Globalization;
using AcaiPos.Application.Abstractions;
using AcaiPos.Application.Models;
using AcaiPos.Application.Services;
using AcaiPos.Desktop.Printing;
using AcaiPos.Domain.Common;
using AcaiPos.Domain.Enums;

namespace AcaiPos.Desktop.ViewModels;

/// <summary>
/// Ajuste de estoque de vários produtos na mesma operação.
/// </summary>
public sealed class AjusteEstoqueViewModel : ObservableObject
{
    private readonly CatalogService _catalogo;
    private readonly Action<string>? _avisar;
    private readonly Func<Task>? _aposAjuste;
    private readonly PesquisaAjusteViewModel _pesquisa;
    private string _termo = string.Empty;
    private CriterioBuscaEstoque _criterio = CriterioBuscaEstoque.Nome;
    private int _resultadoIndice = -1;
    private Guid? _categoriaId = Guid.Empty;
    private bool _somenteAtivos;
    private bool _buscou;
    private string _motivo = string.Empty;
    private string _observacao = string.Empty;
    private string _mensagem = string.Empty;
    private bool _entradaSelecionada = true;
    private bool _zeragemLigada;

    public AjusteEstoqueViewModel(
        CatalogService catalogo,
        ICurrentSession sessao,
        SpoolerTextPrinter bobina,
        Action<string>? avisar,
        Func<Task>? aposAjuste)
    {
        _catalogo = catalogo;
        _avisar = avisar;
        _aposAjuste = aposAjuste;
        _pesquisa = new PesquisaAjusteViewModel(catalogo, sessao, bobina, avisar);
        BuscarCommand = new RelayCommand(async _ => await BuscarAsync());
        LimparResultadosCommand = new RelayCommand(_ => LimparResultados());
        MoverResultadoCommand = new RelayCommand(MoverResultado, _ => Resultados.Count > 0);
        AdicionarCommand = new RelayCommand(p => Adicionar(p as ProductManageDto));
        RemoverCommand = new RelayCommand(p => Remover(p as LinhaAjusteEstoque));
        DefinirEntradaCommand = new RelayCommand(_ => EntradaSelecionada = true);
        DefinirSaidaCommand = new RelayCommand(_ => EntradaSelecionada = false);
        LigarZeragemCommand = new RelayCommand(_ => ZeragemLigada = true);
        DesligarZeragemCommand = new RelayCommand(_ => ZeragemLigada = false);
        ConfirmarCommand = new RelayCommand(async _ => await ConfirmarAsync());
    }

    public ObservableCollection<CategoryManageDto> Categorias { get; } = [];
    public ObservableCollection<ProductManageDto> Resultados { get; } = [];
    public ObservableCollection<LinhaAjusteEstoque> Linhas { get; } = [];
    public PesquisaAjusteViewModel Pesquisa => _pesquisa;

    public RelayCommand BuscarCommand { get; }
    public RelayCommand LimparResultadosCommand { get; }
    public RelayCommand MoverResultadoCommand { get; }
    public RelayCommand AdicionarCommand { get; }
    public RelayCommand RemoverCommand { get; }
    public RelayCommand DefinirEntradaCommand { get; }
    public RelayCommand DefinirSaidaCommand { get; }
    public RelayCommand LigarZeragemCommand { get; }
    public RelayCommand DesligarZeragemCommand { get; }
    public RelayCommand ConfirmarCommand { get; }

    public string Termo
    {
        get => _termo;
        set => SetProperty(ref _termo, value);
    }

    public bool BuscaPorNome
    {
        get => _criterio == CriterioBuscaEstoque.Nome;
        set
        {
            if (value)
                DefinirCriterio(CriterioBuscaEstoque.Nome);
        }
    }

    public bool BuscaPorSku
    {
        get => _criterio == CriterioBuscaEstoque.Sku;
        set
        {
            if (value)
                DefinirCriterio(CriterioBuscaEstoque.Sku);
        }
    }

    public bool BuscaPorEan
    {
        get => _criterio == CriterioBuscaEstoque.Ean;
        set
        {
            if (value)
                DefinirCriterio(CriterioBuscaEstoque.Ean);
        }
    }

    public int ResultadoIndice
    {
        get => _resultadoIndice;
        set => SetProperty(ref _resultadoIndice, value);
    }

    public Guid? CategoriaId
    {
        get => _categoriaId;
        set => SetProperty(ref _categoriaId, value);
    }

    public bool SomenteAtivos
    {
        get => _somenteAtivos;
        set => SetProperty(ref _somenteAtivos, value);
    }

    public string ResultadosVazios => _buscou && Resultados.Count == 0 ? "Visible" : "Collapsed";

    public string Motivo
    {
        get => _motivo;
        set => SetProperty(ref _motivo, value);
    }

    public string Observacao
    {
        get => _observacao;
        set => SetProperty(ref _observacao, value);
    }

    public string Mensagem
    {
        get => _mensagem;
        private set => SetProperty(ref _mensagem, value);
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

    public async Task CarregarAsync()
    {
        var selecionada = CategoriaId;
        Categorias.Clear();
        Categorias.Add(new CategoryManageDto(Guid.Empty, "Todas", null, 0, true));
        foreach (var categoria in await _catalogo.GetManagedCategoriesAsync())
        {
            if (categoria.IsActive)
                Categorias.Add(categoria);
        }

        CategoriaId = Categorias.Any(categoria => categoria.Id == selecionada) ? selecionada : Guid.Empty;
    }

    private async Task BuscarAsync()
    {
        try
        {
            Resultados.Clear();
            foreach (var produto in await _catalogo.GetManagedProductsAsync(
                         CategoriaId,
                         includeInactive: !SomenteAtivos,
                         nome: _criterio == CriterioBuscaEstoque.Nome ? Termo : null,
                         sku: _criterio == CriterioBuscaEstoque.Sku ? Termo : null,
                         ean: _criterio == CriterioBuscaEstoque.Ean ? Termo : null))
                Resultados.Add(produto);

            ResultadoIndice = -1;
            _buscou = true;
            MoverResultadoCommand.RaiseCanExecuteChanged();
            RaisePropertyChanged(nameof(ResultadosVazios));
            if (Mensagem == "Nenhum produto encontrado.")
                Mensagem = string.Empty;
        }
        catch (DomainException ex)
        {
            Mensagem = ex.Message;
        }
    }

    private void LimparResultados()
    {
        Resultados.Clear();
        ResultadoIndice = -1;
        _buscou = false;
        MoverResultadoCommand.RaiseCanExecuteChanged();
        RaisePropertyChanged(nameof(ResultadosVazios));
    }

    private void MoverResultado(object? parametro)
    {
        if (Resultados.Count == 0)
            return;

        var passo = parametro switch
        {
            int numero => numero,
            string texto when int.TryParse(texto, out var lido) => lido,
            _ => 0
        };
        if (passo == 0)
            return;

        var indice = ResultadoIndice < 0
            ? passo > 0 ? 0 : Resultados.Count - 1
            : ResultadoIndice + passo;
        if (indice < 0)
            indice = 0;
        if (indice >= Resultados.Count)
            indice = Resultados.Count - 1;
        ResultadoIndice = indice;
    }

    private void DefinirCriterio(CriterioBuscaEstoque criterio)
    {
        if (_criterio == criterio)
            return;

        _criterio = criterio;
        RaisePropertyChanged(nameof(BuscaPorNome));
        RaisePropertyChanged(nameof(BuscaPorSku));
        RaisePropertyChanged(nameof(BuscaPorEan));
    }

    private void Adicionar(ProductManageDto? produto)
    {
        if (produto is null)
            return;
        if (Linhas.Any(linha => linha.ProdutoId == produto.Id))
        {
            Mensagem = "Esse produto já está na operação.";
            return;
        }

        Linhas.Add(new LinhaAjusteEstoque(produto.Id, produto.Name, produto.Sku, produto.StockQuantity));
        Mensagem = string.Empty;
    }

    private void Remover(LinhaAjusteEstoque? linha)
    {
        if (linha is not null)
            Linhas.Remove(linha);
    }

    private async Task ConfirmarAsync()
    {
        try
        {
            var pedido = new AjusteEstoquePedido(
                EntradaSelecionada ? StockMovementType.Entry : StockMovementType.Exit,
                Motivo,
                Observacao,
                ZeragemLigada,
                Linhas.Select(linha => new AjusteEstoqueLinha(linha.ProdutoId, linha.LerQuantidade())).ToList());

            await _catalogo.AjustarEstoqueAsync(pedido);
            Linhas.Clear();
            Motivo = string.Empty;
            Observacao = string.Empty;
            ZeragemLigada = false;
            EntradaSelecionada = true;
            await BuscarAsync();
            Mensagem = "Estoque ajustado.";
            _avisar?.Invoke(Mensagem);
            if (_aposAjuste is not null)
                await _aposAjuste();
        }
        catch (DomainException ex)
        {
            Mensagem = ex.Message;
        }
        catch (Exception ex)
        {
            Mensagem = $"Erro: {ex.Message}";
        }
    }
}

public enum CriterioBuscaEstoque
{
    Nome,
    Sku,
    Ean
}

public sealed class LinhaAjusteEstoque : ObservableObject
{
    private string _quantidadeTexto = string.Empty;

    public LinhaAjusteEstoque(Guid produtoId, string nome, string sku, decimal saldo)
    {
        ProdutoId = produtoId;
        Nome = nome;
        Sku = sku;
        Saldo = saldo;
    }

    public Guid ProdutoId { get; }
    public string Nome { get; }
    public string Sku { get; }
    public decimal Saldo { get; }
    public string SaldoTexto => Saldo.ToString("0.###", CultureInfo.CurrentCulture);

    public string QuantidadeTexto
    {
        get => _quantidadeTexto;
        set => SetProperty(ref _quantidadeTexto, value);
    }

    public decimal LerQuantidade()
    {
        var texto = (QuantidadeTexto ?? string.Empty).Trim();
        if (decimal.TryParse(texto, NumberStyles.Number, CultureInfo.CurrentCulture, out var quantidade)
            || decimal.TryParse(texto, NumberStyles.Number, CultureInfo.InvariantCulture, out quantidade))
            return quantidade;

        throw new DomainException($"Informe a quantidade de {Nome}.");
    }
}
