using System.Collections.ObjectModel;
using System.Globalization;
using System.Net.Http;
using AcaiPos.Management.Imagens;
using AcaiPos.Management.Models;
using AcaiPos.Management.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AcaiPos.Management.ViewModels;

public partial class MainViewModel : ObservableObject
{
    private static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");

    private readonly ApiGestao _api;
    private readonly SessaoAtual _sessao;
    private int _consulta;

    public MainViewModel(SessaoAtual sessao, ApiGestao api)
    {
        _sessao = sessao;
        _api = api;
        Grade = new GradeConsulta(ConsultarAsync);
        var userName = string.IsNullOrWhiteSpace(sessao.Nome) ? sessao.Username : sessao.Nome;
        UserName = userName;
        UserInitial = string.IsNullOrWhiteSpace(userName)
            ? "?"
            : char.ToUpperInvariant(userName.Trim()[0]).ToString();
        Menus = CreateMenus(sessao);
        Shortcuts = CreateShortcuts(sessao);
        Schemas = CreateSchemas(sessao);
        Rows.CollectionChanged += (_, _) => OnPropertyChanged(nameof(SemResultado));
        if (Schemas.Count > 0)
            SelectedSchema = Schemas[0];
        else
            Mensagem = "Sem permissão para consultar o cadastro.";
    }

    public string UserName { get; }

    public string UserInitial { get; }

    [ObservableProperty]
    private ImageSource? _logo = ImagemLogo.Exibida();

    public IReadOnlyList<TopMenu> Menus { get; }

    public IReadOnlyList<ShortcutItem> Shortcuts { get; }

    public IReadOnlyList<PesquisaSchema> Schemas { get; }

    public GradeConsulta Grade { get; }

    public ObservableCollection<ResultRow> Rows { get; } = [];

    public bool SemResultado => Rows.Count == 0;

    [ObservableProperty]
    private PesquisaSchema? _selectedSchema;

    [ObservableProperty]
    private SearchField _selectedField = SearchField.Id;

    [ObservableProperty]
    private string _searchText = string.Empty;

    [ObservableProperty]
    private string _header0 = string.Empty;

    [ObservableProperty]
    private string _header1 = string.Empty;

    [ObservableProperty]
    private string _header2 = string.Empty;

    [ObservableProperty]
    private string _header3 = string.Empty;

    [ObservableProperty]
    private string _header4 = string.Empty;

    [ObservableProperty]
    private bool _ocupado;

    [ObservableProperty]
    private string _mensagem = string.Empty;

    [ObservableProperty]
    private ResultRow? _linhaAtual;

    public bool IsCpfEnabled => SelectedSchema?.SupportsDocument == true;

    public string DocumentoRotulo => SelectedSchema?.DocumentoRotulo ?? "CPF";

    public bool TemMensagem => !string.IsNullOrWhiteSpace(Mensagem);

    partial void OnSelectedSchemaChanged(PesquisaSchema? value)
    {
        if (value is null)
            return;

        if (!value.SupportsDocument && SelectedField == SearchField.Cpf)
            SelectedField = SearchField.Id;

        OnPropertyChanged(nameof(IsCpfEnabled));
        OnPropertyChanged(nameof(DocumentoRotulo));
        ApplyHeaders(value);
        Rows.Clear();
        LinhaAtual = null;
        Grade.Limpar();
        Mensagem = string.Empty;
        Ocupado = false;
        _consulta++;
    }

    partial void OnMensagemChanged(string value) => OnPropertyChanged(nameof(TemMensagem));

    public async Task CarregarLogoAsync()
    {
        if (string.IsNullOrWhiteSpace(_sessao.Token))
            return;

        try
        {
            var logo = await _api.ObterLogoAsync(_sessao);
            Logo = ImagemLogo.Guardar(logo.Logo);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or InvalidOperationException)
        {
        }
    }

