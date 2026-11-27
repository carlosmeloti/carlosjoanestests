using System.Collections.ObjectModel;
using System.Net.Http;
using System.Net.Http.Json;
using AcaiPos.Application.Services;
using AcaiPos.Application.Sync;
using AcaiPos.Domain.Common;
using AcaiPos.Domain.Entities;
using AcaiPos.Domain.Enums;

namespace AcaiPos.PreVenda;

public sealed partial class PreVendaViewModel
{
    private const int TamanhoPaginaPedidos = 20;
    private readonly System.Windows.Threading.DispatcherTimer _pedidosRelogio = new() { Interval = TimeSpan.FromSeconds(4) };
    private readonly List<PedidoRemoto> _pedidosCarregados = [];
    private List<LinhaPedidoPreVenda> _pedidosFiltrados = [];
    private bool _painelPedido;
    private bool _pedidoEntrega = true;
    private string _pedidoEndereco = string.Empty;
    private string _pedidoTelefone = string.Empty;
    private string _pedidoClienteNome = string.Empty;
    private string _pedidoPainelAviso = string.Empty;
    private OpcaoEnderecoPedido? _enderecoPedidoSelecionado;
    private bool _preenchendoEndereco;
    private string _pedidoObservacao = string.Empty;
    private DateTime _pedidoDe = DateTime.Today;
    private DateTime _pedidoAte = DateTime.Today;
    private bool _ajustandoPeriodoPedido;
    private string _pedidoBusca = string.Empty;
    private string _filtroCanalPedido = "Todos";
    private string _filtroStatusPedido = "Todos";
    private string _periodoPedido = "Hoje";
    private string _horarioPedido = "Todo o dia";
    private string _tipoPedidoFiltro = "Todos";
    private string _pagamentoPedidoFiltro = "Todos";
    private bool _filtrosPedidoVisiveis = true;
    private LinhaPedidoPreVenda? _pedidoSelecionado;
    private PedidoRemoto? _pedidoEmAlteracao;
    private decimal _descontoExtraPedido;
    private decimal _acrescimoPedido;
    private StatusPedido? _limiteAlteracao;
    private string _destinoPedido = string.Empty;
    private string _motivoPedido = string.Empty;
    private string _avisoDetalhePedido = string.Empty;
    private FormaHub? _formaDoPedido;
    private int _paginaPedido;
    private int _indiceGradePedido = -1;
    private Guid? _focoPedidoId;
    private Guid? _focoPedidoSolicitado;
    private int _focoPedidoGeracao;
    private readonly SemaphoreSlim _cargaPedidos = new(1, 1);
    private string _novosPedidos = "0";
    private string _novosMenu = string.Empty;
    private string _preparandoPedidos = "0";
    private string _prontosPedidos = "0";
    private string _entreguesPedidos = "0";
    private string _faturamentoPedidos = "0,00";
    private string _faixaPedidos = "Mostrando 0 de 0";
    private int _totalPeriodoPedidos;
    private string _ticketMedioPedidos = 0m.ToString("C");
    private string _taxaAceitacaoPedidos = "0%";
    private string _legendaTrilha = "Selecione um pedido";
    private bool _trilhaCancelada;
    public ObservableCollection<LinhaPedidoPreVenda> PedidosGrade { get; } = [];
    public ObservableCollection<PassoPedido> TrilhaPedido { get; } = [];
    public ObservableCollection<DestinoPedidoOpcao> DestinosPedido { get; } = [];
    public IReadOnlyList<string> CanaisPedido { get; } = ["Todos", "Loja", "Pré-venda", "iFood", "99Food", "Zé Delivery", "WhatsApp", "Outra"];
    public IReadOnlyList<string> StatusPedidoFiltro { get; } =
    [
        "Todos", "Recebido", "Aceito", "Em preparo", "Pronto", "Saiu para entrega", "Finalizado", "Cancelado"
    ];
    public IReadOnlyList<string> PeriodosPedido { get; } = ["Hoje", "Ontem", "Últimos 7 dias"];
    public IReadOnlyList<string> HorariosPedido { get; } = ["Todo o dia", "Manhã", "Tarde", "Noite"];
    public IReadOnlyList<string> TiposPedido { get; } = ["Todos", "Entrega", "Retirada"];
    public IReadOnlyList<string> PagamentosPedido { get; } = ["Todos", "Pago", "Pendente", "Estornado"];

    public bool PedidoPainelAberto
    {
        get => _painelPedido;
        set => SetProperty(ref _painelPedido, value);
    }

    public bool PedidoEntrega
    {
        get => _pedidoEntrega;
        set
        {
            if (!SetProperty(ref _pedidoEntrega, value))
                return;
            RaisePropertyChanged(nameof(PedidoRetirada));
        }
    }

    public bool PedidoRetirada
    {
        get => !_pedidoEntrega;
        set
        {
            if (value)
                PedidoEntrega = false;
        }
    }

    public string PedidoEndereco
    {
        get => _pedidoEndereco;
        set => SetProperty(ref _pedidoEndereco, value);
    }

    public string PedidoTelefone
    {
        get => _pedidoTelefone;
        set => SetProperty(ref _pedidoTelefone, value);
    }

    public bool PedidoSemCliente => _clienteId is null;

