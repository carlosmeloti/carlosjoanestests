using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Windows.Media.Imaging;
using AcaiPos.Application.Formatting;
using AcaiPos.Application.Sync;
using AcaiPos.Desktop.Behaviors;
using AcaiPos.Domain.Common;
using AcaiPos.Domain.Entities;
using AcaiPos.PreVenda;
using Microsoft.Win32;

namespace AcaiPos.PreVenda;

public sealed class LinhaCarrinho : ObservableObject
{
    private decimal _quantity = 1;
    private decimal _unitPrice;
    private decimal _discount;
    private bool _isEditingQuantity;
    private bool _isEditingPrice;
    private bool _isEditingDiscount;
    private bool _podeEditarPreco;
    private bool _podeEditarDesconto;
    private bool _descontoPercentual;
    private decimal _percentual;
    private string _quantityText = "1";
    private string _priceText = "0,00";
    private string _discountText = "0,00";

    public Guid ProductId { get; init; }
    public string ProductName { get; init; } = string.Empty;
    public string ProductSku { get; init; } = string.Empty;
    public decimal Subtotal => decimal.Round((Quantity * UnitPrice) - DiscountAmount, 2);
    public string UnitPriceLabel => UnitPrice.ToString("C");
    public string SubtotalLabel => Subtotal.ToString("C");
    public string QuantityLabel => Quantity.ToString("0.###", CultureInfo.CurrentCulture);
    public bool HasDiscount => DiscountAmount > 0;
    public bool DescontoPercentual => _descontoPercentual;
    public bool DescontoEmReais => !_descontoPercentual;
    public decimal PercentualDesconto => _percentual;
    public bool MostrarCampoReais => IsEditingDiscount && !_descontoPercentual;
    public bool MostrarCampoPercentual => IsEditingDiscount && _descontoPercentual;
    public string DiscountLabel => _descontoPercentual && HasDiscount
        ? $"Desconto {_percentual.ToString("0.##", CultureInfo.CurrentCulture)}% · {DiscountAmount:C}"
        : HasDiscount ? $"Desconto {DiscountAmount:C}" : "Desconto";
    public bool MostrarDescontoLeitura => HasDiscount && !PodeEditarDesconto;
    public bool MostrarFaixaDesconto => PodeEditarDesconto || MostrarDescontoLeitura;

    public decimal UnitPrice
    {
        get => _unitPrice;
        set
        {
            var preco = decimal.Round(value < 0 ? 0 : value, 2);
            if (!SetProperty(ref _unitPrice, preco))
                return;
            LimitarDesconto();
            RaisePropertyChanged(nameof(UnitPriceLabel));
            NotificarValores();
        }
    }

    public decimal DiscountAmount
    {
        get => _discount;
        set
        {
            var maximo = decimal.Round(Math.Max(0, Quantity * UnitPrice), 2);
            var valor = decimal.Round(value, 2);
            if (valor < 0)
                valor = 0;
            if (valor > maximo)
                valor = maximo;
            if (!SetProperty(ref _discount, valor))
                return;
            NotificarValores();
        }
    }

    public decimal Quantity
    {
        get => _quantity;
        set
        {
            if (!SetProperty(ref _quantity, value))
                return;
            LimitarDesconto();
            RaisePropertyChanged(nameof(QuantityLabel));
            NotificarValores();
        }
    }

    public bool PodeEditarPreco
    {
        get => _podeEditarPreco;
        set => SetProperty(ref _podeEditarPreco, value);
    }

    public bool PodeEditarDesconto
    {
        get => _podeEditarDesconto;
        set
        {
            if (SetProperty(ref _podeEditarDesconto, value))
            {
                RaisePropertyChanged(nameof(MostrarDescontoLeitura));
                RaisePropertyChanged(nameof(MostrarFaixaDesconto));
            }
        }
    }

    public bool IsEditingQuantity
    {
        get => _isEditingQuantity;
        set => SetProperty(ref _isEditingQuantity, value);
    }

    public bool IsEditingPrice
    {
        get => _isEditingPrice;
        set => SetProperty(ref _isEditingPrice, value);
    }

    public bool IsEditingDiscount
    {
        get => _isEditingDiscount;
        set
        {
            if (SetProperty(ref _isEditingDiscount, value))
                NotificarModoDesconto();
        }
    }

    public string QuantityText
    {
        get => _quantityText;
        set => SetProperty(ref _quantityText, value);
    }

