using AcaiPos.Application.Abstractions;
using AcaiPos.Application.Sync;
using AcaiPos.Domain.Entities;
using AcaiPos.Domain.Enums;
using AcaiPos.Infrastructure;
using AcaiPos.Infrastructure.Persistence;
using AcaiPos.Infrastructure.Sync;
using Microsoft.EntityFrameworkCore;

namespace AcaiPos.Api.Tests;

public class SaldoDescidaTests
{
    [Fact]
    public async Task Descida_Com_Saldo_Antigo_Nao_Desfaz_Baixa_Pendente()
    {
        var caminho = Path.Combine(Path.GetTempPath(), $"acaipos-descida-{Guid.NewGuid():N}.db");
        var options = new DbContextOptionsBuilder<PosDbContext>().UseSqlite($"Data Source={caminho}").Options;
        var produtoId = Guid.NewGuid();
        Guid categoriaId;
        await using (var db = new PosDbContext(options))
        {
            await db.Database.EnsureCreatedAsync();
            var categoria = Category.Create("Bowls");
            categoriaId = categoria.Id;
            var produto = Product.Create("Açaí", "ACAI-DESC", [categoria.Id], 10m, stockQuantity: 10);
            produto.AdotarId(produtoId);
            db.Add(categoria);
            db.Add(produto);
            await db.SaveChangesAsync();

            var movimento = StockMovement.Create(produto, StockMovementType.Sale, -1m, "Venda");
            db.Add(movimento);
            var operacoes = new List<SyncOperation>();
            db.Add(SyncOperation.Register(operacoes, SyncAggregateType.StockMovement, movimento.Id, SyncOperationKind.Upsert));
            var inscricao = InscricaoTerminal.Criar("http://127.0.0.1:9", Guid.NewGuid(), Guid.NewGuid(), "segredo");
            inscricao.MarcarCatalogoLido(DateTime.UtcNow.AddHours(-1));
            db.Add(inscricao);
            await db.SaveChangesAsync();
        }

        var transporte = new TransporteCatalogo(new CatalogoRecebido
        {
            Produtos =
            [
                new ProdutoRemoto
                {
                    Id = produtoId,
                    Name = "Açaí",
                    Sku = "ACAI-DESC",
                    CategoryIds = [categoriaId],
                    SalePrice = 10m,
                    StockQuantity = 10m,
                    UnitOfMeasure = "UN",
                    IsActive = true,
                    Ncm = "20079990",
                    Cfop = "5102",
                    Csosn = "102",
                    UpdatedAt = DateTime.UtcNow
                }
            ]
        });
        var sincronizador = new SincronizadorCatalogo(
            new CaminhoBancoLocal(caminho),
            new ProtecaoPlana(),
            transporte,
            new AvisoMudo());
        await sincronizador.SincronizarAsync(CancellationToken.None);

        await using var leitura = new PosDbContext(options);
        var saldo = await leitura.Products.SingleAsync(item => item.Id == produtoId);
        Assert.Equal(9m, saldo.StockQuantity);

        try
        {
            File.Delete(caminho);
        }
        catch (IOException)
        {
        }
    }

    private sealed class TransporteCatalogo(CatalogoRecebido catalogo) : ISyncTransporte
    {
        public Task<ResultadoEnvio> EnviarAsync(string enderecoApi, Guid terminalId, string segredo, CorpoLote corpo, CancellationToken cancellationToken = default)
            => Task.FromResult(ResultadoEnvio.Aceito());

        public Task<ResultadoSemeadura> SemearCatalogoAsync(string enderecoApi, Guid terminalId, string segredo, SemeaduraRemota corpo, CancellationToken cancellationToken = default)
            => throw new InvalidOperationException("A descida não semeia.");

        public Task<CatalogoRecebido?> ObterCatalogoAsync(string enderecoApi, Guid terminalId, string segredo, DateTime? desde, CancellationToken cancellationToken = default)
            => Task.FromResult<CatalogoRecebido?>(catalogo);

        public Task<ResultadoPreco> EnviarPrecoAsync(string enderecoApi, Guid terminalId, string segredo, PrecoRemoto preco, CancellationToken cancellationToken = default)
            => Task.FromResult(new ResultadoPreco(true, preco, 200, null));

        public Task<PessoaRemota?> EnviarPessoaAsync(string enderecoApi, Guid terminalId, string segredo, string caminho, PessoaRemota pessoa, CancellationToken cancellationToken = default)
            => Task.FromResult<PessoaRemota?>(null);

        public Task<PessoasRecebidas?> ObterPessoasAsync(string enderecoApi, Guid terminalId, string segredo, string caminho, DateTime? desde, CancellationToken cancellationToken = default)
            => Task.FromResult<PessoasRecebidas?>(new PessoasRecebidas());

        public Task<UsuariosRecebidos?> ObterUsuariosAsync(string enderecoApi, Guid terminalId, string segredo, DateTime? desde, CancellationToken cancellationToken = default)
            => Task.FromResult<UsuariosRecebidos?>(new UsuariosRecebidos());
    }

    private sealed class ProtecaoPlana : IProtecaoCertificado
    {
        public string Proteger(string senha) => senha;
        public string Revelar(string senhaProtegida) => senhaProtegida;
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
