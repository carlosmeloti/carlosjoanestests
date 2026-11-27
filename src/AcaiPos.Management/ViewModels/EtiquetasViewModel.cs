using System.Collections.ObjectModel;
using System.Globalization;
using AcaiPos.Domain.Entities;
using AcaiPos.Domain.Etiquetas;
using AcaiPos.Management.Printing;
using AcaiPos.Management.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AcaiPos.Management.ViewModels;

public partial class CaixaEditor : ObservableObject
{
    public CaixaEditor(PropriedadeEtiqueta propriedade) => Propriedade = propriedade;

    public PropriedadeEtiqueta Propriedade { get; }

    public string Rotulo => Propriedade.Rotulo();

    [ObservableProperty]
    private double _xmm;

    [ObservableProperty]
    private double _ymm;

    [ObservableProperty]
    private double _larguraMm;

    [ObservableProperty]
    private double _alturaMm;

    [ObservableProperty]
    private string _exemplo = string.Empty;

    [ObservableProperty]
    private AlinhamentoHorizontal _horizontal = AlinhamentoHorizontal.Esquerda;

    [ObservableProperty]
    private AlinhamentoVertical _vertical = AlinhamentoVertical.Meio;
}

public sealed class PropriedadeDisponivel
{
    public PropriedadeDisponivel(PropriedadeEtiqueta propriedade) => Propriedade = propriedade;

    public PropriedadeEtiqueta Propriedade { get; }

    public string Rotulo => Propriedade.Rotulo();
}

public sealed class TamanhoOpcao
{
    public TamanhoOpcao(int largura, int altura)
    {
        Largura = largura;
        Altura = altura;
    }

    public int Largura { get; }

    public int Altura { get; }

    public string Rotulo => Largura + " × " + Altura + " mm";

    public override string ToString() => Rotulo;
}

public partial class ModeloLinha
{
    public required ModeloEtiquetaGestao Modelo { get; init; }

    public string Nome => Modelo.Padrao ? Modelo.Nome + " · padrão" : Modelo.Nome;
}

public partial class EtiquetasViewModel : ObservableObject
{
    private static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");
    private readonly ApiGestao _api;
    private readonly SessaoAtual _sessao;
    private readonly INavigationService _navigation;
    private bool _carregando;
    private Guid? _id;
    private byte[]? _logo;
    private string _nomeLoja = string.Empty;

    public EtiquetasViewModel(ApiGestao api, SessaoAtual sessao, INavigationService navigation)
    {
        _api = api;
        _sessao = sessao;
        _navigation = navigation;
        Tamanhos = TamanhoEtiqueta.Lista.Select(item => new TamanhoOpcao(item.Largura, item.Altura)).ToList();
        TamanhoSelecionado = Tamanhos.First(item => item.Largura == 50 && item.Altura == 30);
    }

    public ObservableCollection<ModeloLinha> Modelos { get; } = [];

    public ObservableCollection<CaixaEditor> Caixas { get; } = [];

    public ObservableCollection<PropriedadeDisponivel> Disponiveis { get; } = [];

    public IReadOnlyList<TamanhoOpcao> Tamanhos { get; }

    [ObservableProperty]
    private string _nome = "Etiqueta";

    [ObservableProperty]
    private TamanhoOpcao? _tamanhoSelecionado;

    [ObservableProperty]
    private bool _padrao;

    [ObservableProperty]
    private int _larguraMm = 50;

    [ObservableProperty]
    private int _alturaMm = 30;

    [ObservableProperty]
    private string? _mensagem;

    [ObservableProperty]
    private string? _avisoBarras;

    [ObservableProperty]
    private string? _avisoColunas;

    [ObservableProperty]
    private ImageSource? _previa;

    [ObservableProperty]
    private bool _ocupado;

    [ObservableProperty]
    private ModeloLinha? _modeloDaFila;

    [ObservableProperty]
    private CaixaEditor? _caixaSelecionada;

    [ObservableProperty]
    private string _larguraPapelTexto = "0";

    [ObservableProperty]
    private string _espacoEntreEtiquetas = "0";

    [ObservableProperty]
    private string _colunasTexto = "1";

    [ObservableProperty]
    private string _espacoEntreColunas = "0";

    [ObservableProperty]
    private AlinhamentoHorizontal _posicaoNoPapel = AlinhamentoHorizontal.Esquerda;

    public string PosicaoNoPapelAtual => "Posição da etiqueta no papel: " + NomeHorizontal(PosicaoNoPapel);

