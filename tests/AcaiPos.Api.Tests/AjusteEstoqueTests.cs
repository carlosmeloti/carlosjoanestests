using AcaiPos.Application.Models;
using AcaiPos.Application.Services;
using AcaiPos.Application.Sync;
using AcaiPos.Domain.Common;
using AcaiPos.Domain.Entities;
using AcaiPos.Domain.Enums;
using AcaiPos.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace AcaiPos.Api.Tests;

public class AjusteEstoqueTests
{
    [Fact]
    public async Task Entrada_Depois_Da_Zeragem_Termina_Em_2_E_Aponta_A_Manual()
    {
        await using var cenario = await CenarioAsync(-5m);

        var saldos = await cenario.Servico.AjustarEstoqueAsync(cenario.Pedido(StockMovementType.Entry, 2m, zerar: true, "Compra", "Nota"));

        Assert.Equal(2m, saldos[cenario.ProdutoId]);
        var movimentos = cenario.Db.StockMovements.Where(item => item.ProductId == cenario.ProdutoId).ToList();
        var zeragem = Assert.Single(movimentos, item => item.Type == StockMovementType.Adjustment);
        var manual = Assert.Single(movimentos, item => item.Type == StockMovementType.Entry);
        Assert.Equal(5m, zeragem.Quantity);
        Assert.Equal(StockMovement.MotivoZeragem, zeragem.Reason);
        Assert.Equal(manual.Id, zeragem.MovimentoManualId);
        Assert.NotNull(zeragem.OperacaoId);
        Assert.Equal(zeragem.OperacaoId, manual.OperacaoId);
        Assert.Equal(2m, manual.Quantity);
        Assert.Equal("Compra", manual.Reason);
        Assert.Equal("Nota", manual.Observacao);
        Assert.Null(manual.MovimentoManualId);
        Assert.Equal(2m, cenario.Db.Products.Single(item => item.Id == cenario.ProdutoId).StockQuantity);
    }

    [Fact]
    public async Task Saida_Com_Saldo_Positivo_Nao_Gera_Zeragem()
    {
        await using var cenario = await CenarioAsync(10m);

        var saldos = await cenario.Servico.AjustarEstoqueAsync(cenario.Pedido(StockMovementType.Exit, 3m, zerar: true, "Quebra", null));

        Assert.Equal(7m, saldos[cenario.ProdutoId]);
        var movimento = Assert.Single(cenario.Db.StockMovements.Where(item => item.ProductId == cenario.ProdutoId));
        Assert.Equal(StockMovementType.Exit, movimento.Type);
        Assert.Equal(-3m, movimento.Quantity);
        Assert.Equal(7m, movimento.ResultingQuantity);
        Assert.Null(movimento.MovimentoManualId);
        Assert.NotNull(movimento.OperacaoId);
        Assert.Equal(7m, cenario.Db.Products.Single(item => item.Id == cenario.ProdutoId).StockQuantity);
    }

