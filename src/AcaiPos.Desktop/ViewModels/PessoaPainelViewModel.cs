using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Windows.Media.Imaging;
using AcaiPos.Application.Services;
using AcaiPos.Desktop.Imagens;
using AcaiPos.Domain.Common;
using AcaiPos.Domain.Entities;
using Microsoft.Win32;

namespace AcaiPos.Desktop.ViewModels;

public sealed class PessoaCartaoViewModel
{
    public Guid Id { get; init; }
    public string Nome { get; init; } = string.Empty;
    public string? Documento { get; init; }
    public string? Telefone { get; init; }
    public string? TelefoneSecundario { get; init; }
    public decimal Comissao { get; init; }
    public byte[]? FotoBytes { get; init; }
    public BitmapImage? Foto { get; init; }
    public string Inicial { get; init; } = "?";
    public string Contato { get; init; } = string.Empty;
    public IReadOnlyList<EnderecoClienteDto> Enderecos { get; init; } = [];
}

public sealed class EnderecoClienteLinha : ObservableObject
{
    private readonly Action<EnderecoClienteLinha> _marcarEntrega;
    private string _apelido = string.Empty;
    private string _logradouro = string.Empty;
    private string _numero = string.Empty;
    private string _complemento = string.Empty;
    private string _bairro = string.Empty;
    private string _cidade = string.Empty;
    private string _uf = string.Empty;
    private string _cep = string.Empty;
    private bool _entrega;

    private readonly Action<string>? _avisar;

    public EnderecoClienteLinha(Action<EnderecoClienteLinha> marcarEntrega, EnderecoClienteDto? origem = null, Action<string>? avisar = null)
    {
        _marcarEntrega = marcarEntrega;
        _avisar = avisar;
        BuscarCepCommand = new RelayCommand(async _ => await BuscarCepAsync());
        if (origem is not null)
        {
            Id = origem.Id;
            _apelido = origem.Apelido ?? string.Empty;
            _logradouro = origem.Logradouro;
            _numero = origem.Numero;
            _complemento = origem.Complemento ?? string.Empty;
            _bairro = origem.Bairro;
            _cidade = origem.Cidade;
            _uf = origem.Uf;
            _cep = origem.Cep;
            Ibge = origem.Ibge;
            _entrega = origem.Entrega;
        }

        TiposEndereco = string.IsNullOrWhiteSpace(_apelido) || TiposPadrao.Contains(_apelido)
            ? TiposPadrao
            : [..TiposPadrao, _apelido];
    }

    private static readonly string[] TiposPadrao = ["Casa", "Trabalho", "Evento"];

    public Guid Id { get; } = Guid.NewGuid();
    public RelayCommand BuscarCepCommand { get; }
    public IReadOnlyList<string> TiposEndereco { get; }

    private async Task BuscarCepAsync()
    {
        try
        {
            var endereco = await new ConectividadeService().PesquisaEnderecoPorCep(Cep);
            if (endereco is null)
            {
                _avisar?.Invoke("CEP não encontrado.");
                return;
            }

            endereco.Aplicar(
                valor => Logradouro = valor,
                valor => Complemento = valor,
                valor => Bairro = valor,
                valor => Cidade = valor,
                valor => Uf = valor);
            Ibge = endereco.Ibge;
            _avisar?.Invoke("Endereço localizado.");
        }
        catch (Exception ex)
        {
            _avisar?.Invoke(ex is DomainException dominio ? dominio.Message : "Não foi possível consultar o CEP.");
        }
    }

    public string Apelido { get => _apelido; set => SetProperty(ref _apelido, value); }
    public string Logradouro { get => _logradouro; set => SetProperty(ref _logradouro, value); }
    public string Numero { get => _numero; set => SetProperty(ref _numero, value); }
    public string Complemento { get => _complemento; set => SetProperty(ref _complemento, value); }
    public string Bairro { get => _bairro; set => SetProperty(ref _bairro, value); }
    public string Cidade { get => _cidade; set => SetProperty(ref _cidade, value); }
    public string Uf { get => _uf; set => SetProperty(ref _uf, value); }
    public string Cep { get => _cep; set => SetProperty(ref _cep, value); }
    public string? Ibge { get; private set; }

    public bool Entrega
    {
        get => _entrega;
        set
        {
            if (!SetProperty(ref _entrega, value) || !value)
                return;
            _marcarEntrega(this);
        }
    }

