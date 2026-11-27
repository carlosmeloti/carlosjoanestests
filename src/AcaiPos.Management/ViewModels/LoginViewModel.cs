using System.Net.Http;
using AcaiPos.Management.Services;
using Microsoft.Maui.Storage;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AcaiPos.Management.ViewModels;

public partial class LoginViewModel : ObservableObject
{
    public const string ChaveEndereco = "acaipos.management.api";

    private readonly INavigationService _navigation;
    private readonly ApiGestao _api;
    private readonly SessaoAtual _sessao;

    public LoginViewModel(INavigationService navigation, ApiGestao api, SessaoAtual sessao)
    {
        _navigation = navigation;
        _api = api;
        _sessao = sessao;
        EnderecoApi = Preferences.Default.Get(ChaveEndereco, string.Empty);
    }

    [ObservableProperty]
    private string _enderecoApi = string.Empty;

    [ObservableProperty]
    private string _userName = string.Empty;

    [ObservableProperty]
    private string _password = string.Empty;

    [ObservableProperty]
    private string? _errorMessage;

    [ObservableProperty]
    private bool _entrando;

    public bool HasError => !string.IsNullOrWhiteSpace(ErrorMessage);

    public bool PodeEditar => !Entrando;

    partial void OnErrorMessageChanged(string? value) => OnPropertyChanged(nameof(HasError));

    partial void OnEntrandoChanged(bool value)
    {
        OnPropertyChanged(nameof(PodeEditar));
        EnterCommand.NotifyCanExecuteChanged();
    }

    private bool CanEnter() => !Entrando;

    [RelayCommand(CanExecute = nameof(CanEnter))]
    private async Task EnterAsync()
    {
        if (Entrando)
            return;

        if (string.IsNullOrWhiteSpace(EnderecoApi) || string.IsNullOrWhiteSpace(UserName) || string.IsNullOrWhiteSpace(Password))
        {
            ErrorMessage = "Informe o endereço da API, o usuário e a senha.";
            return;
        }

        Entrando = true;
        ErrorMessage = null;
        var endereco = EnderecoApi.Trim().TrimEnd('/');
        Preferences.Default.Set(ChaveEndereco, endereco);
        try
        {
            var sessao = await _api.EntrarAsync(endereco, UserName.Trim(), Password);
            _sessao.Aplicar(endereco, sessao);
            _navigation.ShowMain();
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or InvalidOperationException)
        {
            ErrorMessage = ex is HttpRequestException or TaskCanceledException
                ? "Não foi possível falar com a API."
                : ex.Message;
        }
        finally
        {
            Entrando = false;
        }
    }
}
