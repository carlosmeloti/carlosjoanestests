using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Windows.Media.Imaging;
using AcaiPos.Application.Abstractions;
using AcaiPos.Application.Models;
using AcaiPos.Application.Services;
using AcaiPos.Application.Tickets;
using AcaiPos.Desktop.Printing;
using AcaiPos.Domain.Common;
using AcaiPos.Domain.Enums;

namespace AcaiPos.Desktop.ViewModels;

/// <summary>
/// Linha da consulta de ajustes manuais.
/// </summary>
public sealed class LinhaConsultaAjuste
{
    public required AjusteEstoqueConsulta Origem { get; init; }

    public string DataTexto
        => CashMovementTextFormatter.ToLocal(Origem.OcorridoEm).ToString("dd/MM/yyyy HH:mm", CultureInfo.CurrentCulture);

    public string TipoTexto => Origem.Tipo == StockMovementType.Exit ? "Saída" : "Entrada";

    public string Motivo => Origem.Motivo;

    public string ItensTexto => Origem.QuantidadeItens == 1 ? "1 item" : $"{Origem.QuantidadeItens} itens";
}

/// <summary>
/// Consulta um ajuste já gravado e emite o relatório em bobina ou A4.
/// </summary>
public sealed class PesquisaAjusteViewModel : ObservableObject
{
    private readonly CatalogService _catalogo;
    private readonly ICurrentSession _sessao;
    private readonly SpoolerTextPrinter _bobina;
    private readonly AjusteEstoqueA4Printer _a4 = new();
    private readonly AjusteEstoqueTextFormatter _texto = new();
    private readonly Action<string>? _avisar;
    private DateTime? _de = DateTime.Today;
    private DateTime? _ate = DateTime.Today;
    private FiltroTipoAjuste _filtro = FiltroTipoAjuste.Todas;
    private bool _aberta;
    private bool _relatorioAberto;
    private bool _a4Aberto;
    private string _mensagem = string.Empty;
    private string _textoBobina = string.Empty;
    private LinhaConsultaAjuste? _selecionada;
    private AjusteEstoqueImpressao? _impressao;

    public PesquisaAjusteViewModel(
        CatalogService catalogo,
        ICurrentSession sessao,
        SpoolerTextPrinter bobina,
        Action<string>? avisar)
    {
        _catalogo = catalogo;
        _sessao = sessao;
        _bobina = bobina;
        _avisar = avisar;
        AbrirCommand = new RelayCommand(_ => Abrir());
        FecharCommand = new RelayCommand(_ => Fechar());
        BuscarCommand = new RelayCommand(async _ => await BuscarAsync());
        EmitirCommand = new RelayCommand(async _ => await EmitirAsync(), _ => Selecionada is not null);
        FecharRelatorioCommand = new RelayCommand(_ => FecharRelatorio());
        ImprimirBobinaCommand = new RelayCommand(_ => ImprimirBobina(), _ => _impressao is not null);
        AbrirA4Command = new RelayCommand(_ => AbrirA4(), _ => _impressao is not null);
        FecharA4Command = new RelayCommand(_ => A4Aberto = false);
        ImprimirA4Command = new RelayCommand(_ => ImprimirA4(), _ => _impressao is not null);
    }

    public ObservableCollection<LinhaConsultaAjuste> Resultados { get; } = [];
    public ObservableCollection<BitmapImage> A4Paginas { get; } = [];

    public RelayCommand AbrirCommand { get; }
    public RelayCommand FecharCommand { get; }
    public RelayCommand BuscarCommand { get; }
    public RelayCommand EmitirCommand { get; }
    public RelayCommand FecharRelatorioCommand { get; }
    public RelayCommand ImprimirBobinaCommand { get; }
    public RelayCommand AbrirA4Command { get; }
    public RelayCommand FecharA4Command { get; }
    public RelayCommand ImprimirA4Command { get; }

    public bool Aberta
    {
        get => _aberta;
        private set => SetProperty(ref _aberta, value);
    }

    public bool RelatorioAberto
    {
        get => _relatorioAberto;
        private set => SetProperty(ref _relatorioAberto, value);
    }

    public bool A4Aberto
    {
        get => _a4Aberto;
        private set => SetProperty(ref _a4Aberto, value);
    }

    public DateTime? De
    {
        get => _de;
        set => SetProperty(ref _de, value);
    }

    public DateTime? Ate
    {
        get => _ate;
        set => SetProperty(ref _ate, value);
    }

    public bool FiltroTodas
    {
        get => _filtro == FiltroTipoAjuste.Todas;
        set
        {
            if (value)
                DefinirFiltro(FiltroTipoAjuste.Todas);
        }
    }

    public bool FiltroEntrada
    {
        get => _filtro == FiltroTipoAjuste.Entrada;
        set
        {
            if (value)
                DefinirFiltro(FiltroTipoAjuste.Entrada);
        }
    }

    public bool FiltroSaida
    {
        get => _filtro == FiltroTipoAjuste.Saida;
        set
        {
            if (value)
                DefinirFiltro(FiltroTipoAjuste.Saida);
        }
    }

