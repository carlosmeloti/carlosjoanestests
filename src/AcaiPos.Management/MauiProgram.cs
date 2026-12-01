using Microsoft.Extensions.Logging;
using AcaiPos.Management.Services;
using AcaiPos.Management.ViewModels;
using AcaiPos.Management.Views;

namespace AcaiPos.Management;

public static class MauiProgram
{
	public static MauiApp CreateMauiApp()
	{
		var builder = MauiApp.CreateBuilder();
		builder
			.UseMauiApp<App>()
			.ConfigureFonts(fonts =>
			{
				fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
				fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
			});

		builder.Services.AddSingleton<SessaoAtual>();
		builder.Services.AddSingleton<ApiGestao>();
		builder.Services.AddSingleton<INavigationService, NavigationService>();
		builder.Services.AddTransient<LoginViewModel>();
		builder.Services.AddTransient<LoginPage>();
		builder.Services.AddTransient<UsuariosViewModel>();
		builder.Services.AddTransient<ClientesViewModel>();
		builder.Services.AddTransient<ProdutosViewModel>();
		builder.Services.AddTransient<CategoriasViewModel>();
		builder.Services.AddTransient<FornecedoresViewModel>();
		builder.Services.AddTransient<FidelidadeViewModel>();
		builder.Services.AddTransient<FiscalViewModel>();
		builder.Services.AddTransient<EtiquetasViewModel>();
		builder.Services.AddTransient<ImpressaoEtiquetaViewModel>();
		builder.Services.AddTransient<NotaFiscalViewModel>();
		AjustarRadiosNoWindows();

#if DEBUG
		builder.Logging.AddDebug();
#endif

		return builder.Build();
	}

	private static void AjustarRadiosNoWindows()
	{
#if WINDOWS
		Microsoft.Maui.Handlers.RadioButtonHandler.Mapper.AppendToMapping("LarguraDoConteudo", (handler, _) =>
		{
			handler.PlatformView.MinWidth = 0;
			handler.PlatformView.MinHeight = 0;
		});
#endif
	}
}