    public string PriceText
    {
        get => _priceText;
        set => SetProperty(ref _priceText, value);
    }

    public string DiscountText
    {
        get => _discountText;
        set => SetProperty(ref _discountText, value);
    }

    public void BeginEdit()
    {
        QuantityText = QuantityLabel;
        IsEditingQuantity = true;
    }

    public void BeginPriceEdit()
    {
        PriceText = MascaraMonetaria.Formatar(UnitPrice);
        IsEditingPrice = true;
    }

    public void BeginDiscountEdit()
    {
        DiscountText = _descontoPercentual
            ? _percentual.ToString("0.##", CultureInfo.CurrentCulture)
            : MascaraMonetaria.Formatar(DiscountAmount);
        IsEditingDiscount = true;
    }

    public void DefinirModoPercentual(bool percentual)
    {
        if (_descontoPercentual == percentual)
            return;

        var bruto = Bruto();
        if (percentual)
        {
            _percentual = bruto == 0 ? 0 : decimal.Round(_discount / bruto * 100m, 2);
            if (_percentual > 100)
                _percentual = 100;
            _descontoPercentual = true;
            AplicarPercentual();
        }
        else
        {
            _descontoPercentual = false;
            _percentual = 0;
        }

        if (IsEditingDiscount)
        {
            DiscountText = _descontoPercentual
                ? _percentual.ToString("0.##", CultureInfo.CurrentCulture)
                : MascaraMonetaria.Formatar(_discount);
        }

        NotificarModoDesconto();
        NotificarValores();
    }

    public void AplicarPercentualInformado(decimal percentual)
    {
        if (percentual < 0)
            percentual = 0;
        if (percentual > 100)
            percentual = 100;
        _percentual = decimal.Round(percentual, 2);
        _descontoPercentual = true;
        AplicarPercentual();
        NotificarModoDesconto();
        NotificarValores();
    }

    public void DefinirValor(decimal valor)
    {
        _descontoPercentual = false;
        _percentual = 0;
        NotificarModoDesconto();
        DiscountAmount = valor;
        NotificarValores();
    }

    private void LimitarDesconto()
    {
        var maximo = Bruto();
        if (_descontoPercentual)
        {
            var valor = decimal.Round(maximo * _percentual / 100m, 2);
            if (_discount == valor)
                return;
            _discount = valor;
            RaisePropertyChanged(nameof(DiscountAmount));
            NotificarValores();
            return;
        }

        if (_discount <= maximo)
            return;

        _discount = maximo;
        RaisePropertyChanged(nameof(DiscountAmount));
        NotificarValores();
    }

    private decimal Bruto() => decimal.Round(Math.Max(0, Quantity * UnitPrice), 2);

    private void AplicarPercentual()
    {
        _discount = decimal.Round(Bruto() * _percentual / 100m, 2);
        RaisePropertyChanged(nameof(DiscountAmount));
        RaisePropertyChanged(nameof(PercentualDesconto));
    }

    private void NotificarModoDesconto()
    {
        RaisePropertyChanged(nameof(DescontoPercentual));
        RaisePropertyChanged(nameof(DescontoEmReais));
        RaisePropertyChanged(nameof(PercentualDesconto));
        RaisePropertyChanged(nameof(MostrarCampoReais));
        RaisePropertyChanged(nameof(MostrarCampoPercentual));
    }

    private void NotificarValores()
    {
        RaisePropertyChanged(nameof(DiscountLabel));
        RaisePropertyChanged(nameof(HasDiscount));
        RaisePropertyChanged(nameof(MostrarDescontoLeitura));
        RaisePropertyChanged(nameof(MostrarFaixaDesconto));
        RaisePropertyChanged(nameof(Subtotal));
        RaisePropertyChanged(nameof(SubtotalLabel));
    }
}

public sealed class ChipCategoria : ObservableObject
{
    private bool _isSelected;
    public Guid Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }
}

