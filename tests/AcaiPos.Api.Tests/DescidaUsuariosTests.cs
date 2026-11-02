using AcaiPos.Application.Abstractions;
using AcaiPos.Application.Sync;
using AcaiPos.Domain.Entities;
using AcaiPos.Domain.Enums;
using AcaiPos.Infrastructure;
using AcaiPos.Infrastructure.Persistence;
using AcaiPos.Infrastructure.Sync;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace AcaiPos.Api.Tests;

public class DescidaUsuariosTests
{
    [Fact]
    public async Task Login_Igual_Reaponta_A_Venda_E_O_Segundo_Usuario_Desce()
    {
        var caminho = Path.Combine(Path.GetTempPath(), $"acaipos-usuarios-{Guid.NewGuid():N}.db");
        var options = new DbContextOptionsBuilder<PosDbContext>().UseSqlite($"Data Source={caminho}").Options;
        var lojaId = Guid.NewGuid();
        var terminalId = Guid.NewGuid();
        var adminLocalId = Guid.NewGuid();
        var adminCentralId = Guid.NewGuid();
        var operadorCentralId = Guid.NewGuid();
        Guid vendaId;

        try
        {
            await using (var db = new PosDbContext(options))
            {
                await db.Database.EnsureCreatedAsync();
                var loja = Store.Create("LOJA-01", "Açaí Prime Centro");
                loja.AdotarId(lojaId);
                var terminal = Terminal.Create(lojaId, "PDV-01", "Caixa 1");
                terminal.AdotarId(terminalId);
                var admin = User.Create("Administrador", "admin", "pin-local", UserRole.Administrator);
                admin.AdotarId(adminLocalId);
                var caixa = CashRegister.Open(terminalId, lojaId, adminLocalId, 0);
                var venda = Sale.Create(caixa.Id, terminalId, lojaId, adminLocalId, "T-1");
                vendaId = venda.Id;
                db.Add(loja);
                db.Add(terminal);
                db.Add(admin);
                db.Add(caixa);
                db.Add(venda);
                db.Add(InscricaoTerminal.Criar("https://api.exemplo", lojaId, terminalId, "segredo"));
                await db.SaveChangesAsync();
            }

            var registro = new RegistroLog();
            var aviso = new Aviso();
            var sincronizador = new SincronizadorUsuarios(
                new CaminhoBancoLocal(caminho),
                new Protecao(),
                new Transporte(adminCentralId, operadorCentralId),
                aviso,
                registro);

            await sincronizador.SincronizarAsync();
            Assert.True(registro.Mensagens.Count == 0, string.Join(Environment.NewLine, registro.Mensagens));

            await using var leitura = new PosDbContext(options);
            var gravada = await leitura.Sales.SingleAsync(item => item.Id == vendaId);
            Assert.Equal(adminCentralId, gravada.OperatorId);
            Assert.Null(await leitura.Users.SingleOrDefaultAsync(item => item.Id == adminLocalId));
            var central = await leitura.Users.SingleAsync(item => item.Id == adminCentralId);
            Assert.Equal("admin", central.Username);
            Assert.Equal("Administrador", central.Name);
            Assert.NotNull(await leitura.Users.SingleOrDefaultAsync(item => item.Id == operadorCentralId && item.Username == "operador"));
            var inscricao = await leitura.InscricoesTerminais.SingleAsync();
            Assert.NotNull(inscricao.UsuariosLidoEm);
            Assert.True(aviso.Avisou);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (File.Exists(caminho))
                File.Delete(caminho);
        }
    }

    private sealed class Transporte : ISyncTransporte
    {
        private readonly Guid _adminId;
        private readonly Guid _operadorId;

        public Transporte(Guid adminId, Guid operadorId)
        {
            _adminId = adminId;
            _operadorId = operadorId;
        }

        public Task<UsuariosRecebidos?> ObterUsuariosAsync(
            string enderecoApi,
            Guid terminalId,
            string segredo,
            DateTime? desde,
            CancellationToken cancellationToken = default)
            => Task.FromResult<UsuariosRecebidos?>(new UsuariosRecebidos
            {
                Usuarios =
                [
                    new UsuarioRecebido
                    {
                        Id = _adminId,
                        Nome = "Administrador",
                        Username = "admin",
                        PinHash = "pin-central",
                        Papel = UserRole.Administrator,
                        IsActive = true,
                        UpdatedAt = DateTime.UtcNow
                    },
                    new UsuarioRecebido
                    {
                        Id = _operadorId,
                        Nome = "Operador",
                        Username = "operador",
                        PinHash = "pin-operador",
                        Papel = UserRole.Operator,
                        IsActive = true,
                        UpdatedAt = DateTime.UtcNow
                    }
                ]
            });

        public Task<ResultadoEnvio> EnviarAsync(string enderecoApi, Guid terminalId, string segredo, CorpoLote corpo, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task<ResultadoSemeadura> SemearCatalogoAsync(string enderecoApi, Guid terminalId, string segredo, SemeaduraRemota corpo, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task<CatalogoRecebido?> ObterCatalogoAsync(string enderecoApi, Guid terminalId, string segredo, DateTime? desde, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task<ResultadoPreco> EnviarPrecoAsync(string enderecoApi, Guid terminalId, string segredo, PrecoRemoto preco, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task<PessoaRemota?> EnviarPessoaAsync(string enderecoApi, Guid terminalId, string segredo, string caminho, PessoaRemota pessoa, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task<PessoasRecebidas?> ObterPessoasAsync(string enderecoApi, Guid terminalId, string segredo, string caminho, DateTime? desde, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();
    }

    private sealed class Protecao : IProtecaoCertificado
    {
        public string Proteger(string senha) => senha;

        public string Revelar(string senhaProtegida) => senhaProtegida;
    }

    private sealed class RegistroLog : ILogger<SincronizadorUsuarios>
    {
        public List<string> Mensagens { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            => Mensagens.Add(formatter(state, exception) + Environment.NewLine + exception);
    }

    private sealed class Aviso : IAvisoCatalogo
    {
        public int Geracao => 0;

        public bool Avisou { get; private set; }

        public event Action? Aplicado;
        public event Action? PessoasAplicadas;
        public event Action? UsuariosAplicados;

        public void CatalogoAplicado() => Aplicado?.Invoke();

        public void AvisarPessoas() => PessoasAplicadas?.Invoke();

        public void AvisarUsuarios()
        {
            Avisou = true;
            UsuariosAplicados?.Invoke();
        }
    }
}
