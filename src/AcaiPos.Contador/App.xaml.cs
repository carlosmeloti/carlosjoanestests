using AcaiPos.Contador.Views;
using AcaiPos.Contador.WinUI;
using Microsoft.Extensions.DependencyInjection;

namespace AcaiPos.Contador;

public partial class App : Application
{
    public App()
    {
        InitializeComponent();
        UserAppTheme = AppTheme.Dark;
    }

    protected override Window CreateWindow(IActivationState? activationState)
    {
        var inicio = IPlatformApplication.Current?.Services.GetRequiredService<InicioPage>()
            ?? throw new InvalidOperationException("Não foi possível abrir o Contador.");

        var janela = new Window(inicio)
        {
            Title = "AcaiPos Contador",
            Width = 1280,
            Height = 800,
            MinimumWidth = 1100,
            MinimumHeight = 700
        };
        janela.Created += (_, _) => BarraJanela.Aplicar(janela);
        return janela;
    }
}
