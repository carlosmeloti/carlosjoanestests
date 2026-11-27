using System.Collections.ObjectModel;
using System.Net.Http;
using AcaiPos.Management.Models;
using AcaiPos.Management.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AcaiPos.Management.ViewModels;

public partial class FornecedoresViewModel : ObservableObject
{
    private readonly ApiGestao _api;
    private readonly SessaoAtual _sessao;
    private readonly INavigationService _navigation;
    private Guid? _editando;
    private int _consulta;

    public FornecedoresViewModel(ApiGestao api, SessaoAtual sessao, INavigationService navigation)
    {
        _api = api;
        _sessao = sessao;
        _navigation = navigation;
        Grade = new GradeConsulta(ConsultarAsync);
    }

    public GradeConsulta Grade { get; }

    public ObservableCollection<FornecedorGestao> Fornecedores { get; } = [];

    [ObservableProperty]
    private string _termo = string.Empty;

    [ObservableProperty]
    private SearchField _campo = SearchField.Name;

    [ObservableProperty]
    private string _cnpj = string.Empty;

    [ObservableProperty]
    private string _nome = string.Empty;

    [ObservableProperty]
    private string _fantasia = string.Empty;

    [ObservableProperty]
    private string _inscricaoEstadual = string.Empty;

    [ObservableProperty]
    private string _endereco = string.Empty;

    [ObservableProperty]
    private string _bairro = string.Empty;

    [ObservableProperty]
    private string _municipio = string.Empty;

    [ObservableProperty]
    private string _uf = string.Empty;

    [ObservableProperty]
    private string _cep = string.Empty;

    [ObservableProperty]
    private string _telefone = string.Empty;

    [ObservableProperty]
    private string? _mensagem;

    [ObservableProperty]
    private bool _ocupado;

    public string TituloEditor => _editando is null ? "Novo fornecedor" : "Editar fornecedor";

    public bool CnpjEditavel => _editando is null;

    [RelayCommand]
    private Task Pesquisar()
    {
        if (string.IsNullOrWhiteSpace(Termo))
        {
            Mensagem = "Informe o termo da pesquisa.";
            return Task.CompletedTask;
        }

        Grade.Iniciar(Termo, CampoConsulta.ParaApi(Campo));
        return ConsultarAsync();
    }

    [RelayCommand]
    private Task ListarTodos()
    {
        Grade.Iniciar(null, null);
        return ConsultarAsync();
    }

    [RelayCommand]
    private void Voltar() => _navigation.ShowMain();

    [RelayCommand]
    private void Novo() => Limpar();

    [RelayCommand]
    private void Editar(FornecedorGestao? fornecedor)
    {
        if (fornecedor is null)
            return;

        _editando = fornecedor.Id;
        Cnpj = fornecedor.Cnpj;
        Nome = fornecedor.Nome;
        Fantasia = fornecedor.Fantasia ?? string.Empty;
        InscricaoEstadual = fornecedor.InscricaoEstadual ?? string.Empty;
        Endereco = fornecedor.Endereco ?? string.Empty;
        Bairro = fornecedor.Bairro ?? string.Empty;
        Municipio = fornecedor.Municipio ?? string.Empty;
        Uf = fornecedor.Uf ?? string.Empty;
        Cep = fornecedor.Cep ?? string.Empty;
        Telefone = fornecedor.Telefone ?? string.Empty;
        OnPropertyChanged(nameof(TituloEditor));
        OnPropertyChanged(nameof(CnpjEditavel));
        Mensagem = "O CNPJ não muda.";
    }

    [RelayCommand]
    private async Task SalvarAsync()
    {
        if (Ocupado)
            return;

        var consulta = ++_consulta;
        Ocupado = true;
        Mensagem = null;
        try
        {
            await _api.SalvarFornecedorAsync(_sessao, _editando, new FornecedorGestao
            {
                Cnpj = Cnpj,
                Nome = Nome,
                Fantasia = Fantasia,
                InscricaoEstadual = InscricaoEstadual,
                Endereco = Endereco,
                Bairro = Bairro,
                Municipio = Municipio,
                Uf = Uf,
                Cep = Cep,
                Telefone = Telefone
            });
            Limpar();
            if (Grade.Ativa)
                await PreencherAsync();
            Mensagem = "Fornecedor salvo.";
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or InvalidOperationException)
        {
            Mensagem = Falha(ex);
        }
        finally
        {
            if (consulta == _consulta)
                Ocupado = false;
        }
    }

    private async Task ConsultarAsync()
    {
        if (!Grade.Ativa)
            return;

        var consulta = ++_consulta;
        Ocupado = true;
        Mensagem = null;
        try
        {
            await PreencherAsync();
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or InvalidOperationException)
        {
            if (consulta == _consulta)
            {
                Fornecedores.Clear();
                Mensagem = Falha(ex);
            }
        }
        finally
        {
            if (consulta == _consulta)
                Ocupado = false;
        }
    }

    private async Task PreencherAsync()
    {
        var pagina = await _api.ListarFornecedoresAsync(_sessao, Grade.Pagina, GradeConsulta.Tamanho, Grade.Termo, Grade.Campo);
        Fornecedores.Clear();
        foreach (var fornecedor in pagina.Itens)
            Fornecedores.Add(fornecedor);
        Grade.Aplicar(pagina.Total, pagina.Pagina);
    }

    private static string Falha(Exception ex)
        => ex is HttpRequestException or TaskCanceledException
            ? "Não foi possível falar com a API."
            : ex.Message;

    private void Limpar()
    {
        _editando = null;
        Cnpj = string.Empty;
        Nome = string.Empty;
        Fantasia = string.Empty;
        InscricaoEstadual = string.Empty;
        Endereco = string.Empty;
        Bairro = string.Empty;
        Municipio = string.Empty;
        Uf = string.Empty;
        Cep = string.Empty;
        Telefone = string.Empty;
        OnPropertyChanged(nameof(TituloEditor));
        OnPropertyChanged(nameof(CnpjEditavel));
    }
}