    public void LimparEntrega() => SetProperty(ref _entrega, false);
}

public sealed class PessoaPainelViewModel : ObservableObject
{
    private readonly PessoaService _pessoas;
    private readonly Func<bool> _linhas;
    private readonly Action<string> _avisar;
    private readonly Action<bool, Guid, string> _escolher;
    private readonly Action<bool> _limpar;

    private bool _aberto;
    private bool _ehCliente;
    private bool _editando;
    private bool _emLinhas;
    private string _titulo = "Cliente";
    private string _busca = string.Empty;
    private string _nome = string.Empty;
    private string _documento = string.Empty;
    private string _telefone = string.Empty;
    private string _telefoneSecundario = string.Empty;
    private string _comissaoTexto = "0";
    private byte[]? _foto;
    private BitmapImage? _fotoAtual;
    private Guid? _editandoId;
    private int _pagina;
    private bool _temProxima;
    private bool _carregandoBusca;
    private bool _listarTodos;

    public PessoaPainelViewModel(
        PessoaService pessoas,
        Func<bool> linhas,
        Action<string> avisar,
        Action<bool, Guid, string> escolher,
        Action<bool> limpar)
    {
        _pessoas = pessoas;
        _linhas = linhas;
        _avisar = avisar;
        _escolher = escolher;
        _limpar = limpar;
        Itens = [];
        BuscarCommand = new RelayCommand(async _ => await BuscarAsync());
        TodosCommand = new RelayCommand(async _ => await ListarTodosAsync());
        NovoCommand = new RelayCommand(_ => AbrirFormulario(null));
        EditarCommand = new RelayCommand(p => AbrirFormulario(p as PessoaCartaoViewModel));
        EscolherCommand = new RelayCommand(p => Escolher(p as PessoaCartaoViewModel));
        SalvarCommand = new RelayCommand(async _ => await SalvarAsync());
        FotoCommand = new RelayCommand(_ => EscolherFoto());
        LimparCommand = new RelayCommand(_ => LimparEscolha());
        FecharCommand = new RelayCommand(_ => Fechar());
        AnteriorCommand = new RelayCommand(async _ => await MudarPaginaAsync(-1), _ => _pagina > 0);
        ProximoCommand = new RelayCommand(async _ => await MudarPaginaAsync(1), _ => _temProxima);
        CancelarEdicaoCommand = new RelayCommand(async _ => await VoltarListaAsync());
        IncluirEnderecoCommand = new RelayCommand(_ => Enderecos.Add(new EnderecoClienteLinha(MarcarEntrega, avisar: _avisar)));
        RemoverEnderecoCommand = new RelayCommand(p =>
        {
            if (p is EnderecoClienteLinha linha)
                Enderecos.Remove(linha);
        });
    }

    public ObservableCollection<PessoaCartaoViewModel> Itens { get; }
    public ObservableCollection<EnderecoClienteLinha> Enderecos { get; } = [];
    public RelayCommand IncluirEnderecoCommand { get; }
    public RelayCommand RemoverEnderecoCommand { get; }
    public RelayCommand BuscarCommand { get; }
    public RelayCommand TodosCommand { get; }
    public RelayCommand NovoCommand { get; }
    public RelayCommand EditarCommand { get; }
    public RelayCommand EscolherCommand { get; }
    public RelayCommand SalvarCommand { get; }
    public RelayCommand FotoCommand { get; }
    public RelayCommand LimparCommand { get; }
    public RelayCommand FecharCommand { get; }
    public RelayCommand AnteriorCommand { get; }
    public RelayCommand ProximoCommand { get; }
    public RelayCommand CancelarEdicaoCommand { get; }

    public bool Aberto
    {
        get => _aberto;
        private set => SetProperty(ref _aberto, value);
    }

    public bool Editando
    {
        get => _editando;
        private set => SetProperty(ref _editando, value);
    }

    public bool EmLinhas
    {
        get => _emLinhas;
        private set => SetProperty(ref _emLinhas, value);
    }

    public string Titulo
    {
        get => _titulo;
        private set => SetProperty(ref _titulo, value);
    }

    public string Busca
    {
        get => _busca;
        set
        {
            if (!SetProperty(ref _busca, value) || _carregandoBusca)
                return;

            _listarTodos = false;
            _pagina = 0;
            _ = CarregarAsync();
        }
    }

    public string Nome
    {
        get => _nome;
        set => SetProperty(ref _nome, value);
    }

