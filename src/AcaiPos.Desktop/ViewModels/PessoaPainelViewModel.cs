using System.Collections.ObjectModel;
using System.IO;
using System.Windows.Media.Imaging;
using AcaiPos.Application.Services;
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
    public byte[]? FotoBytes { get; init; }
    public BitmapImage? Foto { get; init; }
    public string Inicial { get; init; } = "?";
    public string Contato { get; init; } = string.Empty;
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
    private byte[]? _foto;
    private BitmapImage? _fotoAtual;
    private Guid? _editandoId;
    private int _pagina;
    private bool _temProxima;
    private bool _carregandoBusca;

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
    }

    public ObservableCollection<PessoaCartaoViewModel> Itens { get; }
    public RelayCommand BuscarCommand { get; }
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

    public BitmapImage? FotoAtual
    {
        get => _fotoAtual;
        private set => SetProperty(ref _fotoAtual, value);
    }

    public string PaginaTexto => $"Página {_pagina + 1}";
    public string TextoLimpar => _ehCliente ? "Sem cliente" : "Sem vendedor";
    public string AvisoLista => _ehCliente && string.IsNullOrWhiteSpace(_busca)
        ? "Busque por nome, documento ou telefone."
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
        _carregandoBusca = true;
        Busca = string.Empty;
        _carregandoBusca = false;
        Aberto = true;
        RaisePropertyChanged(nameof(TextoLimpar));
        RaisePropertyChanged(nameof(AvisoLista));
        _ = CarregarAsync();
    }

    private void Fechar()
    {
        Aberto = false;
        Editando = false;
    }

    private async Task BuscarAsync()
    {
        _pagina = 0;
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
                ? await _pessoas.BuscarClientesAsync(Busca, _pagina)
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
        _foto = cartao?.FotoBytes;
        FotoAtual = cartao?.Foto;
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
                ? await _pessoas.SalvarClienteAsync(_editandoId, Nome, Documento, Telefone, TelefoneSecundario, _foto)
                : await _pessoas.SalvarVendedorAsync(_editandoId, Nome, Documento, Telefone, TelefoneSecundario, _foto);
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

        var bytes = File.ReadAllBytes(dialogo.FileName);
        if (bytes.Length > PessoaRegras.FotoMaxima)
        {
            _avisar("A foto deve ter no máximo 256 KB.");
            return;
        }

        _foto = bytes;
        FotoAtual = CriarImagem(bytes);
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
            FotoBytes = pessoa.Foto,
            Foto = CriarImagem(pessoa.Foto),
            Inicial = inicial,
            Contato = contato
        };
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
