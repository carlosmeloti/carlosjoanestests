using System.Data;
using Microsoft.EntityFrameworkCore;

namespace AcaiPos.Api.Persistence;

public static class EtiquetaSchema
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
            if (sqlite)
                await GarantirSqliteAsync(connection, cancellationToken);
            else
                await GarantirMysqlAsync(connection, cancellationToken);
        }
        finally
        {
            if (abriu)
                await connection.CloseAsync();
        }
    }

    private static async Task GarantirSqliteAsync(System.Data.Common.DbConnection connection, CancellationToken cancellationToken)
    {
        await ExecutarAsync(connection, """
            CREATE TABLE IF NOT EXISTS "ModelosEtiqueta" (
                "Id" TEXT NOT NULL CONSTRAINT "PK_ModelosEtiqueta" PRIMARY KEY,
                "LojaId" TEXT NOT NULL,
                "Nome" TEXT NOT NULL,
                "LarguraMm" INTEGER NOT NULL,
                "AlturaMm" INTEGER NOT NULL,
                "Colunas" INTEGER NOT NULL,
                "Linhas" INTEGER NOT NULL,
                "EspacoEntreColunasMm" TEXT NOT NULL,
                "EspacoEntreLinhasMm" TEXT NOT NULL,
                "LarguraPapelMm" INTEGER NOT NULL DEFAULT 0,
                "PosicaoNoPapel" INTEGER NOT NULL DEFAULT 0,
                "Padrao" INTEGER NOT NULL
            );
            """, cancellationToken);
        await ExecutarAsync(connection, """CREATE INDEX IF NOT EXISTS "IX_ModelosEtiqueta_LojaId" ON "ModelosEtiqueta" ("LojaId");""", cancellationToken);
        await ExecutarAsync(connection, """
            CREATE TABLE IF NOT EXISTS "ElementosEtiqueta" (
                "Id" TEXT NOT NULL CONSTRAINT "PK_ElementosEtiqueta" PRIMARY KEY,
                "ModeloId" TEXT NOT NULL,
                "Propriedade" INTEGER NOT NULL,
                "Xmm" TEXT NOT NULL,
                "Ymm" TEXT NOT NULL,
                "LarguraMm" TEXT NOT NULL,
                "AlturaMm" TEXT NOT NULL,
                "Horizontal" INTEGER NOT NULL DEFAULT 0,
                "Vertical" INTEGER NOT NULL DEFAULT 1,
                CONSTRAINT "FK_ElementosEtiqueta_ModelosEtiqueta_ModeloId" FOREIGN KEY ("ModeloId") REFERENCES "ModelosEtiqueta" ("Id") ON DELETE CASCADE
            );
            """, cancellationToken);
        await ExecutarAsync(connection, """CREATE UNIQUE INDEX IF NOT EXISTS "IX_ElementosEtiqueta_ModeloId_Propriedade" ON "ElementosEtiqueta" ("ModeloId", "Propriedade");""", cancellationToken);
        await ColunaAsync(connection, sqlite: true, "ElementosEtiqueta", "Horizontal", """ALTER TABLE "ElementosEtiqueta" ADD COLUMN "Horizontal" INTEGER NOT NULL DEFAULT 0;""", cancellationToken);
        await ColunaAsync(connection, sqlite: true, "ElementosEtiqueta", "Vertical", """ALTER TABLE "ElementosEtiqueta" ADD COLUMN "Vertical" INTEGER NOT NULL DEFAULT 1;""", cancellationToken);
        await ColunaAsync(connection, sqlite: true, "ModelosEtiqueta", "LarguraPapelMm", """ALTER TABLE "ModelosEtiqueta" ADD COLUMN "LarguraPapelMm" INTEGER NOT NULL DEFAULT 0;""", cancellationToken);
        await ColunaAsync(connection, sqlite: true, "ModelosEtiqueta", "PosicaoNoPapel", """ALTER TABLE "ModelosEtiqueta" ADD COLUMN "PosicaoNoPapel" INTEGER NOT NULL DEFAULT 0;""", cancellationToken);
    }

    private static async Task GarantirMysqlAsync(System.Data.Common.DbConnection connection, CancellationToken cancellationToken)
    {
        await ExecutarAsync(connection, """
            CREATE TABLE IF NOT EXISTS ModelosEtiqueta (
                Id char(36) NOT NULL,
                LojaId char(36) NOT NULL,
                Nome varchar(60) NOT NULL,
                LarguraMm int NOT NULL,
                AlturaMm int NOT NULL,
                Colunas int NOT NULL,
                Linhas int NOT NULL,
                EspacoEntreColunasMm decimal(8,1) NOT NULL,
                EspacoEntreLinhasMm decimal(8,1) NOT NULL,
                LarguraPapelMm int NOT NULL DEFAULT 0,
                PosicaoNoPapel int NOT NULL DEFAULT 0,
                Padrao tinyint(1) NOT NULL,
                PRIMARY KEY (Id),
                KEY IX_ModelosEtiqueta_LojaId (LojaId)
            );
            """, cancellationToken);
        await ExecutarAsync(connection, """
            CREATE TABLE IF NOT EXISTS ElementosEtiqueta (
                Id char(36) NOT NULL,
                ModeloId char(36) NOT NULL,
                Propriedade int NOT NULL,
                Xmm decimal(8,1) NOT NULL,
                Ymm decimal(8,1) NOT NULL,
                LarguraMm decimal(8,1) NOT NULL,
                AlturaMm decimal(8,1) NOT NULL,
                Horizontal int NOT NULL DEFAULT 0,
                Vertical int NOT NULL DEFAULT 1,
                PRIMARY KEY (Id),
                UNIQUE KEY IX_ElementosEtiqueta_ModeloId_Propriedade (ModeloId, Propriedade),
                CONSTRAINT FK_ElementosEtiqueta_ModelosEtiqueta_ModeloId FOREIGN KEY (ModeloId) REFERENCES ModelosEtiqueta (Id) ON DELETE CASCADE
            );
            """, cancellationToken);
        await ColunaAsync(connection, sqlite: false, "ElementosEtiqueta", "Horizontal", "ALTER TABLE ElementosEtiqueta ADD COLUMN Horizontal int NOT NULL DEFAULT 0;", cancellationToken);
        await ColunaAsync(connection, sqlite: false, "ElementosEtiqueta", "Vertical", "ALTER TABLE ElementosEtiqueta ADD COLUMN Vertical int NOT NULL DEFAULT 1;", cancellationToken);
        await ColunaAsync(connection, sqlite: false, "ModelosEtiqueta", "LarguraPapelMm", "ALTER TABLE ModelosEtiqueta ADD COLUMN LarguraPapelMm int NOT NULL DEFAULT 0;", cancellationToken);
        await ColunaAsync(connection, sqlite: false, "ModelosEtiqueta", "PosicaoNoPapel", "ALTER TABLE ModelosEtiqueta ADD COLUMN PosicaoNoPapel int NOT NULL DEFAULT 0;", cancellationToken);
    }

    private static async Task ColunaAsync(System.Data.Common.DbConnection connection, bool sqlite, string tabela, string coluna, string sql, CancellationToken cancellationToken)
    {
        if (await TemColunaAsync(connection, sqlite, tabela, coluna, cancellationToken))
            return;
        await ExecutarAsync(connection, sql, cancellationToken);
    }

    private static async Task<bool> TemColunaAsync(System.Data.Common.DbConnection connection, bool sqlite, string tabela, string coluna, CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        if (sqlite)
        {
            command.CommandText = $"SELECT COUNT(*) FROM pragma_table_info('{tabela}') WHERE name = $nome;";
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
