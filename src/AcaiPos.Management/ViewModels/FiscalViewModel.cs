using System.Collections.ObjectModel;
using System.Globalization;
using System.Net.Http;
using AcaiPos.Management.Imagens;
using AcaiPos.Management.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AcaiPos.Management.ViewModels;

public partial class FiscalViewModel : ObservableObject
{
    private static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");
    private readonly ApiGestao _api;
    private readonly SessaoAtual _sessao;
    private readonly INavigationService _navigation;

    public FiscalViewModel(ApiGestao api, SessaoAtual sessao, INavigationService navigation)
    {
        _api = api;
        _sessao = sessao;
        _navigation = navigation;
    }

    public ObservableCollection<CrtOpcao> Crts { get; } = [];

    [ObservableProperty]
    private CrtOpcao? _crtSelecionado;

    [ObservableProperty]
    private string _aliquotaPis = "0";

    [ObservableProperty]
    private string _aliquotaCofins = "0";

    [ObservableProperty]
    private string? _mensagem;

    [ObservableProperty]
    private string? _mensagemLogo;

    [ObservableProperty]
    private ImageSource? _previaLogo;

    [ObservableProperty]
    private bool _ocupado;

    private string? _logoPendente;

    [RelayCommand]
    private void Voltar() => _navigation.ShowMain();

    [RelayCommand]
    private async Task CarregarAsync()
    {
        if (Ocupado)
            return;

        Ocupado = true;
        Mensagem = null;
        try
        {
            Aplicar(await _api.ObterFiscalAsync(_sessao));
            await CarregarLogoAsync();
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or InvalidOperationException)
        {
            Mensagem = Falha(ex);
        }
        finally
        {
            Ocupado = false;
        }
    }

    [RelayCommand]
    private async Task SalvarAsync()
    {
        if (Ocupado)
            return;

        if (CrtSelecionado is null)
        {
            Mensagem = "Escolha o CRT.";
            return;
        }

        if (!TentarAliquota(AliquotaPis, out var pis))
        {
            Mensagem = "Alíquota de PIS inválida.";
            return;
        }

        if (!TentarAliquota(AliquotaCofins, out var cofins))
        {
            Mensagem = "Alíquota de COFINS inválida.";
            return;
        }

        Ocupado = true;
        Mensagem = null;
        try
        {
            Aplicar(await _api.SalvarFiscalAsync(_sessao, new FiscalGestao
            {
                Crt = CrtSelecionado.Codigo,
                AliquotaPis = pis,
                AliquotaCofins = cofins
            }));
            Mensagem = "Área fiscal salva. As lojas recebem no próximo catálogo.";
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or InvalidOperationException)
        {
            Mensagem = Falha(ex);
        }
        finally
        {
            Ocupado = false;
        }
    }

    public async Task PrepararLogoAsync(Stream imagem)
    {
        MensagemLogo = null;
        try
        {
            _logoPendente = await RedutorDeImagem.ParaJpegAsync(imagem);
            PreviaLogo = ImagemLogo.DeBase64(_logoPendente);
            MensagemLogo = "Imagem pronta. Salve para gravar na loja.";
        }
        catch (Exception ex) when (ex is InvalidOperationException or HttpRequestException)
        {
            MensagemLogo = ex.Message;
        }
    }

    [RelayCommand]
    private async Task SalvarLogoAsync()
    {
        if (Ocupado)
            return;
        if (string.IsNullOrWhiteSpace(_logoPendente))
        {
            MensagemLogo = "Escolha uma imagem.";
            return;
        }

        await GravarLogoAsync(_logoPendente, "Logo salva na loja.");
    }

    [RelayCommand]
    private Task RemoverLogoAsync() => GravarLogoAsync(null, "Logo removida da loja.");

    private async Task CarregarLogoAsync()
    {
        var logo = await _api.ObterLogoAsync(_sessao);
        _logoPendente = logo.Logo;
        PreviaLogo = ImagemLogo.DeBase64(logo.Logo);
    }

    private async Task GravarLogoAsync(string? logo, string sucesso)
    {
        if (Ocupado)
            return;

        Ocupado = true;
        MensagemLogo = null;
        try
        {
            var gravada = await _api.SalvarLogoAsync(_sessao, logo);
            _logoPendente = gravada.Logo;
            PreviaLogo = ImagemLogo.DeBase64(gravada.Logo);
            ImagemLogo.Guardar(gravada.Logo);
            MensagemLogo = sucesso;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or InvalidOperationException)
        {
            MensagemLogo = Falha(ex);
        }
        finally
        {
            Ocupado = false;
        }
    }

    private void Aplicar(FiscalGestao fiscal)
    {
        Crts.Clear();
        foreach (var item in fiscal.Crts)
            Crts.Add(item);
        CrtSelecionado = Crts.FirstOrDefault(item => item.Codigo == fiscal.Crt) ?? Crts.FirstOrDefault();
        AliquotaPis = fiscal.AliquotaPis.ToString("0.####", PtBr);
        AliquotaCofins = fiscal.AliquotaCofins.ToString("0.####", PtBr);
    }

    private static bool TentarAliquota(string? texto, out decimal valor)
    {
        valor = 0;
        if (string.IsNullOrWhiteSpace(texto))
            return true;
        return decimal.TryParse(texto.Trim(), NumberStyles.Number, PtBr, out valor) && valor >= 0;
    }

    private static string Falha(Exception ex)
        => ex is HttpRequestException or TaskCanceledException
            ? "Não foi possível falar com a API."
            : ex.Message;
}
