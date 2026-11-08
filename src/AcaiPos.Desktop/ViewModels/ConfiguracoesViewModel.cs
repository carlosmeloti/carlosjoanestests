using System.Windows.Input;
using AcaiPos.Application.Services;
using AcaiPos.Desktop.Behaviors;
using AcaiPos.Domain.Common;
using AcaiPos.Domain.Entities;
using AcaiPos.Domain.Enums;

namespace AcaiPos.Desktop.ViewModels;

public sealed class ConfiguracoesViewModel : ObservableObject
{
    private readonly ConfiguracaoService _service;
    private readonly InscricaoTerminalService _inscricao;
    private readonly Action<string>? _notify;
    private readonly Action<bool, bool>? _aoMudarExibicao;
    private readonly Action<bool, bool>? _aoMudarPrecoDesconto;
    private readonly Func<Task>? _aoGravarPadraoFiscal;
    private readonly Action<bool>? _aoMudarModoDelivery;
    private bool _modoDelivery;
    private ModoInterface _modo = ModoInterface.Touchscreen;
    private bool _exibirBlocosProdutos = true;
    private bool _exibirCategorias = true;
    private bool _exibirPessoasEmLinhas;
    private bool _permitirPrecoItem = true;
    private bool _permitirDescontoItem = true;
    private bool _exibirSeletorCupomFiscal = true;
    private bool _cupomFiscalLigado;
    private bool _carregando;
    private bool _aplicando;
    private string _enderecoApi = string.Empty;
    private string _enderecoHub = string.Empty;
    private string _lojaId = string.Empty;
    private string _terminalId = string.Empty;
    private string _segredo = string.Empty;
    private bool _temSegredo;
    private string _padraoNcm = string.Empty;
    private string _padraoCfop = "5102";
    private int _padraoOrigem;
    private string _padraoCsosn = "102";
    private string _padraoCest = string.Empty;
    private string _padraoPisCst = "49";
    private string _padraoCofinsCst = "49";
    private string _padraoIbsCbsCst = "000";
    private string _padraoCClassTrib = "000001";

    public ConfiguracoesViewModel(
        ConfiguracaoService service,
        InscricaoTerminalService inscricao,
        Action<string>? notify = null,
        Action<bool, bool>? aoMudarExibicao = null,
        Action<bool, bool>? aoMudarPrecoDesconto = null,
        Func<Task>? aoGravarPadraoFiscal = null,
        Action<bool>? aoMudarModoDelivery = null)
    {
        _service = service;
        _inscricao = inscricao;
        _notify = notify;
        _aoMudarExibicao = aoMudarExibicao;
        _aoMudarPrecoDesconto = aoMudarPrecoDesconto;
        _aoGravarPadraoFiscal = aoGravarPadraoFiscal;
        _aoMudarModoDelivery = aoMudarModoDelivery;
        SalvarInscricaoCommand = new RelayCommand(_ => SalvarInscricaoAsync());
        SalvarHubCommand = new RelayCommand(_ => SalvarHubAsync());
        SalvarPadraoFiscalCommand = new RelayCommand(_ => SalvarPadraoFiscalAsync());
    }

    public string EnderecoApi
    {
        get => _enderecoApi;
        set => SetProperty(ref _enderecoApi, value);
    }

    public string EnderecoHub
    {
        get => _enderecoHub;
        set => SetProperty(ref _enderecoHub, value);
    }

    public string LojaId
    {
        get => _lojaId;
        set => SetProperty(ref _lojaId, value);
    }

    public string TerminalId
    {
        get => _terminalId;
        set => SetProperty(ref _terminalId, value);
    }

    public string Segredo
    {
        get => _segredo;
        set => SetProperty(ref _segredo, value);
    }

    public bool TemSegredo
    {
        get => _temSegredo;
        private set
        {
            if (SetProperty(ref _temSegredo, value))
                RaisePropertyChanged(nameof(AvisoSegredo));
        }
    }

    public string AvisoSegredo => _temSegredo
        ? "Segredo já gravado neste PDV. Deixe o campo vazio para mantê-lo."
        : "Digite o segredo recebido na inscrição. Depois de gravar, o campo fica vazio.";

