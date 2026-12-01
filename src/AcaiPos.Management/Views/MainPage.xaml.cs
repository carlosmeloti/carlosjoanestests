using AcaiPos.Management.Models;
using AcaiPos.Management.Services;
using AcaiPos.Management.ViewModels;
using Microsoft.Extensions.DependencyInjection;

namespace AcaiPos.Management.Views;

public partial class MainPage : ContentPage
{
	private static readonly Color MenuBar = Color.FromArgb("#182028");
	private static readonly Color MenuHover = Color.FromArgb("#2A3642");
	private static readonly Color MenuText = Color.FromArgb("#F4F1EC");
	private static readonly Color MenuOpen = Color.FromArgb("#222C36");

	private VisualElement? _openCaption;
	private TopMenu? _openMenu;
	private bool _abertoNesteEnter;
	private long _ultimoClique;
	private CancellationTokenSource? _fecharMenu;
	private double _lastWidth;
	private double _lastHeight;
	private bool _teclasTermo;
	private bool _teclasPagina;

	public MainPage(MainViewModel viewModel)
	{
		InitializeComponent();
		BindingContext = viewModel;
		SizeChanged += OnPageSizeChanged;
		viewModel.PropertyChanged += (_, args) =>
		{
			if (args.PropertyName == nameof(MainViewModel.LinhaAtual) && viewModel.LinhaAtual is not null)
				RolarAte(viewModel.LinhaAtual);
		};
		PrepararHover(PesquisarBotao, "Accent", "AccentHover");
		PrepararHover(ListarBotao, "BgTile", "BgTileHover");
		MontarMenus(viewModel);
		LigarClique(MenuDismiss, HideMenu);
		TermoBusca.HandlerChanged += (_, _) => LigarTeclasTermo();
		LigarTeclasTermo();
	}

	protected override void OnHandlerChanged()
	{
		base.OnHandlerChanged();
#if WINDOWS
		if (_teclasPagina || Handler?.PlatformView is not Microsoft.UI.Xaml.UIElement pagina)
			return;

		_teclasPagina = true;
		pagina.PreviewKeyDown += (_, args) =>
		{
			if (BindingContext is not MainViewModel viewModel || SubmenuPanel.IsVisible)
				return;
			if (args.OriginalSource is Microsoft.UI.Xaml.Controls.TextBox
				or Microsoft.UI.Xaml.Controls.ComboBox
				or Microsoft.UI.Xaml.Controls.RadioButton)
				return;

			var passo = args.Key switch
			{
				Windows.System.VirtualKey.Down => 1,
				Windows.System.VirtualKey.Up => -1,
				_ => 0
			};
			if (passo == 0)
				return;

			args.Handled = true;
			viewModel.MoverLinha(passo);
		};
#endif
	}

	private void OnLinhaTocada(object? sender, TappedEventArgs e)
	{
#if WINDOWS
		Dispatcher.Dispatch(() =>
		{
			if (ListaResultado.Handler?.PlatformView is not Microsoft.UI.Xaml.Controls.Control lista)
				return;

			lista.IsTabStop = true;
			lista.Focus(Microsoft.UI.Xaml.FocusState.Programmatic);
		});
#endif
	}

	protected override void OnAppearing()
	{
		base.OnAppearing();
		if (BindingContext is MainViewModel inicio)
			_ = inicio.CarregarLogoAsync();
	}

	private void LigarTeclasTermo()
	{
#if WINDOWS
		if (_teclasTermo || TermoBusca.Handler?.PlatformView is not Microsoft.UI.Xaml.Controls.TextBox caixa)
			return;

		_teclasTermo = true;
		caixa.PreviewKeyDown += (_, args) =>
		{
			if (BindingContext is not MainViewModel viewModel)
				return;

			var passo = args.Key switch
			{
				Windows.System.VirtualKey.Down => 1,
				Windows.System.VirtualKey.Up => -1,
				_ => 0
			};
			if (passo == 0)
				return;

			args.Handled = true;
			viewModel.MoverLinha(passo);
		};
#endif
	}

