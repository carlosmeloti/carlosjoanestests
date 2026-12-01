using System.Collections.ObjectModel;
using System.Globalization;
using AcaiPos.Management.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AcaiPos.Management.ViewModels;

public partial class NotaFiscalViewModel : ObservableObject
{
    private static readonly CultureInfo Cultura = CultureInfo.GetCultureInfo("pt-BR");
    private readonly SessaoAtual _sessao;
    private readonly ApiGestao _api;
    private readonly INavigationService _navegacao;
    private string? _xml;

    public NotaFiscalViewModel(SessaoAtual sessao, ApiGestao api, INavigationService navegacao)
    {
        _sessao = sessao;
        _api = api;
        _navegacao = navegacao;
    }

    private const int PaginaMinima = 4;
    private int _pagina;
    private int _tamanhoPagina = 8;

    public ObservableCollection<ItemNotaLinha> Itens { get; } = [];
    public ObservableCollection<ItemNotaLinha> PaginaItens { get; } = [];

    [ObservableProperty] private string _numero = "—";
    [ObservableProperty] private string _serie = "—";
    [ObservableProperty] private string _chave = "Nenhuma nota aberta";
    [ObservableProperty] private string _emissao = "—";
    [ObservableProperty] private string _total = "—";
    [ObservableProperty] private string _emitente = "—";
    [ObservableProperty] private string _emitenteCnpj = "—";
    [ObservableProperty] private string _destinatario = "—";
    [ObservableProperty] private string _destinatarioDocumento = "—";
    [ObservableProperty] private string _situacao = "Aguardando arquivo";
    [ObservableProperty] private Color _statusCor = Color.FromArgb("#E0A045");
    [ObservableProperty] private string _mensagem = string.Empty;
    [ObservableProperty] private bool _podeConfirmar;
    [ObservableProperty] private bool _podeCancelar;
    [ObservableProperty] private bool _temNota;
    [ObservableProperty] private EmitentePreviaNota? _emitenteAtual;
    [ObservableProperty] private bool _fornecedorCadastrado;
    [ObservableProperty] private Guid? _entradaId;
    [ObservableProperty] private ItemNotaLinha? _itemSelecionado;
    [ObservableProperty] private string _textoPagina = "Nenhum item";
    [ObservableProperty] private bool _podeAnterior;
    [ObservableProperty] private bool _podeProxima;
    [ObservableProperty] private bool _ocupado;
    [ObservableProperty] private bool _gerarEanSemGtin;
    [ObservableProperty] private string _textoEanPadrao = "O padrão desta loja é EAN-13.";

    public string PerguntaRecebimento => $"Confirmar o recebimento da nota {Numero}?";
    public string PerguntaCancelamento => $"Cancelar o recebimento da nota {Numero}?";

    [RelayCommand]
    private async Task AbrirAsync()
    {
        try
        {
            var arquivo = await FilePicker.Default.PickAsync(new PickOptions
            {
                PickerTitle = "XML da NFe",
                FileTypes = new FilePickerFileType(new Dictionary<DevicePlatform, IEnumerable<string>>
                {
                    { DevicePlatform.WinUI, [".xml"] }
                })
            });
            if (arquivo is null)
                return;

            await using var fluxo = await arquivo.OpenReadAsync();
            using var leitor = new StreamReader(fluxo);
            _xml = await leitor.ReadToEndAsync();
            Ocupado = true;
            try
            {
                await CarregarPreviaAsync();
            }
            finally
            {
                Ocupado = false;
            }
        }
        catch (Exception ex)
        {
            Mensagem = ex.Message;
        }
    }