    public string Documento
    {
        get => _documento;
        set => SetProperty(ref _documento, value);
    }

    public string Telefone
    {
        get => _telefone;
        set => SetProperty(ref _telefone, value);
    }

    public string TelefoneSecundario
    {
        get => _telefoneSecundario;
        set => SetProperty(ref _telefoneSecundario, value);
    }

    public string ComissaoTexto
    {
        get => _comissaoTexto;
        set => SetProperty(ref _comissaoTexto, value);
    }

    public bool EhVendedor => !_ehCliente;

    public BitmapImage? FotoAtual
    {
        get => _fotoAtual;
        private set => SetProperty(ref _fotoAtual, value);
    }

    public string PaginaTexto => $"Página {_pagina + 1}";
    public string TextoLimpar => _ehCliente ? "Sem cliente" : "Sem vendedor";
    public string AvisoLista => _ehCliente && !_listarTodos && string.IsNullOrWhiteSpace(_busca)
        ? "Digite o nome ou o telefone."
        : Itens.Count == 0 ? "Nenhuma pessoa encontrada." : string.Empty;

    public void AbrirCliente() => Abrir(true);
    public void AbrirVendedor() => Abrir(false);

    public async Task RecarregarAsync()
    {
        if (!Aberto || Editando)
            return;

        await CarregarAsync();
    }

    private void Abrir(bool cliente)
    {
        _ehCliente = cliente;
        Titulo = cliente ? "Cliente" : "Vendedor";
        Editando = false;
        EmLinhas = _linhas();
        _pagina = 0;
        _listarTodos = false;
        _carregandoBusca = true;
        Busca = string.Empty;
        _carregandoBusca = false;
        Aberto = true;
        RaisePropertyChanged(nameof(TextoLimpar));
        RaisePropertyChanged(nameof(AvisoLista));
        RaisePropertyChanged(nameof(EhVendedor));
        _ = CarregarAsync();
    }

    private void Fechar()
    {
        Aberto = false;
        Editando = false;
    }

    private async Task BuscarAsync()
    {
        _listarTodos = false;
        _pagina = 0;
        await CarregarAsync();
    }

    private async Task ListarTodosAsync()
    {
        if (!_ehCliente)
            return;

        _listarTodos = true;
        _pagina = 0;
        _carregandoBusca = true;
        Busca = string.Empty;
        _carregandoBusca = false;
        await CarregarAsync();
    }

    private async Task MudarPaginaAsync(int delta)
    {
        _pagina = Math.Max(0, _pagina + delta);
        await CarregarAsync();
    }

    private async Task CarregarAsync()
    {
        try
        {
            EmLinhas = _linhas();
            var pagina = _ehCliente
                ? await _pessoas.BuscarClientesAsync(Busca, _pagina, _listarTodos)
                : await _pessoas.ListarVendedoresAsync(Busca, _pagina);
            Itens.Clear();
            foreach (var item in pagina.Itens)
                Itens.Add(Cartao(item));
            _temProxima = pagina.TemProxima;
            _pagina = pagina.Pagina;
            AnteriorCommand.RaiseCanExecuteChanged();
            ProximoCommand.RaiseCanExecuteChanged();
            RaisePropertyChanged(nameof(PaginaTexto));
            RaisePropertyChanged(nameof(AvisoLista));
        }
        catch (Exception ex)
        {
            _avisar(ex.Message);
        }
    }

    private void AbrirFormulario(PessoaCartaoViewModel? cartao)
    {
        _editandoId = cartao?.Id;
        Nome = cartao?.Nome ?? string.Empty;
        Documento = cartao?.Documento ?? string.Empty;
        Telefone = cartao?.Telefone ?? string.Empty;
        TelefoneSecundario = cartao?.TelefoneSecundario ?? string.Empty;
        ComissaoTexto = (cartao?.Comissao ?? 0m).ToString("0.##", CultureInfo.GetCultureInfo("pt-BR"));
        _foto = cartao?.FotoBytes;
        FotoAtual = cartao?.Foto;
        Enderecos.Clear();
        if (_ehCliente)
        {
            foreach (var endereco in cartao?.Enderecos ?? [])
                Enderecos.Add(new EnderecoClienteLinha(MarcarEntrega, endereco, _avisar));
        }

        Editando = true;
    }

    private async Task VoltarListaAsync()
    {
        Editando = false;
        await CarregarAsync();
    }

