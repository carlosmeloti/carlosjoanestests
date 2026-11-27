using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO.Compression;
using AcaiPos.Contador.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AcaiPos.Contador.ViewModels;

public partial class VendasViewModel : ObservableObject
{
    private static readonly Color Mudo = Color.FromArgb("#9AA7B5");
    private static readonly Color Perigo = Color.FromArgb("#E15B64");
    private static readonly Color Ok = Color.FromArgb("#2F9E7A");

    private readonly AcessoContador _acesso;
    private readonly InscricoesLocais _inscricoes;
    private readonly INavegacao _navegacao;
    private readonly ISalvarArquivo _salvar;
    private List<VendaRemota> _consulta = [];
    private bool _consultou;

    public VendasViewModel(AcessoContador acesso, InscricoesLocais inscricoes, INavegacao navegacao, ISalvarArquivo salvar)
    {
        _acesso = acesso;
        _inscricoes = inscricoes;
        _navegacao = navegacao;
        _salvar = salvar;
        Empresas = inscricoes.Empresas.ToList();
        EmpresaSelecionada = Empresas.FirstOrDefault(item => item.Cnpj == acesso.Empresa?.Cnpj) ?? Empresas.FirstOrDefault();
        Desde = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
        Ate = DateTime.Today;
        Situacao = Situacoes[0];
        AtualizarCartoes();
    }

    public ObservableCollection<VendaRemota> Vendas { get; } = [];

    public IReadOnlyList<string> Situacoes { get; } = ["Todas", "Autorizadas", "Canceladas", "Inutilizadas"];

    [ObservableProperty]
    private List<EmpresaLocal> empresas = [];

    [ObservableProperty]
    private EmpresaLocal? empresaSelecionada;

    [ObservableProperty]
    private DateTime desde;

    [ObservableProperty]
    private DateTime ate;

    [ObservableProperty]
    private string situacao = "Todas";

    [ObservableProperty]
    private VendaRemota? selecionada;

    [ObservableProperty]
    private VendaDetalheRemota? detalhe;

    [ObservableProperty]
    private string mensagem = string.Empty;

    [ObservableProperty]
    private bool ocupado;

    public int QuantidadeAutorizadas { get; private set; }
    public decimal ValorAutorizadas { get; private set; }
    public int QuantidadeCanceladas { get; private set; }
    public decimal ValorCanceladas { get; private set; }
    public int QuantidadeInutilizadas { get; private set; }
    public decimal ValorInutilizadas { get; private set; }
    public int QuantidadeTodas { get; private set; }
    public decimal ValorTodas { get; private set; }

    public string EmpresaAtual => _acesso.Empresa?.Nome ?? "Empresa";

    public bool TemDetalhe => Detalhe is not null;

    public bool TemEvento => Selecionada?.TemEvento == true;

    public Color CorStatus => Cor(Selecionada?.StatusFiscal, Ok);

    partial void OnDetalheChanged(VendaDetalheRemota? value) => OnPropertyChanged(nameof(TemDetalhe));

    partial void OnSituacaoChanged(string value) => AplicarFiltro();

    partial void OnSelecionadaChanged(VendaRemota? value)
    {
        if (value is not null)
            _ = CarregarDetalheAsync(value);
        else
            Detalhe = null;
        OnPropertyChanged(nameof(TemEvento));
        OnPropertyChanged(nameof(CorStatus));
    }

    [RelayCommand]
    private async Task ConsultarAsync()
    {
        if (Ate.Date < Desde.Date)
        {
            Mensagem = "O fim do período fica depois do início.";
            return;
        }

        await ExecutarAsync(async () =>
        {
            _consulta = (await _acesso.VendasAsync(Desde.Date, Ate.Date.AddDays(1))).ToList();
            _consultou = true;
            AplicarFiltro();
        });
    }

    [RelayCommand]
    private async Task TrocarEmpresaAsync()
    {
        if (EmpresaSelecionada is null || EmpresaSelecionada.Cnpj == _acesso.Empresa?.Cnpj)
            return;

        await ExecutarAsync(async () =>
        {
            await _acesso.EntrarAsync(EmpresaSelecionada);
            OnPropertyChanged(nameof(EmpresaAtual));
            _consulta = [];
            _consultou = false;
            Vendas.Clear();
            Detalhe = null;
            AtualizarCartoes();
            Mensagem = $"Aberto em {EmpresaSelecionada.Nome}.";
        });
    }

    [RelayCommand]
    private void Subir() => Mover(-1);

    [RelayCommand]
    private void Descer() => Mover(1);

    public void Mover(int passo)
    {
        if (Vendas.Count == 0)
            return;

        var indice = Selecionada is null ? -1 : Vendas.IndexOf(Selecionada);
        var novo = Math.Clamp(indice + passo, 0, Vendas.Count - 1);
        Selecionada = Vendas[novo];
    }

    [RelayCommand]
    private async Task BaixarXmlAsync()
    {
        if (Selecionada is null)
            return;

        var venda = Selecionada;
        await ExecutarAsync(async () =>
        {
            var xml = await _acesso.XmlAsync(venda.Id, evento: false);
            await _salvar.SalvarAsync(Nome(venda, "xml"), xml);
        });
    }

    [RelayCommand]
    private async Task BaixarEventoAsync()
    {
        if (Selecionada is null || !Selecionada.TemEvento)
            return;

        var venda = Selecionada;
        await ExecutarAsync(async () =>
        {
            var xml = await _acesso.XmlAsync(venda.Id, evento: true);
            await _salvar.SalvarAsync(Nome(venda, "evento.xml"), xml);
        });
    }

