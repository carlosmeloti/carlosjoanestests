using AcaiPos.Application.Abstractions;
using AcaiPos.Domain.Common;
using AcaiPos.Domain.Entities;
using AcaiPos.Domain.Enums;

namespace AcaiPos.Application.Services;

public sealed record ExibicaoVenda(bool BlocosProdutos, bool Categorias);

public sealed record LayoutBlocos(PosicaoFotoBloco Posicao, int PorLinha);

public sealed record SeletorCupomFiscal(bool Exibir, bool Ligado);

public sealed class ConfiguracaoService
{
    private readonly IPosDbContext _db;

    public ConfiguracaoService(IPosDbContext db)
    {
        _db = db;
    }

    public Task<ModoInterface> ObterModoInterfaceAsync()
    {
        var config = _db.Configuracoes.FirstOrDefault(item => item.DeletedAt == null);
        return Task.FromResult(config?.ModoInterface ?? ModoInterface.Touchscreen);
    }

    public async Task DefinirModoInterfaceAsync(ModoInterface modo, CancellationToken cancellationToken = default)
    {
        if (!Enum.IsDefined(modo))
            throw new DomainException("Modo de interface inválido.");

        var config = ObterOuCriar();
        config.DefinirModoInterface(modo);
        await _db.SaveChangesAsync(cancellationToken);
    }

    public Task<ExibicaoVenda> ObterExibicaoVendaAsync()
    {
        var config = _db.Configuracoes.FirstOrDefault(item => item.DeletedAt == null);
        return Task.FromResult(new ExibicaoVenda(
            config?.ExibirBlocosProdutos ?? true,
            config?.ExibirCategorias ?? true));
    }

    public async Task DefinirExibicaoVendaAsync(
        bool blocosProdutos,
        bool categorias,
        CancellationToken cancellationToken = default)
    {
        var config = ObterOuCriar();
        config.DefinirExibicaoVenda(blocosProdutos, categorias);
        await _db.SaveChangesAsync(cancellationToken);
    }

    public Task<LayoutBlocos> ObterLayoutBlocosAsync()
    {
        var config = _db.Configuracoes.FirstOrDefault(item => item.DeletedAt == null);
        var porLinha = config?.BlocosPorLinha ?? 4;
        if (porLinha < 1 || porLinha > 8)
            porLinha = 4;
        var posicao = config?.PosicaoFotoBloco ?? PosicaoFotoBloco.Acima;
        if (!Enum.IsDefined(posicao))
            posicao = PosicaoFotoBloco.Acima;
        if (posicao == PosicaoFotoBloco.Acima && config?.BlocosHorizontais == true)
            posicao = PosicaoFotoBloco.Esquerda;
        return Task.FromResult(new LayoutBlocos(posicao, porLinha));
    }

    public async Task DefinirLayoutBlocosAsync(
        PosicaoFotoBloco posicao,
        int porLinha,
        CancellationToken cancellationToken = default)
    {
        var config = ObterOuCriar();
        config.DefinirLayoutBlocos(posicao, porLinha);
        await _db.SaveChangesAsync(cancellationToken);
    }

    public Task<bool> ObterPessoasEmLinhasAsync()
    {
        var config = _db.Configuracoes.FirstOrDefault(item => item.DeletedAt == null);
        return Task.FromResult(config?.ExibirPessoasEmLinhas ?? false);
    }

    public async Task DefinirPessoasEmLinhasAsync(bool linhas, CancellationToken cancellationToken = default)
    {
        var config = ObterOuCriar();
        config.DefinirPessoasEmLinhas(linhas);
        await _db.SaveChangesAsync(cancellationToken);
    }

    public Task<bool> ObterCarrinhoEmGradeAsync()
    {
        var config = _db.Configuracoes.FirstOrDefault(item => item.DeletedAt == null);
        return Task.FromResult(config?.CarrinhoEmGrade ?? false);
    }

    public async Task DefinirCarrinhoEmGradeAsync(bool grade, CancellationToken cancellationToken = default)
    {
        var config = ObterOuCriar();
        config.DefinirCarrinhoEmGrade(grade);
        await _db.SaveChangesAsync(cancellationToken);
    }

    public Task<SeletorCupomFiscal> ObterSeletorCupomFiscalAsync()
    {
        var config = _db.Configuracoes.FirstOrDefault(item => item.DeletedAt == null);
        return Task.FromResult(new SeletorCupomFiscal(
            config?.ExibirSeletorCupomFiscal ?? true,
            config?.CupomFiscalLigado ?? false));
    }