    public string PedidoClienteNome
    {
        get => _pedidoClienteNome;
        set => SetProperty(ref _pedidoClienteNome, value);
    }

    public string PedidoPainelAviso
    {
        get => _pedidoPainelAviso;
        private set => SetProperty(ref _pedidoPainelAviso, value);
    }

    public bool TemAvisoPedido => !string.IsNullOrWhiteSpace(_pedidoPainelAviso);

    public string PedidoObservacao
    {
        get => _pedidoObservacao;
        set => SetProperty(ref _pedidoObservacao, value);
    }

    public ObservableCollection<OpcaoEnderecoPedido> EnderecosPedido { get; } = [];

    public bool TemEnderecosPedido => EnderecosPedido.Count > 0;

    public OpcaoEnderecoPedido? EnderecoPedidoSelecionado
    {
        get => _enderecoPedidoSelecionado;
        set
        {
            if (!SetProperty(ref _enderecoPedidoSelecionado, value) || _preenchendoEndereco || value is null)
                return;
            PedidoEndereco = value.Texto;
        }
    }

    public DateTime PedidoDe
    {
        get => _pedidoDe;
        set => DefinirDataPedido(ref _pedidoDe, value, nameof(PedidoDe), ate: false);
    }

    public DateTime PedidoAte
    {
        get => _pedidoAte;
        set => DefinirDataPedido(ref _pedidoAte, value, nameof(PedidoAte), ate: true);
    }

    public string PedidoBusca
    {
        get => _pedidoBusca;
        set
        {
            if (!SetProperty(ref _pedidoBusca, value))
                return;
            _paginaPedido = 0;
            _focoPedidoId = null;
            _indiceGradePedido = -1;
            RaisePropertyChanged(nameof(IndiceGradePedido));
            AplicarGrade();
        }
    }

    public string FiltroCanalPedido
    {
        get => _filtroCanalPedido;
        set
        {
            if (!SetProperty(ref _filtroCanalPedido, value))
                return;
            _paginaPedido = 0;
            AplicarGrade();
        }
    }

    public string FiltroStatusPedido
    {
        get => _filtroStatusPedido;
        set
        {
            if (!SetProperty(ref _filtroStatusPedido, value))
                return;
            _paginaPedido = 0;
            AplicarGrade();
        }
    }

    public string PeriodoPedido
    {
        get => _periodoPedido;
        set
        {
            if (!SetProperty(ref _periodoPedido, value) || value == "Dia")
                return;
            var hoje = DateTime.Today;
            var (de, ate) = value switch
            {
                "Ontem" => (hoje.AddDays(-1), hoje.AddDays(-1)),
                "Últimos 7 dias" => (hoje.AddDays(-6), hoje),
                _ => (hoje, hoje)
            };
            _ajustandoPeriodoPedido = true;
            PedidoDe = de;
            PedidoAte = ate;
            _ajustandoPeriodoPedido = false;
            _paginaPedido = 0;
            _ = CarregarPedidosAsync();
        }
    }

    public string HorarioPedido
    {
        get => _horarioPedido;
        set
        {
            if (!SetProperty(ref _horarioPedido, value))
                return;
            _paginaPedido = 0;
            AplicarGrade();
        }
    }

    public string TipoPedidoFiltro
    {
        get => _tipoPedidoFiltro;
        set
        {
            if (!SetProperty(ref _tipoPedidoFiltro, value))
                return;
            _paginaPedido = 0;
            AplicarGrade();
        }
    }

    public string PagamentoPedidoFiltro
    {
        get => _pagamentoPedidoFiltro;
        set
        {
            if (!SetProperty(ref _pagamentoPedidoFiltro, value))
                return;
            _paginaPedido = 0;
            AplicarGrade();
        }
    }

    public bool FiltrosPedidoVisiveis
    {
        get => _filtrosPedidoVisiveis;
        set => SetProperty(ref _filtrosPedidoVisiveis, value);
    }

    public bool ExibirPedidosEmBlocos
    {
        get => _ajustes.ExibirPedidosEmBlocos;
        set
        {
            if (_ajustes.ExibirPedidosEmBlocos == value)
                return;
            _ajustes.ExibirPedidosEmBlocos = value;
            _ajustes.Gravar();
            RaisePropertyChanged(nameof(ExibirPedidosEmBlocos));
            RaisePropertyChanged(nameof(ExibirPedidosEmGrade));
        }
    }

    public bool ExibirPedidosEmGrade
    {
        get => !_ajustes.ExibirPedidosEmBlocos;
        set
        {
            if (value)
                ExibirPedidosEmBlocos = false;
        }
    }

