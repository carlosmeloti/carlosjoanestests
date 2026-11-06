using System.Collections.ObjectModel;
using System.Net.Http;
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

    public UsuariosViewModel(ApiGestao api, SessaoAtual sessao, INavigationService navigation)
    {
        _api = api;
        _sessao = sessao;
        _navigation = navigation;
        Papeis = ["Operador", "Operador avançado", "Gerente", "Administrador"];
        Papel = Papeis[0];
    }

    public ObservableCollection<UsuarioGestaoItem> Usuarios { get; } = [];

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

    public async Task CarregarAsync()
    {
        Ocupado = true;
        Mensagem = null;
        try
        {
            Usuarios.Clear();
            foreach (var usuario in await _api.ListarAsync(_sessao))
                Usuarios.Add(usuario);
            Limpar();
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or InvalidOperationException)
        {
            Mensagem = ex is HttpRequestException or TaskCanceledException
                ? "Não foi possível falar com a API."
                : ex.Message;
        }
        finally
        {
            Ocupado = false;
        }
    }

    [RelayCommand]
    private Task Carregar() => CarregarAsync();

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
            await CarregarAsync();
            Mensagem = "Usuário salvo.";
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or InvalidOperationException)
        {
            Mensagem = ex is HttpRequestException or TaskCanceledException
                ? "Não foi possível falar com a API."
                : ex.Message;
        }
        finally
        {
            Ocupado = false;
        }
    }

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