    [RelayCommand]
    private async Task BaixarZipAsync()
    {
        if (Ate.Date < Desde.Date)
        {
            Mensagem = "O fim do período fica depois do início.";
            return;
        }

        await ExecutarAsync(async () =>
        {
            var zip = await _acesso.ZipAsync(Desde.Date, Ate.Date.AddDays(1));
            using var leitura = new MemoryStream(zip);
            using var arquivo = new ZipArchive(leitura, ZipArchiveMode.Read);
            if (arquivo.Entries.Count == 0)
            {
                Mensagem = "Nenhuma NFC-e com XML neste período.";
                return;
            }

            await _salvar.SalvarAsync($"nfce-{Desde:yyyyMMdd}-{Ate:yyyyMMdd}.zip", zip);
        });
    }

    [RelayCommand]
    private async Task SalvarPdfAsync()
    {
        if (!TemRelatorio())
            return;

        await ExecutarAsync(async () =>
        {
            var pdf = MontarRelatorio();
            await _salvar.SalvarAsync($"nfce-{Desde:yyyyMMdd}-{Ate:yyyyMMdd}.pdf", pdf);
        });
    }

    [RelayCommand]
    private async Task ImprimirAsync()
    {
        if (!TemRelatorio())
            return;

        await ExecutarAsync(async () =>
        {
            var caminho = Path.Combine(Path.GetTempPath(), $"nfce-{Guid.NewGuid():N}.pdf");
            await File.WriteAllBytesAsync(caminho, MontarRelatorio());
            try
            {
                Process.Start(new ProcessStartInfo(caminho) { UseShellExecute = true, Verb = "print" });
                Mensagem = "Relatório enviado para a impressora, em A4.";
            }
            catch (Exception)
            {
                Process.Start(new ProcessStartInfo(caminho) { UseShellExecute = true });
                Mensagem = "Abri o PDF para impressão em A4.";
            }
        });
    }

    [RelayCommand]
    private void Voltar() => _navegacao.IrParaInicio();

    private bool TemRelatorio()
    {
        if (Vendas.Count > 0)
            return true;

        Mensagem = "Nenhuma NFC-e para o relatório.";
        return false;
    }

    private byte[] MontarRelatorio()
    {
        var empresa = EmpresaSelecionada ?? _acesso.Empresa;
        return RelatorioNfce.Gerar(empresa?.Nome ?? "Empresa", empresa?.Cnpj ?? string.Empty, Desde.Date, Ate.Date, Situacao, Vendas.ToList());
    }

    private void AplicarFiltro()
    {
        var origem = Filtradas();
        Vendas.Clear();
        foreach (var venda in origem)
            Vendas.Add(venda);
        Selecionada = Vendas.FirstOrDefault();
        AtualizarCartoes(origem);
        if (_consultou)
            Mensagem = Vendas.Count == 0 ? "Nenhuma NFC-e no período." : $"{Vendas.Count} NFC-e.";
    }

    private List<VendaRemota> Filtradas() => Situacao switch
    {
        "Autorizadas" => _consulta.Where(item => item.StatusFiscal == "Autorizada").ToList(),
        "Canceladas" => _consulta.Where(item => item.StatusFiscal == "Cancelada").ToList(),
        "Inutilizadas" => _consulta.Where(item => item.StatusFiscal == "Inutilizada").ToList(),
        _ => _consulta.ToList()
    };

    private void AtualizarCartoes() => AtualizarCartoes(Filtradas());

    private void AtualizarCartoes(IReadOnlyList<VendaRemota> origem)
    {
        (QuantidadeAutorizadas, ValorAutorizadas) = Somar(origem, "Autorizada");
        (QuantidadeCanceladas, ValorCanceladas) = Somar(origem, "Cancelada");
        (QuantidadeInutilizadas, ValorInutilizadas) = Somar(origem, "Inutilizada");
        QuantidadeTodas = origem.Count;
        ValorTodas = origem.Sum(item => item.Total);
        OnPropertyChanged(nameof(QuantidadeAutorizadas));
        OnPropertyChanged(nameof(ValorAutorizadas));
        OnPropertyChanged(nameof(QuantidadeCanceladas));
        OnPropertyChanged(nameof(ValorCanceladas));
        OnPropertyChanged(nameof(QuantidadeInutilizadas));
        OnPropertyChanged(nameof(ValorInutilizadas));
        OnPropertyChanged(nameof(QuantidadeTodas));
        OnPropertyChanged(nameof(ValorTodas));
    }

    private static (int Quantidade, decimal Valor) Somar(IReadOnlyList<VendaRemota> origem, string status)
    {
        var itens = origem.Where(item => item.StatusFiscal == status).ToList();
        return (itens.Count, itens.Sum(item => item.Total));
    }

    private async Task CarregarDetalheAsync(VendaRemota venda)
    {
        try
        {
            var detalhe = await _acesso.DetalheAsync(venda.Id);
            if (Selecionada?.Id == venda.Id)
                Detalhe = detalhe;
        }
        catch (Exception ex)
        {
            if (Selecionada?.Id == venda.Id)
                Mensagem = ex.Message;
        }
    }

    private async Task ExecutarAsync(Func<Task> acao)
    {
        if (Ocupado)
            return;

        Ocupado = true;
        try
        {
            await acao();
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

    private static Color Cor(string? status, Color padrao) => status switch
    {
        "Cancelada" => Perigo,
        "Inutilizada" => Mudo,
        _ => padrao
    };

    private static string Nome(VendaRemota venda, string extensao)
    {
        var baseNome = string.IsNullOrWhiteSpace(venda.Chave) ? venda.Ticket : venda.Chave;
        foreach (var invalido in Path.GetInvalidFileNameChars())
            baseNome = baseNome.Replace(invalido, '-');
        return extensao == "evento.xml" ? baseNome + "-evento.xml" : baseNome + ".xml";
    }
}
