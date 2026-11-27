using System.Collections.ObjectModel;
using System.Windows.Threading;
using AcaiPos.Application.Models;
using AcaiPos.Application.Services;
using AcaiPos.Application.Sync;
using AcaiPos.Desktop.Sync;
using AcaiPos.Domain.Common;
using AcaiPos.Domain.Entities;
using AcaiPos.Domain.Enums;

namespace AcaiPos.Desktop.ViewModels;

public sealed class PedidosViewModel : ObservableObject
{
    private const int TamanhoPagina = 20;
    private readonly PedidosQuadro _quadro;
    private readonly SaleService _vendas;
    private readonly CashRegisterService _caixa;
    private readonly Action<string> _avisar;
    private readonly Func<PedidoRemoto, Task> _abrirNoPdv;
    private readonly Func<PedidoRemoto, Task> _alterar;
    private readonly Func<PedidoRemoto, Task> _reimprimir;
    private readonly Func<Task<StatusPedido?>> _obterLimite;
    private readonly Func<bool, Task> _salvarBlocos;
    private readonly DispatcherTimer _timer;
    private bool _acompanhar;
    private bool _atualizacaoAutomatica = true;
    private bool _tela;
    private List<PedidoRemoto> _base = [];
    private List<PedidoRemoto> _filtrados = [];
    private int _pagina;
    private bool _carregando;
    private DateTime _dataDe = DateTime.Today;
    private DateTime _dataAte = DateTime.Today;
    private bool _ajustandoPeriodo;
    private string _busca = string.Empty;
    private string _canal = "Todos";
    private string _status = "Todos";
    private string _periodo = "Hoje";
    private string _horario = "Todo o dia";
    private string _tipo = "Todos";
    private string _pagamento = "Todos";
    private CicloOpcao? _ciclo;
    private bool _filtrosVisiveis = true;
    private PedidoLinha? _selecionado;
    private string _motivo = string.Empty;
    private string _avisoDetalhe = string.Empty;
    private string _autorizador = string.Empty;
    private string _pin = string.Empty;
    private string? _destino;
    private int _indiceGrade = -1;
    private Guid? _focoId;
    private Guid? _focoSolicitado;
    private int _focoGeracao;
    private bool _reaplicarFoco;
    private bool _exibirBlocos;
    private bool _aplicandoPreferencia;
    private bool _atualizarLimite = true;
    private StatusPedido? _limiteAlteracao;
    private string _legendaTrilha = "Selecione um pedido";
    private bool _trilhaCancelada;

