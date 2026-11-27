using System.Collections.ObjectModel;
using AcaiPos.Management.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AcaiPos.Management.ViewModels;

public partial class ItemNotaViewModel : ObservableObject
{
    private readonly NotaFiscalViewModel _nota;
    private readonly ApiGestao _api;
    private readonly SessaoAtual _sessao;
    private readonly INavigationService _navegacao;

    public ItemNotaViewModel(
        NotaFiscalViewModel nota,
        ItemNotaLinha linha,
        ApiGestao api,
        SessaoAtual sessao,
        INavigationService navegacao)
    {
        _nota = nota;
        _api = api;
        _sessao = sessao;
        _navegacao = navegacao;
        Linha = linha;
    }

    public ItemNotaLinha Linha { get; }
    public ObservableCollection<ProdutoBuscaNota> Resultados { get; } = [];
    public string Titulo => Linha.NomeXml;
    public string Codigo => Linha.Codigo;

    [ObservableProperty] private string _busca = string.Empty;
    [ObservableProperty] private string _mensagem = string.Empty;
    [ObservableProperty] private bool _ocupado;
    public ProdutoBuscaNota? Pendente { get; private set; }
    public string AvisoVinculo { get; private set; } = string.Empty;

    [RelayCommand]
    private async Task BuscarAsync()
    {
        Ocupado = true;
        try
        {
            Resultados.Clear();
            var achados = await _api.BuscarProdutosNotaAsync(_sessao, Busca, Linha.CnpjEmitente);
            foreach (var produto in achados)
                Resultados.Add(produto);
            Mensagem = Resultados.Count == 0 ? "Nenhum produto encontrado." : string.Empty;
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

    public bool PrecisaConfirmar(ProdutoBuscaNota produto)
    {
        if (!string.IsNullOrWhiteSpace(produto.CodigoFornecedorVinculado)
            && !string.Equals(produto.CodigoFornecedorVinculado, Linha.Codigo, StringComparison.Ordinal))
        {
            Pendente = produto;
            AvisoVinculo = $"O produto {produto.Nome} já está vinculado ao código {produto.CodigoFornecedorVinculado} deste fornecedor. Deseja substituir o vínculo?";
            return true;
        }

        Linha.Vincular(produto);
        Mensagem = $"{Linha.NomeXml} vinculado a {produto.Nome}.";
        return false;
    }

    public void ConfirmarVinculo()
    {
        if (Pendente is null)
            return;
        Linha.Vincular(Pendente);
        Mensagem = $"{Linha.NomeXml} vinculado a {Pendente.Nome}.";
        Pendente = null;
    }

    [RelayCommand]
    private void Limpar()
    {
        Linha.LimparVinculo();
        Mensagem = "Vínculo removido desta linha.";
    }

    [RelayCommand]
    private void LimparEdicoes()
    {
        Linha.RestaurarXml();
        Busca = string.Empty;
        Resultados.Clear();
        Pendente = null;
        Mensagem = "O item voltou aos valores do XML.";
    }

    [RelayCommand]
    private void Voltar() => _navegacao.ShowNotas(_nota);
}
