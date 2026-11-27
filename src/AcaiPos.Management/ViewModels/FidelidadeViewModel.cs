using System.Collections.ObjectModel;
using System.Globalization;
using AcaiPos.Management.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AcaiPos.Management.ViewModels;

public partial class FidelidadeViewModel : ObservableObject
{
    private readonly SessaoAtual _sessao;
    private readonly ApiGestao _api;
    private readonly INavigationService _navegacao;
    private Guid? _clienteId;
    private bool _programaCarregado;
    private int _consulta;

    public FidelidadeViewModel(SessaoAtual sessao, ApiGestao api, INavigationService navegacao)
    {
        _sessao = sessao;
        _api = api;
        _navegacao = navegacao;
        PodeGerir = sessao.PodeGerirFidelidade;
        GradeClientes = new GradeConsulta(ConsultarClientesAsync);
        GradeExtrato = new GradeConsulta(ConsultarExtratoAsync);
    }

    public GradeConsulta GradeClientes { get; }

    public GradeConsulta GradeExtrato { get; }

    public bool PodeGerir { get; }
    public ObservableCollection<ClienteFidelidade> Clientes { get; } = [];
    public ObservableCollection<LancamentoFidelidade> Lancamentos { get; } = [];

    [ObservableProperty] private string _nome = "Cashback";
    [ObservableProperty] private string? _descricao;
    [ObservableProperty] private bool _ativo;
    [ObservableProperty] private bool _bloquearResgate;
    [ObservableProperty] private string _tratamento = "Compõe o total da nota";
    [ObservableProperty] private string _percentual = "5";
    [ObservableProperty] private string _minimoCompra = "0";
    [ObservableProperty] private string _teto = string.Empty;
    [ObservableProperty] private string _diasLiberacao = "0";
    [ObservableProperty] private string _diasValidade = "90";
    [ObservableProperty] private string _percentualResgate = "100";
    [ObservableProperty] private string _minimoResgate = "0";
    [ObservableProperty] private string _termo = string.Empty;
    [ObservableProperty] private string _carteira = string.Empty;
    [ObservableProperty] private string _ajusteValor = string.Empty;
    [ObservableProperty] private string _ajusteMotivo = string.Empty;
    [ObservableProperty] private string _relatorio = string.Empty;
    [ObservableProperty] private string _mensagem = string.Empty;
    [ObservableProperty] private bool _ocupado;

    public string[] Tratamentos { get; } = ["Compõe o total da nota", "Abate como desconto"];