    public ICommand SalvarInscricaoCommand { get; }
    public ICommand SalvarHubCommand { get; }
    public ICommand SalvarPadraoFiscalCommand { get; }

    public string PadraoNcm
    {
        get => _padraoNcm;
        set => SetProperty(ref _padraoNcm, value);
    }

    public string PadraoCfop
    {
        get => _padraoCfop;
        set => SetProperty(ref _padraoCfop, value);
    }

    public int PadraoOrigem
    {
        get => _padraoOrigem;
        set => SetProperty(ref _padraoOrigem, value);
    }

    public string PadraoCsosn
    {
        get => _padraoCsosn;
        set => SetProperty(ref _padraoCsosn, value);
    }

    public string PadraoCest
    {
        get => _padraoCest;
        set => SetProperty(ref _padraoCest, value);
    }

    public string PadraoPisCst
    {
        get => _padraoPisCst;
        set => SetProperty(ref _padraoPisCst, value);
    }

    public string PadraoCofinsCst
    {
        get => _padraoCofinsCst;
        set => SetProperty(ref _padraoCofinsCst, value);
    }

    public string PadraoIbsCbsCst
    {
        get => _padraoIbsCbsCst;
        set => SetProperty(ref _padraoIbsCbsCst, value);
    }

    public string PadraoCClassTrib
    {
        get => _padraoCClassTrib;
        set => SetProperty(ref _padraoCClassTrib, value);
    }

    public bool Touchscreen
    {
        get => _modo == ModoInterface.Touchscreen;
        set
        {
            if (value)
                _ = AplicarAsync(ModoInterface.Touchscreen);
        }
    }

    public bool DispositivosPadrao
    {
        get => _modo == ModoInterface.DispositivosPadrao;
        set
        {
            if (value)
                _ = AplicarAsync(ModoInterface.DispositivosPadrao);
        }
    }

    public bool ExibirBlocosProdutos
    {
        get => _exibirBlocosProdutos;
        set
        {
            if (_carregando || value == _exibirBlocosProdutos)
                return;

            _ = DefinirExibicaoAsync(value, _exibirCategorias);
        }
    }

    public bool ExibirCategorias
    {
        get => _exibirCategorias;
        set
        {
            if (_carregando || value == _exibirCategorias)
                return;

            _ = DefinirExibicaoAsync(_exibirBlocosProdutos, value);
        }
    }

    public bool ExibirPessoasEmLinhas
    {
        get => _exibirPessoasEmLinhas;
        set
        {
            if (_carregando || value == _exibirPessoasEmLinhas)
                return;

            _ = DefinirPessoasEmLinhasAsync(value);
        }
    }

    public bool PermitirPrecoItem
    {
        get => _permitirPrecoItem;
        set
        {
            if (_carregando || value == _permitirPrecoItem)
                return;

            _ = DefinirPrecoDescontoAsync(value, _permitirDescontoItem);
        }
    }

    public bool PermitirDescontoItem
    {
        get => _permitirDescontoItem;
        set
        {
            if (_carregando || value == _permitirDescontoItem)
                return;

            _ = DefinirPrecoDescontoAsync(_permitirPrecoItem, value);
        }
    }

    public bool ExibirSeletorCupomFiscal
    {
        get => _exibirSeletorCupomFiscal;
        set
        {
            if (_carregando || value == _exibirSeletorCupomFiscal)
                return;

            _ = DefinirSeletorCupomFiscalAsync(value, _cupomFiscalLigado);
        }
    }

    public bool CupomFiscalLigado
    {
        get => _cupomFiscalLigado;
        set
        {
            if (_carregando || !value)
                return;

            _ = DefinirSeletorCupomFiscalAsync(_exibirSeletorCupomFiscal, true);
        }
    }

    public bool ModoDelivery
    {
        get => _modoDelivery;
        set
        {
            if (_carregando || value == _modoDelivery)
                return;

            _ = DefinirModoDeliveryAsync(value);
        }
    }

