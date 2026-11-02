using AcaiPos.Management.ViewModels;
using AcaiPos.Management.Views;
using Microsoft.Extensions.DependencyInjection;

namespace AcaiPos.Management.Services;

public sealed class NavigationService : INavigationService
{
    private readonly IServiceProvider _services;

    public NavigationService(IServiceProvider services) => _services = services;

    public void ShowMain()
    {
        var sessao = _services.GetRequiredService<SessaoAtual>();
        Janela().Page = new MainPage(new MainViewModel(sessao));
    }

    public void ShowUsuarios()
    {
        var usuarios = _services.GetRequiredService<UsuariosViewModel>();
        Janela().Page = new UsuariosPage(usuarios);
    }

    private static Window Janela()
        => Application.Current?.Windows.FirstOrDefault()
            ?? throw new InvalidOperationException("A janela principal ainda não está disponível.");
}
