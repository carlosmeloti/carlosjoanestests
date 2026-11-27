using System.Data;
using Microsoft.EntityFrameworkCore;

namespace AcaiPos.Api.Persistence;

public static class WhatsAppSchema
{
    public static async Task GarantirAsync(CentralDbContext db, CancellationToken cancellationToken = default)
    {
        var connection = db.Database.GetDbConnection();
        var abriu = connection.State != ConnectionState.Open;
        if (abriu)
            await connection.OpenAsync(cancellationToken);

        try
        {
            var sqlite = db.Database.ProviderName?.Contains("Sqlite", StringComparison.OrdinalIgnoreCase) == true;
            if (!await ExisteAsync(connection, sqlite, "PedidosCanal", cancellationToken))
            {
                await ExecutarAsync(connection, sqlite ? PedidosSqlite : PedidosMysql, cancellationToken);
                if (sqlite)
                    await ExecutarAsync(connection, """CREATE UNIQUE INDEX "IX_PedidosCanal_Loja_Externo" ON "PedidosCanal" ("LojaId", "IdExterno");""", cancellationToken);
            }
            if (!await ExisteAsync(connection, sqlite, "ItensPedidoCanal", cancellationToken))
                await ExecutarAsync(connection, sqlite ? ItensSqlite : ItensMysql, cancellationToken);
            if (!await ExisteAsync(connection, sqlite, "MensagensWhatsApp", cancellationToken))
            {
                await ExecutarAsync(connection, sqlite ? MensagensSqlite : MensagensMysql, cancellationToken);
                if (sqlite)
                    await ExecutarAsync(connection, """CREATE UNIQUE INDEX "IX_MensagensWhatsApp_MessageId" ON "MensagensWhatsApp" ("MessageId");""", cancellationToken);
            }
            if (!await ExisteAsync(connection, sqlite, "SessoesWhatsApp", cancellationToken))
            {
                await ExecutarAsync(connection, sqlite ? SessoesSqlite : SessoesMysql, cancellationToken);
                if (sqlite)
                    await ExecutarAsync(connection, """CREATE UNIQUE INDEX "IX_SessoesWhatsApp_Loja_Wa" ON "SessoesWhatsApp" ("LojaId", "WaId");""", cancellationToken);
            }
            if (!await ExisteAsync(connection, sqlite, "NumerosWhatsApp", cancellationToken))
                await ExecutarAsync(connection, sqlite ? NumerosSqlite : NumerosMysql, cancellationToken);
        }
        finally
        {
            if (abriu)
                await connection.CloseAsync();
        }
    }

    private static async Task<bool> ExisteAsync(System.Data.Common.DbConnection connection, bool sqlite, string tabela, CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = sqlite
            ? "SELECT 1 FROM sqlite_master WHERE type = 'table' AND name = $name LIMIT 1;"
            : "SELECT 1 FROM information_schema.TABLES WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = @name LIMIT 1;";
        var parameter = command.CreateParameter();
        parameter.ParameterName = sqlite ? "$name" : "@name";
        parameter.Value = tabela;
        command.Parameters.Add(parameter);
        var result = await command.ExecuteScalarAsync(cancellationToken);
        return result is not null and not DBNull;
    }