    [RelayCommand]
    private async Task ConfirmarAsync()
    {
        if (_xml is null || !PodeConfirmar)
            return;
        Ocupado = true;
        try
        {
            var corpo = new
            {
                xml = _xml,
                gerarEanSemGtin = GerarEanSemGtin,
                itens = Itens.Select(item => item.ParaConfirmacao()).ToList()
            };
            var resposta = await _api.ConfirmarNotaAsync(_sessao, corpo);
            Mensagem = resposta.Mensagem;
            await CarregarPreviaAsync();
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

    public async Task CarregarEanPadraoAsync()
    {
        try
        {
            var fiscal = await _api.ObterFiscalAsync(_sessao);
            TextoEanPadrao = fiscal.EanPadrao == 8
                ? "O padrão desta loja é EAN-8."
                : "O padrão desta loja é EAN-13.";
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or InvalidOperationException)
        {
            TextoEanPadrao = "O padrão desta loja é EAN-13.";
        }
    }

    [RelayCommand]
    private async Task CancelarAsync()
    {
        if (EntradaId is not Guid id || !PodeCancelar)
            return;
        Ocupado = true;
        try
        {
            var resposta = await _api.CancelarNotaAsync(_sessao, id);
            Mensagem = resposta.Mensagem;
            await CarregarPreviaAsync();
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
    private void Editar(ItemNotaLinha? linha)
    {
        if (linha is null || !TemNota)
            return;
        Selecionar(linha);
        if (linha.Duplicado)
        {
            Mensagem = "Não é possível editar um item duplicado.";
            return;
        }

        _navegacao.ShowItemNota(this, linha);
    }

    [RelayCommand]
    private void Selecionar(ItemNotaLinha? linha)
    {
        if (linha is null || !Itens.Contains(linha))
            return;
        MarcarSelecao(linha);
    }

    [RelayCommand]
    private void Anterior() => IrParaPagina(_pagina - 1);

    [RelayCommand]
    private void Proxima() => IrParaPagina(_pagina + 1);

    public void MoverSelecao(int delta)
    {
        if (Itens.Count == 0 || delta == 0)
            return;
        var indice = ItemSelecionado is null ? -1 : Itens.IndexOf(ItemSelecionado);
        if (indice < 0)
            indice = delta > 0 ? -1 : Itens.Count;
        var destino = Math.Clamp(indice + delta, 0, Itens.Count - 1);
        MarcarSelecao(Itens[destino]);
    }

    public void DefinirTamanhoPagina(int tamanho)
    {
        tamanho = Math.Max(PaginaMinima, tamanho);
        if (tamanho == _tamanhoPagina)
            return;
        _tamanhoPagina = tamanho;
        if (ItemSelecionado is not null)
            MarcarSelecao(ItemSelecionado, forcarPagina: true);
        else
            MontarPagina();
    }

    [RelayCommand]
    private void VerEmitente()
    {
        if (!TemNota || EmitenteAtual is null)
            return;
        _navegacao.ShowEmitente(this);
    }

    [RelayCommand]
    private void Voltar() => _navegacao.ShowMain();

    public void Reexibir() => _navegacao.ShowNotas(this);

    private async Task CarregarPreviaAsync()
    {
        if (_xml is null)
            return;
        var previa = await _api.PreviaNotaAsync(_sessao, _xml);
        EntradaId = previa.EntradaId;
        Numero = string.IsNullOrWhiteSpace(previa.Numero) ? "—" : previa.Numero;
        Serie = string.IsNullOrWhiteSpace(previa.Serie) ? "—" : previa.Serie;
        Chave = previa.Chave;
        Emissao = previa.Emissao.ToLocalTime().ToString("dd/MM/yyyy HH:mm", Cultura);
        Total = previa.Total.ToString("C", Cultura);
        Emitente = string.IsNullOrWhiteSpace(previa.EmitenteNome) ? "—" : previa.EmitenteNome;
        EmitenteCnpj = FormatarDocumento(previa.EmitenteCnpj);
        EmitenteAtual = previa.Emitente;
        FornecedorCadastrado = previa.FornecedorCadastrado;
        Destinatario = string.IsNullOrWhiteSpace(previa.DestinatarioNome) ? "—" : previa.DestinatarioNome;
        DestinatarioDocumento = FormatarDocumento(previa.DestinatarioDocumento);
        PodeConfirmar = previa.PodeConfirmar;
        PodeCancelar = previa.PodeCancelar;
        TemNota = true;
        Situacao = previa.Situacao switch
        {
            "Recebida" => "Nota recebida",
            "DestinatarioDiferente" => "Destinatário não permitido",
            _ => "Aguardando recebimento"
        };
        StatusCor = previa.Situacao switch
        {
            "Recebida" => Color.FromArgb("#E0A045"),
            "DestinatarioDiferente" => Color.FromArgb("#D4583B"),
            _ => Color.FromArgb("#2F9E7A")
        };
        if (!string.IsNullOrWhiteSpace(previa.Mensagem))
            Mensagem = previa.Mensagem;
        var markup = await LerMarkupAsync();
        Itens.Clear();
        foreach (var item in previa.Itens)
        {
            var linha = ItemNotaLinha.DaPrevia(item, previa.EmitenteCnpj);
            linha.AplicarMarkup(markup, item.CustoUnitario);
            Itens.Add(linha);
        }
        ItemSelecionado = null;
        _pagina = 0;
        if (Itens.Count > 0)
            MarcarSelecao(Itens[0]);
        else
            MontarPagina();
        OnPropertyChanged(nameof(PerguntaRecebimento));
        OnPropertyChanged(nameof(PerguntaCancelamento));
    }

    private async Task<decimal?> LerMarkupAsync()
    {
        try
        {
            var fiscal = await _api.ObterFiscalAsync(_sessao);
            if (!fiscal.MarkupAtivo || fiscal.Markup is not decimal valor || valor <= 0)
                return null;
            return decimal.Round(valor, 2, MidpointRounding.AwayFromZero);
        }
        catch (Exception)
        {
            return null;
        }
    }

    private void IrParaPagina(int pagina)
    {
        if (Itens.Count == 0)
            return;
        var total = TotalPaginas();
        var destino = Math.Clamp(pagina, 0, total - 1);
        if (destino == _pagina)
            return;
        MarcarSelecao(Itens[destino * _tamanhoPagina]);
    }

    private void MarcarSelecao(ItemNotaLinha linha, bool forcarPagina = false)
    {
        foreach (var item in Itens)
            item.Selecionado = ReferenceEquals(item, linha);
        ItemSelecionado = linha;
        var indice = Math.Max(0, Itens.IndexOf(linha));
        var pagina = indice / _tamanhoPagina;
        var esperado = Math.Min(_tamanhoPagina, Itens.Count - (pagina * _tamanhoPagina));
        if (forcarPagina || pagina != _pagina || PaginaItens.Count != esperado)
        {
            _pagina = pagina;
            MontarPagina();
        }
    }

    private void MontarPagina()
    {
        PaginaItens.Clear();
        if (Itens.Count == 0)
        {
            TextoPagina = "Nenhum item";
            PodeAnterior = false;
            PodeProxima = false;
            return;
        }

        var inicio = _pagina * _tamanhoPagina;
        foreach (var item in Itens.Skip(inicio).Take(_tamanhoPagina))
            PaginaItens.Add(item);
        var fim = inicio + PaginaItens.Count;
        TextoPagina = $"Página {_pagina + 1} de {TotalPaginas()} · {inicio + 1}–{fim} de {Itens.Count}";
        PodeAnterior = _pagina > 0;
        PodeProxima = fim < Itens.Count;
    }

    private int TotalPaginas()
        => Math.Max(1, (int)Math.Ceiling(Itens.Count / (double)_tamanhoPagina));

    private static string FormatarDocumento(string documento)
    {
        var digitos = new string((documento ?? string.Empty).Where(char.IsDigit).ToArray());
        if (digitos.Length == 14)
            return $"{digitos[..2]}.{digitos[2..5]}.{digitos[5..8]}/{digitos[8..12]}-{digitos[12..]}";
        return string.IsNullOrWhiteSpace(documento) ? "—" : documento;
    }
}

public partial class ItemNotaLinha : ObservableObject
{
    private static readonly CultureInfo Cultura = CultureInfo.GetCultureInfo("pt-BR");

    public int Numero { get; private set; }
    public string Codigo { get; private set; } = string.Empty;
    public string CnpjEmitente { get; private set; } = string.Empty;
    public string NomeXml { get; private set; } = string.Empty;
    public string UnidadeXml { get; private set; } = "UN";
    public string BarrasXml { get; private set; } = string.Empty;
    public string NcmXml { get; private set; } = string.Empty;
    public string CestXml { get; private set; } = string.Empty;
    public string OrigemXml { get; private set; } = "0";
    public bool Duplicado { get; private set; }
    public bool PodeEditar => !Duplicado;
    public string ResumoIcms { get; private set; } = "—";
    public string ResumoIpi { get; private set; } = "—";
    public string ResumoPis { get; private set; } = "—";
    public string ResumoCofins { get; private set; } = "—";

    [ObservableProperty] private string _nome = string.Empty;
    [ObservableProperty] private string _unidade = "UN";
    [ObservableProperty] private string _barras = string.Empty;
    [ObservableProperty] private string _ncm = string.Empty;
    [ObservableProperty] private string _cest = string.Empty;
    [ObservableProperty] private string _origem = "0";
    [ObservableProperty] private string _referencia = string.Empty;
    [ObservableProperty] private bool _fracionado;
    [ObservableProperty] private string _quantidade = string.Empty;
    [ObservableProperty] private string _custo = string.Empty;
    [ObservableProperty] private string _precoVenda = string.Empty;
    [ObservableProperty] private bool _atualizarPreco;
    [ObservableProperty] private bool _atualizarCusto = true;
    [ObservableProperty] private bool _receber = true;
    [ObservableProperty] private Guid? _productId;
    [ObservableProperty] private string? _produtoNome;
    [ObservableProperty] private string _situacao = "Sem cadastro";
    [ObservableProperty] private string _precoAtual = "Sem preço nesta loja";
    [ObservableProperty] private bool _selecionado;
    [ObservableProperty] private string _avisoMarkup = string.Empty;

    private string _referenciaXml = string.Empty;
    private bool _fracionadoXml;
    private string _quantidadeXml = string.Empty;
    private string _custoXml = string.Empty;
    private string _precoVendaXml = string.Empty;
    private bool _atualizarPrecoXml;
    private bool _atualizarCustoXml = true;
    private Guid? _productIdXml;
    private string? _produtoNomeXml;
    private string _situacaoXml = "Sem cadastro";
    private string _precoAtualXml = "Sem preço nesta loja";

    public string NcmGrade => string.IsNullOrWhiteSpace(Ncm) ? "—" : Ncm;
    public string Gtin => string.IsNullOrWhiteSpace(Barras) || Barras.Trim().Equals("SEM GTIN", StringComparison.OrdinalIgnoreCase)
        ? "Sem GTIN"
        : Barras.Trim();

    public bool CadastroTravado => ProductId is not null;
    public bool PodeEditarCadastro => !CadastroTravado;

    partial void OnProductIdChanged(Guid? value)
    {
        OnPropertyChanged(nameof(CadastroTravado));
        OnPropertyChanged(nameof(PodeEditarCadastro));
    }

    partial void OnNcmChanged(string value) => OnPropertyChanged(nameof(NcmGrade));

    partial void OnBarrasChanged(string value) => OnPropertyChanged(nameof(Gtin));

    public static ItemNotaLinha DaPrevia(ItemPreviaNota item, string cnpjEmitente)
    {
        var linha = new ItemNotaLinha
        {
            Numero = item.Numero,
            Codigo = item.Codigo,
            CnpjEmitente = cnpjEmitente,
            NomeXml = item.Descricao,
            UnidadeXml = string.IsNullOrWhiteSpace(item.Unidade) ? "UN" : item.Unidade,
            BarrasXml = Digitos(item.CodigoBarras),
            NcmXml = Digitos(item.Ncm),
            CestXml = Digitos(item.Cest),
            OrigemXml = Digitos(item.Origem.ToString(Cultura)),
            Duplicado = item.Duplicado,
            Nome = item.Descricao,
            Unidade = string.IsNullOrWhiteSpace(item.Unidade) ? "UN" : item.Unidade,
            Barras = Digitos(item.CodigoBarras),
            Ncm = Digitos(item.Ncm),
            Cest = Digitos(item.Cest),
            Origem = Digitos(item.Origem.ToString(Cultura)),
            Referencia = item.Codigo,
            Fracionado = item.Fracionado,
            Quantidade = item.Quantidade.ToString("0.###", Cultura),
            Custo = item.CustoUnitario.ToString("N2", Cultura),
            PrecoVenda = item.PrecoVendaLoja?.ToString("N2", Cultura) ?? string.Empty,
            AtualizarPreco = item.ProductId is null,
            AtualizarCusto = true,
            Receber = item.Receber,
            ProductId = item.ProductId,
            ProdutoNome = item.ProdutoNome,
            Situacao = TextoSituacao(item.Situacao),
            PrecoAtual = item.PrecoVendaLoja is decimal preco ? preco.ToString("C", Cultura) : "Sem preço nesta loja",
            ResumoIcms = Resumo(item.Icms),
            ResumoIpi = Resumo(item.Ipi),
            ResumoPis = Resumo(item.Pis),
            ResumoCofins = Resumo(item.Cofins)
        };
        if (string.IsNullOrWhiteSpace(linha.OrigemXml))
        {
            linha.OrigemXml = "0";
            linha.Origem = "0";
        }
        linha.GuardarOrigem();
        return linha;
    }

    public void AplicarMarkup(decimal? markup, decimal custoUnitario)
    {
        if (markup is not decimal fator || fator <= 0 || custoUnitario <= 0)
            return;

        var venda = decimal.Round(custoUnitario * fator, 2, MidpointRounding.AwayFromZero);
        if (venda <= 0)
            return;
        PrecoVenda = venda.ToString("N2", Cultura);
        AtualizarPreco = true;
        AvisoMarkup = "Calculado por vUnCom × markup. O valor pode ser alterado.";
        GuardarOrigem();
    }

    public void RestaurarXml()
    {
        Nome = NomeXml;
        Unidade = UnidadeXml;
        Referencia = _referenciaXml;
        Fracionado = _fracionadoXml;
        Barras = BarrasXml;
        Ncm = NcmXml;
        Cest = CestXml;
        Origem = OrigemXml;
        Quantidade = _quantidadeXml;
        Custo = _custoXml;
        PrecoVenda = _precoVendaXml;
        AtualizarPreco = _atualizarPrecoXml;
        AtualizarCusto = _atualizarCustoXml;
        ProductId = _productIdXml;
        ProdutoNome = _produtoNomeXml;
        Situacao = _situacaoXml;
        PrecoAtual = _precoAtualXml;
    }

    private void GuardarOrigem()
    {
        _referenciaXml = Referencia;
        _fracionadoXml = Fracionado;
        _quantidadeXml = Quantidade;
        _custoXml = Custo;
        _precoVendaXml = PrecoVenda;
        _atualizarPrecoXml = AtualizarPreco;
        _atualizarCustoXml = AtualizarCusto;
        _productIdXml = ProductId;
        _produtoNomeXml = ProdutoNome;
        _situacaoXml = Situacao;
        _precoAtualXml = PrecoAtual;
    }

    public void Vincular(ProdutoBuscaNota produto)
    {
        ProductId = produto.Id;
        ProdutoNome = produto.Nome;
        Situacao = "Vinculado";
        PrecoAtual = produto.PrecoVenda > 0 ? produto.PrecoVenda.ToString("C", Cultura) : "Sem preço nesta loja";
        if (string.IsNullOrWhiteSpace(PrecoVenda) && produto.PrecoVenda > 0)
            PrecoVenda = produto.PrecoVenda.ToString("N2", Cultura);
        AtualizarPreco = false;
    }

    public void LimparVinculo()
    {
        ProductId = null;
        ProdutoNome = null;
        Situacao = "Sem cadastro";
        Nome = NomeXml;
        Unidade = UnidadeXml;
        Barras = BarrasXml;
        Ncm = NcmXml;
        Cest = CestXml;
        Origem = OrigemXml;
        AtualizarPreco = true;
    }

    public object ParaConfirmacao()
    {
        if (!Tentar(Quantidade, out var quantidade) || quantidade <= 0)
            throw new InvalidOperationException($"Item {Codigo}: informe a quantidade.");
        if (!Tentar(Custo, out var custo) || custo < 0)
            throw new InvalidOperationException($"Item {Codigo}: informe o custo.");
        decimal? preco = null;
        if (Tentar(PrecoVenda, out var precoLido))
            preco = precoLido;
        if (Receber && ProductId is null && (preco is null || preco <= 0))
            throw new InvalidOperationException($"Item {Codigo}: informe o preço de venda.");
        if (Receber && AtualizarPreco && (preco is null || preco <= 0))
            throw new InvalidOperationException($"Item {Codigo}: informe o preço de venda.");
        if (!int.TryParse(Origem, NumberStyles.Integer, Cultura, out var origem))
            origem = 0;

        return new
        {
            numero = Numero,
            receber = Receber,
            quantidade,
            custoUnitario = custo,
            precoVenda = preco,
            atualizarPreco = AtualizarPreco,
            atualizarCusto = AtualizarCusto,
            productId = ProductId,
            nome = Nome,
            unidade = Unidade,
            codigoBarras = string.IsNullOrWhiteSpace(Barras) ? null : Barras.Trim(),
            ncm = Ncm,
            cest = string.IsNullOrWhiteSpace(Cest) ? null : Cest.Trim(),
            origem,
            referencia = Referencia
        };
    }

    private static string Digitos(string? texto)
        => new string((texto ?? string.Empty).Where(char.IsDigit).ToArray());

    private static bool Tentar(string texto, out decimal valor)
        => decimal.TryParse(texto, NumberStyles.Number, Cultura, out valor)
            || decimal.TryParse(texto, NumberStyles.Number, CultureInfo.InvariantCulture, out valor);

    private static string TextoSituacao(string situacao) => situacao switch
    {
        "Encontrado" => "No cadastro",
        "Vinculado" => "Vinculado",
        "Duplicado" => "Repetido",
        _ => "Sem cadastro"
    };

    private static string Resumo(ImpostoPreviaNota imposto)
    {
        var cst = string.IsNullOrWhiteSpace(imposto.Cst) ? "—" : imposto.Cst;
        return $"CST {cst} · base {imposto.Base.ToString("N2", Cultura)} · alíquota {imposto.Aliquota.ToString("N2", Cultura)}% · valor {imposto.Valor.ToString("N2", Cultura)}";
    }
}
