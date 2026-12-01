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
        var api = _services.GetRequiredService<ApiGestao>();
        Janela().Page = new MainPage(new MainViewModel(sessao, api));
    }

    public void ShowUsuarios()
    {
        var usuarios = _services.GetRequiredService<UsuariosViewModel>();
        Janela().Page = new UsuariosPage(usuarios);
    }

    public void ShowClientes()
    {
        var clientes = _services.GetRequiredService<ClientesViewModel>();
        Janela().Page = new ClientesPage(clientes);
    }

    public void ShowProdutos()
    {
        var produtos = _services.GetRequiredService<ProdutosViewModel>();
        Janela().Page = new ProdutosPage(produtos);
    }

    public void ShowCategorias()
    {
        var categorias = _services.GetRequiredService<CategoriasViewModel>();
        Janela().Page = new CategoriasPage(categorias);
    }

    public void ShowFornecedores()
    {
        var fornecedores = _services.GetRequiredService<FornecedoresViewModel>();
        Janela().Page = new FornecedoresPage(fornecedores);
    }

    public void ShowFidelidade()
    {
        var fidelidade = _services.GetRequiredService<FidelidadeViewModel>();
        Janela().Page = new FidelidadePage(fidelidade);
    }

    public void ShowFiscal()
    {
        var fiscal = _services.GetRequiredService<FiscalViewModel>();
        Janela().Page = new FiscalPage(fiscal);
    }

    public void ShowEtiquetas()
    {
        var etiquetas = _services.GetRequiredService<EtiquetasViewModel>();
        Janela().Page = new EtiquetasPage(etiquetas);
    }

    public void ShowImpressaoEtiquetas()
    {
        var impressao = _services.GetRequiredService<ImpressaoEtiquetaViewModel>();
        Janela().Page = new ImpressaoEtiquetaPage(impressao);
    }

    public void ShowNotas(NotaFiscalViewModel? nota = null)
    {
        nota ??= _services.GetRequiredService<NotaFiscalViewModel>();
        Janela().Page = new NotaFiscalPage(nota);
    }

    public void ShowItemNota(NotaFiscalViewModel nota, ItemNotaLinha linha)
    {
        var item = new ItemNotaViewModel(
            nota,
            linha,
            _services.GetRequiredService<ApiGestao>(),
            _services.GetRequiredService<SessaoAtual>(),
            this);
        Janela().Page = new ItemNotaPage(item);
    }

    public void ShowEmitente(NotaFiscalViewModel nota)
    {
        Janela().Page = new EmitenteNotaPage(new EmitenteNotaViewModel(nota, this));
    }

    private static Window Janela()
        => Application.Current?.Windows.FirstOrDefault()
            ?? throw new InvalidOperationException("A janela principal ainda não está disponível.");
}