    private async Task SalvarAsync()
    {
        try
        {
            var salva = _ehCliente
                ? await _pessoas.SalvarClienteAsync(_editandoId, Nome, Documento, Telefone, TelefoneSecundario, _foto, EnderecosParaGravar())
                : await _pessoas.SalvarVendedorAsync(_editandoId, Nome, Documento, Telefone, TelefoneSecundario, _foto, LerComissao(ComissaoTexto));
            _avisar(_ehCliente ? "Cliente gravado." : "Vendedor gravado.");
            Editando = false;
            _pagina = 0;
            if (_ehCliente && string.IsNullOrWhiteSpace(Busca))
                Busca = salva.Nome;
            await CarregarAsync();
        }
        catch (Exception ex) when (ex is DomainException or InvalidOperationException)
        {
            _avisar(ex.Message);
        }
    }

    private void EscolherFoto()
    {
        var dialogo = new OpenFileDialog
        {
            Filter = "Imagens|*.png;*.jpg;*.jpeg;*.bmp;*.webp",
            Title = "Foto"
        };
        if (dialogo.ShowDialog() != true)
            return;

        try
        {
            var bytes = RedutorDeImagem.CaberNaFicha(File.ReadAllBytes(dialogo.FileName));
            _foto = bytes;
            FotoAtual = CriarImagem(bytes);
        }
        catch (Exception ex) when (ex is DomainException or IOException or UnauthorizedAccessException)
        {
            _avisar(ex is DomainException dominio ? dominio.Message : "Não foi possível ler a imagem.");
        }
    }

    private void Escolher(PessoaCartaoViewModel? cartao)
    {
        if (cartao is null)
            return;

        _escolher(_ehCliente, cartao.Id, cartao.Nome);
        Fechar();
    }

    private void LimparEscolha()
    {
        _limpar(_ehCliente);
        Fechar();
    }

    private static PessoaCartaoViewModel Cartao(PessoaDto pessoa)
    {
        var inicial = string.IsNullOrWhiteSpace(pessoa.Nome) ? "?" : pessoa.Nome.Trim()[..1].ToUpperInvariant();
        var contato = string.Join(" · ", new[] { pessoa.Documento, pessoa.Telefone, pessoa.TelefoneSecundario }.Where(item => !string.IsNullOrWhiteSpace(item)));
        return new PessoaCartaoViewModel
        {
            Id = pessoa.Id,
            Nome = pessoa.Nome,
            Documento = pessoa.Documento,
            Telefone = pessoa.Telefone,
            TelefoneSecundario = pessoa.TelefoneSecundario,
            Comissao = pessoa.Comissao,
            FotoBytes = pessoa.Foto,
            Foto = CriarImagem(pessoa.Foto),
            Inicial = inicial,
            Contato = contato,
            Enderecos = pessoa.Enderecos ?? []
        };
    }

    private List<EnderecoClienteDto> EnderecosParaGravar()
        => Enderecos
            .Where(item => !string.IsNullOrWhiteSpace(item.Logradouro))
            .Select(item => new EnderecoClienteDto(
                item.Id,
                item.Apelido,
                item.Logradouro,
                item.Numero,
                item.Complemento,
                item.Bairro,
                item.Cidade,
                item.Uf,
                item.Cep,
                item.Entrega,
                item.Ibge))
            .ToList();

    private void MarcarEntrega(EnderecoClienteLinha escolhido)
    {
        foreach (var endereco in Enderecos)
        {
            if (!ReferenceEquals(endereco, escolhido))
                endereco.LimparEntrega();
        }
    }

    private static decimal LerComissao(string texto)
    {
        if (string.IsNullOrWhiteSpace(texto))
            return 0;

        if (!decimal.TryParse(texto.Trim(), NumberStyles.Number, CultureInfo.GetCultureInfo("pt-BR"), out var valor))
            throw new DomainException("Comissão inválida.");

        return valor;
    }

    private static BitmapImage? CriarImagem(byte[]? bytes)
    {
        if (bytes is not { Length: > 0 })
            return null;

        var imagem = new BitmapImage();
        using var stream = new MemoryStream(bytes);
        imagem.BeginInit();
        imagem.CacheOption = BitmapCacheOption.OnLoad;
        imagem.StreamSource = stream;
        imagem.EndInit();
        imagem.Freeze();
        return imagem;
    }
}