    public async Task DefinirSeletorCupomFiscalAsync(
        bool exibir,
        bool ligado,
        CancellationToken cancellationToken = default)
    {
        var config = ObterOuCriar();
        config.DefinirSeletorCupomFiscal(exibir, ligado);
        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task DefinirEnderecoHubAsync(string? endereco, CancellationToken cancellationToken = default)
    {
        var config = ObterOuCriar();
        config.DefinirEnderecoHub(endereco);
        await _db.SaveChangesAsync(cancellationToken);
    }

    public Task<(bool Preco, bool Desconto)> ObterPrecoDescontoItemAsync()
    {
        var config = _db.Configuracoes.FirstOrDefault(item => item.DeletedAt == null);
        return Task.FromResult((
            config?.PermitirPrecoItem ?? true,
            config?.PermitirDescontoItem ?? true));
    }

    public async Task DefinirPrecoDescontoItemAsync(
        bool preco,
        bool desconto,
        CancellationToken cancellationToken = default)
    {
        var config = ObterOuCriar();
        config.DefinirPrecoDescontoItem(preco, desconto);
        await _db.SaveChangesAsync(cancellationToken);
    }

    public Task<bool> ObterModoDeliveryAsync()
    {
        var config = _db.Configuracoes.FirstOrDefault(item => item.DeletedAt == null);
        return Task.FromResult(config?.ModoDelivery ?? false);
    }

    public async Task DefinirModoDeliveryAsync(bool ligado, CancellationToken cancellationToken = default)
    {
        var config = ObterOuCriar();
        config.DefinirModoDelivery(ligado);
        await _db.SaveChangesAsync(cancellationToken);
    }

    public Task<bool?> ObterExibirCashbackAsync()
    {
        var config = _db.Configuracoes.FirstOrDefault(item => item.DeletedAt == null);
        return Task.FromResult(config?.ExibirCashback);
    }

    public async Task DefinirExibirCashbackAsync(bool exibir, CancellationToken cancellationToken = default)
    {
        var config = ObterOuCriar();
        config.DefinirExibirCashback(exibir);
        await _db.SaveChangesAsync(cancellationToken);
    }

    public Task<bool> ObterImprimirGuiaEntregaAsync()
    {
        var config = _db.Configuracoes.FirstOrDefault(item => item.DeletedAt == null);
        return Task.FromResult(config?.ImprimirGuiaEntrega ?? false);
    }

    public async Task DefinirImprimirGuiaEntregaAsync(bool imprimir, CancellationToken cancellationToken = default)
    {
        var config = ObterOuCriar();
        config.DefinirImprimirGuiaEntrega(imprimir);
        await _db.SaveChangesAsync(cancellationToken);
    }

    public Task<bool> ObterAtualizarGradePedidosAsync()
    {
        var config = _db.Configuracoes.FirstOrDefault(item => item.DeletedAt == null);
        return Task.FromResult(config?.AtualizarGradePedidos ?? true);
    }

    public async Task DefinirAtualizarGradePedidosAsync(bool atualizar, CancellationToken cancellationToken = default)
    {
        var config = ObterOuCriar();
        config.DefinirAtualizarGradePedidos(atualizar);
        await _db.SaveChangesAsync(cancellationToken);
    }

    public Task<StatusPedido?> ObterAlteracaoPedidoAsync()
    {
        var config = _db.Configuracoes.FirstOrDefault(item => item.DeletedAt == null);
        return Task.FromResult(Pedido.CorteAlteracao(config?.AlteracaoPedidoApartirDe));
    }

    public async Task DefinirAlteracaoPedidoAsync(StatusPedido? apartirDe, CancellationToken cancellationToken = default)
    {
        var config = ObterOuCriar();
        config.DefinirAlteracaoPedido(apartirDe);
        await _db.SaveChangesAsync(cancellationToken);
    }

    public Task<string> ObterEnderecoHubAsync()
    {
        var config = _db.Configuracoes.FirstOrDefault(item => item.DeletedAt == null);
        return Task.FromResult(config?.EnderecoHub ?? string.Empty);
    }

    public Task<DadosFiscaisProduto> ObterPadraoFiscalProdutoAsync()
    {
        var config = _db.Configuracoes.FirstOrDefault(item => item.DeletedAt == null);
        return Task.FromResult(config?.LerPadraoFiscalProduto() ?? DadosFiscaisProduto.Padrao);
    }

    public async Task<DadosFiscaisProduto> DefinirPadraoFiscalProdutoAsync(
        string? ncm,
        string? cfop,
        int origem,
        string? csosn,
        string? cest,
        string? pisCst,
        string? cofinsCst,
        string? ibsCbsCst,
        string? cClassTrib,
        string? icmsCst = null,
        decimal aliquotaIcms = 0,
        CancellationToken cancellationToken = default)
    {
        var config = ObterOuCriar();
        var dados = config.DefinirPadraoFiscalProduto(ncm, cfop, origem, csosn, cest, pisCst, cofinsCst, ibsCbsCst, cClassTrib, icmsCst, aliquotaIcms);
        await _db.SaveChangesAsync(cancellationToken);
        return dados;
    }

    private Configuracao ObterOuCriar()
    {
        var config = _db.Configuracoes.FirstOrDefault(item => item.DeletedAt == null);
        if (config is not null)
            return config;

        config = Configuracao.Criar();
        _db.Add(config);
        return config;
    }
}