    [Fact]
    public async Task Saida_Que_Ficaria_Negativa_Nao_Grava()
    {
        await using var cenario = await CenarioAsync(4m);

        var erro = await Assert.ThrowsAsync<DomainException>(() =>
            cenario.Servico.AjustarEstoqueAsync(cenario.Pedido(StockMovementType.Exit, 5m, zerar: false, "Perda", null)));

        Assert.Contains("insuficiente", erro.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(cenario.Db.StockMovements);
        Assert.Equal(4m, cenario.Db.Products.Single(item => item.Id == cenario.ProdutoId).StockQuantity);
    }

    [Fact]
    public async Task Saida_Depois_Da_Zeragem_Que_Ficaria_Negativa_Nao_Grava()
    {
        await using var cenario = await CenarioAsync(-5m);

        var erro = await Assert.ThrowsAsync<DomainException>(() =>
            cenario.Servico.AjustarEstoqueAsync(cenario.Pedido(StockMovementType.Exit, 2m, zerar: true, "Perda", null)));

        Assert.Contains("insuficiente", erro.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(cenario.Db.StockMovements);
        Assert.Equal(-5m, cenario.Db.Products.Single(item => item.Id == cenario.ProdutoId).StockQuantity);
    }

    [Fact]
    public async Task Consulta_Lista_A_Entrada_E_Omite_A_Zeragem()
    {
        await using var cenario = await CenarioAsync(-5m);
        await cenario.Servico.AjustarEstoqueAsync(cenario.Pedido(StockMovementType.Entry, 2m, zerar: true, "Compra", "Nota"));

        var hoje = DateTime.Today;
        var entradas = await cenario.Servico.ConsultarAjustesAsync(hoje, hoje, StockMovementType.Entry);
        var saidas = await cenario.Servico.ConsultarAjustesAsync(hoje, hoje, StockMovementType.Exit);

        var consulta = Assert.Single(entradas);
        Assert.Empty(saidas);
        Assert.Equal("Compra", consulta.Motivo);
        Assert.Equal("Nota", consulta.Observacao);
        Assert.Equal(1, consulta.QuantidadeItens);

        var relatorio = await cenario.Servico.ObterAjusteAsync(consulta.Id);
        Assert.NotNull(relatorio);
        Assert.Equal(StockMovementType.Entry, relatorio.Tipo);
        var item = Assert.Single(relatorio.Itens);
        Assert.Equal(2m, item.Quantidade);
        Assert.StartsWith("Açaí", item.Nome);

        var semDetalhe = new AjusteEstoqueImpressao(
            "01",
            "Loja",
            relatorio with { Observacao = null },
            new DateTime(2026, 11, 10, 12, 0, 0));
        var texto = new AcaiPos.Application.Tickets.AjusteEstoqueTextFormatter().Format(semDetalhe);
        Assert.Contains("ENTRADA", texto);
        Assert.Contains("Compra", texto);
        Assert.DoesNotContain("Detalhes", texto);

        var comDetalhe = new AcaiPos.Application.Tickets.AjusteEstoqueTextFormatter().Format(
            semDetalhe with { Relatorio = relatorio });
        Assert.Contains("Detalhes", comDetalhe);
        Assert.Contains("Nota", comDetalhe);
    }

    private static async Task<Cenario> CenarioAsync(decimal saldo)
    {
        var caminho = Path.Combine(Path.GetTempPath(), $"acaipos-ajuste-{Guid.NewGuid():N}.db");
        var options = new DbContextOptionsBuilder<PosDbContext>().UseSqlite($"Data Source={caminho}").Options;
        var db = new PosDbContext(options);
        await db.Database.EnsureCreatedAsync();
        var categoria = Category.Create("Bowls");
        var produto = Product.Create("Açaí", $"ACAI-{Guid.NewGuid():N}"[..12], [categoria.Id], 10m);
        db.Add(categoria);
        db.Add(produto);
        await db.SaveChangesAsync();
        produto.AplicarSaldoRecebido(saldo);
        await db.SaveChangesAsync();

        var sessao = new CurrentSession();
        sessao.SetUser(User.Create("Gerente", "gerente", "hash", UserRole.Administrator));
        var servico = new CatalogService(db, sessao, new AuditService(db, sessao), new AvisoMudo());
        return new Cenario(db, servico, produto.Id, caminho);
    }

    private sealed class Cenario : IAsyncDisposable
    {
        private readonly string _caminho;

        public Cenario(PosDbContext db, CatalogService servico, Guid produtoId, string caminho)
        {
            Db = db;
            Servico = servico;
            ProdutoId = produtoId;
            _caminho = caminho;
        }

        public PosDbContext Db { get; }
        public CatalogService Servico { get; }
        public Guid ProdutoId { get; }

        public AjusteEstoquePedido Pedido(StockMovementType tipo, decimal quantidade, bool zerar, string motivo, string? observacao)
            => new(tipo, motivo, observacao, zerar, [new AjusteEstoqueLinha(ProdutoId, quantidade)]);

        public async ValueTask DisposeAsync()
        {
            await Db.DisposeAsync();
            try
            {
                File.Delete(_caminho);
            }
            catch (IOException)
            {
            }
        }
    }

    private sealed class AvisoMudo : IAvisoCatalogo
    {
        public int Geracao => 0;
        public event Action? Aplicado;
        public void CatalogoAplicado() => Aplicado?.Invoke();
        public event Action? PessoasAplicadas;
        public void AvisarPessoas() => PessoasAplicadas?.Invoke();
        public event Action? UsuariosAplicados;
        public void AvisarUsuarios() => UsuariosAplicados?.Invoke();
    }
}
