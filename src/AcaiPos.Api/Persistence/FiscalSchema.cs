using System.Data;
using System.Data.Common;
using AcaiPos.Domain.Fiscal;
using Microsoft.EntityFrameworkCore;

namespace AcaiPos.Api.Persistence;

public static class FiscalSchema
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
            if (!await TemTabelaAsync(connection, sqlite, "CodigosCrt", cancellationToken))
                await ExecutarAsync(connection, sqlite ? CodigosSqlite : CodigosMysql, cancellationToken);
            if (!await TemTabelaAsync(connection, sqlite, "SituacoesTributarias", cancellationToken))
                await ExecutarAsync(connection, sqlite ? SituacoesSqlite : SituacoesMysql, cancellationToken);

            await SemearAsync(connection, sqlite, cancellationToken);
        }
        finally
        {
            if (abriu)
                await connection.CloseAsync();
        }
    }

    private static async Task SemearAsync(DbConnection connection, bool sqlite, CancellationToken cancellationToken)
    {
        foreach (var (codigo, descricao) in TabelaFiscal.Crts)
        {
            var sql = sqlite
                ? """
                  INSERT INTO "CodigosCrt" ("Codigo", "Descricao")
                  SELECT $codigo, $descricao
                  WHERE NOT EXISTS (SELECT 1 FROM "CodigosCrt" WHERE "Codigo" = $codigo);
                  """
                : """
                  INSERT INTO CodigosCrt (Codigo, Descricao)
                  SELECT @codigo, @descricao FROM DUAL
                  WHERE NOT EXISTS (SELECT 1 FROM CodigosCrt WHERE Codigo = @codigo);
                  """;
            await ExecutarAsync(connection, sql, cancellationToken, sqlite, ("codigo", codigo), ("descricao", descricao));
        }

        foreach (var (tipo, codigo, crt, descricao) in TabelaFiscal.Situacoes)
        {
            var sql = sqlite
                ? """
                  INSERT INTO "SituacoesTributarias" ("Tipo", "Codigo", "Crt", "Descricao")
                  SELECT $tipo, $codigo, $crt, $descricao
                  WHERE NOT EXISTS (
                      SELECT 1 FROM "SituacoesTributarias"
                      WHERE "Tipo" = $tipo AND "Codigo" = $codigo AND "Crt" = $crt);
                  """
                : """
                  INSERT INTO SituacoesTributarias (Tipo, Codigo, Crt, Descricao)
                  SELECT @tipo, @codigo, @crt, @descricao FROM DUAL
                  WHERE NOT EXISTS (
                      SELECT 1 FROM SituacoesTributarias
                      WHERE Tipo = @tipo AND Codigo = @codigo AND Crt = @crt);
                  """;
            await ExecutarAsync(
                connection,
                sql,
                cancellationToken,
                sqlite,
                ("tipo", tipo),
                ("codigo", codigo),
                ("crt", crt),
                ("descricao", descricao));
        }
    }

    private const string CodigosSqlite = """
        CREATE TABLE "CodigosCrt" (
            "Codigo" INTEGER NOT NULL CONSTRAINT "PK_CodigosCrt" PRIMARY KEY,
            "Descricao" TEXT NOT NULL
        );
        """;

    private const string SituacoesSqlite = """
        CREATE TABLE "SituacoesTributarias" (
            "Tipo" TEXT NOT NULL,
            "Codigo" TEXT NOT NULL,
            "Crt" INTEGER NOT NULL,
            "Descricao" TEXT NOT NULL,
            CONSTRAINT "PK_SituacoesTributarias" PRIMARY KEY ("Tipo", "Codigo", "Crt")
        );
        """;

    private const string CodigosMysql = """
        CREATE TABLE CodigosCrt (
            Codigo int NOT NULL,
            Descricao varchar(80) NOT NULL,
            PRIMARY KEY (Codigo)
        ) CHARACTER SET utf8mb4;
        """;

    private const string SituacoesMysql = """
        CREATE TABLE SituacoesTributarias (
            Tipo varchar(10) NOT NULL,
            Codigo varchar(3) NOT NULL,
            Crt int NOT NULL,
            Descricao varchar(120) NOT NULL,
            PRIMARY KEY (Tipo, Codigo, Crt)
        ) CHARACTER SET utf8mb4;
        """;

    private static async Task<bool> TemTabelaAsync(DbConnection connection, bool sqlite, string tabela, CancellationToken cancellationToken)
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

    private static async Task ExecutarAsync(
        DbConnection connection,
        string sql,
        CancellationToken cancellationToken,
        bool sqlite = false,
        params (string Nome, object Valor)[] parametros)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        foreach (var (nome, valor) in parametros)
        {
            var parametro = command.CreateParameter();
            parametro.ParameterName = sqlite ? "$" + nome : "@" + nome;
            parametro.Value = valor;
            command.Parameters.Add(parametro);
        }

        await command.ExecuteNonQueryAsync(cancellationToken);
    }
}
