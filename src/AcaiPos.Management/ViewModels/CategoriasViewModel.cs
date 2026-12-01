using System.Collections.ObjectModel;
using System.Globalization;
using System.Net.Http;
using AcaiPos.Management.Models;
using AcaiPos.Management.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AcaiPos.Management.ViewModels;

public partial class CategoriaLinha : ObservableObject
{
    public required CategoriaGestao Categoria { get; init; }

    public string Nome => Categoria.Name;

    public string Descricao => string.IsNullOrWhiteSpace(Categoria.Description) ? "—" : Categoria.Description;

    public string Ordem => Categoria.SortOrder.ToString(CultureInfo.GetCultureInfo("pt-BR"));

    public string Situacao => Categoria.IsActive
        ? Categoria.IsDefault ? "Ativa · Padrão" : "Ativa"
        : Categoria.IsDefault ? "Inativa · Padrão" : "Inativa";

    [ObservableProperty]
    private bool _selecionada;
}

public partial class CategoriasViewModel : ObservableObject
{
    private static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");
    private readonly ApiGestao _api;
    private readonly SessaoAtual _sessao;
    private readonly INavigationService _navigation;
    private Guid? _editando;
    private int _consulta;

    public CategoriasViewModel(ApiGestao api, SessaoAtual sessao, INavigationService navigation)
    {
        _api = api;
        _sessao = sessao;
        _navigation = navigation;
        Grade = new GradeConsulta(ConsultarAsync);
        Limpar();
    }

    public GradeConsulta Grade { get; }

    public ObservableCollection<CategoriaLinha> Categorias { get; } = [];

    [ObservableProperty]
    private string _termo = string.Empty;

    [ObservableProperty]
    private SearchField _campo = SearchField.Name;

    [ObservableProperty]
    private string _nome = string.Empty;

    [ObservableProperty]
    private string _descricao = string.Empty;

    [ObservableProperty]
    private string _ordem = "0";

    [ObservableProperty]
    private bool _ativa = true;

    [ObservableProperty]
    private bool _padrao;

    [ObservableProperty]
    private string? _mensagem;

    [ObservableProperty]
    private bool _ocupado;

    public string TituloEditor => _editando is null ? "Nova categoria" : "Editar categoria";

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
    private void Selecionar(CategoriaLinha? linha)
    {
        if (linha is null)
            return;

        var categoria = linha.Categoria;
        _editando = categoria.Id;
        Nome = categoria.Name;
        Descricao = categoria.Description ?? string.Empty;
        Ordem = categoria.SortOrder.ToString(PtBr);
        Ativa = categoria.IsActive;
        Padrao = categoria.IsDefault;
        foreach (var item in Categorias)
            item.Selecionada = item.Categoria.Id == categoria.Id;
        OnPropertyChanged(nameof(TituloEditor));
        Mensagem = null;
    }

    [RelayCommand]
    private async Task SalvarAsync()
    {
        if (Ocupado)
            return;

        if (string.IsNullOrWhiteSpace(Nome))
        {
            Mensagem = "Informe o nome da categoria.";
            return;
        }

        if (!int.TryParse(Ordem, NumberStyles.Integer, PtBr, out var ordem))
            ordem = 0;

        var consulta = ++_consulta;
        Ocupado = true;
        Mensagem = null;
        try
        {
            await _api.SalvarCategoriaAsync(_sessao, _editando, new CategoriaGestao
            {
                Name = Nome,
                Description = Descricao,
                SortOrder = ordem,
                IsActive = Ativa,
                IsDefault = Padrao
            });
            Limpar();
            if (Grade.Ativa)
                await PreencherAsync();
            Mensagem = "Categoria salva.";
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
                Categorias.Clear();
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
        var pagina = await _api.ListarCategoriasAsync(_sessao, Grade.Pagina, GradeConsulta.Tamanho, Grade.Termo, Grade.Campo);
        var editando = _editando;
        Categorias.Clear();
        foreach (var categoria in pagina.Itens)
        {
            Categorias.Add(new CategoriaLinha
            {
                Categoria = categoria,
                Selecionada = categoria.Id == editando
            });
        }

        Grade.Aplicar(pagina.Total, pagina.Pagina);
    }

    private void Limpar()
    {
        _editando = null;
        Nome = string.Empty;
        Descricao = string.Empty;
        Ordem = "0";
        Ativa = true;
        Padrao = false;
        foreach (var item in Categorias)
            item.Selecionada = false;
        OnPropertyChanged(nameof(TituloEditor));
    }

    private static string Falha(Exception ex)
        => ex is HttpRequestException or TaskCanceledException
            ? "Não foi possível falar com a API."
            : ex.Message;
}