    private static async Task ExecutarAsync(System.Data.Common.DbConnection connection, string sql, CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private const string PedidosSqlite = """
        CREATE TABLE "PedidosCanal" (
            "Id" TEXT NOT NULL CONSTRAINT "PK_PedidosCanal" PRIMARY KEY,
            "LojaId" TEXT NOT NULL,
            "IdExterno" TEXT NOT NULL,
            "Numero" TEXT NOT NULL,
            "WaId" TEXT NULL,
            "TokenPagina" TEXT NOT NULL,
            "ClienteId" TEXT NULL,
            "ClienteNome" TEXT NULL,
            "Telefone" TEXT NULL,
            "TipoEntrega" INTEGER NOT NULL,
            "Endereco" TEXT NULL,
            "Observacao" TEXT NULL,
            "FormaPagamentoId" TEXT NULL,
            "FormaPagamentoDescricao" TEXT NULL,
            "MomentoPix" INTEGER NOT NULL,
            "CobrancaPix" INTEGER NOT NULL,
            "LevaMaquineta" INTEGER NOT NULL,
            "ReferenciaPix" TEXT NULL,
            "PayloadPix" TEXT NULL,
            "PixExpiraEm" TEXT NULL,
            "Subtotal" TEXT NOT NULL,
            "Desconto" TEXT NOT NULL,
            "Acrescimo" TEXT NOT NULL,
            "Total" TEXT NOT NULL,
            "StatusEspelho" INTEGER NOT NULL,
            "VersaoCobranca" INTEGER NOT NULL,
            "VersaoDistribuida" INTEGER NOT NULL,
            "DistribuidoEm" TEXT NULL,
            "CriadoEm" TEXT NOT NULL,
            "UpdatedAt" TEXT NOT NULL
        );
        """;

    private const string ItensSqlite = """
        CREATE TABLE "ItensPedidoCanal" (
            "Id" TEXT NOT NULL CONSTRAINT "PK_ItensPedidoCanal" PRIMARY KEY,
            "PedidoId" TEXT NOT NULL,
            "ProductId" TEXT NOT NULL,
            "ProductName" TEXT NOT NULL,
            "ProductSku" TEXT NOT NULL,
            "Quantity" TEXT NOT NULL,
            "UnitPrice" TEXT NOT NULL,
            "DiscountAmount" TEXT NOT NULL,
            "Observacao" TEXT NULL,
            CONSTRAINT "FK_ItensPedidoCanal_PedidosCanal" FOREIGN KEY ("PedidoId") REFERENCES "PedidosCanal" ("Id") ON DELETE CASCADE
        );
        """;

    private const string MensagensSqlite = """
        CREATE TABLE "MensagensWhatsApp" (
            "Id" TEXT NOT NULL CONSTRAINT "PK_MensagensWhatsApp" PRIMARY KEY,
            "LojaId" TEXT NOT NULL,
            "MessageId" TEXT NOT NULL,
            "WaId" TEXT NOT NULL,
            "Conteudo" TEXT NOT NULL,
            "CriadoEm" TEXT NOT NULL
        );
        """;

    private const string SessoesSqlite = """
        CREATE TABLE "SessoesWhatsApp" (
            "Id" TEXT NOT NULL CONSTRAINT "PK_SessoesWhatsApp" PRIMARY KEY,
            "LojaId" TEXT NOT NULL,
            "WaId" TEXT NOT NULL,
            "Estado" TEXT NOT NULL,
            "Rascunho" TEXT NOT NULL,
            "TokenLink" TEXT NOT NULL,
            "UpdatedAt" TEXT NOT NULL
        );
        """;

    private const string NumerosSqlite = """
        CREATE TABLE "NumerosWhatsApp" (
            "PhoneNumberId" TEXT NOT NULL CONSTRAINT "PK_NumerosWhatsApp" PRIMARY KEY,
            "LojaId" TEXT NOT NULL,
            "DisplayNumber" TEXT NULL
        );
        """;

    private const string PedidosMysql = """
        CREATE TABLE PedidosCanal (
            Id char(36) NOT NULL,
            LojaId char(36) NOT NULL,
            IdExterno varchar(80) NOT NULL,
            Numero varchar(40) NOT NULL,
            WaId varchar(20) NULL,
            TokenPagina varchar(40) NOT NULL,
            ClienteId char(36) NULL,
            ClienteNome varchar(120) NULL,
            Telefone varchar(15) NULL,
            TipoEntrega int NOT NULL,
            Endereco varchar(240) NULL,
            Observacao varchar(400) NULL,
            FormaPagamentoId char(36) NULL,
            FormaPagamentoDescricao varchar(80) NULL,
            MomentoPix int NOT NULL,
            CobrancaPix int NOT NULL,
            LevaMaquineta tinyint(1) NOT NULL,
            ReferenciaPix varchar(40) NULL,
            PayloadPix varchar(500) NULL,
            PixExpiraEm datetime(6) NULL,
            Subtotal decimal(18,2) NOT NULL,
            Desconto decimal(18,2) NOT NULL,
            Acrescimo decimal(18,2) NOT NULL,
            Total decimal(18,2) NOT NULL,
            StatusEspelho int NOT NULL,
            VersaoCobranca int NOT NULL,
            VersaoDistribuida int NOT NULL,
            DistribuidoEm datetime(6) NULL,
            CriadoEm datetime(6) NOT NULL,
            UpdatedAt datetime(6) NOT NULL,
            PRIMARY KEY (Id),
            UNIQUE KEY IX_PedidosCanal_Loja_Externo (LojaId, IdExterno)
        );
        """;

    private const string ItensMysql = """
        CREATE TABLE ItensPedidoCanal (
            Id char(36) NOT NULL,
            PedidoId char(36) NOT NULL,
            ProductId char(36) NOT NULL,
            ProductName varchar(120) NOT NULL,
            ProductSku varchar(40) NOT NULL,
            Quantity decimal(18,3) NOT NULL,
            UnitPrice decimal(18,2) NOT NULL,
            DiscountAmount decimal(18,2) NOT NULL,
            Observacao varchar(240) NULL,
            PRIMARY KEY (Id),
            CONSTRAINT FK_ItensPedidoCanal_PedidosCanal FOREIGN KEY (PedidoId) REFERENCES PedidosCanal (Id) ON DELETE CASCADE
        );
        """;

    private const string MensagensMysql = """
        CREATE TABLE MensagensWhatsApp (
            Id char(36) NOT NULL,
            LojaId char(36) NOT NULL,
            MessageId varchar(200) NOT NULL,
            WaId varchar(20) NOT NULL,
            Conteudo text NOT NULL,
            CriadoEm datetime(6) NOT NULL,
            PRIMARY KEY (Id),
            UNIQUE KEY IX_MensagensWhatsApp_MessageId (MessageId)
        );
        """;

    private const string SessoesMysql = """
        CREATE TABLE SessoesWhatsApp (
            Id char(36) NOT NULL,
            LojaId char(36) NOT NULL,
            WaId varchar(20) NOT NULL,
            Estado varchar(40) NOT NULL,
            Rascunho text NOT NULL,
            TokenLink varchar(40) NOT NULL,
            UpdatedAt datetime(6) NOT NULL,
            PRIMARY KEY (Id),
            UNIQUE KEY IX_SessoesWhatsApp_Loja_Wa (LojaId, WaId)
        );
        """;

    private const string NumerosMysql = """
        CREATE TABLE NumerosWhatsApp (
            PhoneNumberId varchar(40) NOT NULL,
            LojaId char(36) NOT NULL,
            DisplayNumber varchar(20) NULL,
            PRIMARY KEY (PhoneNumberId)
        );
        """;
}