    public PedidosViewModel(
        PedidosQuadro quadro,
        SaleService vendas,
        CashRegisterService caixa,
        Action<string> avisar,
        Func<PedidoRemoto, Task> abrirNoPdv,
        Func<bool, Task> salvarBlocos,
        Func<Task<StatusPedido?>> obterLimite,
        Func<PedidoRemoto, Task> alterar,
        Func<PedidoRemoto, Task> reimprimir)
    {
        _quadro = quadro;
        _vendas = vendas;
        _caixa = caixa;
        _avisar = avisar;
        _abrirNoPdv = abrirNoPdv;
        _salvarBlocos = salvarBlocos;
        _obterLimite = obterLimite;
        _alterar = alterar;
        _reimprimir = reimprimir;
        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(4) };
        _timer.Tick += (_, _) => _ = RecarregarAsync();
        AtualizarCommand = new RelayCommand(async _ => await RecarregarAsync());
        LimparFiltrosCommand = new RelayCommand(_ => LimparFiltros());
        RecolherFiltrosCommand = new RelayCommand(_ => FiltrosVisiveis = !FiltrosVisiveis);
        PaginaAnteriorCommand = new RelayCommand(_ => MudarPagina(-1), _ => _pagina > 0);
        PaginaProximaCommand = new RelayCommand(_ => MudarPagina(1), _ => (_pagina + 1) * TamanhoPagina < _filtrados.Count);
        AbrirCommand = new RelayCommand(async p => await AbrirAsync(p as PedidoLinha));
        DetalheCommand = new RelayCommand(p => AbrirDetalhe(p as PedidoLinha));
        FecharDetalheCommand = new RelayCommand(_ => Selecionado = null);
        AlterarCommand = new RelayCommand(
            async p => await AlterarAsync(p as PedidoLinha),
            p => p is PedidoLinha linha ? linha.PodeAlterar : Selecionado is { PodeAlterar: true });
        ReimprimirCommand = new RelayCommand(async p => await ReimprimirAsync(p as PedidoLinha));
        IrCommand = new RelayCommand(async _ => await IrAsync(), _ => PodeConfirmarDestino());
        CancelarCommand = new RelayCommand(async _ => await CancelarAsync(), _ => Selecionado is not null && Selecionado.Origem.Status != StatusPedido.Finalizado && Selecionado.Origem.Status != StatusPedido.Cancelado);
        Ciclos.Add(new CicloOpcao(null, "Todos"));
        _ciclo = Ciclos[0];
        AtualizarTrilha();
    }

    public ObservableCollection<PedidoLinha> Linhas { get; } = [];
    public ObservableCollection<PassoTrilha> Trilha { get; } = [];
    public ObservableCollection<string> Canais { get; } = ["Todos", "Loja", "Pré-venda", "iFood", "99Food", "Zé Delivery", "WhatsApp", "Outra"];
    public ObservableCollection<string> StatusOpcoes { get; } = ["Todos", "Recebido", "Aceito", "Em preparo", "Pronto", "Saiu para entrega", "Finalizado", "Cancelado"];
    public ObservableCollection<string> Periodos { get; } = ["Hoje", "Ontem", "Últimos 7 dias"];
    public ObservableCollection<string> Horarios { get; } = ["Todo o dia", "Manhã", "Tarde", "Noite"];
    public ObservableCollection<string> Tipos { get; } = ["Todos", "Entrega", "Retirada"];
    public ObservableCollection<string> Pagamentos { get; } = ["Todos", "Pago", "Pendente", "Estornado"];
    public ObservableCollection<CicloOpcao> Ciclos { get; } = [];
    public ObservableCollection<DestinoOpcao> Destinos { get; } = [];

    public RelayCommand AtualizarCommand { get; }
    public RelayCommand LimparFiltrosCommand { get; }
    public RelayCommand RecolherFiltrosCommand { get; }
    public RelayCommand PaginaAnteriorCommand { get; }
    public RelayCommand PaginaProximaCommand { get; }
    public RelayCommand AbrirCommand { get; }
    public RelayCommand DetalheCommand { get; }
    public RelayCommand FecharDetalheCommand { get; }
    public RelayCommand AlterarCommand { get; }
    public RelayCommand ReimprimirCommand { get; }
    public RelayCommand IrCommand { get; }
    public RelayCommand CancelarCommand { get; }

    public int Novos { get; private set; }
    public int Preparando { get; private set; }
    public int Prontos { get; private set; }
    public int EntreguesHoje { get; private set; }
    public string FaturamentoHoje { get; private set; } = 0m.ToString("C");
    public int TotalPeriodo { get; private set; }
    public string TicketMedio { get; private set; } = 0m.ToString("C");
    public string TaxaAceitacao { get; private set; } = "0%";
    public string FaixaPagina { get; private set; } = "Mostrando 0 de 0 pedidos";

    public int IndiceGrade
    {
        get => _indiceGrade;
        set
        {
            if (!SetProperty(ref _indiceGrade, value))
                return;
            _focoId = value >= 0 && value < Linhas.Count ? Linhas[value].Origem.Id : null;
            AtualizarTrilha();
        }
    }

    public string LegendaTrilha
    {
        get => _legendaTrilha;
        private set => SetProperty(ref _legendaTrilha, value);
    }

    public bool TrilhaCancelada
    {
        get => _trilhaCancelada;
        private set => SetProperty(ref _trilhaCancelada, value);
    }

    public bool ExibirBlocos
    {
        get => _exibirBlocos;
        set
        {
            if (!SetProperty(ref _exibirBlocos, value))
                return;
            RaisePropertyChanged(nameof(ExibirGrade));
            if (_aplicandoPreferencia)
                return;
            _ = SalvarBlocosAsync(value);
        }
    }

    public bool ExibirGrade
    {
        get => !_exibirBlocos;
        set
        {
            if (value)
                ExibirBlocos = false;
        }
    }

    public void AplicarPreferencia(bool blocos)
    {
        _aplicandoPreferencia = true;
        ExibirBlocos = blocos;
        _aplicandoPreferencia = false;
    }

    public bool FiltrosVisiveis
    {
        get => _filtrosVisiveis;
        set => SetProperty(ref _filtrosVisiveis, value);
    }

    public DateTime DataDe
    {
        get => _dataDe;
        set => DefinirData(ref _dataDe, value, nameof(DataDe), ate: false);
    }

    public DateTime DataAte
    {
        get => _dataAte;
        set => DefinirData(ref _dataAte, value, nameof(DataAte), ate: true);
    }

    public string Busca
    {
        get => _busca;
        set
        {
            if (!SetProperty(ref _busca, value))
                return;
            _focoId = null;
            _indiceGrade = -1;
            RaisePropertyChanged(nameof(IndiceGrade));
            Aplicar();
        }
    }

    public string Canal
    {
        get => _canal;
        set
        {
            if (SetProperty(ref _canal, value))
                Aplicar();
        }
    }

    public string StatusFiltro
    {
        get => _status;
        set
        {
            if (SetProperty(ref _status, value))
                Aplicar();
        }
    }

    public string Periodo
    {
        get => _periodo;
        set
        {
            if (!SetProperty(ref _periodo, value) || value == "Dia")
                return;
            var hoje = DateTime.Today;
            var (de, ate) = value switch
            {
                "Ontem" => (hoje.AddDays(-1), hoje.AddDays(-1)),
                "Últimos 7 dias" => (hoje.AddDays(-6), hoje),
                _ => (hoje, hoje)
            };
            _ajustandoPeriodo = true;
            DataDe = de;
            DataAte = ate;
            _ajustandoPeriodo = false;
            _ = RecarregarAsync();
        }
    }

    public string Horario
    {
        get => _horario;
        set
        {
            if (SetProperty(ref _horario, value))
                Aplicar();
        }
    }

    public string Tipo
    {
        get => _tipo;
        set
        {
            if (SetProperty(ref _tipo, value))
                Aplicar();
        }
    }

    public string PagamentoFiltro
    {
        get => _pagamento;
        set
        {
            if (SetProperty(ref _pagamento, value))
                Aplicar();
        }
    }

    public CicloOpcao? Ciclo
    {
        get => _ciclo;
        set
        {
            if (SetProperty(ref _ciclo, value))
                Aplicar();
        }
    }

    public PedidoLinha? Selecionado
    {
        get => _selecionado;
        private set
        {
            if (!SetProperty(ref _selecionado, value))
                return;
            Destinos.Clear();
            if (value is not null)
            {
                foreach (var destino in DestinosDe(value.Origem))
                    Destinos.Add(new DestinoOpcao(PedidoTexto.Status(destino), MarcarDestino));
            }

            if (Destinos.Count > 0)
                Destinos[0].Definir(true);
            _destino = Destinos.FirstOrDefault()?.Rotulo;
            RaisePropertyChanged(nameof(Destino));
            RaisePropertyChanged(nameof(TemDestinos));
            RaisePropertyChanged(nameof(TemProximo));
            RaisePropertyChanged(nameof(DetalheVisivel));
            RaisePropertyChanged(nameof(PedeAutorizacao));
            IrCommand.RaiseCanExecuteChanged();
            CancelarCommand.RaiseCanExecuteChanged();
            AlterarCommand.RaiseCanExecuteChanged();
        }
    }

    public bool DetalheVisivel => Selecionado is not null;
    public bool TemDestinos => Destinos.Count > 0;
    public bool TemProximo => Destinos.Count > 1;
    public bool PedeAutorizacao => Selecionado?.Origem.Pagamento == SituacaoPagamentoPedido.Pago;

    public string? Destino
    {
        get => _destino;
        set
        {
            if (SetProperty(ref _destino, value))
                IrCommand.RaiseCanExecuteChanged();
        }
    }

    public string Motivo
    {
        get => _motivo;
        set
        {
            if (SetProperty(ref _motivo, value) && !string.IsNullOrWhiteSpace(value))
                DefinirAvisoDetalhe(string.Empty);
        }
    }

    public string AvisoDetalhe
    {
        get => _avisoDetalhe;
        private set => DefinirAvisoDetalhe(value);
    }

    public bool TemAvisoDetalhe => !string.IsNullOrWhiteSpace(_avisoDetalhe);

    public string Autorizador
    {
        get => _autorizador;
        set => SetProperty(ref _autorizador, value);
    }

    public string Pin
    {
        get => _pin;
        set => SetProperty(ref _pin, value);
    }

    public string NovosRotulo => Novos > 0 ? Novos.ToString() : string.Empty;

    public void DefinirAtualizacaoAutomatica(bool ligada)
    {
        _atualizacaoAutomatica = ligada;
        if (ligada && (_tela || _acompanhar))
        {
            if (!_timer.IsEnabled)
                _timer.Start();
            return;
        }

        if (!ligada)
            _timer.Stop();
    }

    public void Acompanhar(bool ligado)
    {
        _acompanhar = ligado;
        if (ligado)
        {
            if (_atualizacaoAutomatica && !_timer.IsEnabled)
                _timer.Start();
            _ = RecarregarAsync();
            return;
        }

        if (!_tela)
            _timer.Stop();
    }

    public void DefinirLimite(StatusPedido? limite)
    {
        _limiteAlteracao = Pedido.CorteAlteracao(limite);
        if (_base.Count > 0)
            Aplicar();
    }

    public void Focar(Guid id)
    {
        if (id == Guid.Empty)
            return;
        _focoId = id;
        _focoSolicitado = id;
        _focoGeracao++;
        if (_carregando)
            _reaplicarFoco = true;
    }

    public void Ligar()
    {
        _tela = true;
        _atualizarLimite = true;
        if (_atualizacaoAutomatica && !_timer.IsEnabled)
            _timer.Start();
        _ = RecarregarAsync();
    }

    public void Desligar()
    {
        _tela = false;
        Selecionado = null;
        if (!_acompanhar)
            _timer.Stop();
    }

    private async Task RecarregarAsync()
    {
        if (_carregando)
            return;

        _carregando = true;
        var geracao = _focoGeracao;
        try
        {
            if (_focoSolicitado is Guid pedido)
                _focoId = pedido;
            var (de, ate) = Intervalo();
            var hoje = DateTime.Today;
            var inicio = de < hoje ? de : hoje;
            var fim = ate > hoje ? ate : hoje;
            var limite = _atualizarLimite ? _obterLimite() : Task.FromResult(_limiteAlteracao);
            var listaTarefa = _quadro.ListarAsync(inicio, fim);
            await Task.WhenAll(limite, listaTarefa);
            if (_atualizarLimite)
            {
                _limiteAlteracao = limite.Result;
                _atualizarLimite = false;
            }

            var lista = listaTarefa.Result;
            _base = lista.ToList();
            await CarregarCiclosAsync();
            Aplicar();
        }
        catch (Exception ex)
        {
            if (_tela)
                _avisar(ex.Message);
        }
        finally
        {
            var deNovo = _reaplicarFoco || geracao != _focoGeracao;
            _reaplicarFoco = false;
            _carregando = false;
            if (geracao == _focoGeracao)
                _focoSolicitado = null;
            if (deNovo)
                _ = RecarregarAsync();
        }
    }

    private async Task CarregarCiclosAsync()
    {
        var atual = _ciclo?.Id;
        var sessoes = await _caixa.ListSessionsAsync();
        Ciclos.Clear();
        Ciclos.Add(new CicloOpcao(null, "Todos"));
        foreach (var sessao in sessoes)
            Ciclos.Add(new CicloOpcao(sessao.Id, sessao.PeriodPrefix));
        _ciclo = Ciclos.FirstOrDefault(item => item.Id == atual) ?? Ciclos[0];
        RaisePropertyChanged(nameof(Ciclo));
    }

    private void Aplicar()
    {
        var (de, ate) = Intervalo();
        var hoje = _base.Where(item => item.CriadoEm.ToLocalTime().Date == DateTime.Today).ToList();
        Novos = hoje.Count(item => item.Status == StatusPedido.Recebido);
        Preparando = hoje.Count(item => item.Status is StatusPedido.Aceito or StatusPedido.EmPreparo);
        Prontos = hoje.Count(item => item.Status == StatusPedido.Pronto);
        EntreguesHoje = hoje.Count(item => item.Status == StatusPedido.Finalizado);
        FaturamentoHoje = hoje.Where(item => item.Pagamento == SituacaoPagamentoPedido.Pago).Sum(item => item.Total).ToString("C");
        RaisePropertyChanged(nameof(Novos));
        RaisePropertyChanged(nameof(NovosRotulo));
        RaisePropertyChanged(nameof(Preparando));
        RaisePropertyChanged(nameof(Prontos));
        RaisePropertyChanged(nameof(EntreguesHoje));
        RaisePropertyChanged(nameof(FaturamentoHoje));

        IEnumerable<PedidoRemoto> consulta = _base.Where(item =>
        {
            var dia = item.CriadoEm.ToLocalTime().Date;
            return dia >= de && dia <= ate;
        });
        var texto = _busca.Trim();
        if (texto.Length > 0)
        {
            consulta = consulta.Where(item =>
                Pedido.ConfereBusca(item.Numero, texto)
                || (item.ClienteNome?.Contains(texto, StringComparison.OrdinalIgnoreCase) ?? false)
                || (item.Endereco?.Contains(texto, StringComparison.OrdinalIgnoreCase) ?? false));
        }

        if (CanalDe(_canal) is CanalPedido canal)
            consulta = consulta.Where(item => item.Canal == canal);
        if (StatusDe(_status) is StatusPedido status)
            consulta = consulta.Where(item => item.Status == status);
        if (_tipo == "Entrega")
            consulta = consulta.Where(item => item.TipoEntrega == TipoEntregaPedido.Entrega);
        else if (_tipo == "Retirada")
            consulta = consulta.Where(item => item.TipoEntrega == TipoEntregaPedido.Retirada);
        if (PagamentoDe(_pagamento) is SituacaoPagamentoPedido pagamento)
            consulta = consulta.Where(item => item.Pagamento == pagamento);
        if (_ciclo?.Id is Guid caixa)
            consulta = consulta.Where(item => item.CashRegisterId == caixa);
        consulta = _horario switch
        {
            "Manhã" => consulta.Where(item => Hora(item) is >= 6 and < 12),
            "Tarde" => consulta.Where(item => Hora(item) is >= 12 and < 18),
            "Noite" => consulta.Where(item => Hora(item) >= 18 || Hora(item) < 6),
            _ => consulta
        };

        _filtrados = consulta.OrderByDescending(item => item.CriadoEm).ToList();
        if (_focoId is Guid foco)
        {
            var posicao = _filtrados.FindIndex(item => item.Id == foco);
            if (posicao >= 0)
                _pagina = posicao / TamanhoPagina;
        }

        var paginas = Math.Max(1, (int)Math.Ceiling(_filtrados.Count / (double)TamanhoPagina));
        if (_pagina >= paginas)
            _pagina = paginas - 1;
        PublicarPagina();
        Resumir();
    }

    private async Task SalvarBlocosAsync(bool blocos)
    {
        try
        {
            await _salvarBlocos(blocos);
        }
        catch (Exception ex)
        {
            _avisar(ex.Message);
        }
    }

    private void AtualizarTrilha()
    {
        var linha = _indiceGrade >= 0 && _indiceGrade < Linhas.Count ? Linhas[_indiceGrade] : null;
        var pedido = linha?.Origem;
        var passos = pedido is null || pedido.TipoEntrega == TipoEntregaPedido.Entrega
            ? new[] { StatusPedido.Recebido, StatusPedido.Aceito, StatusPedido.EmPreparo, StatusPedido.Pronto, StatusPedido.SaiuParaEntrega, StatusPedido.Finalizado }
            : new[] { StatusPedido.Recebido, StatusPedido.Aceito, StatusPedido.EmPreparo, StatusPedido.Pronto, StatusPedido.Finalizado };
        var cancelado = pedido?.Status == StatusPedido.Cancelado;
        var atual = pedido is null || cancelado ? -1 : Array.IndexOf(passos, pedido.Status);

        Trilha.Clear();
        for (var i = 0; i < passos.Length; i++)
        {
            Trilha.Add(new PassoTrilha(
                PedidoTexto.Status(passos[i]),
                IconeDe(passos[i]),
                cumprido: atual > i,
                atual: atual == i,
                ultimo: i == passos.Length - 1));
        }

        TrilhaCancelada = cancelado;
        LegendaTrilha = pedido is null
            ? "Selecione um pedido"
            : cancelado
                ? string.IsNullOrWhiteSpace(pedido.MotivoCancelamento) ? "Cancelado" : $"Cancelado · {pedido.MotivoCancelamento}"
                : $"{linha!.Numero} · {linha.Status}";
    }

    private static string IconeDe(StatusPedido status) => status switch
    {
        StatusPedido.Recebido => "\uE8A5",
        StatusPedido.Aceito => "\uE73E",
        StatusPedido.EmPreparo => "\uE823",
        StatusPedido.Pronto => "\uE7B8",
        StatusPedido.SaiuParaEntrega => "\uE806",
        StatusPedido.Finalizado => "\uE930",
        _ => "\uE711"
    };

    public bool MoverGrade(int delta)
    {
        if (Linhas.Count == 0 || delta == 0)
            return false;

        var proximo = _indiceGrade < 0 ? (delta > 0 ? 0 : -1) : _indiceGrade + delta;
        if (proximo < 0)
        {
            if (_indiceGrade > 0)
            {
                IndiceGrade = 0;
                return true;
            }

            IndiceGrade = -1;
            return false;
        }

        if (proximo >= Linhas.Count)
            proximo = Linhas.Count - 1;
        IndiceGrade = proximo;
        return true;
    }

    private void PublicarPagina()
    {
        var foco = _focoId;
        Linhas.Clear();
        foreach (var item in _filtrados.Skip(_pagina * TamanhoPagina).Take(TamanhoPagina))
            Linhas.Add(new PedidoLinha(item, _limiteAlteracao));
        var indice = -1;
        if (foco is Guid id)
        {
            for (var i = 0; i < Linhas.Count; i++)
            {
                if (Linhas[i].Origem.Id == id)
                {
                    indice = i;
                    break;
                }
            }
        }

        _indiceGrade = indice;
        _focoId = indice >= 0 ? foco : null;
        RaisePropertyChanged(nameof(IndiceGrade));
        AtualizarTrilha();
        var inicio = _filtrados.Count == 0 ? 0 : _pagina * TamanhoPagina + 1;
        var fim = Math.Min(_filtrados.Count, (_pagina + 1) * TamanhoPagina);
        FaixaPagina = $"Mostrando {inicio} a {fim} de {_filtrados.Count} pedidos";
        RaisePropertyChanged(nameof(FaixaPagina));
        PaginaAnteriorCommand.RaiseCanExecuteChanged();
        PaginaProximaCommand.RaiseCanExecuteChanged();
    }

    private void Resumir()
    {
        TotalPeriodo = _filtrados.Count;
        var pagos = _filtrados.Where(item => item.Pagamento == SituacaoPagamentoPedido.Pago).ToList();
        TicketMedio = pagos.Count == 0 ? 0m.ToString("C") : (pagos.Sum(item => item.Total) / pagos.Count).ToString("C");
        TaxaAceitacao = _filtrados.Count == 0
            ? "0%"
            : $"{Math.Round(100d * _filtrados.Count(item => item.Status != StatusPedido.Cancelado) / _filtrados.Count)}%";
        RaisePropertyChanged(nameof(TotalPeriodo));
        RaisePropertyChanged(nameof(TicketMedio));
        RaisePropertyChanged(nameof(TaxaAceitacao));
    }

    private void MudarPagina(int delta)
    {
        _pagina += delta;
        PublicarPagina();
    }

    private void LimparFiltros()
    {
        _busca = string.Empty;
        _canal = "Todos";
        _status = "Todos";
        _horario = "Todo o dia";
        _tipo = "Todos";
        _pagamento = "Todos";
        _periodo = "Hoje";
        _dataDe = DateTime.Today;
        _dataAte = DateTime.Today;
        _ciclo = Ciclos.FirstOrDefault();
        _pagina = 0;
        RaisePropertyChanged(nameof(Busca));
        RaisePropertyChanged(nameof(Canal));
        RaisePropertyChanged(nameof(StatusFiltro));
        RaisePropertyChanged(nameof(Horario));
        RaisePropertyChanged(nameof(Tipo));
        RaisePropertyChanged(nameof(PagamentoFiltro));
        RaisePropertyChanged(nameof(Periodo));
        RaisePropertyChanged(nameof(DataDe));
        RaisePropertyChanged(nameof(DataAte));
        RaisePropertyChanged(nameof(Ciclo));
        _ = RecarregarAsync();
    }

    private async Task AbrirAsync(PedidoLinha? linha)
    {
        if (linha is null || !linha.PodeAbrir)
            return;

        await _abrirNoPdv(linha.Origem);
    }

    private async Task AlterarAsync(PedidoLinha? linha)
    {
        linha ??= Selecionado;
        if (linha is not { PodeAlterar: true })
            return;

        var origem = linha.Origem;
        if (ReferenceEquals(Selecionado, linha))
            Selecionado = null;
        await _alterar(origem);
    }

    private async Task ReimprimirAsync(PedidoLinha? linha)
    {
        if (linha is null)
            return;

        await _reimprimir(linha.Origem);
    }

    private void AbrirDetalhe(PedidoLinha? linha)
    {
        Motivo = string.Empty;
        DefinirAvisoDetalhe(string.Empty);
        Autorizador = string.Empty;
        Pin = string.Empty;
        Selecionado = linha;
    }

    private bool PodeConfirmarDestino() =>
        Selecionado is not null
        && Destinos.Count > 1
        && _destino is not null
        && _destino != PedidoTexto.Status(Selecionado.Origem.Status);

    private void MarcarDestino(DestinoOpcao opcao)
    {
        foreach (var item in Destinos)
        {
            if (!ReferenceEquals(item, opcao))
                item.Definir(false);
        }

        _destino = opcao.Rotulo;
        RaisePropertyChanged(nameof(Destino));
        IrCommand.RaiseCanExecuteChanged();
    }

    private async Task IrAsync()
    {
        if (Selecionado is null || _destino is null)
            return;

        try
        {
            var destino = StatusDe(_destino) ?? throw new DomainException("Escolha o status.");
            await _quadro.IrParaAsync(Selecionado.Origem, destino);
            Selecionado = null;
            await RecarregarAsync();
        }
        catch (Exception ex)
        {
            _avisar(ex.Message);
            await RecarregarAsync();
        }
    }

    private async Task CancelarAsync()
    {
        if (Selecionado is null)
            return;
        if (string.IsNullOrWhiteSpace(_motivo))
        {
            DefinirAvisoDetalhe("É necessário informar o motivo do cancelamento.");
            return;
        }

        try
        {
            if (Selecionado.Origem.SaleId is Guid venda)
            {
                await _vendas.CancelSaleAsync(new CancelSaleRequest(
                    venda,
                    _motivo.Trim(),
                    string.IsNullOrWhiteSpace(_autorizador) ? null : _autorizador.Trim(),
                    string.IsNullOrWhiteSpace(_pin) ? null : _pin));
            }

            await _quadro.CancelarAsync(Selecionado.Origem, _motivo.Trim());
            Selecionado = null;
            await RecarregarAsync();
        }
        catch (Exception ex)
        {
            DefinirAvisoDetalhe(ex.Message);
            await RecarregarAsync();
        }
    }

    private void DefinirAvisoDetalhe(string texto)
    {
        if (!SetProperty(ref _avisoDetalhe, texto, nameof(AvisoDetalhe)))
            return;
        RaisePropertyChanged(nameof(TemAvisoDetalhe));
    }

    private void DefinirData(ref DateTime campo, DateTime valor, string nome, bool ate)
    {
        var data = valor.Date;
        if (campo.Date == data)
            return;
        var de = ate ? _dataDe : data;
        var fim = ate ? data : _dataAte;
        if (fim < de)
        {
            _avisar("A data final não pode ser menor que a inicial.");
            RaisePropertyChanged(nome);
            return;
        }

        campo = data;
        RaisePropertyChanged(nome);
        if (_ajustandoPeriodo)
            return;
        _periodo = RotuloPeriodo(_dataDe, _dataAte);
        RaisePropertyChanged(nameof(Periodo));
        _pagina = 0;
        _ = RecarregarAsync();
    }

    private static string RotuloPeriodo(DateTime de, DateTime ate)
    {
        var hoje = DateTime.Today;
        if (de == hoje && ate == hoje)
            return "Hoje";
        if (de == hoje.AddDays(-1) && ate == de)
            return "Ontem";
        if (de == hoje.AddDays(-6) && ate == hoje)
            return "Últimos 7 dias";
        return "Dia";
    }

    private (DateTime De, DateTime Ate) Intervalo()
        => (_dataDe.Date, _dataAte.Date);

    private static int Hora(PedidoRemoto pedido) => pedido.CriadoEm.ToLocalTime().Hour;

    private static IEnumerable<StatusPedido> DestinosDe(PedidoRemoto pedido)
    {
        var trilha = pedido.TipoEntrega == TipoEntregaPedido.Entrega
            ? new[] { StatusPedido.Recebido, StatusPedido.Aceito, StatusPedido.EmPreparo, StatusPedido.Pronto, StatusPedido.SaiuParaEntrega, StatusPedido.Finalizado }
            : new[] { StatusPedido.Recebido, StatusPedido.Aceito, StatusPedido.EmPreparo, StatusPedido.Pronto, StatusPedido.Finalizado };
        var indice = Array.IndexOf(trilha, pedido.Status);
        if (indice < 0)
        {
            yield return pedido.Status;
            yield break;
        }

        for (var i = indice; i < trilha.Length; i++)
            yield return trilha[i];
    }

    private static CanalPedido? CanalDe(string rotulo) => rotulo switch
    {
        "Loja" => CanalPedido.Loja,
        "Pré-venda" => CanalPedido.PreVenda,
        "iFood" => CanalPedido.IFood,
        "99Food" => CanalPedido.Food99,
        "Zé Delivery" => CanalPedido.ZeDelivery,
        "WhatsApp" => CanalPedido.WhatsApp,
        "Outra" => CanalPedido.Outra,
        _ => null
    };

    private static StatusPedido? StatusDe(string rotulo) => rotulo switch
    {
        "Recebido" => StatusPedido.Recebido,
        "Aceito" => StatusPedido.Aceito,
        "Em preparo" => StatusPedido.EmPreparo,
        "Pronto" => StatusPedido.Pronto,
        "Saiu para entrega" => StatusPedido.SaiuParaEntrega,
        "Finalizado" => StatusPedido.Finalizado,
        "Cancelado" => StatusPedido.Cancelado,
        _ => null
    };

    private static SituacaoPagamentoPedido? PagamentoDe(string rotulo) => rotulo switch
    {
        "Pago" => SituacaoPagamentoPedido.Pago,
        "Pendente" => SituacaoPagamentoPedido.Pendente,
        "Estornado" => SituacaoPagamentoPedido.Estornado,
        _ => null
    };
}

