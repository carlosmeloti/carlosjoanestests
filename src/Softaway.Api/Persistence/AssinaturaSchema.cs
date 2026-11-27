using System.Data;
using Microsoft.EntityFrameworkCore;

namespace Softaway.Api.Persistence;

public static class AssinaturaSchema
{
    public static async Task GarantirAsync(SoftawayDbContext db, CancellationToken cancellationToken = default)
    {
        var connection = db.Database.GetDbConnection();
        var abriu = connection.State != ConnectionState.Open;
        if (abriu)
            await connection.OpenAsync(cancellationToken);

        try
        {
            var sqlite = db.Database.ProviderName?.Contains("Sqlite", StringComparison.OrdinalIgnoreCase) == true;
            if (await ExisteAsync(connection, sqlite, "Assinaturas", cancellationToken))
                return;

            await ExecutarAsync(connection, sqlite ? TabelaSqlite : TabelaMysql, cancellationToken);
        }
        finally
        {
            if (abriu)
                await connection.CloseAsync();
        }
    }

    private static async Task<bool> ExisteAsync(
        System.Data.Common.DbConnection connection,
        bool sqlite,
        string tabela,
        CancellationToken cancellationToken)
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
        CREATE TABLE "Assinaturas" (
            "Cnpj" TEXT NOT NULL CONSTRAINT "PK_Assinaturas" PRIMARY KEY,
            "Nome" TEXT NOT NULL,
            "EnderecoApi" TEXT NOT NULL,
            "Ativa" INTEGER NOT NULL,
            "ValidaAte" TEXT NULL
        );
        """;

    private const string TabelaMysql = """
        CREATE TABLE Assinaturas (
            Cnpj varchar(14) NOT NULL,
            Nome varchar(160) NOT NULL,
            EnderecoApi varchar(300) NOT NULL,
            Ativa tinyint(1) NOT NULL,
            ValidaAte datetime NULL,
            PRIMARY KEY (Cnpj)
        ) CHARACTER SET utf8mb4;
        """;
}