    [RelayCommand]
    private async Task CarregarAsync()
    {
        Ocupado = true;
        try
        {
            var programa = await _api.ObterProgramaAsync(_sessao);
            Nome = string.IsNullOrWhiteSpace(programa.Nome) ? "Cashback" : programa.Nome;
            Descricao = programa.Descricao;
            Ativo = programa.Ativo;
            BloquearResgate = programa.BloquearResgate;
            Tratamento = programa.TratamentoFiscal == "Desconto" ? "Abate como desconto" : "Compõe o total da nota";
            Percentual = programa.Percentual.ToString(CultureInfo.CurrentCulture);
            MinimoCompra = programa.ValorMinimoCompra.ToString(CultureInfo.CurrentCulture);
            Teto = programa.TetoPorVenda?.ToString(CultureInfo.CurrentCulture) ?? string.Empty;
            DiasLiberacao = programa.DiasLiberacao.ToString(CultureInfo.CurrentCulture);
            DiasValidade = programa.DiasValidade.ToString(CultureInfo.CurrentCulture);
            PercentualResgate = programa.PercentualMaximoResgate.ToString(CultureInfo.CurrentCulture);
            MinimoResgate = programa.ValorMinimoResgate.ToString(CultureInfo.CurrentCulture);
            var hoje = DateTime.Today;
            var relatorio = await _api.RelatorioAsync(_sessao, hoje.AddDays(-30), hoje.AddDays(1));
            Relatorio =
                $"Concedido {relatorio.Concedido:C} · resgatado {relatorio.Resgatado:C} · expirado {relatorio.Expirado:C}\n" +
                $"Aberto {relatorio.Aberto:C} · carteiras {relatorio.ClientesComCarteira} · clientes que resgataram {relatorio.ClientesQueResgataram}\n" +
                $"Vendas que geraram {relatorio.VendasQueGeraram} · vendas que usaram {relatorio.VendasQueUsaram} · resgate sobre concedido {relatorio.PercentualResgateSobreConcedido:0.##}%";
            _programaCarregado = true;
            Mensagem = string.Empty;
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
    private async Task SalvarAsync()
    {
        if (!_programaCarregado)
        {
            Mensagem = "Atualize o programa antes de gravar.";
            return;
        }

        if (!PodeGerir)
        {
            Mensagem = "Sem permissão para alterar o programa.";
            return;
        }

        Ocupado = true;
        try
        {
            var programa = new ProgramaFidelidade
            {
                Nome = Nome,
                Descricao = Descricao,
                Ativo = Ativo,
                BloquearResgate = BloquearResgate,
                TratamentoFiscal = Tratamento.Contains("desconto", StringComparison.OrdinalIgnoreCase) ? "Desconto" : "Pagamento",
                Percentual = Parse(Percentual),
                ValorMinimoCompra = Parse(MinimoCompra),
                TetoPorVenda = string.IsNullOrWhiteSpace(Teto) ? null : Parse(Teto),
                DiasLiberacao = int.Parse(DiasLiberacao, CultureInfo.CurrentCulture),
                DiasValidade = int.Parse(DiasValidade, CultureInfo.CurrentCulture),
                PercentualMaximoResgate = Parse(PercentualResgate),
                ValorMinimoResgate = Parse(MinimoResgate),
                NomeRegra = "Padrão"
            };
            await _api.SalvarProgramaAsync(_sessao, programa);
            Mensagem = "Programa gravado.";
            await CarregarAsync();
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
    private Task Pesquisar()
    {
        if (string.IsNullOrWhiteSpace(Termo))
        {
            Mensagem = "Informe o termo da pesquisa.";
            return Task.CompletedTask;
        }

        GradeClientes.Iniciar(Termo, null);
        return ConsultarClientesAsync();
    }

    [RelayCommand]
    private Task ListarTodos()
    {
        GradeClientes.Iniciar(null, null);
        return ConsultarClientesAsync();
    }

    private async Task ConsultarClientesAsync()
    {
        if (!GradeClientes.Ativa)
            return;

        var consulta = ++_consulta;
        Ocupado = true;
        try
        {
            var pagina = await _api.BuscarClientesAsync(_sessao, GradeClientes.Pagina, GradeConsulta.Tamanho, GradeClientes.Termo);
            if (consulta != _consulta)
                return;

            Clientes.Clear();
            foreach (var cliente in pagina.Itens)
                Clientes.Add(cliente);
            GradeClientes.Aplicar(pagina.Total, pagina.Pagina);
            Mensagem = pagina.Total == 0 ? "Nenhum cliente encontrado." : string.Empty;
        }
        catch (Exception ex)
        {
            if (consulta == _consulta)
                Mensagem = ex.Message;
        }
        finally
        {
            if (consulta == _consulta)
                Ocupado = false;
        }
    }

    [RelayCommand]
    private async Task AbrirCarteiraAsync(ClienteFidelidade? cliente)
    {
        if (cliente is null)
            return;
        _clienteId = cliente.Id;
        GradeExtrato.Iniciar(null, null);
        var consulta = ++_consulta;
        Ocupado = true;
        try
        {
            var carteira = await _api.ConsultarCarteiraAsync(_sessao, cliente.Id);
            Carteira = $"{carteira.ClienteNome} · disponível {carteira.Disponivel:C} · pendente {carteira.Pendente:C} · reservado {carteira.Reservado:C} · devedor {carteira.Devedor:C}";
            await PreencherExtratoAsync();
        }
        catch (Exception ex)
        {
            Mensagem = ex.Message;
        }
        finally
        {
            if (consulta == _consulta)
                Ocupado = false;
        }
    }

    private async Task ConsultarExtratoAsync()
    {
        if (!GradeExtrato.Ativa || _clienteId is null)
            return;

        var consulta = ++_consulta;
        Ocupado = true;
        try
        {
            await PreencherExtratoAsync();
        }
        catch (Exception ex)
        {
            if (consulta == _consulta)
                Mensagem = ex.Message;
        }
        finally
        {
            if (consulta == _consulta)
                Ocupado = false;
        }
    }

    private async Task PreencherExtratoAsync()
    {
        if (_clienteId is not Guid cliente)
            return;

        var extrato = await _api.ExtratoAsync(_sessao, cliente, GradeExtrato.Pagina, GradeConsulta.Tamanho);
        Lancamentos.Clear();
        foreach (var lancamento in extrato.Lancamentos)
            Lancamentos.Add(lancamento);
        GradeExtrato.Aplicar(extrato.Total, extrato.Pagina);
    }

    [RelayCommand]
    private async Task AjustarAsync()
    {
        if (!PodeGerir || _clienteId is not Guid cliente)
        {
            Mensagem = "Escolha um cliente e use um perfil autorizado.";
            return;
        }

        Ocupado = true;
        try
        {
            await _api.AjustarAsync(_sessao, cliente, Parse(AjusteValor), AjusteMotivo);
            Mensagem = "Ajuste lançado.";
            var atual = Clientes.FirstOrDefault(item => item.Id == cliente);
            await AbrirCarteiraAsync(atual ?? new ClienteFidelidade { Id = cliente });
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
    private void Voltar() => _navegacao.ShowMain();

    private static decimal Parse(string texto)
        => decimal.Parse(texto.Trim(), CultureInfo.CurrentCulture);
}