    public bool TemCaixaSelecionada => CaixaSelecionada is not null;

    public string AlinhamentoAtual => CaixaSelecionada is null
        ? "Toque um bloco para alinhar o conteúdo dentro dele."
        : CaixaSelecionada.Rotulo + ": " + NomeHorizontal(CaixaSelecionada.Horizontal) + ", " + NomeVertical(CaixaSelecionada.Vertical);

    partial void OnCaixaSelecionadaChanged(CaixaEditor? value)
    {
        _ = value;
        OnPropertyChanged(nameof(TemCaixaSelecionada));
        OnPropertyChanged(nameof(AlinhamentoAtual));
    }

    partial void OnTamanhoSelecionadoChanged(TamanhoOpcao? value)
    {
        if (value is null || _carregando)
            return;
        LarguraMm = value.Largura;
        AlturaMm = value.Altura;
        foreach (var caixa in Caixas)
            Aplicar(caixa, RetanguloMm.Encaixar((decimal)caixa.Xmm, (decimal)caixa.Ymm, (decimal)caixa.LarguraMm, (decimal)caixa.AlturaMm, LarguraMm, AlturaMm));
        AtualizarPrevia();
    }

    partial void OnModeloDaFilaChanged(ModeloLinha? value)
    {
        if (value is null || _carregando)
            return;
        Abrir(value);
    }

    [RelayCommand]
    private async Task CarregarAsync()
    {
        if (Ocupado)
            return;
        Ocupado = true;
        Mensagem = null;
        try
        {
            var lista = await _api.ListarEtiquetasAsync(_sessao);
            _nomeLoja = lista.NomeLoja;
            var logo = await _api.ObterLogoAsync(_sessao);
            _logo = LerLogo(logo.Logo);
            Modelos.Clear();
            foreach (var item in lista.Itens)
                Modelos.Add(new ModeloLinha { Modelo = item });
            var padrao = Modelos.FirstOrDefault(item => item.Modelo.Padrao) ?? Modelos.FirstOrDefault();
            if (padrao is null)
                Novo();
            else
                Abrir(padrao);
        }
        catch (Exception ex)
        {
            Mensagem = ex.Message;
        }
        finally
        {
            Ocupado = false;
        }
    }

    [RelayCommand]
    private void Novo()
    {
        _id = null;
        _carregando = true;
        Nome = "Etiqueta";
        Padrao = Modelos.Count == 0;
        TamanhoSelecionado = Tamanhos.First(item => item.Largura == 50 && item.Altura == 30);
        LarguraMm = TamanhoSelecionado.Largura;
        AlturaMm = TamanhoSelecionado.Altura;
        LarguraPapelTexto = "0";
        EspacoEntreEtiquetas = "0";
        ColunasTexto = "1";
        EspacoEntreColunas = "0";
        PosicaoNoPapel = AlinhamentoHorizontal.Esquerda;
        ModeloDaFila = null;
        _carregando = false;
        Preencher(ModeloEtiqueta.DisposicaoInicial(LarguraMm, AlturaMm));
        Mensagem = null;
    }

    [RelayCommand]
    private void Abrir(ModeloLinha linha)
    {
        var modelo = linha.Modelo;
        _id = modelo.Id;
        _carregando = true;
        Nome = modelo.Nome;
        Padrao = modelo.Padrao;
        TamanhoSelecionado = Tamanhos.FirstOrDefault(item => item.Largura == modelo.LarguraMm && item.Altura == modelo.AlturaMm) ?? TamanhoSelecionado;
        LarguraMm = modelo.LarguraMm;
        AlturaMm = modelo.AlturaMm;
        LarguraPapelTexto = modelo.LarguraPapelMm.ToString(CultureInfo.InvariantCulture);
        EspacoEntreEtiquetas = modelo.EspacoEntreLinhasMm.ToString("0.#", PtBr);
        ColunasTexto = Math.Max(1, modelo.Colunas).ToString(CultureInfo.InvariantCulture);
        EspacoEntreColunas = modelo.EspacoEntreColunasMm.ToString("0.#", PtBr);
        PosicaoNoPapel = modelo.PosicaoNoPapel;
        ModeloDaFila = Modelos.FirstOrDefault(item => item.Modelo.Id == modelo.Id);
        _carregando = false;
        Preencher(modelo.Elementos
            .Select(item => new CaixaModelo(item.Propriedade, item.Xmm, item.Ymm, item.LarguraMm, item.AlturaMm, item.Horizontal, item.Vertical))
            .ToList());
        Mensagem = null;
    }