public sealed class CicloOpcao
{
    public CicloOpcao(Guid? id, string rotulo)
    {
        Id = id;
        Rotulo = rotulo;
    }

    public Guid? Id { get; }
    public string Rotulo { get; }
}

public sealed class PedidoLinha
{
    public PedidoLinha(PedidoRemoto origem, StatusPedido? limiteAlteracao)
    {
        Origem = origem;
        PodeAlterar = Pedido.AceitaItens(origem.Pagamento, origem.Status, limiteAlteracao);
    }

    public PedidoRemoto Origem { get; }
    public bool PodeAlterar { get; }
    public string Numero => Origem.Numero;
    public string Quando => Origem.CriadoEm.ToLocalTime().ToString("dd/MM/yyyy HH:mm");
    public string Canal => Origem.Canal == CanalPedido.Outra ? Origem.NomePlataforma ?? "Outra" : PedidoTexto.Canal(Origem.Canal);
    public string Cliente => string.IsNullOrWhiteSpace(Origem.ClienteNome) ? "—" : Origem.ClienteNome!;
    public string Telefone => Origem.Telefone ?? string.Empty;
    public string Status => PedidoTexto.Status(Origem.Status);
    public string PagamentoLinha
    {
        get
        {
            var texto = string.IsNullOrWhiteSpace(Origem.FormaPagamentoDescricao)
                ? PedidoTexto.Pagamento(Origem.Pagamento)
                : $"{Origem.FormaPagamentoDescricao} · {PedidoTexto.Pagamento(Origem.Pagamento)}";
            var cobranca = PedidoTexto.Cobranca(Origem.MomentoPix, Origem.CobrancaPix);
            if (cobranca.Length > 0)
                texto += " · " + cobranca;
            if (Origem.LevaMaquineta)
                texto += " · Levar maquineta";
            return texto;
        }
    }
    public string Entrega => $"{PedidoTexto.Tipo(Origem.TipoEntrega)} · {PedidoTexto.TempoNaGrade(Origem.Status, Origem.CriadoEm, Origem.FinalizadoEm)}";
    public string Total => Origem.Total.ToString("C");
    public bool PodeAbrir => Origem.Pagamento == SituacaoPagamentoPedido.Pendente && Origem.Status != StatusPedido.Cancelado;
    public bool EhRecebido => Origem.Status == StatusPedido.Recebido;
    public bool EhAceito => Origem.Status == StatusPedido.Aceito;
    public bool EhPreparo => Origem.Status == StatusPedido.EmPreparo;
    public bool EhPronto => Origem.Status == StatusPedido.Pronto;
    public bool EhSaiu => Origem.Status == StatusPedido.SaiuParaEntrega;
    public bool EhFinalizado => Origem.Status == StatusPedido.Finalizado;
    public bool EhCancelado => Origem.Status == StatusPedido.Cancelado;
    public string ItensTexto => string.Join(Environment.NewLine, Origem.Itens.Select(item => $"{item.Quantity:0.###} × {item.ProductName}"));
    public string Endereco => string.IsNullOrWhiteSpace(Origem.Endereco) ? "—" : Origem.Endereco!;
    public string Observacao => string.IsNullOrWhiteSpace(Origem.Observacao) ? "—" : Origem.Observacao!;
}