    public bool CupomFiscalDesligado
    {
        get => !_cupomFiscalLigado;
        set
        {
            if (_carregando || !value)
                return;

            _ = DefinirSeletorCupomFiscalAsync(_exibirSeletorCupomFiscal, false);
        }
    }

    public async Task LoadAsync()
    {
        _carregando = true;
        try
        {
            _modo = await _service.ObterModoInterfaceAsync();
            var exibicao = await _service.ObterExibicaoVendaAsync();
            _exibirBlocosProdutos = exibicao.BlocosProdutos;
            _exibirCategorias = exibicao.Categorias;
            _exibirPessoasEmLinhas = await _service.ObterPessoasEmLinhasAsync();
            var precoDesconto = await _service.ObterPrecoDescontoItemAsync();
            _permitirPrecoItem = precoDesconto.Preco;
            _permitirDescontoItem = precoDesconto.Desconto;
            var seletor = await _service.ObterSeletorCupomFiscalAsync();
            _exibirSeletorCupomFiscal = seletor.Exibir;
            _cupomFiscalLigado = seletor.Ligado;
            _modoDelivery = await _service.ObterModoDeliveryAsync();
            FloatingKeyboards.SetEnabled(_modo == ModoInterface.Touchscreen);
            RaisePropertyChanged(nameof(Touchscreen));
            RaisePropertyChanged(nameof(DispositivosPadrao));
            RaisePropertyChanged(nameof(ExibirBlocosProdutos));
            RaisePropertyChanged(nameof(ExibirCategorias));
            RaisePropertyChanged(nameof(ExibirPessoasEmLinhas));
            RaisePropertyChanged(nameof(PermitirPrecoItem));
            RaisePropertyChanged(nameof(PermitirDescontoItem));
            RaisePropertyChanged(nameof(ExibirSeletorCupomFiscal));
            RaisePropertyChanged(nameof(CupomFiscalLigado));
            RaisePropertyChanged(nameof(CupomFiscalDesligado));
            RaisePropertyChanged(nameof(ModoDelivery));
            _aoMudarModoDelivery?.Invoke(_modoDelivery);
            await CarregarInscricaoAsync();
            _enderecoHub = await _service.ObterEnderecoHubAsync();
            RaisePropertyChanged(nameof(EnderecoHub));
            AplicarPadraoFiscal(await _service.ObterPadraoFiscalProdutoAsync());
        }
        catch (Exception ex)
        {
            _notify?.Invoke(ex.Message);
        }
        finally
        {
            _carregando = false;
        }
    }

    private async Task AplicarAsync(ModoInterface modo)
    {
        if (_carregando || _aplicando || _modo == modo)
            return;

        var anterior = _modo;
        _aplicando = true;
        _modo = modo;
        FloatingKeyboards.SetEnabled(modo == ModoInterface.Touchscreen);
        RaisePropertyChanged(nameof(Touchscreen));
        RaisePropertyChanged(nameof(DispositivosPadrao));

        try
        {
            await _service.DefinirModoInterfaceAsync(modo);
        }
        catch (Exception ex)
        {
            _modo = anterior;
            FloatingKeyboards.SetEnabled(anterior == ModoInterface.Touchscreen);
            RaisePropertyChanged(nameof(Touchscreen));
            RaisePropertyChanged(nameof(DispositivosPadrao));
            _notify?.Invoke(ex is DomainException ? ex.Message : $"Configuração não salva: {ex.Message}");
        }
        finally
        {
            _aplicando = false;
        }
    }