    [RelayCommand]
    private void Adicionar(PropriedadeDisponivel item) => Soltar(item.Propriedade, 1, 1);

    public void Soltar(PropriedadeEtiqueta propriedade, double x, double y)
    {
        if (Caixas.Any(item => item.Propriedade == propriedade))
            return;
        var largura = propriedade switch
        {
            PropriedadeEtiqueta.CodigoBarras => Math.Min(LarguraMm - 2m, Math.Max(20m, LarguraMm * 0.8m)),
            PropriedadeEtiqueta.Logo => Math.Min(16m, LarguraMm - 2m),
            _ => Math.Min(LarguraMm - 2m, Math.Max(12m, LarguraMm * 0.7m))
        };
        var altura = propriedade switch
        {
            PropriedadeEtiqueta.CodigoBarras => Math.Min(AlturaMm * 0.45m, AlturaMm - 2m),
            PropriedadeEtiqueta.Logo => Math.Min(12m, AlturaMm - 2m),
            PropriedadeEtiqueta.Preco => 6m,
            _ => 5m
        };
        var caixa = new CaixaEditor(propriedade);
        Aplicar(caixa, RetanguloMm.Encaixar((decimal)x, (decimal)y, largura, altura, LarguraMm, AlturaMm));
        Caixas.Add(caixa);
        CaixaSelecionada = caixa;
        AtualizarDisponiveis();
        AtualizarPrevia();
    }

    [RelayCommand]
    private void Tirar(CaixaEditor caixa)
    {
        Caixas.Remove(caixa);
        if (CaixaSelecionada == caixa)
            CaixaSelecionada = null;
        AtualizarDisponiveis();
        AtualizarPrevia();
    }

    public void ConcluirArrasto() => AtualizarPrevia();

    public void EscolherCaixa(CaixaEditor? caixa) => CaixaSelecionada = caixa;

    [RelayCommand]
    private void PosicionarNoPapel(string sentido)
    {
        if (!Enum.TryParse<AlinhamentoHorizontal>(sentido, out var valor))
            return;
        PosicaoNoPapel = valor;
    }

    partial void OnLarguraPapelTextoChanged(string value)
    {
        if (!_carregando && value is not null)
            AtualizarPrevia();
    }

    partial void OnEspacoEntreEtiquetasChanged(string value)
    {
        if (!_carregando && value is not null)
            AtualizarPrevia();
    }

    partial void OnColunasTextoChanged(string value)
    {
        if (!_carregando && value is not null)
            AtualizarPrevia();
    }

    partial void OnEspacoEntreColunasChanged(string value)
    {
        if (!_carregando && value is not null)
            AtualizarPrevia();
    }

    partial void OnPosicaoNoPapelChanged(AlinhamentoHorizontal value)
    {
        if (value == PosicaoNoPapel)
            OnPropertyChanged(nameof(PosicaoNoPapelAtual));
        if (!_carregando)
            AtualizarPrevia();
    }

    [RelayCommand]
    private void AlinharHorizontal(string sentido)
    {
        if (CaixaSelecionada is null || !Enum.TryParse<AlinhamentoHorizontal>(sentido, out var valor))
            return;
        CaixaSelecionada.Horizontal = valor;
        OnPropertyChanged(nameof(AlinhamentoAtual));
        AtualizarPrevia();
    }

    [RelayCommand]
    private void AlinharVertical(string sentido)
    {
        if (CaixaSelecionada is null || !Enum.TryParse<AlinhamentoVertical>(sentido, out var valor))
            return;
        CaixaSelecionada.Vertical = valor;
        OnPropertyChanged(nameof(AlinhamentoAtual));
        AtualizarPrevia();
    }

    [RelayCommand]
    private async Task SalvarAsync()
    {
        if (Ocupado)
            return;
        Ocupado = true;
        Mensagem = null;
        try
        {
            var gravado = await _api.SalvarEtiquetaAsync(_sessao, _id, Montar());
            Mensagem = "Etiqueta gravada.";
            await CarregarDepoisDeSalvarAsync(gravado.Id);
        }
        catch (Exception ex)
        {
            Mensagem = ex.Message;
        }
        finally
        {
            Ocupado = false;
        }
    }

    [RelayCommand]
    private async Task ExcluirAsync()
    {
        if (Ocupado || _id is null)
            return;
        Ocupado = true;
        Mensagem = null;
        try
        {
            await _api.ExcluirEtiquetaAsync(_sessao, _id.Value);
            _id = null;
            Mensagem = "Etiqueta excluída.";
            await CarregarDepoisDeSalvarAsync(null);
        }
        catch (Exception ex)
        {
            Mensagem = ex.Message;
        }
        finally
        {
            Ocupado = false;
        }
    }

