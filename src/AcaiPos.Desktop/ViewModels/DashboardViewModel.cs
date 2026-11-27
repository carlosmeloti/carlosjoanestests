using System.Globalization;
using AcaiPos.Application.Services;
using AcaiPos.Desktop.Controls;

namespace AcaiPos.Desktop.ViewModels;

/// <summary>
/// Operador no ranking do painel.
/// </summary>
public sealed class OperadorPainel
{
    public string Nome { get; init; } = string.Empty;
    public string Resumo { get; init; } = string.Empty;
    public double Participacao { get; init; }
}

/// <summary>
/// Vendedor no gráfico de comissão do painel.
/// </summary>
public sealed class VendedorPainel
{
    public string Nome { get; init; } = string.Empty;
    public string Resumo { get; init; } = string.Empty;
}

/// <summary>
/// Estado visual do painel de desempenho do caixa.
/// </summary>
public sealed class DashboardViewModel : ObservableObject
{
    private static readonly CultureInfo Cultura = CultureInfo.GetCultureInfo("pt-BR");

    private readonly DashboardService _service;
    private readonly Action<string> _status;
    private PeriodoPainel _periodo = PeriodoPainel.Hoje;
    private bool _carregando;
    private string _faturamentoTexto = 0m.ToString("C", Cultura);
    private string _vendasTexto = "0";
    private string _ticketTexto = 0m.ToString("C", Cultura);
    private string _canceladasTexto = "0";
    private string _descontosTexto = 0m.ToString("C", Cultura);
    private string _variacaoTexto = string.Empty;
    private string _totalFormasTexto = 0m.ToString("C", Cultura);
    private bool _variacaoPositiva;
    private bool _variacaoNegativa;
    private bool _temCanceladas;
    private bool _temSerie;
    private bool _temFormas;
    private bool _temProdutos;
    private bool _temOperadores;
    private bool _temVendedores;
    private bool _seriePorHora = true;
    private IndiceVendedor _indiceVendedor = IndiceVendedor.Comissao;
    private IReadOnlyList<VendedorDesempenho> _baseVendedores = [];

    public DashboardViewModel(DashboardService service, Action<string> status)
    {
        _service = service;
        _status = status;
        SelecionarPeriodoCommand = new RelayCommand(async p => await SelecionarAsync(p?.ToString()), _ => !_carregando);
        AtualizarCommand = new RelayCommand(async _ => await CarregarAsync(), _ => !_carregando);
        OrdenarVendedoresCommand = new RelayCommand(p => OrdenarVendedores(p?.ToString()));
    }

    public RelayCommand SelecionarPeriodoCommand { get; }
    public RelayCommand AtualizarCommand { get; }
    public RelayCommand OrdenarVendedoresCommand { get; }

    public IReadOnlyList<PontoGrafico> Serie { get; private set; } = [];
    public IReadOnlyList<PontoGrafico> Fatias { get; private set; } = [];
    public IReadOnlyList<PontoGrafico> Produtos { get; private set; } = [];
    public IReadOnlyList<PontoGrafico> VendedoresBarras { get; private set; } = [];
    public IReadOnlyList<OperadorPainel> Operadores { get; private set; } = [];
    public IReadOnlyList<VendedorPainel> Vendedores { get; private set; } = [];

    public string FaturamentoTexto => _faturamentoTexto;
    public string VendasTexto => _vendasTexto;
    public string TicketTexto => _ticketTexto;
    public string CanceladasTexto => _canceladasTexto;
    public string DescontosTexto => _descontosTexto;
    public string VariacaoTexto => _variacaoTexto;
    public string TotalFormasTexto => _totalFormasTexto;
    public bool VariacaoPositiva => _variacaoPositiva;
    public bool VariacaoNegativa => _variacaoNegativa;
    public bool TemVariacao => _variacaoTexto.Length > 0;
    public bool TemCanceladas => _temCanceladas;
    public bool TemSerie => _temSerie;
    public bool TemFormas => _temFormas;
    public bool TemProdutos => _temProdutos;
    public bool TemOperadores => _temOperadores;
    public bool TemVendedores => _temVendedores;
    public bool SeriePorHora => _seriePorHora;
    public bool BarrasEmMoeda => _indiceVendedor != IndiceVendedor.Produtos;
    public bool OrdenadoPorComissao => _indiceVendedor == IndiceVendedor.Comissao;
    public bool OrdenadoPorVendas => _indiceVendedor == IndiceVendedor.Vendas;
    public bool OrdenadoPorProdutos => _indiceVendedor == IndiceVendedor.Produtos;
    public bool OrdenadoPorTicket => _indiceVendedor == IndiceVendedor.Ticket;
    public bool EhHoje => _periodo == PeriodoPainel.Hoje;
    public bool EhSete => _periodo == PeriodoPainel.SeteDias;
    public bool EhTrinta => _periodo == PeriodoPainel.TrintaDias;

