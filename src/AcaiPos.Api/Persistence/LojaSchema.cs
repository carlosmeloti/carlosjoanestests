using System.Data;
using Microsoft.EntityFrameworkCore;

namespace AcaiPos.Api.Persistence;

public static class LojaSchema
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
            if (!await TemTabelaAsync(connection, sqlite, "Stores", cancellationToken))
                return;
            if (!await TemColunaAsync(connection, sqlite, "Stores", "Logo", cancellationToken))
            {
                var logo = sqlite
                    ? """ALTER TABLE "Stores" ADD COLUMN "Logo" TEXT NULL;"""
                    : "ALTER TABLE Stores ADD COLUMN Logo LONGTEXT NULL;";
                await ExecutarAsync(connection, logo, cancellationToken);
            }

            if (!await TemColunaAsync(connection, sqlite, "Stores", "EanPadrao", cancellationToken))
            {
                var ean = sqlite
                    ? """ALTER TABLE "Stores" ADD COLUMN "EanPadrao" INTEGER NOT NULL DEFAULT 13;"""
                    : "ALTER TABLE Stores ADD COLUMN EanPadrao int NOT NULL DEFAULT 13;";
                await ExecutarAsync(connection, ean, cancellationToken);
            }

            if (await TemColunaAsync(connection, sqlite, "Stores", "Cnpj", cancellationToken))
                return;

            var tipo = sqlite ? "TEXT NULL" : "varchar(14) NULL";
            var sql = sqlite
                ? """ALTER TABLE "Stores" ADD COLUMN "Cnpj" TEXT NULL;"""
                : $"ALTER TABLE Stores ADD COLUMN Cnpj {tipo};";
            await ExecutarAsync(connection, sql, cancellationToken);
        }
        finally
        {
            if (abriu)
                await connection.CloseAsync();
        }
    }

    private static async Task<bool> TemTabelaAsync(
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

    private static async Task<bool> TemColunaAsync(
        System.Data.Common.DbConnection connection,
        bool sqlite,
        string tabela,
        string coluna,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        if (sqlite)
        {
            command.CommandText = """SELECT COUNT(*) FROM pragma_table_info('Stores') WHERE name = $nome;""";
            var parametro = command.CreateParameter();
            parametro.ParameterName = "$nome";
            parametro.Value = coluna;
            command.Parameters.Add(parametro);
        }
        else
        {
            command.CommandText = """
                SELECT COUNT(*) FROM information_schema.COLUMNS
                WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = @tabela AND COLUMN_NAME = @coluna;
                """;
            var tabelaParam = command.CreateParameter();
            tabelaParam.ParameterName = "@tabela";
            tabelaParam.Value = tabela;
            command.Parameters.Add(tabelaParam);
            var colunaParam = command.CreateParameter();
            colunaParam.ParameterName = "@coluna";
            colunaParam.Value = coluna;
            command.Parameters.Add(colunaParam);
        }

        var resultado = await command.ExecuteScalarAsync(cancellationToken);
        return Convert.ToInt32(resultado) > 0;
    }

    private static async Task ExecutarAsync(System.Data.Common.DbConnection connection, string sql, CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        await command.ExecuteNonQueryAsync(cancellationToken);
    }
}