    [RelayCommand]
    private void Voltar() => _navigation.ShowMain();

    private async Task CarregarDepoisDeSalvarAsync(Guid? id)
    {
        var lista = await _api.ListarEtiquetasAsync(_sessao);
        _nomeLoja = lista.NomeLoja;
        Modelos.Clear();
        foreach (var item in lista.Itens)
            Modelos.Add(new ModeloLinha { Modelo = item });
        var linha = Modelos.FirstOrDefault(item => item.Modelo.Id == id) ?? Modelos.FirstOrDefault(item => item.Modelo.Padrao) ?? Modelos.FirstOrDefault();
        if (linha is null)
            Novo();
        else
            Abrir(linha);
    }

    private void Preencher(IReadOnlyList<CaixaModelo> caixas)
    {
        CaixaSelecionada = null;
        Caixas.Clear();
        foreach (var caixa in caixas)
        {
            var editor = new CaixaEditor(caixa.Propriedade)
            {
                Horizontal = caixa.Horizontal,
                Vertical = caixa.Vertical
            };
            Aplicar(editor, RetanguloMm.Encaixar(caixa.X, caixa.Y, caixa.Largura, caixa.Altura, LarguraMm, AlturaMm));
            Caixas.Add(editor);
        }

        AtualizarDisponiveis();
        AtualizarPrevia();
    }

    private void AtualizarDisponiveis()
    {
        Disponiveis.Clear();
        foreach (var propriedade in Enum.GetValues<PropriedadeEtiqueta>())
        {
            if (Caixas.Any(item => item.Propriedade == propriedade))
                continue;
            Disponiveis.Add(new PropriedadeDisponivel(propriedade));
        }
    }

    private void AtualizarPrevia()
    {
        foreach (var caixa in Caixas)
            caixa.Exemplo = TextoDa(caixa.Propriedade, ConteudoExemplo());
        var barras = Caixas.FirstOrDefault(item => item.Propriedade == PropriedadeEtiqueta.CodigoBarras);
        AvisoBarras = barras is not null && !CodigoBarrasEtiqueta.LarguraLegivel((decimal)barras.LarguraMm, CodigoBarrasEtiqueta.ModulosEan13)
            ? "O código de barras está estreito para o leitor."
            : null;
        try
        {
            var modelo = Montar();
            AvisoColunas = GradeEtiqueta.CabeNoPapel(modelo.LarguraMm, modelo.Colunas, modelo.EspacoEntreColunasMm, modelo.LarguraPapelMm)
                ? null
                : AvisoDaFileira(modelo);
            var png = DesenhoEtiqueta.Png(modelo, ConteudoExemplo());
            Previa = ImageSource.FromStream(() => new MemoryStream(png));
        }
        catch (Exception ex)
        {
            AvisoColunas = null;
            Mensagem = ex.Message;
        }
    }

    private ModeloEtiquetaGestao Montar()
    {
        var midia = LerMidia();
        return new()
        {
        Id = _id ?? Guid.Empty,
        Nome = Nome,
        LarguraMm = LarguraMm,
        AlturaMm = AlturaMm,
        Colunas = midia.Colunas,
        Linhas = 1,
        EspacoEntreColunasMm = midia.EntreColunas,
        EspacoEntreLinhasMm = midia.Espaco,
        LarguraPapelMm = midia.Papel,
        PosicaoNoPapel = PosicaoNoPapel,
        Padrao = Padrao,
        Elementos = Caixas.Select(item => new ElementoEtiquetaGestao
        {
            Propriedade = item.Propriedade,
            Xmm = (decimal)item.Xmm,
            Ymm = (decimal)item.Ymm,
            LarguraMm = (decimal)item.LarguraMm,
            AlturaMm = (decimal)item.AlturaMm,
            Horizontal = item.Horizontal,
            Vertical = item.Vertical
        }).ToList()
        };
    }