    public string PeriodoRotulo => _periodo switch
    {
        PeriodoPainel.SeteDias => "Últimos 7 dias neste terminal",
        PeriodoPainel.TrintaDias => "Últimos 30 dias neste terminal",
        _ => "Hoje neste terminal"
    };

    public string TituloSerie => _seriePorHora ? "Faturamento por hora" : "Faturamento por dia";

    public async Task<bool> CarregarAsync()
    {
        if (_carregando)
            return false;

        _carregando = true;
        SelecionarPeriodoCommand.RaiseCanExecuteChanged();
        AtualizarCommand.RaiseCanExecuteChanged();
        try
        {
            Aplicar(await _service.ConsultarAsync(_periodo));
            return true;
        }
        catch (Exception ex)
        {
            LimparNumeros();
            _status($"Erro ao carregar o painel: {ex.Message}");
            return false;
        }
        finally
        {
            _carregando = false;
            SelecionarPeriodoCommand.RaiseCanExecuteChanged();
            AtualizarCommand.RaiseCanExecuteChanged();
        }
    }

    public void Limpar()
    {
        _periodo = PeriodoPainel.Hoje;
        PublicarPeriodo();
        LimparNumeros();
    }

    private async Task SelecionarAsync(string? valor)
    {
        var periodo = valor switch
        {
            "7" => PeriodoPainel.SeteDias,
            "30" => PeriodoPainel.TrintaDias,
            _ => PeriodoPainel.Hoje
        };

        if (periodo == _periodo)
            return;

        _periodo = periodo;
        PublicarPeriodo();
        await CarregarAsync();
    }

    private void Aplicar(PainelDesempenho painel)
    {
        _faturamentoTexto = painel.Faturamento.ToString("C", Cultura);
        _vendasTexto = painel.Vendas.ToString(Cultura);
        _ticketTexto = painel.TicketMedio.ToString("C", Cultura);
        _canceladasTexto = painel.Canceladas.ToString(Cultura);
        _descontosTexto = painel.Descontos.ToString("C", Cultura);
        _temCanceladas = painel.Canceladas > 0;
        _variacaoPositiva = painel.VariacaoPercentual is > 0;
        _variacaoNegativa = painel.VariacaoPercentual is < 0;
        _variacaoTexto = painel.VariacaoPercentual is decimal variacao
            ? $"{variacao.ToString("+0.0;-0.0;0", Cultura)}% vs. anterior"
            : painel.Faturamento > 0 ? "sem base anterior" : string.Empty;
        _seriePorHora = painel.SeriePorHora;
        _temSerie = painel.Vendas > 0;

        Serie = painel.Serie.Select((ponto, indice) => new PontoGrafico
        {
            Rotulo = ponto.Rotulo,
            Valor = (double)ponto.Valor,
            Indice = indice,
            Texto = string.IsNullOrWhiteSpace(ponto.Complemento)
                ? $"{ponto.Rotulo} · {ponto.Valor.ToString("C", Cultura)}"
                : $"{ponto.Complemento} · {ponto.Valor.ToString("C", Cultura)}"
        }).ToList();

        var totalFormas = painel.Formas.Sum(f => f.Valor);
        Fatias = painel.Formas.Select((fatia, indice) => new PontoGrafico
        {
            Rotulo = fatia.Nome,
            Valor = (double)fatia.Valor,
            Indice = indice,
            Texto = fatia.Valor.ToString("C", Cultura),
            Detalhe = totalFormas <= 0 ? "0%" : (fatia.Valor / totalFormas * 100m).ToString("0.0", Cultura) + "%"
        }).ToList();
        _totalFormasTexto = totalFormas.ToString("C", Cultura);
        _temFormas = Fatias.Count > 0;

        Produtos = painel.Produtos.Select((produto, indice) => new PontoGrafico
        {
            Rotulo = produto.Nome,
            Valor = (double)produto.Faturamento,
            Indice = indice,
            Texto = $"{produto.Quantidade.ToString("0.###", Cultura)} un · {produto.Faturamento.ToString("C", Cultura)}"
        }).ToList();
        _temProdutos = Produtos.Count > 0;

        var topo = painel.Operadores.Count == 0 ? 0 : painel.Operadores.Max(o => o.Total);
        Operadores = painel.Operadores.Select(operador => new OperadorPainel
        {
            Nome = operador.Nome,
            Resumo = operador.Vendas == 1
                ? $"1 venda · {operador.Total.ToString("C", Cultura)}"
                : $"{operador.Vendas} vendas · {operador.Total.ToString("C", Cultura)}",
            Participacao = topo <= 0 ? 0 : (double)(operador.Total / topo)
        }).ToList();
        _temOperadores = Operadores.Count > 0;
        _baseVendedores = painel.Vendedores;
        PublicarVendedores();

        PublicarConteudo();
    }

