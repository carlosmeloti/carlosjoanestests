using System.Collections.ObjectModel;
using System.Net.Http;
using AcaiPos.Management.Models;
using AcaiPos.Management.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AcaiPos.Management.ViewModels;

public partial class UsuariosViewModel : ObservableObject
{
    private readonly ApiGestao _api;
    private readonly SessaoAtual _sessao;
    private readonly INavigationService _navigation;
    private Guid? _editando;
    private int _consulta;

    public UsuariosViewModel(ApiGestao api, SessaoAtual sessao, INavigationService navigation)
    {
        _api = api;
        _sessao = sessao;
        _navigation = navigation;
        Grade = new GradeConsulta(ConsultarAsync);
        Papeis = ["Operador", "Operador avançado", "Gerente", "Administrador"];
        Papel = Papeis[0];
    }

    public GradeConsulta Grade { get; }

    public ObservableCollection<UsuarioGestaoItem> Usuarios { get; } = [];

    [ObservableProperty]
    private string _termo = string.Empty;

    [ObservableProperty]
    private SearchField _campo = SearchField.Name;

    public IReadOnlyList<string> Papeis { get; }

    [ObservableProperty]
    private string _nome = string.Empty;

    [ObservableProperty]
    private string _username = string.Empty;

    [ObservableProperty]
    private string _papel = "Operador";

    [ObservableProperty]
    private string _pin = string.Empty;

    [ObservableProperty]
    private string _senha = string.Empty;

    [ObservableProperty]
    private bool _ativo = true;

    [ObservableProperty]
    private string? _mensagem;

    [ObservableProperty]
    private bool _ocupado;

    public string TituloEditor => _editando is null ? "Novo usuário" : "Editar usuário";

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
    private void Editar(UsuarioGestaoItem? usuario)
    {
        if (usuario is null)
            return;

        _editando = usuario.Id;
        Nome = usuario.Nome;
        Username = usuario.Username;
        Papel = Rotulo(usuario.Papel);
        Pin = string.Empty;
        Senha = string.Empty;
        Ativo = usuario.IsActive;
        OnPropertyChanged(nameof(TituloEditor));
        Mensagem = "Deixe o PIN e a senha em branco para manter.";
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
            await _api.SalvarAsync(
                _sessao,
                _editando,
                Nome,
                Username,
                Codigo(Papel),
                Pin,
                Senha,
                Ativo);
            Limpar();
            if (Grade.Ativa)
                await PreencherAsync();
            Mensagem = "Usuário salvo.";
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
                Usuarios.Clear();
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
        var pagina = await _api.ListarUsuariosAsync(_sessao, Grade.Pagina, GradeConsulta.Tamanho, Grade.Termo, Grade.Campo);
        Usuarios.Clear();
        foreach (var usuario in pagina.Itens)
            Usuarios.Add(usuario);
        Grade.Aplicar(pagina.Total, pagina.Pagina);
    }

    private static string Falha(Exception ex)
        => ex is HttpRequestException or TaskCanceledException
            ? "Não foi possível falar com a API."
            : ex.Message;

    private void Limpar()
    {
        _editando = null;
        Nome = string.Empty;
        Username = string.Empty;
        Papel = Papeis[0];
        Pin = string.Empty;
        Senha = string.Empty;
        Ativo = true;
        OnPropertyChanged(nameof(TituloEditor));
    }

    private static string Rotulo(string papel) => papel switch
    {
        "AdvancedOperator" => "Operador avançado",
        "Manager" => "Gerente",
        "Administrator" => "Administrador",
        _ => "Operador"
    };

    private static string Codigo(string papel) => papel switch
    {
        "Operador avançado" => "AdvancedOperator",
        "Gerente" => "Manager",
        "Administrador" => "Administrator",
        _ => "Operator"
    };
}