public sealed class CotacaoLinha
{
    public CotacaoLinha(OrcamentoRemoto origem)
    {
        Origem = origem;
        Titulo = string.IsNullOrWhiteSpace(origem.ClienteNome) ? "Sem cliente" : origem.ClienteNome;
        if (!string.IsNullOrWhiteSpace(origem.VendedorNome))
            Titulo += " · " + origem.VendedorNome;
        Quando = (origem.CriadoEm == default ? DateTime.UtcNow : origem.CriadoEm).ToLocalTime().ToString("dd/MM/yyyy HH:mm");
        Resumo = string.Join(", ", origem.Itens.Select(item => $"{item.Quantity:0.###} {item.ProductName}"));
        Total = origem.Itens.Sum(item =>
        {
            var bruto = decimal.Round(item.Quantity * item.UnitPrice, 2);
            var desconto = decimal.Round(item.DiscountAmount, 2);
            if (desconto < 0)
                desconto = 0;
            if (desconto > bruto)
                desconto = bruto;
            return bruto - desconto;
        }).ToString("C");
        Forma = string.IsNullOrWhiteSpace(origem.FormaPagamentoDescricao) ? "Sem forma de pagamento" : origem.FormaPagamentoDescricao;
    }

    public OrcamentoRemoto Origem { get; }
    public string Titulo { get; }
    public string Quando { get; }
    public string Resumo { get; }
    public string Total { get; }
    public string Forma { get; }
}

public sealed class CartaoPessoa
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

public sealed class PessoaPainel : ObservableObject
{
    private readonly PreVendaViewModel _dono;
    private readonly List<PessoaRemota> _clientes = [];
    private readonly List<PessoaRemota> _vendedores = [];
    private bool _aberto;
    private bool _ehCliente;
    private bool _editando;
    private bool _podeCadastrar;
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

    public PessoaPainel(PreVendaViewModel dono)
    {
        _dono = dono;
        Itens = [];
        NovoCommand = new RelayCommand(_ => AbrirFormulario(null));
        EditarCommand = new RelayCommand(p => AbrirFormulario(p as CartaoPessoa));
        EscolherCommand = new RelayCommand(p => Escolher(p as CartaoPessoa));
        SalvarCommand = new RelayCommand(async _ => await SalvarAsync());
        FotoCommand = new RelayCommand(_ => EscolherFoto());
        LimparCommand = new RelayCommand(_ => Limpar());
        FecharCommand = new RelayCommand(_ => Fechar());
        AnteriorCommand = new RelayCommand(_ => MudarPagina(-1), _ => _pagina > 0);
        ProximoCommand = new RelayCommand(_ => MudarPagina(1), _ => TemProxima);
        CancelarEdicaoCommand = new RelayCommand(_ => { Editando = false; Mostrar(); });
    }

    public ObservableCollection<CartaoPessoa> Itens { get; }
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

    public bool Aberto { get => _aberto; private set => SetProperty(ref _aberto, value); }
    public bool Editando { get => _editando; private set => SetProperty(ref _editando, value); }
    public bool PodeCadastrar { get => _podeCadastrar; private set => SetProperty(ref _podeCadastrar, value); }
    public bool EmLinhas => _dono.ExibirPessoasEmLinhas;
    public string Titulo { get => _titulo; private set => SetProperty(ref _titulo, value); }
    public string Nome { get => _nome; set => SetProperty(ref _nome, value); }
    public string Documento { get => _documento; set => SetProperty(ref _documento, value); }
    public string Telefone { get => _telefone; set => SetProperty(ref _telefone, value); }
    public string TelefoneSecundario { get => _telefoneSecundario; set => SetProperty(ref _telefoneSecundario, value); }
    public BitmapImage? FotoAtual { get => _fotoAtual; private set => SetProperty(ref _fotoAtual, value); }
    public string TextoLimpar => _ehCliente ? "Sem cliente" : "Sem vendedor";
    public string PaginaTexto => $"Página {_pagina + 1}";
    public bool TemProxima { get; private set; }
    public string AvisoLista => _ehCliente && string.IsNullOrWhiteSpace(Busca)
        ? "Busque por nome, documento ou telefone."
        : Itens.Count == 0 ? "Nenhuma pessoa encontrada." : string.Empty;

    public string Busca
    {
        get => _busca;
        set
        {
            if (!SetProperty(ref _busca, value))
                return;
            _pagina = 0;
            Mostrar();
        }
    }

    public void DefinirFontes(IEnumerable<PessoaRemota> clientes, IEnumerable<PessoaRemota> vendedores)
    {
        _clientes.Clear();
        _clientes.AddRange(clientes);
        _vendedores.Clear();
        _vendedores.AddRange(vendedores);
        if (Aberto)
            Mostrar();
    }

    public void AbrirCliente() => Abrir(true);
    public void AbrirVendedor() => Abrir(false);

