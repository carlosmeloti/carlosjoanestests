using System.Collections.ObjectModel;
using System.Globalization;
using AcaiPos.Application.Models;
using AcaiPos.Application.Services;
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
    private string _busca = string.Empty;
    private string _motivo = string.Empty;
    private string _observacao = string.Empty;
    private string _mensagem = string.Empty;
    private bool _entradaSelecionada = true;
    private bool _zeragemLigada;

    public AjusteEstoqueViewModel(CatalogService catalogo, Action<string>? avisar, Func<Task>? aposAjuste)
    {
        _catalogo = catalogo;
        _avisar = avisar;
        _aposAjuste = aposAjuste;
        BuscarCommand = new RelayCommand(async _ => await BuscarAsync());
        AdicionarCommand = new RelayCommand(p => Adicionar(p as ProductManageDto));
        RemoverCommand = new RelayCommand(p => Remover(p as LinhaAjusteEstoque));
        DefinirEntradaCommand = new RelayCommand(_ => EntradaSelecionada = true);
        DefinirSaidaCommand = new RelayCommand(_ => EntradaSelecionada = false);
        LigarZeragemCommand = new RelayCommand(_ => ZeragemLigada = true);
        DesligarZeragemCommand = new RelayCommand(_ => ZeragemLigada = false);
        ConfirmarCommand = new RelayCommand(async _ => await ConfirmarAsync());
    }

    public ObservableCollection<ProductManageDto> Resultados { get; } = [];
    public ObservableCollection<LinhaAjusteEstoque> Linhas { get; } = [];

    public RelayCommand BuscarCommand { get; }
    public RelayCommand AdicionarCommand { get; }
    public RelayCommand RemoverCommand { get; }
    public RelayCommand DefinirEntradaCommand { get; }
    public RelayCommand DefinirSaidaCommand { get; }
    public RelayCommand LigarZeragemCommand { get; }
    public RelayCommand DesligarZeragemCommand { get; }
    public RelayCommand ConfirmarCommand { get; }

    public string Busca
    {
        get => _busca;
        set => SetProperty(ref _busca, value);
    }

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

    private async Task BuscarAsync()
    {
        try
        {
            Resultados.Clear();
            foreach (var produto in await _catalogo.GetManagedProductsAsync(search: Busca, includeInactive: false))
                Resultados.Add(produto);
            Mensagem = Resultados.Count == 0 ? "Nenhum produto encontrado." : string.Empty;
        }
        catch (DomainException ex)
        {
            Mensagem = ex.Message;
        }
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
