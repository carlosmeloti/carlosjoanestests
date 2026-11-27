using AcaiPos.Contador.Views;
using AcaiPos.Contador.WinUI;
using Microsoft.Extensions.DependencyInjection;

namespace AcaiPos.Contador.Services;

public sealed class Navegacao : INavegacao
{
    public void IrParaInicio() => Abrir<InicioPage>();

    public void IrParaVendas() => Abrir<VendasPage>();

    private static void Abrir<TPage>() where TPage : Page
    {
        var pagina = IPlatformApplication.Current?.Services.GetRequiredService<TPage>()
            ?? throw new InvalidOperationException("Não foi possível abrir a tela.");
        var janela = Application.Current?.Windows.FirstOrDefault()
            ?? throw new InvalidOperationException("Não foi possível abrir a tela.");
        janela.Page = pagina;
        BarraJanela.Aplicar(janela);
    }
}
