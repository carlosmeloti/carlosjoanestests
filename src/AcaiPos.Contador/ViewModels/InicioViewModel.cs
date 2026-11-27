using AcaiPos.Contador.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AcaiPos.Contador.ViewModels;

public partial class InicioViewModel : ObservableObject
{
    private readonly AcessoContador _acesso;
    private readonly InscricoesLocais _inscricoes;
    private readonly INavegacao _navegacao;

    public InicioViewModel(AcessoContador acesso, InscricoesLocais inscricoes, INavegacao navegacao)
    {
        _acesso = acesso;
        _inscricoes = inscricoes;
        _navegacao = navegacao;
        EnderecoSoftaway = inscricoes.EnderecoSoftaway;
        Empresas = inscricoes.Empresas.ToList();
        EmpresaSelecionada = Empresas.FirstOrDefault(item => item.Cnpj == acesso.Empresa?.Cnpj) ?? Empresas.FirstOrDefault();
        NovaEmpresaAberta = Empresas.Count == 0;
    }

    [ObservableProperty]
    private string enderecoSoftaway = string.Empty;

    [ObservableProperty]
    private string senha = string.Empty;

    [ObservableProperty]
    private string arquivo = string.Empty;

    [ObservableProperty]
    private string mensagem = string.Empty;

    [ObservableProperty]
    private bool ocupado;

    [ObservableProperty]
    private List<EmpresaLocal> empresas = [];

    [ObservableProperty]
    private EmpresaLocal? empresaSelecionada;

    [ObservableProperty]
    private bool novaEmpresaAberta;

    public string NomeArquivo => string.IsNullOrWhiteSpace(Arquivo) ? "Solte o A1 aqui ou escolha o arquivo .pfx" : Path.GetFileName(Arquivo);

    partial void OnArquivoChanged(string value) => OnPropertyChanged(nameof(NomeArquivo));

    public void DefinirArquivo(string caminho) => Arquivo = caminho;

    [RelayCommand]
    private async Task EscolherArquivoAsync()
    {
        var escolha = await FilePicker.Default.PickAsync(new PickOptions
        {
            PickerTitle = "Certificado A1",
            FileTypes = new FilePickerFileType(new Dictionary<DevicePlatform, IEnumerable<string>>
            {
                { DevicePlatform.WinUI, [".pfx", ".p12"] }
            })
        });
        if (escolha is not null)
            Arquivo = escolha.FullPath;
    }

    [RelayCommand]
    private void AlternarNovaEmpresa() => NovaEmpresaAberta = !NovaEmpresaAberta;

    [RelayCommand]
    private async Task EntrarAsync()
    {
        if (EmpresaSelecionada is null)
        {
            Mensagem = "Escolha uma empresa já inscrita, ou solte o certificado.";
            return;
        }

        await ExecutarAsync(async () =>
        {
            await _acesso.EntrarAsync(EmpresaSelecionada);
            _navegacao.IrParaVendas();
        });
    }

    [RelayCommand]
    private async Task InscreverAsync()
    {
        if (string.IsNullOrWhiteSpace(Arquivo))
        {
            Mensagem = "Solte o certificado A1.";
            return;
        }

        await ExecutarAsync(async () =>
        {
            await _acesso.InscreverAsync(EnderecoSoftaway, Arquivo, Senha);
            _navegacao.IrParaVendas();
        });
    }

    private async Task ExecutarAsync(Func<Task> acao)
    {
        if (Ocupado)
            return;

        Ocupado = true;
        Mensagem = string.Empty;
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
}
