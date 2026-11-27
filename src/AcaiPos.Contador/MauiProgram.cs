using System.Globalization;
using AcaiPos.Contador.Services;
using AcaiPos.Contador.ViewModels;
using AcaiPos.Contador.Views;
using Microsoft.Extensions.Logging;

namespace AcaiPos.Contador;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var cultura = new CultureInfo("pt-BR");
        CultureInfo.DefaultThreadCurrentCulture = cultura;
        CultureInfo.DefaultThreadCurrentUICulture = cultura;

        var builder = MauiApp.CreateBuilder();
        builder
            .UseMauiApp<App>();

        var pasta = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AcaiPos", "Contador");
        builder.Services.AddSingleton(new InscricoesLocais(pasta));
        builder.Services.AddSingleton<AcessoContador>();
        builder.Services.AddSingleton<INavegacao, Navegacao>();
        builder.Services.AddSingleton<ISalvarArquivo, SalvarArquivo>();
        builder.Services.AddTransient<InicioViewModel>();
        builder.Services.AddTransient<VendasViewModel>();
        builder.Services.AddTransient<InicioPage>();
        builder.Services.AddTransient<VendasPage>();

#if DEBUG
        builder.Logging.AddDebug();
#endif

        return builder.Build();
    }
}