    [RelayCommand]
    private Task Pesquisar()
    {
        if (SelectedSchema is null)
        {
            Mensagem = "Sem permissão para consultar o cadastro.";
            return Task.CompletedTask;
        }

        if (string.IsNullOrWhiteSpace(SearchText))
        {
            Mensagem = "Informe o termo da pesquisa.";
            return Task.CompletedTask;
        }

        Grade.Iniciar(SearchText, CampoConsulta.ParaApi(SelectedField));
        return ConsultarAsync();
    }

    [RelayCommand]
    private Task ListarTodos()
    {
        if (SelectedSchema is null)
        {
            Mensagem = "Sem permissão para consultar o cadastro.";
            return Task.CompletedTask;
        }

        Grade.Iniciar(null, null);
        return ConsultarAsync();
    }

    private async Task ConsultarAsync()
    {
        if (!Grade.Ativa || SelectedSchema is null)
            return;

        var consulta = ++_consulta;
        var schema = SelectedSchema;
        Ocupado = true;
        Mensagem = string.Empty;
        try
        {
            var pagina = await BuscarAsync(schema);
            if (consulta != _consulta)
                return;

            Rows.Clear();
            foreach (var linha in pagina.Itens)
                Rows.Add(linha);
            Grade.Aplicar(pagina.Total, pagina.Pagina);
            if (Rows.Count > 0)
                MarcarLinha(Rows[0]);
            else
                LinhaAtual = null;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or InvalidOperationException)
        {
            if (consulta != _consulta)
                return;

            Rows.Clear();
            LinhaAtual = null;
            Grade.Aplicar(0, 1);
            Mensagem = ex is HttpRequestException or TaskCanceledException
                ? "Não foi possível falar com a API."
                : ex.Message;
        }
        finally
        {
            if (consulta == _consulta)
                Ocupado = false;
        }
    }

    public void MoverLinha(int passo)
    {
        if (Rows.Count == 0 || passo == 0)
            return;

        var indice = LinhaAtual is null ? -1 : Rows.IndexOf(LinhaAtual);
        if (indice < 0)
            indice = passo > 0 ? -1 : 0;

        MarcarLinha(Rows[Math.Clamp(indice + passo, 0, Rows.Count - 1)]);
    }

    [RelayCommand]
    private void SelecionarLinha(ResultRow? linha)
    {
        if (linha is null || !Rows.Contains(linha))
            return;

        MarcarLinha(linha);
    }

    private void MarcarLinha(ResultRow linha)
    {
        foreach (var item in Rows)
            item.Selecionada = ReferenceEquals(item, linha);

        LinhaAtual = linha;
    }

    private async Task<PaginaConsulta<ResultRow>> BuscarAsync(PesquisaSchema schema)
    {
        var pagina = Grade.Pagina;
        var termo = Grade.Termo;
        var campo = Grade.Campo;
        return schema.Entidade switch
        {
            PesquisaEntidade.Cliente => MapearPagina(await _api.ListarClientesAsync(_sessao, pagina, GradeConsulta.Tamanho, termo, campo), Mapear),
            PesquisaEntidade.Produto => MapearPagina(await _api.ListarProdutosAsync(_sessao, pagina, GradeConsulta.Tamanho, termo, campo), Mapear),
            PesquisaEntidade.Fornecedor => MapearPagina(await _api.ListarFornecedoresAsync(_sessao, pagina, GradeConsulta.Tamanho, termo, campo), Mapear),
            PesquisaEntidade.Categoria => MapearPagina(await _api.ListarCategoriasAsync(_sessao, pagina, GradeConsulta.Tamanho, termo, campo), Mapear),
            PesquisaEntidade.Usuario => MapearPagina(await _api.ListarUsuariosAsync(_sessao, pagina, GradeConsulta.Tamanho, termo, campo), Mapear),
            _ => new PaginaConsulta<ResultRow>()
        };
    }

    private static PaginaConsulta<ResultRow> MapearPagina<T>(PaginaConsulta<T> pagina, Func<T, ResultRow> mapear) => new()
    {
        Itens = pagina.Itens.Select(mapear).ToList(),
        Pagina = pagina.Pagina,
        Tamanho = pagina.Tamanho,
        Total = pagina.Total
    };