	private static void PrepararHover(Border alvo, string normal, string hover)
	{
		var ponteiro = new PointerGestureRecognizer();
		ponteiro.PointerEntered += (_, _) => alvo.BackgroundColor = (Color)Application.Current!.Resources[hover];
		ponteiro.PointerExited += (_, _) => alvo.BackgroundColor = (Color)Application.Current!.Resources[normal];
		alvo.GestureRecognizers.Add(ponteiro);
	}

	private void OnPageSizeChanged(object? sender, EventArgs e)
	{
		if (SubmenuPanel.IsVisible
			&& (Math.Abs(Width - _lastWidth) > 0.5 || Math.Abs(Height - _lastHeight) > 0.5))
		{
			HideMenu();
		}

		_lastWidth = Width;
		_lastHeight = Height;
	}

	private void OnShortcutTapped(object? sender, TappedEventArgs e)
	{
		if (sender is not TapGestureRecognizer gesto || gesto.Parent?.BindingContext is not ShortcutItem item)
			return;
		Abrir(item.Acao);
	}

	private void MontarMenus(MainViewModel viewModel)
	{
		MenuCaptions.Children.Clear();
		foreach (var menu in viewModel.Menus)
		{
			var caption = new Border
			{
				Padding = new Thickness(14, 10),
				BackgroundColor = MenuBar,
				StrokeThickness = 0,
				Content = new Label
				{
					Text = menu.Title,
					TextColor = MenuText,
					FontSize = 13,
					InputTransparent = true,
					VerticalTextAlignment = TextAlignment.Center
				}
			};

			var atual = menu;
			var ponteiro = new PointerGestureRecognizer();
			ponteiro.PointerEntered += (_, _) => AbrirPorHover(caption, atual);
			ponteiro.PointerExited += (_, _) =>
			{
				_abertoNesteEnter = false;
				AgendarFechar();
			};
			caption.GestureRecognizers.Add(ponteiro);
			LigarClique(caption, () => AlternarPorClique(caption, atual));
			MenuCaptions.Children.Add(caption);
		}
	}

	private void AbrirPorHover(Border caption, TopMenu menu)
	{
		CancelarFechar();
		if (SubmenuPanel.IsVisible && ReferenceEquals(_openMenu, menu))
			return;

		_abertoNesteEnter = true;
		ShowMenu(caption, menu);
	}

	private void AlternarPorClique(Border caption, TopMenu menu)
	{
		CancelarFechar();
		if (SubmenuPanel.IsVisible && ReferenceEquals(_openMenu, menu))
		{
			if (_abertoNesteEnter)
			{
				_abertoNesteEnter = false;
				return;
			}

			HideMenu();
			return;
		}

		_abertoNesteEnter = false;
		ShowMenu(caption, menu);
	}

	private void OnMenuZonaEntered(object? sender, PointerEventArgs e) => CancelarFechar();

	private static void LigarClique(VisualElement alvo, Action aoPressionar)
	{
#if WINDOWS
		var ligado = false;
		void Ligar()
		{
			if (ligado || alvo.Handler?.PlatformView is not Microsoft.UI.Xaml.UIElement elemento)
				return;

			ligado = true;
			elemento.PointerPressed += (_, args) =>
			{
				if (!args.GetCurrentPoint(elemento).Properties.IsLeftButtonPressed)
					return;

				args.Handled = true;
				aoPressionar();
			};
		}

		alvo.HandlerChanged += (_, _) => Ligar();
		Ligar();
#endif
	}

	private void OnDismissMenuTapped(object? sender, TappedEventArgs e) => HideMenu();

	private void AgendarFechar()
	{
		_fecharMenu?.Cancel();
		var fechar = new CancellationTokenSource();
		_fecharMenu = fechar;
		_ = FecharDepois(fechar.Token);
	}

	private async Task FecharDepois(CancellationToken token)
	{
		try
		{
			await Task.Delay(220, token);
		}
		catch (TaskCanceledException)
		{
			return;
		}

		if (!token.IsCancellationRequested)
			HideMenu();
	}