    private async Task DefinirExibicaoAsync(bool blocosProdutos, bool categorias)
    {
        if (_carregando || _aplicando || (_exibirBlocosProdutos == blocosProdutos && _exibirCategorias == categorias))
        {
            RaisePropertyChanged(nameof(ExibirBlocosProdutos));
            RaisePropertyChanged(nameof(ExibirCategorias));
            return;
        }

        var anteriorBlocos = _exibirBlocosProdutos;
        var anteriorCategorias = _exibirCategorias;
        _aplicando = true;
        _exibirBlocosProdutos = blocosProdutos;
        _exibirCategorias = categorias;
        RaisePropertyChanged(nameof(ExibirBlocosProdutos));
        RaisePropertyChanged(nameof(ExibirCategorias));

        try
        {
            await _service.DefinirExibicaoVendaAsync(blocosProdutos, categorias);
            _aoMudarExibicao?.Invoke(blocosProdutos, categorias);
        }
        catch (Exception ex)
        {
            _exibirBlocosProdutos = anteriorBlocos;
            _exibirCategorias = anteriorCategorias;
            RaisePropertyChanged(nameof(ExibirBlocosProdutos));
            RaisePropertyChanged(nameof(ExibirCategorias));
            _notify?.Invoke(ex is DomainException ? ex.Message : $"Configuração não salva: {ex.Message}");
        }
        finally
        {
            _aplicando = false;
        }
    }

    private async Task DefinirModoDeliveryAsync(bool ligado)
    {
        var anterior = _modoDelivery;
        _modoDelivery = ligado;
        RaisePropertyChanged(nameof(ModoDelivery));
        try
        {
            await _service.DefinirModoDeliveryAsync(ligado);
            _aoMudarModoDelivery?.Invoke(ligado);
        }
        catch (Exception ex)
        {
            _modoDelivery = anterior;
            RaisePropertyChanged(nameof(ModoDelivery));
            _notify?.Invoke(ex.Message);
        }
    }

    private async Task DefinirSeletorCupomFiscalAsync(bool exibir, bool ligado)
    {
        if (_carregando || _aplicando || (_exibirSeletorCupomFiscal == exibir && _cupomFiscalLigado == ligado))
        {
            if (!_carregando)
            {
                RaisePropertyChanged(nameof(ExibirSeletorCupomFiscal));
                RaisePropertyChanged(nameof(CupomFiscalLigado));
                RaisePropertyChanged(nameof(CupomFiscalDesligado));
            }

            return;
        }

        var anteriorExibir = _exibirSeletorCupomFiscal;
        var anteriorLigado = _cupomFiscalLigado;
        _aplicando = true;
        _exibirSeletorCupomFiscal = exibir;
        _cupomFiscalLigado = ligado;
        RaisePropertyChanged(nameof(ExibirSeletorCupomFiscal));
        RaisePropertyChanged(nameof(CupomFiscalLigado));
        RaisePropertyChanged(nameof(CupomFiscalDesligado));

        try
        {
            await _service.DefinirSeletorCupomFiscalAsync(exibir, ligado);
        }
        catch (Exception ex)
        {
            _exibirSeletorCupomFiscal = anteriorExibir;
            _cupomFiscalLigado = anteriorLigado;
            RaisePropertyChanged(nameof(ExibirSeletorCupomFiscal));
            RaisePropertyChanged(nameof(CupomFiscalLigado));
            RaisePropertyChanged(nameof(CupomFiscalDesligado));
            _notify?.Invoke(ex is DomainException ? ex.Message : $"Configuração não salva: {ex.Message}");
        }
        finally
        {
            _aplicando = false;
        }
    }

    private async Task DefinirPessoasEmLinhasAsync(bool linhas)
    {
        var anterior = _exibirPessoasEmLinhas;
        _aplicando = true;
        _exibirPessoasEmLinhas = linhas;
        RaisePropertyChanged(nameof(ExibirPessoasEmLinhas));
        try
        {
            await _service.DefinirPessoasEmLinhasAsync(linhas);
        }
        catch (Exception ex)
        {
            _exibirPessoasEmLinhas = anterior;
            RaisePropertyChanged(nameof(ExibirPessoasEmLinhas));
            _notify?.Invoke(ex is DomainException ? ex.Message : $"Configuração não salva: {ex.Message}");
        }
        finally
        {
            _aplicando = false;
        }
    }