    private void Abrir(bool cliente)
    {
        _ehCliente = cliente;
        PodeCadastrar = cliente;
        Titulo = cliente ? "Cliente" : "Vendedor";
        Editando = false;
        _pagina = 0;
        Busca = string.Empty;
        Aberto = true;
        RaisePropertyChanged(nameof(EmLinhas));
        RaisePropertyChanged(nameof(TextoLimpar));
        Mostrar();
    }

    private void Fechar()
    {
        Aberto = false;
        Editando = false;
    }

    private void Mostrar()
    {
        var termo = Busca.Trim();
        IEnumerable<PessoaRemota> consulta = _ehCliente ? _clientes : _vendedores;
        if (_ehCliente && string.IsNullOrWhiteSpace(termo))
            consulta = [];
        else if (!string.IsNullOrWhiteSpace(termo))
        {
            var digitos = PessoaRegras.Digitos(termo);
            consulta = consulta.Where(item =>
                item.Nome.Contains(termo, StringComparison.CurrentCultureIgnoreCase)
                || (item.Documento?.Contains(digitos, StringComparison.Ordinal) ?? false)
                || (item.Telefone?.Contains(digitos, StringComparison.Ordinal) ?? false)
                || (item.TelefoneSecundario?.Contains(digitos, StringComparison.Ordinal) ?? false));
        }

        var pagina = consulta.Skip(_pagina * 12).Take(13).ToList();
        TemProxima = pagina.Count > 12;
        Itens.Clear();
        foreach (var pessoa in pagina.Take(12))
            Itens.Add(Cartao(pessoa));
        AnteriorCommand.RaiseCanExecuteChanged();
        ProximoCommand.RaiseCanExecuteChanged();
        RaisePropertyChanged(nameof(PaginaTexto));
        RaisePropertyChanged(nameof(AvisoLista));
        RaisePropertyChanged(nameof(EmLinhas));
    }

    private void MudarPagina(int delta)
    {
        _pagina = Math.Max(0, _pagina + delta);
        Mostrar();
    }

    private void AbrirFormulario(CartaoPessoa? cartao)
    {
        if (!PodeCadastrar)
            return;
        _editandoId = cartao?.Id;
        Nome = cartao?.Nome ?? string.Empty;
        Documento = cartao?.Documento ?? string.Empty;
        Telefone = cartao?.Telefone ?? string.Empty;
        TelefoneSecundario = cartao?.TelefoneSecundario ?? string.Empty;
        _foto = cartao?.FotoBytes;
        FotoAtual = cartao?.Foto;
        Editando = true;
    }

    private async Task SalvarAsync()
    {
        try
        {
            var salva = await _dono.GravarClienteAsync(new PessoaRemota
            {
                Id = _editandoId ?? Guid.Empty,
                Nome = Nome,
                Documento = Documento,
                Telefone = Telefone,
                TelefoneSecundario = TelefoneSecundario,
                Foto = _foto
            });
            _dono.StatusMessage = "Cliente gravado.";
            Editando = false;
            _pagina = 0;
            Busca = salva.Nome;
        }
        catch (Exception ex)
        {
            _dono.StatusMessage = ex.Message;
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
            _dono.StatusMessage = "A foto deve ter no máximo 256 KB.";
            return;
        }

        _foto = bytes;
        FotoAtual = Imagem(bytes);
    }

    private void Escolher(CartaoPessoa? cartao)
    {
        if (cartao is null)
            return;
        _dono.DefinirPessoa(_ehCliente, cartao.Id, cartao.Nome);
        Fechar();
    }

    private void Limpar()
    {
        _dono.DefinirPessoa(_ehCliente, null, null);
        Fechar();
    }

    private static CartaoPessoa Cartao(PessoaRemota pessoa)
    {
        var inicial = string.IsNullOrWhiteSpace(pessoa.Nome) ? "?" : pessoa.Nome.Trim()[..1].ToUpperInvariant();
        var contato = string.Join(" · ", new[] { pessoa.Documento, pessoa.Telefone, pessoa.TelefoneSecundario }.Where(item => !string.IsNullOrWhiteSpace(item)));
        return new CartaoPessoa
        {
            Id = pessoa.Id,
            Nome = pessoa.Nome,
            Documento = pessoa.Documento,
            Telefone = pessoa.Telefone,
            TelefoneSecundario = pessoa.TelefoneSecundario,
            FotoBytes = pessoa.Foto,
            Foto = Imagem(pessoa.Foto),
            Inicial = inicial,
            Contato = contato
        };
    }

    private static BitmapImage? Imagem(byte[]? bytes)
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