	private void CancelarFechar() => _fecharMenu?.Cancel();

	private void ShowMenu(VisualElement caption, TopMenu menu)
	{
		CancelarFechar();
		Highlight(caption);
		_openMenu = menu;
		SubmenuLateral.IsVisible = false;
		SubmenuFilhos.Children.Clear();
		BuildSubmenu(menu);

		var captionOffset = GetOffset(caption, Root);
		var menuHostOffset = GetOffset(MenuBarHost, Root);
		var menuBottom = menuHostOffset.Y + MenuBarHost.Height;
		var width = Math.Max(180, menu.Items.Max(item => item.Title.Length) * 8.0 + 48);
		var height = (menu.Items.Count * 34) + 8;
		var x = captionOffset.X;
		if (x + width > Root.Width)
			x = Math.Max(8, Root.Width - width - 8);

		var y = captionOffset.Y + caption.Height;
		MenuDismiss.Margin = new Thickness(0, menuBottom, 0, 0);
		SubmenuPanel.WidthRequest = width;
		SubmenuPanel.HeightRequest = height;
		SubmenuPanel.Margin = new Thickness(x, y, 0, 0);
		MenuDismiss.IsVisible = true;
		SubmenuPanel.IsVisible = true;
	}

	private void BuildSubmenu(TopMenu menu)
	{
		SubmenuItems.Children.Clear();
		foreach (var item in menu.Items)
		{
			var titulo = new Label
			{
				Text = item.Title,
				TextColor = MenuText,
				FontSize = 13,
				InputTransparent = true,
				HorizontalTextAlignment = TextAlignment.Start,
				VerticalTextAlignment = TextAlignment.Center
			};
			var filhos = item.Filhos;
			View conteudo = titulo;
			if (filhos.Count > 0)
			{
				var grade = new Grid
				{
					ColumnDefinitions =
					[
						new ColumnDefinition { Width = GridLength.Star },
						new ColumnDefinition { Width = GridLength.Auto }
					]
				};
				var seta = new Label
				{
					Text = "›",
					TextColor = MenuText,
					FontSize = 13,
					InputTransparent = true,
					HorizontalOptions = LayoutOptions.End
				};
				grade.Add(titulo);
				grade.Add(seta, 1, 0);
				conteudo = grade;
			}

			var row = new Border
			{
				BackgroundColor = MenuOpen,
				StrokeThickness = 0,
				Padding = new Thickness(12, 7),
				HorizontalOptions = LayoutOptions.Fill,
				Content = conteudo
			};
			var pointer = new PointerGestureRecognizer();
			pointer.PointerEntered += (_, _) =>
			{
				CancelarFechar();
				row.BackgroundColor = MenuHover;
				if (filhos.Count > 0)
					MostrarFilhos(row, filhos);
				else
					EsconderFilhos();
			};
			pointer.PointerExited += (_, _) =>
			{
				row.BackgroundColor = MenuOpen;
				AgendarFechar();
			};
			row.GestureRecognizers.Add(pointer);

			if (filhos.Count > 0)
			{
				pointer.PointerPressed += (_, _) => MostrarFilhos(row, filhos);
				LigarClique(row, () => MostrarFilhos(row, filhos));
			}
			else
			{
				var acao = item.Acao;
				pointer.PointerPressed += (_, _) => AcionarItem(acao);
				LigarClique(row, () => AcionarItem(acao));
			}

			SubmenuItems.Children.Add(row);
		}
	}