    public int IndiceGradePedido
    {
        get => _indiceGradePedido;
        set
        {
            if (!SetProperty(ref _indiceGradePedido, value))
                return;
            _focoPedidoId = value >= 0 && value < PedidosGrade.Count ? PedidosGrade[value].Origem.Id : null;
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

    public bool DetalhePedidoVisivel => _pedidoSelecionado is not null;
    public bool TemDestinosPedido => DestinosPedido.Count > 0;
    public bool TemProximoPedido => DestinosPedido.Count > 1;

    public LinhaPedidoPreVenda? PedidoSelecionado
    {
        get => _pedidoSelecionado;
        set
        {
            if (!SetProperty(ref _pedidoSelecionado, value))
                return;
            DestinosPedido.Clear();
            if (value is not null)
            {
                foreach (var destino in DestinosDe(value.Origem))
                    DestinosPedido.Add(new DestinoPedidoOpcao(PedidoTexto.Status(destino), MarcarDestinoPedido));
            }

            if (DestinosPedido.Count > 0)
                DestinosPedido[0].Definir(true);
            _destinoPedido = DestinosPedido.FirstOrDefault()?.Rotulo ?? string.Empty;
            RaisePropertyChanged(nameof(DetalhePedidoVisivel));
            RaisePropertyChanged(nameof(TemDestinosPedido));
            RaisePropertyChanged(nameof(TemProximoPedido));
            IrPedidoCommand.RaiseCanExecuteChanged();
            CancelarPedidoCommand.RaiseCanExecuteChanged();
            InformarFormaPedidoCommand.RaiseCanExecuteChanged();
            AlterarPedidoCommand.RaiseCanExecuteChanged();
        }
    }

    public string DestinoPedido
    {
        get => _destinoPedido;
        set => SetProperty(ref _destinoPedido, value);
    }

    public string MotivoPedido
    {
        get => _motivoPedido;
        set
        {
            if (SetProperty(ref _motivoPedido, value) && !string.IsNullOrWhiteSpace(value))
                DefinirAvisoDetalhePedido(string.Empty);
        }
    }

    public string AvisoDetalhePedido
    {
        get => _avisoDetalhePedido;
        private set => DefinirAvisoDetalhePedido(value);
    }

    public bool TemAvisoDetalhePedido => !string.IsNullOrWhiteSpace(_avisoDetalhePedido);

    public FormaHub? FormaDoPedido
    {
        get => _formaDoPedido;
        set => SetProperty(ref _formaDoPedido, value);
    }

    public string NovosPedidos
    {
        get => _novosPedidos;
        private set => SetProperty(ref _novosPedidos, value);
    }

    public string NovosMenu
    {
        get => _novosMenu;
        private set => SetProperty(ref _novosMenu, value);
    }

    public string PreparandoPedidos
    {
        get => _preparandoPedidos;
        private set => SetProperty(ref _preparandoPedidos, value);
    }

    public string ProntosPedidos
    {
        get => _prontosPedidos;
        private set => SetProperty(ref _prontosPedidos, value);
    }

    public string EntreguesPedidos
    {
        get => _entreguesPedidos;
        private set => SetProperty(ref _entreguesPedidos, value);
    }

    public string FaturamentoPedidos
    {
        get => _faturamentoPedidos;
        private set => SetProperty(ref _faturamentoPedidos, value);
    }

    public string FaixaPedidos
    {
        get => _faixaPedidos;
        private set => SetProperty(ref _faixaPedidos, value);
    }

    public int TotalPeriodoPedidos
    {
        get => _totalPeriodoPedidos;
        private set => SetProperty(ref _totalPeriodoPedidos, value);
    }

    public string TicketMedioPedidos
    {
        get => _ticketMedioPedidos;
        private set => SetProperty(ref _ticketMedioPedidos, value);
    }

    public string TaxaAceitacaoPedidos
    {
        get => _taxaAceitacaoPedidos;
        private set => SetProperty(ref _taxaAceitacaoPedidos, value);
    }

    public bool MoverGradePedido(int delta)
    {
        if (PedidosGrade.Count == 0 || delta == 0)
            return false;

        var proximo = _indiceGradePedido < 0 ? (delta > 0 ? 0 : -1) : _indiceGradePedido + delta;
        if (proximo < 0)
        {
            if (_indiceGradePedido > 0)
            {
                IndiceGradePedido = 0;
                return true;
            }

            IndiceGradePedido = -1;
            return false;
        }

        if (proximo >= PedidosGrade.Count)
            proximo = PedidosGrade.Count - 1;
        IndiceGradePedido = proximo;
        return true;
    }

    private async Task AbrirPedidosAsync(Guid? pedidoId = null)
    {
        if (pedidoId is Guid id && id != Guid.Empty)
        {
            _focoPedidoId = id;
            _focoPedidoSolicitado = id;
            _focoPedidoGeracao++;
        }

        Tela = "Orders";
        await CarregarPedidosAsync();
        StatusMessage = "Pedidos do dia.";
    }

    private void AbrirPainelPedido()
    {
        if (Cart.Count == 0)
        {
            StatusMessage = "Inclua um produto no pedido.";
            return;
        }

        PedidoEntrega = true;
        PedidoObservacao = string.Empty;
        PedidoClienteNome = string.Empty;
        PedidoPainelAviso = string.Empty;
        PreencherPedidoDoCliente();
        RaisePropertyChanged(nameof(PedidoSemCliente));
        RaisePropertyChanged(nameof(TemAvisoPedido));
        PedidoPainelAberto = true;
    }

    private string? AvisoDoPedido()
    {
        if (_clienteId is null)
        {
            if (string.IsNullOrWhiteSpace(PedidoClienteNome))
                return "Informe o nome do cliente.";
            if (PedidoClienteNome.Trim().Length > 120)
                return "Nome deve ter no máximo 120 caracteres.";
            try
            {
                if (PessoaRegras.Telefone(PedidoTelefone) is null)
                    return "Informe o telefone.";
            }
            catch (DomainException ex)
            {
                return ex.Message;
            }
        }

        if (PedidoEntrega && string.IsNullOrWhiteSpace(PedidoEndereco))
            return "Entrega exige endereço.";
        return null;
    }

    private string? NomeDoPedido()
        => _clienteId is null ? PedidoClienteNome.Trim() : _clienteNome;

    private string? TelefoneDoPedido()
    {
        if (_clienteId is null)
            return PessoaRegras.Telefone(PedidoTelefone);
        return string.IsNullOrWhiteSpace(PedidoTelefone) ? null : PedidoTelefone.Trim();
    }

    private void PreencherPedidoDoCliente()
    {
        _preenchendoEndereco = true;
        EnderecosPedido.Clear();
        PedidoEndereco = string.Empty;
        PedidoTelefone = string.Empty;
        var cliente = _clienteId is Guid clienteId ? Pessoas.Cliente(clienteId) : null;
        if (cliente is not null)
        {
            PedidoTelefone = cliente.Telefone ?? string.Empty;
            var enderecos = (cliente.Enderecos ?? []).ToList();
            foreach (var endereco in enderecos)
            {
                EnderecosPedido.Add(new OpcaoEnderecoPedido(
                    string.IsNullOrWhiteSpace(endereco.Apelido) ? endereco.Logradouro : endereco.Apelido,
                    ClienteEndereco.MontarTexto(endereco.Logradouro, endereco.Numero, endereco.Complemento, endereco.Bairro, endereco.Cidade, endereco.Uf, endereco.Cep),
                    endereco.Entrega));
            }

            var escolhido = EscolhaEndereco.ParaPedido(enderecos, item => item.Entrega, item => item.Apelido);
            if (escolhido is not null)
                _enderecoPedidoSelecionado = EnderecosPedido[enderecos.IndexOf(escolhido)];
            if (_enderecoPedidoSelecionado is not null)
                PedidoEndereco = _enderecoPedidoSelecionado.Texto;
        }
        else
        {
            _enderecoPedidoSelecionado = null;
        }

        _preenchendoEndereco = false;
        RaisePropertyChanged(nameof(EnderecoPedidoSelecionado));
        RaisePropertyChanged(nameof(TemEnderecosPedido));
    }

    private async Task GravarPedidoAsync()
    {
        if (Cart.Count == 0)
        {
            StatusMessage = "Inclua um produto no pedido.";
            return;
        }

        var aviso = AvisoDoPedido();
        if (aviso is not null)
        {
            PedidoPainelAviso = aviso;
            RaisePropertyChanged(nameof(TemAvisoPedido));
            return;
        }

        var remoto = new PedidoRemoto
        {
            Canal = CanalPedido.PreVenda,
            TipoEntrega = PedidoEntrega ? TipoEntregaPedido.Entrega : TipoEntregaPedido.Retirada,
            Pagamento = SituacaoPagamentoPedido.Pendente,
            ClienteId = _clienteId,
            ClienteNome = NomeDoPedido(),
            VendedorId = _vendedorId,
            VendedorNome = _vendedorNome,
            Telefone = TelefoneDoPedido(),
            Endereco = string.IsNullOrWhiteSpace(PedidoEndereco) ? null : PedidoEndereco.Trim(),
            Observacao = string.IsNullOrWhiteSpace(PedidoObservacao) ? null : PedidoObservacao.Trim(),
            FormaPagamentoId = _formaId,
            FormaPagamentoDescricao = _formaNome,
            Desconto = Cart.Sum(item => item.DiscountAmount),
            Itens = Cart.Select(item => new PedidoItemRemoto
            {
                ProductId = item.ProductId,
                ProductName = item.ProductName,
                ProductSku = item.ProductSku,
                Quantity = item.Quantity,
                UnitPrice = item.UnitPrice,
                DiscountAmount = item.DiscountAmount
            }).ToList()
        };

        try
        {
            using var resposta = await _http.PostAsJsonAsync($"{BaseUrl()}/api/pedidos", remoto, JsonLote.Opcoes);
            if (!resposta.IsSuccessStatusCode)
            {
                StatusMessage = await LerMensagemAsync(resposta);
                return;
            }

            var gravado = await resposta.Content.ReadFromJsonAsync<PedidoRemoto>(JsonLote.Opcoes);
            LimparCarrinho();
            PedidoPainelAberto = false;
            StatusMessage = $"Pedido {gravado?.Numero ?? remoto.Numero} gravado como pendente.";
            await AbrirPedidosAsync(gravado?.Id);
        }
        catch (Exception ex)
        {
            StatusMessage = ex.Message;
        }
    }

    private async Task CarregarPedidosAsync()
    {
        await _cargaPedidos.WaitAsync();
        var geracao = _focoPedidoGeracao;
        try
        {
            if (_focoPedidoSolicitado is Guid pedido)
                _focoPedidoId = pedido;
            var (de, ate) = IntervaloPedido();
            var hoje = DateTime.Today;
            var inicio = de < hoje ? de : hoje;
            var fim = ate > hoje ? ate : hoje;
            _limiteAlteracao = await LerLimiteAlteracaoAsync();
            var url = $"{BaseUrl()}/api/pedidos?de={inicio:yyyy-MM-dd}&ate={fim:yyyy-MM-dd}";
            var lista = await _http.GetFromJsonAsync<List<PedidoRemoto>>(url, JsonLote.Opcoes) ?? [];
            _pedidosCarregados.Clear();
            _pedidosCarregados.AddRange(lista);
            AplicarGrade();
            SincronizarDetalhe();
        }
        catch (Exception ex)
        {
            if (Tela == "Orders")
                StatusMessage = ex.Message;
        }
        finally
        {
            if (geracao == _focoPedidoGeracao)
                _focoPedidoSolicitado = null;
            _cargaPedidos.Release();
        }
    }

    private void AplicarGrade()
    {
        var hoje = DateTime.Today;
        var doDia = _pedidosCarregados.Where(item => item.CriadoEm.ToLocalTime().Date == hoje).ToList();
        var novos = doDia.Count(item => item.Status == StatusPedido.Recebido);
        NovosPedidos = novos.ToString();
        NovosMenu = novos > 0 ? novos.ToString() : string.Empty;
        PreparandoPedidos = doDia.Count(item => item.Status is StatusPedido.Aceito or StatusPedido.EmPreparo).ToString();
        ProntosPedidos = doDia.Count(item => item.Status == StatusPedido.Pronto).ToString();
        EntreguesPedidos = doDia.Count(item => item.Status == StatusPedido.Finalizado).ToString();
        FaturamentoPedidos = doDia.Where(item => item.Pagamento == SituacaoPagamentoPedido.Pago).Sum(item => item.Total).ToString("N2");

        var (de, ate) = IntervaloPedido();
        var busca = _pedidoBusca.Trim();
        IEnumerable<PedidoRemoto> consulta = _pedidosCarregados.Where(item =>
        {
            var dia = item.CriadoEm.ToLocalTime().Date;
            return dia >= de && dia <= ate;
        });
        if (busca.Length > 0)
        {
            consulta = consulta.Where(item =>
                Pedido.ConfereBusca(item.Numero, busca)
                || (item.ClienteNome ?? string.Empty).Contains(busca, StringComparison.OrdinalIgnoreCase)
                || (item.Endereco ?? string.Empty).Contains(busca, StringComparison.OrdinalIgnoreCase));
        }

        if (CanalDe(_filtroCanalPedido) is CanalPedido canal)
            consulta = consulta.Where(item => item.Canal == canal);
        if (StatusDe(_filtroStatusPedido) is StatusPedido status)
            consulta = consulta.Where(item => item.Status == status);
        if (_tipoPedidoFiltro == "Entrega")
            consulta = consulta.Where(item => item.TipoEntrega == TipoEntregaPedido.Entrega);
        else if (_tipoPedidoFiltro == "Retirada")
            consulta = consulta.Where(item => item.TipoEntrega == TipoEntregaPedido.Retirada);
        if (PagamentoDe(_pagamentoPedidoFiltro) is SituacaoPagamentoPedido pagamento)
            consulta = consulta.Where(item => item.Pagamento == pagamento);
        consulta = _horarioPedido switch
        {
            "Manhã" => consulta.Where(item => HoraPedido(item) is >= 6 and < 12),
            "Tarde" => consulta.Where(item => HoraPedido(item) is >= 12 and < 18),
            "Noite" => consulta.Where(item => HoraPedido(item) >= 18 || HoraPedido(item) < 6),
            _ => consulta
        };

        _pedidosFiltrados = consulta
            .OrderByDescending(item => item.CriadoEm)
            .Select(item => new LinhaPedidoPreVenda(item, _limiteAlteracao))
            .ToList();
        if (_focoPedidoId is Guid foco)
        {
            var posicao = _pedidosFiltrados.FindIndex(item => item.Origem.Id == foco);
            if (posicao >= 0)
                _paginaPedido = posicao / TamanhoPaginaPedidos;
        }

        var paginas = Math.Max(1, (int)Math.Ceiling(_pedidosFiltrados.Count / (double)TamanhoPaginaPedidos));
        if (_paginaPedido >= paginas)
            _paginaPedido = paginas - 1;
        PublicarPaginaPedido();
        ResumirPedidos();
    }

    private void PublicarPaginaPedido()
    {
        var foco = _focoPedidoId;
        PedidosGrade.Clear();
        foreach (var linha in _pedidosFiltrados.Skip(_paginaPedido * TamanhoPaginaPedidos).Take(TamanhoPaginaPedidos))
            PedidosGrade.Add(linha);
        var indice = -1;
        if (foco is Guid id)
        {
            for (var i = 0; i < PedidosGrade.Count; i++)
            {
                if (PedidosGrade[i].Origem.Id == id)
                {
                    indice = i;
                    break;
                }
            }
        }

        _indiceGradePedido = indice;
        _focoPedidoId = indice >= 0 ? foco : null;
        RaisePropertyChanged(nameof(IndiceGradePedido));
        AtualizarTrilha();
        var inicio = _pedidosFiltrados.Count == 0 ? 0 : _paginaPedido * TamanhoPaginaPedidos + 1;
        var fim = Math.Min(_pedidosFiltrados.Count, (_paginaPedido + 1) * TamanhoPaginaPedidos);
        FaixaPedidos = $"Mostrando {inicio} a {fim} de {_pedidosFiltrados.Count}";
        PaginaPedidoAnteriorCommand.RaiseCanExecuteChanged();
        PaginaPedidoProximaCommand.RaiseCanExecuteChanged();
    }

    private void ResumirPedidos()
    {
        TotalPeriodoPedidos = _pedidosFiltrados.Count;
        var pagos = _pedidosFiltrados.Where(item => item.Origem.Pagamento == SituacaoPagamentoPedido.Pago).ToList();
        TicketMedioPedidos = pagos.Count == 0 ? 0m.ToString("C") : (pagos.Sum(item => item.Origem.Total) / pagos.Count).ToString("C");
        TaxaAceitacaoPedidos = _pedidosFiltrados.Count == 0
            ? "0%"
            : $"{Math.Round(100d * _pedidosFiltrados.Count(item => item.Origem.Status != StatusPedido.Cancelado) / _pedidosFiltrados.Count)}%";
    }

    private void AtualizarTrilha()
    {
        var linha = _indiceGradePedido >= 0 && _indiceGradePedido < PedidosGrade.Count ? PedidosGrade[_indiceGradePedido] : null;
        var pedido = linha?.Origem;
        var passos = pedido is null || pedido.TipoEntrega == TipoEntregaPedido.Entrega
            ? new[] { StatusPedido.Recebido, StatusPedido.Aceito, StatusPedido.EmPreparo, StatusPedido.Pronto, StatusPedido.SaiuParaEntrega, StatusPedido.Finalizado }
            : new[] { StatusPedido.Recebido, StatusPedido.Aceito, StatusPedido.EmPreparo, StatusPedido.Pronto, StatusPedido.Finalizado };
        var cancelado = pedido?.Status == StatusPedido.Cancelado;
        var atual = pedido is null || cancelado ? -1 : Array.IndexOf(passos, pedido.Status);

        TrilhaPedido.Clear();
        for (var i = 0; i < passos.Length; i++)
        {
            TrilhaPedido.Add(new PassoPedido(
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

    private void SincronizarDetalhe()
    {
        if (_pedidoSelecionado is null)
            return;
        var atual = _pedidosCarregados.FirstOrDefault(item => item.Id == _pedidoSelecionado.Origem.Id);
        if (atual is null)
        {
            PedidoSelecionado = null;
            return;
        }

        if (atual.UpdatedAt == _pedidoSelecionado.Origem.UpdatedAt && atual.Status == _pedidoSelecionado.Origem.Status)
            return;
        PedidoSelecionado = new LinhaPedidoPreVenda(atual, _limiteAlteracao);
    }

    private void LimparFiltrosPedido()
    {
        _pedidoBusca = string.Empty;
        _filtroCanalPedido = "Todos";
        _filtroStatusPedido = "Todos";
        _horarioPedido = "Todo o dia";
        _tipoPedidoFiltro = "Todos";
        _pagamentoPedidoFiltro = "Todos";
        _periodoPedido = "Hoje";
        _pedidoDe = DateTime.Today;
        _pedidoAte = DateTime.Today;
        _paginaPedido = 0;
        _focoPedidoId = null;
        RaisePropertyChanged(nameof(PedidoBusca));
        RaisePropertyChanged(nameof(FiltroCanalPedido));
        RaisePropertyChanged(nameof(FiltroStatusPedido));
        RaisePropertyChanged(nameof(HorarioPedido));
        RaisePropertyChanged(nameof(TipoPedidoFiltro));
        RaisePropertyChanged(nameof(PagamentoPedidoFiltro));
        RaisePropertyChanged(nameof(PeriodoPedido));
        RaisePropertyChanged(nameof(PedidoDe));
        RaisePropertyChanged(nameof(PedidoAte));
        _ = CarregarPedidosAsync();
    }

    private async Task<StatusPedido?> LerLimiteAlteracaoAsync()
    {
        try
        {
            var ajuste = await _http.GetFromJsonAsync<AjusteAlteracaoPedido>($"{BaseUrl()}/api/pedidos/ajuste", JsonLote.Opcoes);
            return Pedido.CorteAlteracao(ajuste?.AlteracaoApartirDe);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException)
        {
            return _limiteAlteracao;
        }
    }

    public bool GravarAlteracaoVisivel => _pedidoEmAlteracao is not null;

    public string FaixaAlteracao => _pedidoEmAlteracao is null
        ? string.Empty
        : $"Alterando o pedido {_pedidoEmAlteracao.Numero}";

    private void NotificarAlteracaoPedido()
    {
        RaisePropertyChanged(nameof(GravarAlteracaoVisivel));
        RaisePropertyChanged(nameof(FaixaAlteracao));
        GravarAlteracoesPedidoCommand.RaiseCanExecuteChanged();
        CancelarAlteracaoPedidoCommand.RaiseCanExecuteChanged();
    }

    private void AlterarPedido(LinhaPedidoPreVenda? linha)
    {
        linha ??= PedidoSelecionado;
        if (linha is not { PodeAlterar: true })
            return;

        var origem = linha.Origem;
        Cart.Clear();
        _orcamentoId = null;
        _pedidoEmAlteracao = origem;
        _descontoExtraPedido = Math.Max(0, origem.Desconto - origem.Itens.Sum(item => item.DiscountAmount));
        _acrescimoPedido = origem.Acrescimo;
        DefinirPessoa(true, origem.ClienteId, origem.ClienteNome);
        DefinirPessoa(false, origem.VendedorId, origem.VendedorNome);
        foreach (var item in origem.Itens)
        {
            var carrinho = new LinhaCarrinho
            {
                ProductId = item.ProductId,
                ProductName = item.ProductName,
                ProductSku = item.ProductSku,
                Quantity = item.Quantity,
                UnitPrice = item.UnitPrice,
                DiscountAmount = item.DiscountAmount
            };
            Marcar(carrinho);
            Cart.Add(carrinho);
        }

        AtualizarCarrinho();
        NotificarAlteracaoPedido();
        if (ReferenceEquals(PedidoSelecionado, linha))
            PedidoSelecionado = null;
        Tela = "Sale";
        StatusMessage = $"Pedido {origem.Numero} em alteração.";
    }

    private async Task GravarAlteracoesPedidoAsync()
    {
        if (_pedidoEmAlteracao is null)
            return;
        if (Cart.Count == 0)
        {
            StatusMessage = "Pedido exige itens.";
            return;
        }

        var corpo = new ItensPedido
        {
            UpdatedAt = _pedidoEmAlteracao.UpdatedAt,
            Desconto = decimal.Round(_descontoExtraPedido + Cart.Sum(item => item.DiscountAmount), 2),
            Acrescimo = decimal.Round(_acrescimoPedido, 2),
            Itens = Cart.Select(item => new PedidoItemRemoto
            {
                ProductId = item.ProductId,
                ProductName = item.ProductName,
                ProductSku = item.ProductSku,
                Quantity = item.Quantity,
                UnitPrice = item.UnitPrice,
                DiscountAmount = item.DiscountAmount
            }).ToList()
        };

        try
        {
            using var resposta = await _http.PostAsJsonAsync(
                $"{BaseUrl()}/api/pedidos/{_pedidoEmAlteracao.Id}/itens",
                corpo,
                JsonLote.Opcoes);
            if (!resposta.IsSuccessStatusCode)
            {
                StatusMessage = await LerMensagemAsync(resposta);
                return;
            }

            var gravado = await resposta.Content.ReadFromJsonAsync<PedidoRemoto>(JsonLote.Opcoes);
            var numero = gravado?.Numero ?? _pedidoEmAlteracao.Numero;
            var id = gravado?.Id ?? _pedidoEmAlteracao.Id;
            LimparCarrinho();
            StatusMessage = $"Pedido {numero} atualizado.";
            await AbrirPedidosAsync(id);
        }
        catch (Exception ex)
        {
            StatusMessage = ex.Message;
        }
    }

    private async Task CancelarAlteracaoPedidoAsync()
    {
        if (_pedidoEmAlteracao is null)
            return;

        LimparCarrinho();
        await AbrirPedidosAsync();
    }

    private void AbrirDetalhePedido(LinhaPedidoPreVenda? linha)
    {
        if (linha is null)
            return;
        MotivoPedido = string.Empty;
        DefinirAvisoDetalhePedido(string.Empty);
        PedidoSelecionado = linha;
    }

    private void MudarPaginaPedido(int delta)
    {
        _paginaPedido = Math.Max(0, _paginaPedido + delta);
        _focoPedidoId = null;
        AplicarGrade();
    }

    private async Task IrPedidoAsync()
    {
        if (PedidoSelecionado is null || string.IsNullOrWhiteSpace(_destinoPedido))
            return;
        if (StatusDe(_destinoPedido) is not StatusPedido status)
            return;
        if (await EnviarPedidoAsync(
            $"api/pedidos/{PedidoSelecionado.Origem.Id}/ir",
            new DestinoPedido { UpdatedAt = PedidoSelecionado.Origem.UpdatedAt, Status = status }))
            PedidoSelecionado = null;
    }

    private async Task CancelarPedidoAsync()
    {
        if (PedidoSelecionado is null)
            return;
        if (string.IsNullOrWhiteSpace(MotivoPedido))
        {
            DefinirAvisoDetalhePedido("É necessário informar o motivo do cancelamento.");
            return;
        }

        if (!await EnviarPedidoAsync(
            $"api/pedidos/{PedidoSelecionado.Origem.Id}/cancelar",
            new CancelamentoPedido { UpdatedAt = PedidoSelecionado.Origem.UpdatedAt, Motivo = MotivoPedido.Trim() }))
        {
            if (!string.IsNullOrWhiteSpace(StatusMessage))
                DefinirAvisoDetalhePedido(StatusMessage);
            return;
        }
        MotivoPedido = string.Empty;
        PedidoSelecionado = null;
    }

    private async Task InformarFormaPedidoAsync()
    {
        if (PedidoSelecionado is null)
            return;
        Guid? formaId = FormaDoPedido is null ? _formaId : FormaDoPedido.Id;
        var formaNome = FormaDoPedido?.Descricao ?? _formaNome;
        if (formaId is null || formaId == Guid.Empty)
        {
            StatusMessage = "Escolha a forma de pagamento.";
            return;
        }

        await EnviarPedidoAsync(
            $"api/pedidos/{PedidoSelecionado.Origem.Id}/forma",
            new FormaPedido
            {
                UpdatedAt = PedidoSelecionado.Origem.UpdatedAt,
                FormaPagamentoId = formaId,
                FormaPagamentoDescricao = formaNome
            });
    }

    private async Task<bool> EnviarPedidoAsync(string caminho, object corpo)
    {
        try
        {
            using var resposta = await _http.PostAsJsonAsync($"{BaseUrl()}/{caminho}", corpo, JsonLote.Opcoes);
            if (!resposta.IsSuccessStatusCode)
            {
                StatusMessage = await LerMensagemAsync(resposta);
                await CarregarPedidosAsync();
                return false;
            }

            await CarregarPedidosAsync();
            return true;
        }
        catch (Exception ex)
        {
            StatusMessage = ex.Message;
            return false;
        }
    }

    private bool PodeConfirmarDestinoPedido() =>
        PedidoSelecionado is not null
        && DestinosPedido.Count > 1
        && !string.IsNullOrWhiteSpace(_destinoPedido)
        && _destinoPedido != PedidoTexto.Status(PedidoSelecionado.Origem.Status);

    private void DefinirAvisoDetalhePedido(string texto)
    {
        if (!SetProperty(ref _avisoDetalhePedido, texto, nameof(AvisoDetalhePedido)))
            return;
        RaisePropertyChanged(nameof(TemAvisoDetalhePedido));
    }

    private bool PodeCancelarPedido() =>
        PedidoSelecionado is not null
        && PedidoSelecionado.Origem.Status != StatusPedido.Finalizado
        && PedidoSelecionado.Origem.Status != StatusPedido.Cancelado;

    private void MarcarDestinoPedido(DestinoPedidoOpcao opcao)
    {
        foreach (var item in DestinosPedido)
        {
            if (!ReferenceEquals(item, opcao))
                item.Definir(false);
        }

        _destinoPedido = opcao.Rotulo;
        RaisePropertyChanged(nameof(DestinoPedido));
        IrPedidoCommand.RaiseCanExecuteChanged();
    }

    private void DefinirDataPedido(ref DateTime campo, DateTime valor, string nome, bool ate)
    {
        var data = valor.Date;
        if (campo.Date == data)
            return;
        var de = ate ? _pedidoDe : data;
        var fim = ate ? data : _pedidoAte;
        if (fim < de)
        {
            StatusMessage = "A data final não pode ser menor que a inicial.";
            RaisePropertyChanged(nome);
            return;
        }

        campo = data;
        RaisePropertyChanged(nome);
        if (_ajustandoPeriodoPedido)
            return;
        _periodoPedido = RotuloPeriodoPedido(_pedidoDe, _pedidoAte);
        RaisePropertyChanged(nameof(PeriodoPedido));
        _paginaPedido = 0;
        _focoPedidoId = null;
        _indiceGradePedido = -1;
        RaisePropertyChanged(nameof(IndiceGradePedido));
        _ = CarregarPedidosAsync();
    }

    private static string RotuloPeriodoPedido(DateTime de, DateTime ate)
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

    private (DateTime De, DateTime Ate) IntervaloPedido()
        => (_pedidoDe.Date, _pedidoAte.Date);

    private static int HoraPedido(PedidoRemoto pedido) => pedido.CriadoEm.ToLocalTime().Hour;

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

public sealed class LinhaPedidoPreVenda
{
    public LinhaPedidoPreVenda(PedidoRemoto origem, StatusPedido? limiteAlteracao)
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
    public string Ticket => Origem.Ticket ?? "—";
    public string ItensTexto => string.Join(Environment.NewLine, Origem.Itens.Select(item => $"{item.Quantity:0.###} × {item.ProductName}"));
    public string Endereco => string.IsNullOrWhiteSpace(Origem.Endereco) ? "—" : Origem.Endereco!;
    public string Observacao => string.IsNullOrWhiteSpace(Origem.Observacao) ? "—" : Origem.Observacao!;
    public bool EhRecebido => Origem.Status == StatusPedido.Recebido;
    public bool EhPreparo => Origem.Status == StatusPedido.EmPreparo;
    public bool EhPronto => Origem.Status == StatusPedido.Pronto;
    public bool EhCancelado => Origem.Status == StatusPedido.Cancelado;
}

public sealed class PassoPedido
{
    public PassoPedido(string rotulo, string icone, bool cumprido, bool atual, bool ultimo)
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

public sealed class DestinoPedidoOpcao : ObservableObject
{
    private readonly Action<DestinoPedidoOpcao> _aoMarcar;
    private bool _pressionado;

    public DestinoPedidoOpcao(string rotulo, Action<DestinoPedidoOpcao> aoMarcar)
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

public sealed class OpcaoEnderecoPedido
{
    public OpcaoEnderecoPedido(string rotulo, string texto, bool entrega)
    {
        Rotulo = rotulo;
        Texto = texto;
        Entrega = entrega;
    }

    public string Rotulo { get; }
    public string Texto { get; }
    public bool Entrega { get; }
}