    private void LimparNumeros()
    {
        Aplicar(new PainelDesempenho(0, 0, 0, 0, 0, null, _periodo == PeriodoPainel.Hoje, [], [], [], [], []));
    }

    private void PublicarPeriodo()
    {
        _seriePorHora = _periodo == PeriodoPainel.Hoje;
        RaisePropertyChanged(nameof(EhHoje));
        RaisePropertyChanged(nameof(EhSete));
        RaisePropertyChanged(nameof(EhTrinta));
        RaisePropertyChanged(nameof(PeriodoRotulo));
        RaisePropertyChanged(nameof(TituloSerie));
        RaisePropertyChanged(nameof(SeriePorHora));
    }

    private void PublicarConteudo()
    {
        RaisePropertyChanged(nameof(FaturamentoTexto));
        RaisePropertyChanged(nameof(VendasTexto));
        RaisePropertyChanged(nameof(TicketTexto));
        RaisePropertyChanged(nameof(CanceladasTexto));
        RaisePropertyChanged(nameof(DescontosTexto));
        RaisePropertyChanged(nameof(VariacaoTexto));
        RaisePropertyChanged(nameof(TotalFormasTexto));
        RaisePropertyChanged(nameof(VariacaoPositiva));
        RaisePropertyChanged(nameof(VariacaoNegativa));
        RaisePropertyChanged(nameof(TemVariacao));
        RaisePropertyChanged(nameof(TemCanceladas));
        RaisePropertyChanged(nameof(TemSerie));
        RaisePropertyChanged(nameof(TemFormas));
        RaisePropertyChanged(nameof(TemProdutos));
        RaisePropertyChanged(nameof(TemOperadores));
        RaisePropertyChanged(nameof(SeriePorHora));
        RaisePropertyChanged(nameof(TituloSerie));
        RaisePropertyChanged(nameof(Serie));
        RaisePropertyChanged(nameof(Fatias));
        RaisePropertyChanged(nameof(Produtos));
        RaisePropertyChanged(nameof(Operadores));
        RaisePropertyChanged(nameof(Vendedores));
        RaisePropertyChanged(nameof(VendedoresBarras));
        RaisePropertyChanged(nameof(TemVendedores));
        RaisePropertyChanged(nameof(BarrasEmMoeda));
        RaisePropertyChanged(nameof(OrdenadoPorComissao));
        RaisePropertyChanged(nameof(OrdenadoPorVendas));
        RaisePropertyChanged(nameof(OrdenadoPorProdutos));
        RaisePropertyChanged(nameof(OrdenadoPorTicket));
    }

    private void OrdenarVendedores(string? valor)
    {
        _indiceVendedor = valor switch
        {
            "Vendas" => IndiceVendedor.Vendas,
            "Produtos" => IndiceVendedor.Produtos,
            "Ticket" => IndiceVendedor.Ticket,
            _ => IndiceVendedor.Comissao
        };
        PublicarVendedores();
        RaisePropertyChanged(nameof(BarrasEmMoeda));
        RaisePropertyChanged(nameof(OrdenadoPorComissao));
        RaisePropertyChanged(nameof(OrdenadoPorVendas));
        RaisePropertyChanged(nameof(OrdenadoPorProdutos));
        RaisePropertyChanged(nameof(OrdenadoPorTicket));
    }

    private void PublicarVendedores()
    {
        var ordenados = _baseVendedores
            .OrderByDescending(ValorIndice)
            .ThenBy(v => v.Nome, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
        VendedoresBarras = ordenados.Select((vendedor, indice) => new PontoGrafico
        {
            Rotulo = vendedor.Nome,
            Valor = (double)ValorIndice(vendedor),
            Indice = indice,
            Texto = Resumo(vendedor)
        }).ToList();
        Vendedores = ordenados.Select(vendedor => new VendedorPainel
        {
            Nome = vendedor.Nome,
            Resumo = Resumo(vendedor)
        }).ToList();
        _temVendedores = ordenados.Count > 0;
        RaisePropertyChanged(nameof(Vendedores));
        RaisePropertyChanged(nameof(VendedoresBarras));
        RaisePropertyChanged(nameof(TemVendedores));
    }

    private decimal ValorIndice(VendedorDesempenho vendedor) => _indiceVendedor switch
    {
        IndiceVendedor.Vendas => vendedor.Vendas,
        IndiceVendedor.Produtos => vendedor.Quantidade,
        IndiceVendedor.Ticket => vendedor.TicketMedio,
        _ => vendedor.Comissao
    };

    private static string Resumo(VendedorDesempenho vendedor)
        => $"{vendedor.Comissao.ToString("C", Cultura)} · {vendedor.Vendas.ToString("C", Cultura)} · {vendedor.Quantidade.ToString("0.###", Cultura)} un · {vendedor.TicketMedio.ToString("C", Cultura)}";
}