    public string Mensagem
    {
        get => _mensagem;
        private set => SetProperty(ref _mensagem, value);
    }

    public string TextoBobina
    {
        get => _textoBobina;
        private set => SetProperty(ref _textoBobina, value);
    }

    public bool ResultadosVazios => Resultados.Count == 0 && _buscou;

    private bool _buscou;

    public LinhaConsultaAjuste? Selecionada
    {
        get => _selecionada;
        set
        {
            if (SetProperty(ref _selecionada, value))
                EmitirCommand.RaiseCanExecuteChanged();
        }
    }

    private void Abrir()
    {
        De ??= DateTime.Today;
        Ate ??= DateTime.Today;
        Mensagem = string.Empty;
        Aberta = true;
    }

    private void Fechar()
    {
        A4Aberto = false;
        RelatorioAberto = false;
        Aberta = false;
    }

    private async Task BuscarAsync()
    {
        if (De is not DateTime de || Ate is not DateTime ate)
        {
            Mensagem = "Informe o período.";
            return;
        }

        try
        {
            var tipo = _filtro switch
            {
                FiltroTipoAjuste.Entrada => StockMovementType.Entry,
                FiltroTipoAjuste.Saida => StockMovementType.Exit,
                _ => (StockMovementType?)null
            };
            var consultas = await _catalogo.ConsultarAjustesAsync(de, ate, tipo);
            Resultados.Clear();
            foreach (var consulta in consultas)
                Resultados.Add(new LinhaConsultaAjuste { Origem = consulta });
            Selecionada = null;
            _buscou = true;
            RaisePropertyChanged(nameof(ResultadosVazios));
            Mensagem = consultas.Count == 0 ? "Nenhuma movimentação no período." : string.Empty;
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

    private async Task EmitirAsync()
    {
        if (Selecionada is null)
            return;

        try
        {
            var relatorio = await _catalogo.ObterAjusteAsync(Selecionada.Origem.Id);
            if (relatorio is null)
            {
                Mensagem = "Movimentação não encontrada.";
                return;
            }

            var loja = _sessao.CurrentStore;
            _impressao = new AjusteEstoqueImpressao(
                loja?.Code ?? string.Empty,
                loja?.Name ?? string.Empty,
                relatorio,
                DateTime.Now);
            TextoBobina = _texto.Format(_impressao);
            A4Aberto = false;
            RelatorioAberto = true;
            ImprimirBobinaCommand.RaiseCanExecuteChanged();
            AbrirA4Command.RaiseCanExecuteChanged();
            ImprimirA4Command.RaiseCanExecuteChanged();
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

    private void FecharRelatorio()
    {
        A4Aberto = false;
        RelatorioAberto = false;
        TextoBobina = string.Empty;
        A4Paginas.Clear();
        _impressao = null;
        ImprimirBobinaCommand.RaiseCanExecuteChanged();
        AbrirA4Command.RaiseCanExecuteChanged();
        ImprimirA4Command.RaiseCanExecuteChanged();
    }

    private void ImprimirBobina()
    {
        if (_impressao is null)
            return;

        try
        {
            _bobina.Print("Ajuste de estoque", TextoBobina);
            Avisar("Ajuste de estoque enviado para a bobina.");
        }
        catch (DomainException ex)
        {
            Avisar(ex.Message);
        }
        catch (Exception ex)
        {
            Avisar($"Falha na impressão: {ex.Message}");
        }
    }

    private void AbrirA4()
    {
        if (_impressao is null)
            return;

        try
        {
            var paginas = _a4.RenderPreviewPngs(_impressao);
            A4Paginas.Clear();
            foreach (var png in paginas)
                A4Paginas.Add(LoadPng(png));
            A4Aberto = true;
        }
        catch (Exception ex)
        {
            Avisar($"Falha na pré-visualização: {ex.Message}");
        }
    }

    private void ImprimirA4()
    {
        if (_impressao is null)
            return;

        try
        {
            var impresso = _a4.ShowAndPrint(_impressao);
            Avisar(impresso ? "Ajuste de estoque enviado para impressão." : "Impressão cancelada.");
        }
        catch (Exception ex)
        {
            Avisar($"Falha na impressão: {ex.Message}");
        }
    }

    private void DefinirFiltro(FiltroTipoAjuste filtro)
    {
        if (_filtro == filtro)
            return;

        _filtro = filtro;
        RaisePropertyChanged(nameof(FiltroTodas));
        RaisePropertyChanged(nameof(FiltroEntrada));
        RaisePropertyChanged(nameof(FiltroSaida));
    }

    private void Avisar(string mensagem)
    {
        Mensagem = mensagem;
        _avisar?.Invoke(mensagem);
    }

    private static BitmapImage LoadPng(byte[] png)
    {
        var image = new BitmapImage();
        using var stream = new MemoryStream(png);
        image.BeginInit();
        image.CacheOption = BitmapCacheOption.OnLoad;
        image.StreamSource = stream;
        image.EndInit();
        image.Freeze();
        return image;
    }

    private enum FiltroTipoAjuste
    {
        Todas,
        Entrada,
        Saida
    }
}