public sealed class PassoTrilha
{
    public PassoTrilha(string rotulo, string icone, bool cumprido, bool atual, bool ultimo)
    {
        Rotulo = rotulo;
        Icone = icone;
        EhCumprido = cumprido;
        EhAtual = atual;
        EhUltimo = ultimo;
    }

    public string Rotulo { get; }
    public string Icone { get; }
    public bool EhCumprido { get; }
    public bool EhAtual { get; }
    public bool EhUltimo { get; }
    public bool TemTraco => !EhUltimo;
    public bool TracoAceso => EhCumprido;
    public int Tamanho => EhAtual ? 52 : 44;
    public int Fonte => EhAtual ? 22 : 18;
    public bool EhRealcado => EhCumprido || EhAtual;
}

public sealed class DestinoOpcao : ObservableObject
{
    private readonly Action<DestinoOpcao> _aoMarcar;
    private bool _pressionado;

    public DestinoOpcao(string rotulo, Action<DestinoOpcao> aoMarcar)
    {
        Rotulo = rotulo;
        _aoMarcar = aoMarcar;
    }

    public string Rotulo { get; }

    public bool Pressionado
    {
        get => _pressionado;
        set
        {
            if (value == _pressionado)
                return;
            if (!value)
            {
                RaisePropertyChanged(nameof(Pressionado));
                return;
            }

            _pressionado = true;
            RaisePropertyChanged(nameof(Pressionado));
            _aoMarcar(this);
        }
    }

    public void Definir(bool pressionado)
    {
        if (_pressionado == pressionado)
            return;
        _pressionado = pressionado;
        RaisePropertyChanged(nameof(Pressionado));
    }
}