    private static ResultRow Mapear(ClienteGestao cliente)
    {
        var id = cliente.Id.ToString();
        return new ResultRow
        {
            Id = id,
            Name = cliente.Nome,
            Document = cliente.Documento,
            C0 = Curto(id),
            C1 = cliente.Nome,
            C2 = Texto(cliente.Documento),
            C3 = Texto(cliente.Telefone),
            C4 = Texto(cliente.TelefoneSecundario)
        };
    }

    private static ResultRow Mapear(ProdutoGestao produto)
    {
        var id = produto.Id.ToString();
        return new ResultRow
        {
            Id = id,
            Name = produto.Name,
            C0 = Curto(id),
            C1 = produto.Name,
            C2 = produto.CategoryNames.Count == 0 ? "—" : string.Join(", ", produto.CategoryNames),
            C3 = produto.SalePrice.ToString("C", PtBr),
            C4 = string.IsNullOrWhiteSpace(produto.UnitOfMeasure) ? "—" : produto.UnitOfMeasure
        };
    }

    private static ResultRow Mapear(FornecedorGestao fornecedor)
    {
        var id = fornecedor.Id.ToString();
        return new ResultRow
        {
            Id = id,
            Name = fornecedor.Nome,
            Document = fornecedor.Cnpj,
            C0 = Curto(id),
            C1 = fornecedor.Nome,
            C2 = Texto(fornecedor.Cnpj),
            C3 = Texto(fornecedor.Telefone),
            C4 = Texto(fornecedor.Municipio)
        };
    }

    private static ResultRow Mapear(CategoriaGestao categoria)
    {
        var id = categoria.Id.ToString();
        return new ResultRow
        {
            Id = id,
            Name = categoria.Name,
            C0 = Curto(id),
            C1 = categoria.Name,
            C2 = Texto(categoria.Description),
            C3 = categoria.SortOrder.ToString(PtBr),
            C4 = categoria.IsActive ? "Sim" : "Não"
        };
    }

    private static ResultRow Mapear(UsuarioGestaoItem usuario)
    {
        var id = usuario.Id.ToString();
        return new ResultRow
        {
            Id = id,
            Name = usuario.Nome,
            C0 = Curto(id),
            C1 = usuario.Nome,
            C2 = usuario.Username,
            C3 = Papel(usuario.Papel),
            C4 = usuario.IsActive ? "Sim" : "Não"
        };
    }

    private void ApplyHeaders(PesquisaSchema schema)
    {
        Header0 = schema.Headers[0];
        Header1 = schema.Headers[1];
        Header2 = schema.Headers[2];
        Header3 = schema.Headers[3];
        Header4 = schema.Headers[4];
    }

    private static string Curto(string id) => id.Length <= 8 ? id : id[..8];

    private static string Texto(string? valor) => string.IsNullOrWhiteSpace(valor) ? "—" : valor;

    private static string Papel(string papel) => papel switch
    {
        "AdvancedOperator" => "Operador avançado",
        "Manager" => "Gerente",
        "Administrator" => "Administrador",
        _ => "Operador"
    };

    private static IReadOnlyList<PesquisaSchema> CreateSchemas(SessaoAtual sessao)
    {
        var schemas = new List<PesquisaSchema>();
        if (sessao.PodeGerirCatalogo)
        {
            schemas.Add(Schema(PesquisaEntidade.Cliente, "Cliente", true, "CPF", ["Id", "Nome", "CPF", "Telefone", "Telefone 2"]));
            schemas.Add(Schema(PesquisaEntidade.Produto, "Produto", false, "CPF", ["Id", "Nome", "Categoria", "Preço", "Unidade"]));
            schemas.Add(Schema(PesquisaEntidade.Fornecedor, "Fornecedor", true, "CNPJ", ["Id", "Nome", "CNPJ", "Telefone", "Município"]));
            schemas.Add(Schema(PesquisaEntidade.Categoria, "Categoria", false, "CPF", ["Id", "Nome", "Descrição", "Ordem", "Ativa"]));
        }

        if (sessao.PodeGerirUsuarios)
            schemas.Add(Schema(PesquisaEntidade.Usuario, "Usuário", false, "CPF", ["Id", "Nome", "Login", "Papel", "Ativo"]));

        return schemas;
    }

