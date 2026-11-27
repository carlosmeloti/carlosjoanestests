using System.Data;
using Microsoft.EntityFrameworkCore;

namespace AcaiPos.Api.Persistence;

public static class DocumentoFiscalSchema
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
            if (await ExisteAsync(connection, sqlite, "DocumentosFiscais", cancellationToken))
                return;

            await ExecutarAsync(connection, sqlite ? TabelaSqlite : TabelaMysql, cancellationToken);
            if (sqlite)
            {
                await ExecutarAsync(connection, """CREATE INDEX "IX_DocumentosFiscais_StoreId" ON "DocumentosFiscais" ("StoreId");""", cancellationToken);
                await ExecutarAsync(connection, """CREATE INDEX "IX_DocumentosFiscais_SaleId" ON "DocumentosFiscais" ("SaleId");""", cancellationToken);
                await ExecutarAsync(connection, """CREATE INDEX "IX_DocumentosFiscais_Chave" ON "DocumentosFiscais" ("Chave");""", cancellationToken);
            }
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

    private const string TabelaSqlite = """
        CREATE TABLE "DocumentosFiscais" (
            "Id" TEXT NOT NULL CONSTRAINT "PK_DocumentosFiscais" PRIMARY KEY,
            "StoreId" TEXT NOT NULL,
            "TerminalId" TEXT NOT NULL,
            "SaleId" TEXT NULL,
            "Modelo" INTEGER NOT NULL,
            "Serie" INTEGER NOT NULL,
            "Numero" INTEGER NOT NULL,
            "Chave" TEXT NULL,
            "TipoEmissao" INTEGER NOT NULL,
            "Status" INTEGER NOT NULL,
            "Protocolo" TEXT NULL,
            "CStat" TEXT NULL,
            "Motivo" TEXT NULL,
            "QrCode" TEXT NULL,
            "UrlChave" TEXT NULL,
            "Xml" TEXT NULL,
            "ProtocoloCancelamento" TEXT NULL,
            "XmlEvento" TEXT NULL,
            "EmitidoEm" TEXT NOT NULL,
            "AutorizadoEm" TEXT NULL,
            "CanceladoEm" TEXT NULL,
            "CreatedAt" TEXT NOT NULL,
            "UpdatedAt" TEXT NOT NULL,
            "DeletedAt" TEXT NULL,
            "SyncStatus" INTEGER NOT NULL
        );
        """;

    private const string TabelaMysql = """
        CREATE TABLE DocumentosFiscais (
            Id char(36) NOT NULL,
            StoreId char(36) NOT NULL,
            TerminalId char(36) NOT NULL,
            SaleId char(36) NULL,
            Modelo int NOT NULL,
            Serie int NOT NULL,
            Numero int NOT NULL,
            Chave varchar(44) NULL,
            TipoEmissao int NOT NULL,
            Status int NOT NULL,
            Protocolo varchar(20) NULL,
            CStat varchar(10) NULL,
            Motivo varchar(500) NULL,
            QrCode varchar(1000) NULL,
            UrlChave varchar(300) NULL,
            Xml mediumtext NULL,
            ProtocoloCancelamento varchar(20) NULL,
            XmlEvento mediumtext NULL,
            EmitidoEm datetime(6) NOT NULL,
            AutorizadoEm datetime(6) NULL,
            CanceladoEm datetime(6) NULL,
            CreatedAt datetime(6) NOT NULL,
            UpdatedAt datetime(6) NOT NULL,
            DeletedAt datetime(6) NULL,
            SyncStatus int NOT NULL,
            PRIMARY KEY (Id),
            KEY IX_DocumentosFiscais_StoreId (StoreId),
            KEY IX_DocumentosFiscais_SaleId (SaleId),
            KEY IX_DocumentosFiscais_Chave (Chave)
        );
        """;
}
