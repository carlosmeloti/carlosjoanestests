using System.Data;
using System.Data.Common;
using System.Globalization;
using Microsoft.EntityFrameworkCore;

namespace AcaiPos.Api.Persistence;

public static class EmpresaSchema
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
            await GarantirEmpresaAsync(connection, sqlite, cancellationToken);
            await GarantirColunasEmpresaAsync(connection, sqlite, cancellationToken);
            var empresaId = await EmpresaIdAsync(connection, cancellationToken);
            await GarantirEmpresaNaLojaAsync(connection, sqlite, empresaId, cancellationToken);
            await GarantirPosicaoAsync(connection, sqlite, cancellationToken);
            if (await TemColunaAsync(connection, sqlite, "Categories", "LojaId", cancellationToken))
            {
                var conflitos = await ConflitosAsync(connection, sqlite, cancellationToken);
                if (conflitos.Count > 0)
                    throw new InvalidOperationException(
                        "Cadastro mestre repetido entre lojas. Resolva antes de subir a API: " + string.Join("; ", conflitos));

                await CopiarPosicaoAsync(connection, sqlite, cancellationToken);
                await MigrarMestreAsync(connection, sqlite, "Categories", empresaId, "IX_Categories_LojaId_Name", "IX_Categories_EmpresaId_Name", "EmpresaId", "Name", cancellationToken);
                await MigrarMestreAsync(connection, sqlite, "Products", empresaId, "IX_Products_LojaId_Sku", "IX_Products_EmpresaId_Sku", "EmpresaId", "Sku", cancellationToken);
                await MigrarMestreAsync(connection, sqlite, "FormasPagamento", empresaId, "IX_FormasPagamento_LojaId_Descricao", "IX_FormasPagamento_EmpresaId_Descricao", "EmpresaId", "Descricao", cancellationToken);
                await MigrarMestreAsync(connection, sqlite, "Clientes", empresaId, null, "IX_Clientes_EmpresaId_Documento", "EmpresaId", "Documento", cancellationToken);
                await MigrarMestreAsync(connection, sqlite, "Vendedores", empresaId, null, null, null, null, cancellationToken);
            }

            await RemoverColunaAsync(connection, sqlite, "Products", "SalePrice", cancellationToken);
            await RemoverColunaAsync(connection, sqlite, "Products", "CostPrice", cancellationToken);
            await RemoverColunaAsync(connection, sqlite, "Products", "StockQuantity", cancellationToken);

            await GarantirIndiceAsync(connection, sqlite, "Categories", "IX_Categories_EmpresaId_Name", "EmpresaId", "Name", cancellationToken);
            await GarantirIndiceAsync(connection, sqlite, "Products", "IX_Products_EmpresaId_Sku", "EmpresaId", "Sku", cancellationToken);
            await GarantirIndiceAsync(connection, sqlite, "FormasPagamento", "IX_FormasPagamento_EmpresaId_Descricao", "EmpresaId", "Descricao", cancellationToken);
            await GarantirIndiceAsync(connection, sqlite, "Clientes", "IX_Clientes_EmpresaId_Documento", "EmpresaId", "Documento", cancellationToken);
            await GarantirGatilhosPosicaoAsync(connection, sqlite, cancellationToken);
        }
        finally
        {
            if (abriu)
                await connection.CloseAsync();
        }
    }

    private static async Task GarantirEmpresaAsync(DbConnection connection, bool sqlite, CancellationToken cancellationToken)
    {
        if (await TemTabelaAsync(connection, sqlite, "Empresas", cancellationToken))
            return;

        var sql = sqlite
            ? """
              CREATE TABLE "Empresas" (
                  "Id" TEXT NOT NULL CONSTRAINT "PK_Empresas" PRIMARY KEY,
                  "Nome" TEXT NOT NULL,
                  "Cnpj" TEXT NULL,
                  "RazaoSocial" TEXT NULL,
                  "NomeFantasia" TEXT NULL,
                  "Cnae" TEXT NULL,
                  "RegimeTributario" TEXT NULL,
                  "Cep" TEXT NULL,
                  "Logradouro" TEXT NULL,
                  "Numero" TEXT NULL,
                  "Complemento" TEXT NULL,
                  "NomeBairro" TEXT NULL,
                  "Localidade" TEXT NULL,
                  "Uf" TEXT NULL,
                  "Ibge" TEXT NULL,
                  "Crt" INTEGER NOT NULL DEFAULT 1,
                  "AliquotaPis" NUMERIC NOT NULL DEFAULT 0,
                  "AliquotaCofins" NUMERIC NOT NULL DEFAULT 0,
                  "ProximoEan13" INTEGER NOT NULL DEFAULT 0,
                  "ProximoEan8" INTEGER NOT NULL DEFAULT 0,
                  "MarkupAtivo" INTEGER NOT NULL DEFAULT 0,
                  "Markup" NUMERIC NULL
              );
              """
            : """
              CREATE TABLE Empresas (
                  Id char(36) NOT NULL,
                  Nome varchar(120) NOT NULL,
                  Cnpj varchar(14) NULL,
                  RazaoSocial varchar(120) NULL,
                  NomeFantasia varchar(120) NULL,
                  Cnae varchar(7) NULL,
                  RegimeTributario varchar(40) NULL,
                  Cep varchar(8) NULL,
                  Logradouro varchar(120) NULL,
                  Numero varchar(20) NULL,
                  Complemento varchar(60) NULL,
                  NomeBairro varchar(80) NULL,
                  Localidade varchar(80) NULL,
                  Uf varchar(2) NULL,
                  Ibge varchar(7) NULL,
                  Crt int NOT NULL DEFAULT 1,
                  AliquotaPis decimal(8,4) NOT NULL DEFAULT 0,
                  AliquotaCofins decimal(8,4) NOT NULL DEFAULT 0,
                  ProximoEan13 bigint NOT NULL DEFAULT 0,
                  ProximoEan8 int NOT NULL DEFAULT 0,
                  MarkupAtivo tinyint(1) NOT NULL DEFAULT 0,
                  Markup decimal(18,2) NULL,
                  PRIMARY KEY (Id)
              );
              """;
        await ExecutarAsync(connection, sql, cancellationToken);
    }

    private static async Task GarantirColunasEmpresaAsync(DbConnection connection, bool sqlite, CancellationToken cancellationToken)
    {
        if (!await TemTabelaAsync(connection, sqlite, "Empresas", cancellationToken))
            return;

        var colunas = new (string Nome, string Sqlite, string Mysql)[]
        {
            ("Cnpj", "TEXT NULL", "varchar(14) NULL"),
            ("RazaoSocial", "TEXT NULL", "varchar(120) NULL"),
            ("NomeFantasia", "TEXT NULL", "varchar(120) NULL"),
            ("Cnae", "TEXT NULL", "varchar(7) NULL"),
            ("RegimeTributario", "TEXT NULL", "varchar(40) NULL"),
            ("Cep", "TEXT NULL", "varchar(8) NULL"),
            ("Logradouro", "TEXT NULL", "varchar(120) NULL"),
            ("Numero", "TEXT NULL", "varchar(20) NULL"),
            ("Complemento", "TEXT NULL", "varchar(60) NULL"),
            ("NomeBairro", "TEXT NULL", "varchar(80) NULL"),
            ("Localidade", "TEXT NULL", "varchar(80) NULL"),
            ("Uf", "TEXT NULL", "varchar(2) NULL"),
            ("Ibge", "TEXT NULL", "varchar(7) NULL"),
            ("Crt", "INTEGER NOT NULL DEFAULT 1", "int NOT NULL DEFAULT 1"),
            ("AliquotaPis", "NUMERIC NOT NULL DEFAULT 0", "decimal(8,4) NOT NULL DEFAULT 0"),
            ("AliquotaCofins", "NUMERIC NOT NULL DEFAULT 0", "decimal(8,4) NOT NULL DEFAULT 0"),
            ("ProximoEan13", "INTEGER NOT NULL DEFAULT 0", "bigint NOT NULL DEFAULT 0"),
            ("ProximoEan8", "INTEGER NOT NULL DEFAULT 0", "int NOT NULL DEFAULT 0"),
            ("MarkupAtivo", "INTEGER NOT NULL DEFAULT 0", "tinyint(1) NOT NULL DEFAULT 0"),
            ("Markup", "NUMERIC NULL", "decimal(18,2) NULL")
        };
        foreach (var coluna in colunas)
        {
            if (await TemColunaAsync(connection, sqlite, "Empresas", coluna.Nome, cancellationToken))
                continue;

            var sql = sqlite
                ? $"""ALTER TABLE "Empresas" ADD COLUMN "{coluna.Nome}" {coluna.Sqlite};"""
                : $"ALTER TABLE Empresas ADD COLUMN {coluna.Nome} {coluna.Mysql};";
            await ExecutarAsync(connection, sql, cancellationToken);
        }

        if (await TemIndiceAsync(connection, sqlite, "Empresas", "IX_Empresas_Cnpj", cancellationToken))
            return;

        var indice = sqlite
            ? """CREATE UNIQUE INDEX "IX_Empresas_Cnpj" ON "Empresas" ("Cnpj");"""
            : "CREATE UNIQUE INDEX IX_Empresas_Cnpj ON Empresas (Cnpj);";
        await ExecutarAsync(connection, indice, cancellationToken);
    }

    private static async Task<string> EmpresaIdAsync(DbConnection connection, CancellationToken cancellationToken)
    {
        var existente = await EscalarAsync(connection, "SELECT Id FROM Empresas LIMIT 1;", cancellationToken);
        if (!string.IsNullOrWhiteSpace(existente))
            return existente;

        var nome = await EscalarAsync(connection, "SELECT Name FROM Stores ORDER BY CreatedAt LIMIT 1;", cancellationToken);
        if (string.IsNullOrWhiteSpace(nome))
            nome = "Empresa";
        var id = Guid.NewGuid().ToString().ToUpperInvariant();
        await ExecutarAsync(
            connection,
            "INSERT INTO Empresas (Id, Nome, Crt, AliquotaPis, AliquotaCofins, MarkupAtivo, ProximoEan13, ProximoEan8) VALUES (" + Aspas(id) + ", " + Aspas(nome) + ", 1, 0, 0, 0, 0, 0);",
            cancellationToken);
        return id;
    }

    private static async Task GarantirEmpresaNaLojaAsync(
        DbConnection connection,
        bool sqlite,
        string empresaId,
        CancellationToken cancellationToken)
    {
        if (!await TemTabelaAsync(connection, sqlite, "Stores", cancellationToken))
            return;
        if (!await TemColunaAsync(connection, sqlite, "Stores", "EmpresaId", cancellationToken))
        {
            var tipo = sqlite ? "TEXT NULL" : "char(36) NULL";
            var sql = sqlite
                ? """ALTER TABLE "Stores" ADD COLUMN "EmpresaId" TEXT NULL;"""
                : $"ALTER TABLE Stores ADD COLUMN EmpresaId {tipo};";
            await ExecutarAsync(connection, sql, cancellationToken);
        }

        var vazio = sqlite ? "''" : "''";
        await ExecutarAsync(
            connection,
            "UPDATE Stores SET EmpresaId = " + Aspas(empresaId) + " WHERE EmpresaId IS NULL OR EmpresaId = " + vazio + ";",
            cancellationToken);
    }

    private static async Task GarantirPosicaoAsync(DbConnection connection, bool sqlite, CancellationToken cancellationToken)
    {
        if (!await TemTabelaAsync(connection, sqlite, "PrecosLoja", cancellationToken))
        {
            var sql = sqlite
                ? """
                  CREATE TABLE "PrecosLoja" (
                      "ProductId" TEXT NOT NULL,
                      "LojaId" TEXT NOT NULL,
                      "SalePrice" TEXT NOT NULL,
                      "CostPrice" TEXT NULL,
                      "UpdatedAt" TEXT NOT NULL,
                      CONSTRAINT "PK_PrecosLoja" PRIMARY KEY ("ProductId", "LojaId")
                  );
                  """
                : """
                  CREATE TABLE PrecosLoja (
                      ProductId char(36) NOT NULL,
                      LojaId char(36) NOT NULL,
                      SalePrice decimal(18,2) NOT NULL,
                      CostPrice decimal(18,2) NULL,
                      UpdatedAt datetime(6) NOT NULL,
                      PRIMARY KEY (ProductId, LojaId)
                  );
                  """;
            await ExecutarAsync(connection, sql, cancellationToken);
        }

        if (await TemTabelaAsync(connection, sqlite, "SaldosLoja", cancellationToken))
            return;

        var saldos = sqlite
            ? """
              CREATE TABLE "SaldosLoja" (
                  "ProductId" TEXT NOT NULL,
                  "LojaId" TEXT NOT NULL,
                  "Quantity" TEXT NOT NULL,
                  "UpdatedAt" TEXT NOT NULL,
                  CONSTRAINT "PK_SaldosLoja" PRIMARY KEY ("ProductId", "LojaId")
              );
              """
            : """
              CREATE TABLE SaldosLoja (
                  ProductId char(36) NOT NULL,
                  LojaId char(36) NOT NULL,
                  Quantity decimal(18,3) NOT NULL,
                  UpdatedAt datetime(6) NOT NULL,
                  PRIMARY KEY (ProductId, LojaId)
              );
              """;
        await ExecutarAsync(connection, saldos, cancellationToken);
    }

    private static async Task MigrarMestreAsync(
        DbConnection connection,
        bool sqlite,
        string tabela,
        string empresaId,
        string? indiceAntigo,
        string? indiceNovo,
        string? colunaIndice,
        string? colunaNatural,
        CancellationToken cancellationToken)
    {
        if (!await TemTabelaAsync(connection, sqlite, tabela, cancellationToken))
            return;
        if (!await TemColunaAsync(connection, sqlite, tabela, "LojaId", cancellationToken))
            return;

        if (!await TemColunaAsync(connection, sqlite, tabela, "EmpresaId", cancellationToken))
        {
            var sql = sqlite
                ? $"""ALTER TABLE "{tabela}" ADD COLUMN "EmpresaId" TEXT NULL;"""
                : $"ALTER TABLE {tabela} ADD COLUMN EmpresaId char(36) NULL;";
            await ExecutarAsync(connection, sql, cancellationToken);
        }

        await ExecutarAsync(
            connection,
            $"UPDATE {Qualificar(sqlite, tabela)} SET {Qualificar(sqlite, "EmpresaId")} = {Aspas(empresaId)} WHERE {Qualificar(sqlite, "EmpresaId")} IS NULL OR {Qualificar(sqlite, "EmpresaId")} = '';",
            cancellationToken);

        if (indiceAntigo is not null)
            await RemoverIndiceAsync(connection, sqlite, tabela, indiceAntigo, cancellationToken);
        await RemoverColunaAsync(connection, sqlite, tabela, "LojaId", cancellationToken);
        if (indiceNovo is not null && colunaIndice is not null && colunaNatural is not null)
            await GarantirIndiceAsync(connection, sqlite, tabela, indiceNovo, colunaIndice, colunaNatural, cancellationToken);
    }

    private static async Task CopiarPosicaoAsync(DbConnection connection, bool sqlite, CancellationToken cancellationToken)
    {
        if (!await TemColunaAsync(connection, sqlite, "Products", "SalePrice", cancellationToken))
            return;
        if (!await TemColunaAsync(connection, sqlite, "Products", "LojaId", cancellationToken))
            return;

        var produtos = Qualificar(sqlite, "Products");
        var precos = Qualificar(sqlite, "PrecosLoja");
        var saldos = Qualificar(sqlite, "SaldosLoja");
        await ExecutarAsync(connection, $"""
            INSERT INTO {precos} ({Qualificar(sqlite, "ProductId")}, {Qualificar(sqlite, "LojaId")}, {Qualificar(sqlite, "SalePrice")}, {Qualificar(sqlite, "CostPrice")}, {Qualificar(sqlite, "UpdatedAt")})
            SELECT {Qualificar(sqlite, "Id")}, {Qualificar(sqlite, "LojaId")}, {Qualificar(sqlite, "SalePrice")}, {Qualificar(sqlite, "CostPrice")}, {Qualificar(sqlite, "UpdatedAt")}
            FROM {produtos}
            WHERE NOT EXISTS (
                SELECT 1 FROM {precos} AS preco
                WHERE preco.{Qualificar(sqlite, "ProductId")} = {produtos}.{Qualificar(sqlite, "Id")}
                  AND preco.{Qualificar(sqlite, "LojaId")} = {produtos}.{Qualificar(sqlite, "LojaId")}
            );
            """, cancellationToken);
        await ExecutarAsync(connection, $"""
            INSERT INTO {saldos} ({Qualificar(sqlite, "ProductId")}, {Qualificar(sqlite, "LojaId")}, {Qualificar(sqlite, "Quantity")}, {Qualificar(sqlite, "UpdatedAt")})
            SELECT {Qualificar(sqlite, "Id")}, {Qualificar(sqlite, "LojaId")}, {Qualificar(sqlite, "StockQuantity")}, {Qualificar(sqlite, "UpdatedAt")}
            FROM {produtos}
            WHERE NOT EXISTS (
                SELECT 1 FROM {saldos} AS saldo
                WHERE saldo.{Qualificar(sqlite, "ProductId")} = {produtos}.{Qualificar(sqlite, "Id")}
                  AND saldo.{Qualificar(sqlite, "LojaId")} = {produtos}.{Qualificar(sqlite, "LojaId")}
            );
            """, cancellationToken);
    }

    private static async Task<List<string>> ConflitosAsync(DbConnection connection, bool sqlite, CancellationToken cancellationToken)
    {
        var conflitos = new List<string>();
        conflitos.AddRange(await RepetidosAsync(connection, sqlite, "Categories", "Name", false, "categoria", cancellationToken));
        conflitos.AddRange(await RepetidosAsync(connection, sqlite, "Products", "Sku", true, "SKU", cancellationToken));
        conflitos.AddRange(await RepetidosAsync(connection, sqlite, "FormasPagamento", "Descricao", false, "forma", cancellationToken));
        conflitos.AddRange(await RepetidosAsync(connection, sqlite, "Clientes", "Documento", true, "documento", cancellationToken));
        return conflitos;
    }

    private static async Task<List<string>> RepetidosAsync(
        DbConnection connection,
        bool sqlite,
        string tabela,
        string coluna,
        bool ignorarVazio,
        string rotulo,
        CancellationToken cancellationToken)
    {
        if (!await TemTabelaAsync(connection, sqlite, tabela, cancellationToken))
            return [];
        if (!await TemColunaAsync(connection, sqlite, tabela, coluna, cancellationToken))
            return [];

        var filtro = ignorarVazio
            ? $" WHERE {Qualificar(sqlite, coluna)} IS NOT NULL AND {Qualificar(sqlite, coluna)} <> ''"
            : string.Empty;
        var sql = $"""
            SELECT {Qualificar(sqlite, coluna)}
            FROM {Qualificar(sqlite, tabela)}{filtro}
            GROUP BY {Qualificar(sqlite, coluna)}
            HAVING COUNT(*) > 1;
            """;
        var valores = await ListaAsync(connection, sql, cancellationToken);
        return valores.Select(valor => rotulo + " " + valor).ToList();
    }

    private static async Task GarantirIndiceAsync(
        DbConnection connection,
        bool sqlite,
        string tabela,
        string indice,
        string esquerda,
        string direita,
        CancellationToken cancellationToken)
    {
        if (!await TemTabelaAsync(connection, sqlite, tabela, cancellationToken))
            return;
        if (await TemIndiceAsync(connection, sqlite, tabela, indice, cancellationToken))
            return;

        var sql = sqlite
            ? $"""CREATE UNIQUE INDEX "{indice}" ON "{tabela}" ("{esquerda}", "{direita}");"""
            : $"CREATE UNIQUE INDEX {indice} ON {tabela} ({esquerda}, {direita});";
        await ExecutarAsync(connection, sql, cancellationToken);
    }

    private static async Task GarantirGatilhosPosicaoAsync(DbConnection connection, bool sqlite, CancellationToken cancellationToken)
    {
        await GatilhoAsync(connection, sqlite, "PrecosLoja", cancellationToken);
        await GatilhoAsync(connection, sqlite, "SaldosLoja", cancellationToken);
    }

    private static async Task GatilhoAsync(DbConnection connection, bool sqlite, string tabela, CancellationToken cancellationToken)
    {
        if (!await TemTabelaAsync(connection, sqlite, tabela, cancellationToken))
            return;

        var gatilho = "trg_" + tabela + "_UpdatedAt";
        if (sqlite)
        {
            await ExecutarAsync(connection, $"""DROP TRIGGER IF EXISTS "{gatilho}";""", cancellationToken);
            await ExecutarAsync(connection, $"""
                CREATE TRIGGER "{gatilho}"
                AFTER UPDATE ON "{tabela}"
                FOR EACH ROW
                WHEN NEW."UpdatedAt" = OLD."UpdatedAt"
                BEGIN
                    UPDATE "{tabela}"
                    SET "UpdatedAt" = strftime('%Y-%m-%d %H:%M:%f', 'now')
                    WHERE "ProductId" = NEW."ProductId" AND "LojaId" = NEW."LojaId";
                END;
                """, cancellationToken);
            return;
        }

        await ExecutarAsync(connection, $"DROP TRIGGER IF EXISTS {gatilho};", cancellationToken);
        await ExecutarAsync(connection, $"""
            CREATE TRIGGER {gatilho}
            BEFORE UPDATE ON {tabela}
            FOR EACH ROW
            SET NEW.UpdatedAt = IF(NEW.UpdatedAt = OLD.UpdatedAt, UTC_TIMESTAMP(6), NEW.UpdatedAt);
            """, cancellationToken);
    }

    private static async Task RemoverIndiceAsync(
        DbConnection connection,
        bool sqlite,
        string tabela,
        string indice,
        CancellationToken cancellationToken)
    {
        if (!await TemIndiceAsync(connection, sqlite, tabela, indice, cancellationToken))
            return;

        var sql = sqlite
            ? $"""DROP INDEX "{indice}";"""
            : $"DROP INDEX {indice} ON {tabela};";
        await ExecutarAsync(connection, sql, cancellationToken);
    }

    private static async Task RemoverColunaAsync(
        DbConnection connection,
        bool sqlite,
        string tabela,
        string coluna,
        CancellationToken cancellationToken)
    {
        if (!await TemColunaAsync(connection, sqlite, tabela, coluna, cancellationToken))
            return;

        var sql = sqlite
            ? $"""ALTER TABLE "{tabela}" DROP COLUMN "{coluna}";"""
            : $"ALTER TABLE {tabela} DROP COLUMN {coluna};";
        await ExecutarAsync(connection, sql, cancellationToken);
    }

    private static string Qualificar(bool sqlite, string nome) => sqlite ? "\"" + nome + "\"" : nome;

    private static string Aspas(string valor) => "'" + valor.Replace("'", "''", StringComparison.Ordinal) + "'";

    private static async Task<bool> TemTabelaAsync(DbConnection connection, bool sqlite, string tabela, CancellationToken cancellationToken)
    {
        var sql = sqlite
            ? "SELECT 1 FROM sqlite_master WHERE type = 'table' AND name = " + Aspas(tabela) + " LIMIT 1;"
            : "SELECT 1 FROM information_schema.TABLES WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = " + Aspas(tabela) + " LIMIT 1;";
        return await EscalarAsync(connection, sql, cancellationToken) is not null;
    }

    private static async Task<bool> TemColunaAsync(
        DbConnection connection,
        bool sqlite,
        string tabela,
        string coluna,
        CancellationToken cancellationToken)
    {
        if (sqlite)
        {
            var sql = "SELECT 1 FROM pragma_table_info(" + Aspas(tabela) + ") WHERE name = " + Aspas(coluna) + " LIMIT 1;";
            return await EscalarAsync(connection, sql, cancellationToken) is not null;
        }

        var mysql = """
            SELECT 1 FROM information_schema.COLUMNS
            WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 
            """ + Aspas(tabela) + " AND COLUMN_NAME = " + Aspas(coluna) + " LIMIT 1;";
        return await EscalarAsync(connection, mysql, cancellationToken) is not null;
    }

    private static async Task<bool> TemIndiceAsync(
        DbConnection connection,
        bool sqlite,
        string tabela,
        string indice,
        CancellationToken cancellationToken)
    {
        var sql = sqlite
            ? "SELECT 1 FROM sqlite_master WHERE type = 'index' AND name = " + Aspas(indice) + " LIMIT 1;"
            : "SELECT 1 FROM information_schema.STATISTICS WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = " + Aspas(tabela) + " AND INDEX_NAME = " + Aspas(indice) + " LIMIT 1;";
        return await EscalarAsync(connection, sql, cancellationToken) is not null;
    }

    private static async Task<string?> EscalarAsync(DbConnection connection, string sql, CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        var resultado = await command.ExecuteScalarAsync(cancellationToken);
        return resultado is null or DBNull ? null : Convert.ToString(resultado, CultureInfo.InvariantCulture);
    }

    private static async Task<List<string>> ListaAsync(DbConnection connection, string sql, CancellationToken cancellationToken)
    {
        var valores = new List<string>();
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            if (!reader.IsDBNull(0))
                valores.Add(reader.GetString(0));
        }

        return valores;
    }

    private static async Task ExecutarAsync(DbConnection connection, string sql, CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        await command.ExecuteNonQueryAsync(cancellationToken);
    }
}