    private (int Papel, decimal Espaco, int Colunas, decimal EntreColunas) LerMidia()
    {
        var textoPapel = (LarguraPapelTexto ?? string.Empty).Trim();
        if (!int.TryParse(textoPapel, NumberStyles.Integer, CultureInfo.InvariantCulture, out var papel)
            && !int.TryParse(textoPapel, NumberStyles.Integer, PtBr, out papel))
            throw new InvalidOperationException("Informe a largura do papel em milímetros. Zero usa a largura da fileira.");

        var textoColunas = (ColunasTexto ?? string.Empty).Trim();
        if (!int.TryParse(textoColunas, NumberStyles.Integer, CultureInfo.InvariantCulture, out var colunas)
            && !int.TryParse(textoColunas, NumberStyles.Integer, PtBr, out colunas))
            throw new InvalidOperationException("Informe as colunas, de 1 a 8.");

        var entreColunas = LerMilimetros(EspacoEntreColunas, "Informe o espaço entre colunas em milímetros.");
        var espaco = LerMilimetros(EspacoEntreEtiquetas, "Informe o espaço entre etiquetas em milímetros.");
        GradeEtiqueta.ExigirMidiaDesteCorte(colunas, 1, entreColunas, espaco);
        GradeEtiqueta.ExigirPapel(LarguraMm, papel, PosicaoNoPapel);
        return (papel, espaco, colunas, entreColunas);
    }

    private static decimal LerMilimetros(string? texto, string erro)
    {
        var valorTexto = (texto ?? string.Empty).Trim();
        if (!decimal.TryParse(valorTexto, NumberStyles.Number, PtBr, out var valor)
            && !decimal.TryParse(valorTexto, NumberStyles.Number, CultureInfo.InvariantCulture, out valor))
            throw new InvalidOperationException(erro);
        return decimal.Round(valor, 1, MidpointRounding.AwayFromZero);
    }

    private static string AvisoDaFileira(ModeloEtiquetaGestao modelo)
    {
        var fileira = GradeEtiqueta.LarguraPagina(modelo.LarguraMm, modelo.Colunas, modelo.EspacoEntreColunasMm);
        return modelo.Colunas + " colunas de " + modelo.LarguraMm + " mm com "
            + modelo.EspacoEntreColunasMm.ToString("0.#", PtBr) + " mm entre elas somam "
            + fileira.ToString("0.#", PtBr) + " mm e não cabem em " + modelo.LarguraPapelMm + " mm de papel.";
    }

    private ConteudoEtiqueta ConteudoExemplo() => new()
    {
        Nome = "Açaí 500 ml",
        Preco = 12.5m,
        Sku = "ACAI-500",
        CodigoBarras = "7891000315507",
        Unidade = "UN",
        NomeLoja = string.IsNullOrWhiteSpace(_nomeLoja) ? "Loja" : _nomeLoja,
        Logo = _logo
    };

    private static string NomeHorizontal(AlinhamentoHorizontal valor) => valor switch
    {
        AlinhamentoHorizontal.Centro => "centro",
        AlinhamentoHorizontal.Direita => "direita",
        _ => "esquerda"
    };

    private static string NomeVertical(AlinhamentoVertical valor) => valor switch
    {
        AlinhamentoVertical.Topo => "topo",
        AlinhamentoVertical.Fundo => "fundo",
        _ => "meio"
    };

    private static string TextoDa(PropriedadeEtiqueta propriedade, ConteudoEtiqueta conteudo) => propriedade switch
    {
        PropriedadeEtiqueta.Nome => conteudo.Nome,
        PropriedadeEtiqueta.Preco => conteudo.Preco.ToString("C", PtBr),
        PropriedadeEtiqueta.Sku => conteudo.Sku,
        PropriedadeEtiqueta.EanTexto => conteudo.CodigoBarras ?? string.Empty,
        PropriedadeEtiqueta.CodigoBarras => string.IsNullOrWhiteSpace(conteudo.CodigoBarras) ? "sem código" : conteudo.CodigoBarras,
        PropriedadeEtiqueta.Unidade => conteudo.Unidade,
        PropriedadeEtiqueta.NomeLoja => conteudo.NomeLoja,
        PropriedadeEtiqueta.Logo => "Logo",
        _ => propriedade.Rotulo()
    };

    private static void Aplicar(CaixaEditor caixa, RetanguloMm retangulo)
    {
        caixa.Xmm = (double)retangulo.X;
        caixa.Ymm = (double)retangulo.Y;
        caixa.LarguraMm = (double)retangulo.Largura;
        caixa.AlturaMm = (double)retangulo.Altura;
    }

    private static byte[]? LerLogo(string? base64)
    {
        if (string.IsNullOrWhiteSpace(base64))
            return null;
        try
        {
            return Convert.FromBase64String(base64);
        }
        catch (FormatException)
        {
            return null;
        }
    }
}