	private void MostrarFilhos(Border row, IReadOnlyList<MenuEntry> filhos)
	{
		CancelarFechar();
		row.BackgroundColor = MenuHover;
		SubmenuFilhos.Children.Clear();
		foreach (var filho in filhos)
		{
			var item = new Border
			{
				BackgroundColor = MenuOpen,
				StrokeThickness = 0,
				Padding = new Thickness(12, 7),
				HorizontalOptions = LayoutOptions.Fill,
				Content = new Label
				{
					Text = filho.Title,
					TextColor = MenuText,
					FontSize = 13,
					InputTransparent = true
				}
			};
			var acao = filho.Acao;
			var ponteiro = new PointerGestureRecognizer();
			ponteiro.PointerEntered += (_, _) =>
			{
				CancelarFechar();
				item.BackgroundColor = MenuHover;
			};
			ponteiro.PointerExited += (_, _) =>
			{
				item.BackgroundColor = MenuOpen;
				AgendarFechar();
			};
			ponteiro.PointerPressed += (_, _) => AcionarItem(acao);
			item.GestureRecognizers.Add(ponteiro);
			LigarClique(item, () => AcionarItem(acao));
			SubmenuFilhos.Children.Add(item);
		}

		var offset = GetOffset(row, Root);
		var width = Math.Max(160, filhos.Max(item => item.Title.Length) * 8.0 + 36);
		SubmenuLateral.WidthRequest = width;
		SubmenuLateral.HeightRequest = (filhos.Count * 34) + 8;
		SubmenuLateral.Margin = new Thickness(SubmenuPanel.Margin.Left + SubmenuPanel.Width - 6, offset.Y, 0, 0);
		SubmenuLateral.IsVisible = true;
	}

	private void EsconderFilhos()
	{
		SubmenuLateral.IsVisible = false;
		SubmenuFilhos.Children.Clear();
	}

	private void AcionarItem(string? acao)
	{
		var agora = Environment.TickCount64;
		if (agora - _ultimoClique < 400)
			return;

		_ultimoClique = agora;
		HideMenu();
		Abrir(acao);
	}

	private void Highlight(VisualElement caption)
	{
		if (_openCaption is not null)
			_openCaption.BackgroundColor = MenuBar;

		_openCaption = caption;
		caption.BackgroundColor = MenuOpen;
	}

	private void HideMenu()
	{
		MenuDismiss.IsVisible = false;
		SubmenuPanel.IsVisible = false;
		SubmenuLateral.IsVisible = false;
		SubmenuItems.Children.Clear();
		SubmenuFilhos.Children.Clear();
		_openMenu = null;
		_abertoNesteEnter = false;
		if (_openCaption is not null)
			_openCaption.BackgroundColor = MenuBar;

		_openCaption = null;
	}

	private async void RolarAte(ResultRow linha)
	{
		foreach (var filho in ListaItens.Children)
		{
			if (filho is not VisualElement elemento || !ReferenceEquals(elemento.BindingContext, linha))
				continue;

			await ListaResultado.ScrollToAsync(elemento, ScrollToPosition.MakeVisible, false);
			return;
		}
	}

	private static void Abrir(string? acao)
	{
		var navegacao = IPlatformApplication.Current?.Services.GetRequiredService<INavigationService>();
		if (navegacao is null || string.IsNullOrEmpty(acao))
			return;

		switch (acao)
		{
			case "usuarios":
				navegacao.ShowUsuarios();
				break;
			case "clientes":
				navegacao.ShowClientes();
				break;
			case "produtos":
				navegacao.ShowProdutos();
				break;
			case "categorias":
				navegacao.ShowCategorias();
				break;
			case "etiquetas":
				navegacao.ShowEtiquetas();
				break;
			case "etiquetas-impressao":
				navegacao.ShowImpressaoEtiquetas();
				break;
			case "fornecedores":
				navegacao.ShowFornecedores();
				break;
			case "fidelidade":
				navegacao.ShowFidelidade();
				break;
			case "fiscal":
				navegacao.ShowFiscal();
				break;
			case "notas":
				navegacao.ShowNotas();
				break;
		}
	}

	private static Point GetOffset(VisualElement element, VisualElement relativeTo)
	{
		if (element.Handler?.PlatformView is not Microsoft.UI.Xaml.UIElement from
			|| relativeTo.Handler?.PlatformView is not Microsoft.UI.Xaml.UIElement to)
		{
			return new Point(0, 0);
		}

		var point = from.TransformToVisual(to).TransformPoint(new global::Windows.Foundation.Point(0, 0));
		return new Point(point.X, point.Y);
	}
}