    private static PesquisaSchema Schema(
        PesquisaEntidade entidade,
        string label,
        bool documento,
        string rotulo,
        string[] headers)
        => new()
        {
            Entidade = entidade,
            Label = label,
            SupportsDocument = documento,
            DocumentoRotulo = rotulo,
            Headers = headers
        };

    private static IReadOnlyList<TopMenu> CreateMenus(SessaoAtual sessao)
    {
        var catalogo = sessao.PodeGerirCatalogo;
        var cadastros = new List<MenuEntry>
        {
            new() { Title = "Clientes", Acao = catalogo ? "clientes" : null },
            new() { Title = "Produtos", Acao = catalogo ? "produtos" : null },
            new() { Title = "Categorias", Acao = catalogo ? "categorias" : null },
            new()
            {
                Title = "Etiquetas",
                Filhos = catalogo
                    ? [new() { Title = "Configurações", Acao = "etiquetas" }, new() { Title = "Impressão", Acao = "etiquetas-impressao" }]
                    : []
            },
            new() { Title = "Fornecedores", Acao = catalogo ? "fornecedores" : null },
            new() { Title = "Notas fiscais", Acao = catalogo ? "notas" : null }
        };
        if (sessao.PodeGerirUsuarios)
            cadastros.Insert(0, new MenuEntry { Title = "Usuários", Acao = "usuarios" });
        if (sessao.PodeConsultarFidelidade)
            cadastros.Add(new MenuEntry { Title = "Fidelização", Acao = "fidelidade" });

        return
        [
            new TopMenu
            {
                Title = "Arquivo",
                Items = [new MenuEntry { Title = "Sobre" }]
            },
            new TopMenu
            {
                Title = "Cadastros",
                Items = cadastros
            },
            new TopMenu
            {
                Title = "Movimentos",
                Items =
                [
                    new MenuEntry { Title = "Vendas" },
                    new MenuEntry { Title = "Consulta" },
                    new MenuEntry { Title = "Histórico" }
                ]
            },
            new TopMenu
            {
                Title = "Relatórios",
                Items =
                [
                    new MenuEntry { Title = "Vendas" },
                    new MenuEntry { Title = "Financeiro" }
                ]
            },
            new TopMenu
            {
                Title = "Configurações",
                Items =
                [
                    new MenuEntry { Title = "Parâmetros", Acao = sessao.PodeGerirCatalogo ? "fiscal" : null }
                ]
            }
        ];
    }

    private static IReadOnlyList<ShortcutItem> CreateShortcuts(SessaoAtual sessao)
    {
        var catalogo = sessao.PodeGerirCatalogo;
        return
        [
            new ShortcutItem
            {
                Title = "Vendas",
                IsExpanded = true,
                Children =
                [
                    new ShortcutItem { Title = "Consulta" },
                    new ShortcutItem { Title = "Histórico" }
                ]
            },
            new ShortcutItem { Title = "Clientes", Acao = catalogo ? "clientes" : null },
            new ShortcutItem { Title = "Produtos", Acao = catalogo ? "produtos" : null },
            new ShortcutItem { Title = "Categorias", Acao = catalogo ? "categorias" : null },
            new ShortcutItem
            {
                Title = "Etiquetas",
                Children = catalogo
                    ? [new() { Title = "Configurações", Acao = "etiquetas" }, new() { Title = "Impressão", Acao = "etiquetas-impressao" }]
                    : []
            },
            new ShortcutItem { Title = "Fornecedores", Acao = catalogo ? "fornecedores" : null },
            new ShortcutItem { Title = "Notas fiscais", Acao = catalogo ? "notas" : null },
            new ShortcutItem { Title = "Relatórios" }
        ];
    }
}