    private async Task DefinirPrecoDescontoAsync(bool preco, bool desconto)
    {
        if (_carregando || _aplicando)
        {
            RaisePropertyChanged(nameof(PermitirPrecoItem));
            RaisePropertyChanged(nameof(PermitirDescontoItem));
            return;
        }

        var anteriorPreco = _permitirPrecoItem;
        var anteriorDesconto = _permitirDescontoItem;
        _aplicando = true;
        _permitirPrecoItem = preco;
        _permitirDescontoItem = desconto;
        RaisePropertyChanged(nameof(PermitirPrecoItem));
        RaisePropertyChanged(nameof(PermitirDescontoItem));
        try
        {
            await _service.DefinirPrecoDescontoItemAsync(preco, desconto);
            _aoMudarPrecoDesconto?.Invoke(preco, desconto);
        }
        catch (Exception ex)
        {
            _permitirPrecoItem = anteriorPreco;
            _permitirDescontoItem = anteriorDesconto;
            RaisePropertyChanged(nameof(PermitirPrecoItem));
            RaisePropertyChanged(nameof(PermitirDescontoItem));
            _notify?.Invoke(ex is DomainException ? ex.Message : $"Configuração não salva: {ex.Message}");
        }
        finally
        {
            _aplicando = false;
        }
    }

    private async Task CarregarInscricaoAsync()
    {
        var atual = await _inscricao.ObterAsync();
        _enderecoApi = atual?.EnderecoApi ?? string.Empty;
        _lojaId = atual is null ? string.Empty : atual.LojaId.ToString();
        _terminalId = atual is null ? string.Empty : atual.TerminalId.ToString();
        _segredo = string.Empty;
        _temSegredo = atual?.TemSegredo ?? false;
        RaisePropertyChanged(nameof(EnderecoApi));
        RaisePropertyChanged(nameof(LojaId));
        RaisePropertyChanged(nameof(TerminalId));
        RaisePropertyChanged(nameof(Segredo));
        RaisePropertyChanged(nameof(TemSegredo));
        RaisePropertyChanged(nameof(AvisoSegredo));
    }

    private async Task SalvarInscricaoAsync()
    {
        try
        {
            await _inscricao.SalvarAsync(_enderecoApi, _lojaId, _terminalId, _segredo);
            _segredo = string.Empty;
            _temSegredo = true;
            RaisePropertyChanged(nameof(Segredo));
            RaisePropertyChanged(nameof(TemSegredo));
            RaisePropertyChanged(nameof(AvisoSegredo));
            _notify?.Invoke("Inscrição gravada. O próximo ciclo de sincronização passa a usá-la.");
        }
        catch (Exception ex)
        {
            _notify?.Invoke(ex is DomainException ? ex.Message : $"Inscrição não salva: {ex.Message}");
        }
    }

    private void AplicarPadraoFiscal(DadosFiscaisProduto dados)
    {
        PadraoNcm = dados.Ncm;
        PadraoCfop = dados.Cfop;
        PadraoOrigem = dados.Origem;
        PadraoCsosn = dados.Csosn;
        PadraoCest = dados.Cest ?? string.Empty;
        PadraoPisCst = dados.PisCst;
        PadraoCofinsCst = dados.CofinsCst;
        PadraoIbsCbsCst = dados.IbsCbsCst;
        PadraoCClassTrib = dados.CClassTrib;
    }

    private async Task SalvarPadraoFiscalAsync()
    {
        try
        {
            var dados = await _service.DefinirPadraoFiscalProdutoAsync(
                _padraoNcm,
                _padraoCfop,
                _padraoOrigem,
                _padraoCsosn,
                _padraoCest,
                _padraoPisCst,
                _padraoCofinsCst,
                _padraoIbsCbsCst,
                _padraoCClassTrib);
            AplicarPadraoFiscal(dados);
            _notify?.Invoke("Padrão fiscal gravado.");
            if (_aoGravarPadraoFiscal is not null)
                await _aoGravarPadraoFiscal();
        }
        catch (Exception ex)
        {
            _notify?.Invoke(ex is DomainException ? ex.Message : $"Padrão fiscal não salvo: {ex.Message}");
        }
    }

    private async Task SalvarHubAsync()
    {
        try
        {
            await _service.DefinirEnderecoHubAsync(_enderecoHub);
            _notify?.Invoke("Endereço do hub gravado.");
        }
        catch (Exception ex)
        {
            _notify?.Invoke(ex.Message);
        }
    }
}
