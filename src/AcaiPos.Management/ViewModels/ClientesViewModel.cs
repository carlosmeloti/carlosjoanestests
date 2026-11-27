using System.Collections.ObjectModel;
using System.Net.Http;
using AcaiPos.Management.Models;
using AcaiPos.Management.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AcaiPos.Management.ViewModels;

public partial class ClientesViewModel : ObservableObject
{
    private readonly ApiGestao _api;
    private readonly SessaoAtual _sessao;
    private readonly INavigationService _navigation;
    private Guid? _editando;
    private int _consulta;

    public ClientesViewModel(ApiGestao api, SessaoAtual sessao, INavigationService navigation)
    {
        _api = api;
        _sessao = sessao;
        _navigation = navigation;
        Grade = new GradeConsulta(ConsultarAsync);
    }

    public GradeConsulta Grade { get; }

    public ObservableCollection<ClienteGestao> Clientes { get; } = [];

    [ObservableProperty]
    private string _termo = string.Empty;

    [ObservableProperty]
    private SearchField _campo = SearchField.Name;

    [ObservableProperty]
    private string _nome = string.Empty;

    [ObservableProperty]
    private string _documento = string.Empty;

    [ObservableProperty]
    private string _telefone = string.Empty;

    [ObservableProperty]
    private string _telefoneSecundario = string.Empty;

    [ObservableProperty]
    private string? _mensagem;

    [ObservableProperty]
    private bool _ocupado;

    public string TituloEditor => _editando is null ? "Novo cliente" : "Editar cliente";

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
    private void Editar(ClienteGestao? cliente)
    {
        if (cliente is null)
            return;

        _editando = cliente.Id;
        Nome = cliente.Nome;
        Documento = cliente.Documento ?? string.Empty;
        Telefone = cliente.Telefone ?? string.Empty;
        TelefoneSecundario = cliente.TelefoneSecundario ?? string.Empty;
        OnPropertyChanged(nameof(TituloEditor));
        Mensagem = null;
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
            await _api.SalvarClienteAsync(_sessao, _editando, new ClienteGestao
            {
                Nome = Nome,
                Documento = Documento,
                Telefone = Telefone,
                TelefoneSecundario = TelefoneSecundario
            });
            Limpar();
            if (Grade.Ativa)
                await PreencherAsync();
            Mensagem = "Cliente salvo.";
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
                Clientes.Clear();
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
        var pagina = await _api.ListarClientesAsync(_sessao, Grade.Pagina, GradeConsulta.Tamanho, Grade.Termo, Grade.Campo);
        Clientes.Clear();
        foreach (var cliente in pagina.Itens)
            Clientes.Add(cliente);
        Grade.Aplicar(pagina.Total, pagina.Pagina);
    }

    private void Limpar()
    {
        _editando = null;
        Nome = string.Empty;
        Documento = string.Empty;
        Telefone = string.Empty;
        TelefoneSecundario = string.Empty;
        OnPropertyChanged(nameof(TituloEditor));
    }

    private static string Falha(Exception ex)
        => ex is HttpRequestException or TaskCanceledException
            ? "Não foi possível falar com a API."
            : ex.Message;
}
