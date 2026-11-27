using System.Data;
using Microsoft.EntityFrameworkCore;

namespace AcaiPos.Api.Persistence;

public static class CatalogoSchema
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
            if (!await ExisteAsync(connection, sqlite, "Categories", cancellationToken))
            {
                await ExecutarAsync(connection, sqlite ? CategoriasSqlite : CategoriasMysql, cancellationToken);
                await ExecutarAsync(connection, sqlite
                    ? """CREATE UNIQUE INDEX "IX_Categories_EmpresaId_Name" ON "Categories" ("EmpresaId", "Name");"""
                    : "SELECT 1;", cancellationToken);
            }
            if (!await ExisteAsync(connection, sqlite, "Products", cancellationToken))
            {
                await ExecutarAsync(connection, sqlite ? ProdutosSqlite : ProdutosMysql, cancellationToken);
                if (sqlite)
                    await ExecutarAsync(connection, """CREATE UNIQUE INDEX "IX_Products_EmpresaId_Sku" ON "Products" ("EmpresaId", "Sku");""", cancellationToken);
            }
            if (!await ExisteAsync(connection, sqlite, "ProductCategories", cancellationToken))
                await ExecutarAsync(connection, sqlite ? VinculosSqlite : VinculosMysql, cancellationToken);
            if (!await ExisteAsync(connection, sqlite, "ProductImages", cancellationToken))
                await ExecutarAsync(connection, sqlite ? ImagensSqlite : ImagensMysql, cancellationToken);
            if (!await ExisteAsync(connection, sqlite, "FormasPagamento", cancellationToken))
            {
                await ExecutarAsync(connection, sqlite ? FormasSqlite : FormasMysql, cancellationToken);
                if (sqlite)
                    await ExecutarAsync(connection, """CREATE UNIQUE INDEX "IX_FormasPagamento_EmpresaId_Descricao" ON "FormasPagamento" ("EmpresaId", "Descricao");""", cancellationToken);
            }

            await ConverterFormaPagamentoAsync(connection, sqlite, cancellationToken);
            await GarantirPessoasAsync(connection, sqlite, cancellationToken);
            await GarantirIdentidadeAsync(connection, sqlite, cancellationToken);
            await GarantirGatilhosUpdatedAtAsync(connection, sqlite, cancellationToken);
            if (await ExisteAsync(connection, sqlite, "StockMovements", cancellationToken))
            {
                var texto = sqlite ? "TEXT NULL" : "varchar(250) NULL";
                var identificador = sqlite ? "TEXT NULL" : "char(36) NULL";
                await ColunaAsync(connection, sqlite, "StockMovements", "Observacao", texto, cancellationToken);
                await ColunaAsync(connection, sqlite, "StockMovements", "OperacaoId", identificador, cancellationToken);
                await ColunaAsync(connection, sqlite, "StockMovements", "MovimentoManualId", identificador, cancellationToken);
            }

            if (await ExisteAsync(connection, sqlite, "Products", cancellationToken))
            {
                await ColunaAsync(connection, sqlite, "Products", "IcmsCst", sqlite ? "TEXT NOT NULL DEFAULT '40'" : "varchar(2) NOT NULL DEFAULT '40'", cancellationToken);
                await ColunaAsync(connection, sqlite, "Products", "AliquotaIcms", sqlite ? "NUMERIC NOT NULL DEFAULT 0" : "decimal(8,4) NOT NULL DEFAULT 0", cancellationToken);
            }

            if (await ExisteAsync(connection, sqlite, "Products", cancellationToken) && !sqlite)
            {
                await ExecutarAsync(connection, "ALTER TABLE Products MODIFY Sku varchar(40) NULL;", cancellationToken);
                await ExecutarAsync(connection, "UPDATE Products SET Sku = NULL WHERE Sku = '';", cancellationToken);
            }

            if (!await ExisteAsync(connection, sqlite, "ClientesEnderecos", cancellationToken))
            {
                await ExecutarAsync(connection, sqlite ? EnderecosSqlite : EnderecosMysql, cancellationToken);
                if (sqlite)
                    await ExecutarAsync(connection, """CREATE INDEX "IX_ClientesEnderecos_ClienteId" ON "ClientesEnderecos" ("ClienteId");""", cancellationToken);
            }

            if (await ExisteAsync(connection, sqlite, "ClientesEnderecos", cancellationToken))
                await ColunaAsync(connection, sqlite, "ClientesEnderecos", "Ibge", sqlite ? "TEXT NULL" : "varchar(7) NULL", cancellationToken);
        }
        finally
        {
            if (abriu)
                await connection.CloseAsync();
        }
    }

    private static async Task ConverterFormaPagamentoAsync(System.Data.Common.DbConnection connection, bool sqlite, CancellationToken cancellationToken)
    {
        if (!await ExisteAsync(connection, sqlite, "Payments", cancellationToken))
            return;

        if (!await ColunaInteiraAsync(connection, sqlite, cancellationToken))
            return;

        if (sqlite)
        {
            await ExecutarAsync(connection, """
                CREATE TABLE "Payments__guid" (
                    "Id" TEXT NOT NULL CONSTRAINT "PK_Payments" PRIMARY KEY,
                    "SaleId" TEXT NOT NULL,
                    "FormaPagamentoId" TEXT NOT NULL,
                    "Descricao" TEXT NOT NULL,
                    "Amount" TEXT NOT NULL,
                    "AmountReceived" TEXT NULL,
                    "ChangeAmount" TEXT NOT NULL,
                    "ExternalReference" TEXT NULL,
                    "Status" INTEGER NOT NULL,
                    "PaidAt" TEXT NOT NULL
                );
                """, cancellationToken);
            await ExecutarAsync(connection, """
                INSERT INTO "Payments__guid"
                SELECT "Id", "SaleId",
                    CASE "FormaPagamentoId"
                        WHEN 1 THEN '00000000-0000-4000-8000-000000000001'
                        WHEN 2 THEN '00000000-0000-4000-8000-000000000002'
                        WHEN 3 THEN '00000000-0000-4000-8000-000000000003'
                        WHEN 4 THEN '00000000-0000-4000-8000-000000000004'
                        ELSE '00000000-0000-4000-8000-000000000004'
                    END,
                    "Descricao", "Amount", "AmountReceived", "ChangeAmount", "ExternalReference", "Status", "PaidAt"
                FROM "Payments";
                """, cancellationToken);
            await ExecutarAsync(connection, """DROP TABLE "Payments";""", cancellationToken);
            await ExecutarAsync(connection, """ALTER TABLE "Payments__guid" RENAME TO "Payments";""", cancellationToken);
            return;
        }

        await ExecutarAsync(connection, """
            ALTER TABLE Payments ADD COLUMN FormaPagamentoGuid char(36) NULL;
            """, cancellationToken);
        await ExecutarAsync(connection, """
            UPDATE Payments SET FormaPagamentoGuid = CASE FormaPagamentoId
                WHEN 1 THEN '00000000-0000-4000-8000-000000000001'
                WHEN 2 THEN '00000000-0000-4000-8000-000000000002'
                WHEN 3 THEN '00000000-0000-4000-8000-000000000003'
                WHEN 4 THEN '00000000-0000-4000-8000-000000000004'
                ELSE '00000000-0000-4000-8000-000000000004'
            END;
            """, cancellationToken);
        await ExecutarAsync(connection, "ALTER TABLE Payments DROP COLUMN FormaPagamentoId;", cancellationToken);
        await ExecutarAsync(connection, "ALTER TABLE Payments CHANGE FormaPagamentoGuid FormaPagamentoId char(36) NOT NULL;", cancellationToken);
    }

    private static async Task<bool> ColunaInteiraAsync(System.Data.Common.DbConnection connection, bool sqlite, CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = sqlite
            ? "SELECT type FROM pragma_table_info('Payments') WHERE name = 'FormaPagamentoId' LIMIT 1;"
            : """
              SELECT DATA_TYPE FROM information_schema.COLUMNS
              WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'Payments' AND COLUMN_NAME = 'FormaPagamentoId'
              LIMIT 1;
              """;
        var result = await command.ExecuteScalarAsync(cancellationToken);
        var tipo = result?.ToString() ?? string.Empty;
        return tipo.Contains("int", StringComparison.OrdinalIgnoreCase);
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

    private static async Task GarantirGatilhosUpdatedAtAsync(
        System.Data.Common.DbConnection connection,
        bool sqlite,
        CancellationToken cancellationToken)
    {
        foreach (var tabela in new[] { "Products", "Categories", "FormasPagamento", "Clientes", "Vendedores" })
        {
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
                        WHERE "Id" = NEW."Id";
                    END;
                    """, cancellationToken);
                continue;
            }

            await ExecutarAsync(connection, $"DROP TRIGGER IF EXISTS {gatilho};", cancellationToken);
            await ExecutarAsync(connection, $"""
                CREATE TRIGGER {gatilho}
                BEFORE UPDATE ON {tabela}
                FOR EACH ROW
                SET NEW.UpdatedAt = IF(NEW.UpdatedAt = OLD.UpdatedAt, UTC_TIMESTAMP(6), NEW.UpdatedAt);
                """, cancellationToken);
        }
    }

    private static async Task GarantirPessoasAsync(
        System.Data.Common.DbConnection connection,
        bool sqlite,
        CancellationToken cancellationToken)
    {
        if (!await ExisteAsync(connection, sqlite, "Clientes", cancellationToken))
            await ExecutarAsync(connection, sqlite ? PessoasSqlite("Clientes") : PessoasMysql("Clientes"), cancellationToken);
        if (!await ExisteAsync(connection, sqlite, "Vendedores", cancellationToken))
            await ExecutarAsync(connection, sqlite ? PessoasSqlite("Vendedores") : PessoasMysql("Vendedores"), cancellationToken);

        await ColunaAsync(connection, sqlite, "Sales", "ClienteId", sqlite ? "TEXT NULL" : "char(36) NULL", cancellationToken);
        await ColunaAsync(connection, sqlite, "Sales", "ClienteNome", sqlite ? "TEXT NULL" : "varchar(120) NULL", cancellationToken);
        await ColunaAsync(connection, sqlite, "Sales", "VendedorId", sqlite ? "TEXT NULL" : "char(36) NULL", cancellationToken);
        await ColunaAsync(connection, sqlite, "Sales", "VendedorNome", sqlite ? "TEXT NULL" : "varchar(120) NULL", cancellationToken);
        await ColunaAsync(connection, sqlite, "Vendedores", "Comissao", sqlite ? "TEXT NOT NULL DEFAULT '0.0'" : "decimal(18,2) NOT NULL DEFAULT 0", cancellationToken);
        await ColunaAsync(connection, sqlite, "Sales", "Comissao", sqlite ? "TEXT NOT NULL DEFAULT '0.0'" : "decimal(18,2) NOT NULL DEFAULT 0", cancellationToken);
    }

    private static string PessoasSqlite(string tabela) => $"""
        CREATE TABLE "{tabela}" (
            "Id" TEXT NOT NULL CONSTRAINT "PK_{tabela}" PRIMARY KEY,
            "EmpresaId" TEXT NOT NULL,
            "Nome" TEXT NOT NULL,
            "Documento" TEXT NULL,
            "Telefone" TEXT NULL,
            "TelefoneSecundario" TEXT NULL,
            "Foto" BLOB NULL,
            "CreatedAt" TEXT NOT NULL,
            "UpdatedAt" TEXT NOT NULL,
            "DeletedAt" TEXT NULL,
            "SyncStatus" INTEGER NOT NULL
        );
        """;

    private static string PessoasMysql(string tabela) => $"""
        CREATE TABLE IF NOT EXISTS {tabela} (
            Id char(36) NOT NULL,
            EmpresaId char(36) NOT NULL,
            Nome varchar(120) NOT NULL,
            Documento varchar(14) NULL,
            Telefone varchar(15) NULL,
            TelefoneSecundario varchar(15) NULL,
            Foto longblob NULL,
            CreatedAt datetime(6) NOT NULL,
            UpdatedAt datetime(6) NOT NULL,
            DeletedAt datetime(6) NULL,
            SyncStatus int NOT NULL,
            PRIMARY KEY (Id)
        ) CHARACTER SET utf8mb4;
        """;

    private static async Task ColunaAsync(
        System.Data.Common.DbConnection connection,
        bool sqlite,
        string tabela,
        string coluna,
        string tipo,
        CancellationToken cancellationToken)
    {
        if (await TemColunaAsync(connection, sqlite, tabela, coluna, cancellationToken))
            return;

        var sql = sqlite
            ? $"""ALTER TABLE "{tabela}" ADD COLUMN "{coluna}" {tipo};"""
            : $"ALTER TABLE {tabela} ADD COLUMN {coluna} {tipo};";
        await ExecutarAsync(connection, sql, cancellationToken);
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
            command.CommandText = $"""SELECT COUNT(*) FROM pragma_table_info('{tabela}') WHERE name = $nome;""";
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

    private const string CategoriasSqlite = """
        CREATE TABLE "Categories" (
            "Id" TEXT NOT NULL CONSTRAINT "PK_Categories" PRIMARY KEY,
            "EmpresaId" TEXT NOT NULL,
            "Name" TEXT NOT NULL,
            "Description" TEXT NULL,
            "IsActive" INTEGER NOT NULL,
            "IsDefault" INTEGER NOT NULL,
            "SortOrder" INTEGER NOT NULL,
            "CreatedAt" TEXT NOT NULL,
            "UpdatedAt" TEXT NOT NULL,
            "DeletedAt" TEXT NULL,
            "SyncStatus" INTEGER NOT NULL
        );
        """;

    private const string ProdutosSqlite = """
        CREATE TABLE "Products" (
            "Id" TEXT NOT NULL CONSTRAINT "PK_Products" PRIMARY KEY,
            "EmpresaId" TEXT NOT NULL,
            "Name" TEXT NOT NULL,
            "Sku" TEXT NULL,
            "Barcode" TEXT NULL,
            "UnitOfMeasure" TEXT NOT NULL,
            "Ncm" TEXT NOT NULL,
            "Cfop" TEXT NOT NULL,
            "Origem" INTEGER NOT NULL,
            "Csosn" TEXT NOT NULL,
            "Cest" TEXT NULL,
            "PisCst" TEXT NOT NULL,
            "CofinsCst" TEXT NOT NULL,
            "IbsCbsCst" TEXT NOT NULL,
            "CClassTrib" TEXT NOT NULL,
            "IcmsCst" TEXT NOT NULL DEFAULT '40',
            "AliquotaIcms" NUMERIC NOT NULL DEFAULT 0,
            "IsActive" INTEGER NOT NULL,
            "CreatedAt" TEXT NOT NULL,
            "UpdatedAt" TEXT NOT NULL,
            "DeletedAt" TEXT NULL,
            "SyncStatus" INTEGER NOT NULL
        );
        """;

    private const string VinculosSqlite = """
        CREATE TABLE "ProductCategories" (
            "ProductId" TEXT NOT NULL,
            "CategoryId" TEXT NOT NULL,
            CONSTRAINT "PK_ProductCategories" PRIMARY KEY ("ProductId", "CategoryId")
        );
        """;

    private const string FormasSqlite = """
        CREATE TABLE "FormasPagamento" (
            "Id" TEXT NOT NULL CONSTRAINT "PK_FormasPagamento" PRIMARY KEY,
            "EmpresaId" TEXT NOT NULL,
            "Descricao" TEXT NOT NULL,
            "CalculaTroco" INTEGER NOT NULL,
            "IsParcela" INTEGER NOT NULL,
            "CorRgbBotao" TEXT NOT NULL,
            "Ordem" INTEGER NOT NULL,
            "IsEnable" INTEGER NOT NULL,
            "CodigoTpag" TEXT NOT NULL,
            "UpdatedAt" TEXT NOT NULL,
            "DeletedAt" TEXT NULL
        );
        """;

    private const string CategoriasMysql = """
        CREATE TABLE Categories (
            Id char(36) NOT NULL,
            EmpresaId char(36) NOT NULL,
            Name varchar(80) NOT NULL,
            Description varchar(250) NULL,
            IsActive tinyint(1) NOT NULL,
            IsDefault tinyint(1) NOT NULL,
            SortOrder int NOT NULL,
            CreatedAt datetime(6) NOT NULL,
            UpdatedAt datetime(6) NOT NULL,
            DeletedAt datetime(6) NULL,
            SyncStatus int NOT NULL,
            PRIMARY KEY (Id),
            UNIQUE KEY IX_Categories_EmpresaId_Name (EmpresaId, Name)
        );
        """;

    private const string ProdutosMysql = """
        CREATE TABLE Products (
            Id char(36) NOT NULL,
            EmpresaId char(36) NOT NULL,
            Name varchar(120) NOT NULL,
            Sku varchar(40) NULL,
            Barcode varchar(60) NULL,
            UnitOfMeasure varchar(10) NOT NULL,
            Ncm varchar(8) NOT NULL,
            Cfop varchar(4) NOT NULL,
            Origem int NOT NULL,
            Csosn varchar(3) NOT NULL,
            Cest varchar(7) NULL,
            PisCst varchar(2) NOT NULL,
            CofinsCst varchar(2) NOT NULL,
            IbsCbsCst varchar(3) NOT NULL,
            CClassTrib varchar(6) NOT NULL,
            IcmsCst varchar(2) NOT NULL DEFAULT '40',
            AliquotaIcms decimal(8,4) NOT NULL DEFAULT 0,
            IsActive tinyint(1) NOT NULL,
            CreatedAt datetime(6) NOT NULL,
            UpdatedAt datetime(6) NOT NULL,
            DeletedAt datetime(6) NULL,
            SyncStatus int NOT NULL,
            PRIMARY KEY (Id),
            UNIQUE KEY IX_Products_EmpresaId_Sku (EmpresaId, Sku)
        );
        """;

    private const string ImagensSqlite = """
        CREATE TABLE "ProductImages" (
            "Id" TEXT NOT NULL CONSTRAINT "PK_ProductImages" PRIMARY KEY,
            "ProductId" TEXT NOT NULL,
            "Ordem" INTEGER NOT NULL,
            "Conteudo" TEXT NOT NULL,
            "EhVitrine" INTEGER NOT NULL,
            "CreatedAt" TEXT NOT NULL,
            "UpdatedAt" TEXT NOT NULL,
            "DeletedAt" TEXT NULL,
            "SyncStatus" INTEGER NOT NULL,
            CONSTRAINT "FK_ProductImages_Products_ProductId" FOREIGN KEY ("ProductId") REFERENCES "Products" ("Id") ON DELETE CASCADE
        );
        """;

    private const string ImagensMysql = """
        CREATE TABLE ProductImages (
            Id char(36) NOT NULL,
            ProductId char(36) NOT NULL,
            Ordem int NOT NULL,
            Conteudo mediumtext NOT NULL,
            EhVitrine tinyint(1) NOT NULL,
            CreatedAt datetime(6) NOT NULL,
            UpdatedAt datetime(6) NOT NULL,
            DeletedAt datetime(6) NULL,
            SyncStatus int NOT NULL,
            PRIMARY KEY (Id),
            KEY IX_ProductImages_ProductId (ProductId),
            CONSTRAINT FK_ProductImages_Products_ProductId FOREIGN KEY (ProductId) REFERENCES Products (Id) ON DELETE CASCADE
        );
        """;

    private const string VinculosMysql = """
        CREATE TABLE ProductCategories (
            ProductId char(36) NOT NULL,
            CategoryId char(36) NOT NULL,
            PRIMARY KEY (ProductId, CategoryId)
        );
        """;

    private const string FormasMysql = """
        CREATE TABLE FormasPagamento (
            Id char(36) NOT NULL,
            EmpresaId char(36) NOT NULL,
            Descricao varchar(50) NOT NULL,
            CalculaTroco tinyint(1) NOT NULL,
            IsParcela tinyint(1) NOT NULL,
            CorRgbBotao varchar(7) NOT NULL,
            Ordem int NOT NULL,
            IsEnable tinyint(1) NOT NULL,
            CodigoTpag varchar(2) NOT NULL,
            UpdatedAt datetime(6) NOT NULL,
            DeletedAt datetime(6) NULL,
            PRIMARY KEY (Id),
            UNIQUE KEY IX_FormasPagamento_EmpresaId_Descricao (EmpresaId, Descricao)
        );
        """;

    private static async Task GarantirIdentidadeAsync(System.Data.Common.DbConnection connection, bool sqlite, CancellationToken cancellationToken)
    {
        if (!await ExisteAsync(connection, sqlite, "Users", cancellationToken))
        {
            await ExecutarAsync(connection, sqlite ? UsuariosSqlite : UsuariosMysql, cancellationToken);
            if (sqlite)
                await ExecutarAsync(connection, """CREATE UNIQUE INDEX "IX_Users_Username" ON "Users" ("Username");""", cancellationToken);
        }

        if (!await ExisteAsync(connection, sqlite, "VinculosLoja", cancellationToken))
        {
            await ExecutarAsync(connection, sqlite ? VinculosLojaSqlite : VinculosLojaMysql, cancellationToken);
            if (sqlite)
                await ExecutarAsync(connection, """CREATE UNIQUE INDEX "IX_VinculosLoja_UsuarioId_LojaId" ON "VinculosLoja" ("UsuarioId", "LojaId");""", cancellationToken);
        }

        await ColunaAsync(
            connection,
            sqlite,
            "Users",
            "PedidosEmBlocos",
            sqlite ? "INTEGER NOT NULL DEFAULT 0" : "tinyint(1) NOT NULL DEFAULT 0",
            cancellationToken);
    }

    private const string UsuariosSqlite = """
        CREATE TABLE "Users" (
            "Id" TEXT NOT NULL CONSTRAINT "PK_Users" PRIMARY KEY,
            "Name" TEXT NOT NULL,
            "Username" TEXT NOT NULL,
            "PinHash" TEXT NOT NULL,
            "Role" INTEGER NOT NULL,
            "IsActive" INTEGER NOT NULL,
            "CreatedAt" TEXT NOT NULL,
            "UpdatedAt" TEXT NOT NULL,
            "DeletedAt" TEXT NULL,
            "SyncStatus" INTEGER NOT NULL,
            "SenhaHash" TEXT NULL,
            "FalhasAcesso" INTEGER NOT NULL DEFAULT 0,
            "BloqueadoAte" TEXT NULL,
            "PedidosEmBlocos" INTEGER NOT NULL DEFAULT 0
        );
        """;

    private const string VinculosLojaSqlite = """
        CREATE TABLE "VinculosLoja" (
            "Id" TEXT NOT NULL CONSTRAINT "PK_VinculosLoja" PRIMARY KEY,
            "UsuarioId" TEXT NOT NULL,
            "LojaId" TEXT NOT NULL,
            "Papel" INTEGER NOT NULL
        );
        """;

    private const string UsuariosMysql = """
        CREATE TABLE Users (
            Id char(36) NOT NULL,
            Name varchar(120) NOT NULL,
            Username varchar(60) NOT NULL,
            PinHash varchar(500) NOT NULL,
            Role int NOT NULL,
            IsActive tinyint(1) NOT NULL,
            CreatedAt datetime(6) NOT NULL,
            UpdatedAt datetime(6) NOT NULL,
            DeletedAt datetime(6) NULL,
            SyncStatus int NOT NULL,
            SenhaHash varchar(500) NULL,
            FalhasAcesso int NOT NULL DEFAULT 0,
            BloqueadoAte datetime(6) NULL,
            PedidosEmBlocos tinyint(1) NOT NULL DEFAULT 0,
            PRIMARY KEY (Id),
            UNIQUE KEY IX_Users_Username (Username)
        );
        """;

    private const string VinculosLojaMysql = """
        CREATE TABLE VinculosLoja (
            Id char(36) NOT NULL,
            UsuarioId char(36) NOT NULL,
            LojaId char(36) NOT NULL,
            Papel int NOT NULL,
            PRIMARY KEY (Id),
            UNIQUE KEY IX_VinculosLoja_UsuarioId_LojaId (UsuarioId, LojaId)
        );
        """;

    private const string EnderecosSqlite = """
        CREATE TABLE "ClientesEnderecos" (
            "Id" TEXT NOT NULL CONSTRAINT "PK_ClientesEnderecos" PRIMARY KEY,
            "ClienteId" TEXT NOT NULL,
            "Apelido" TEXT NULL,
            "Logradouro" TEXT NOT NULL,
            "Numero" TEXT NOT NULL,
            "Complemento" TEXT NULL,
            "Bairro" TEXT NOT NULL,
            "Cidade" TEXT NOT NULL,
            "Uf" TEXT NOT NULL,
            "Cep" TEXT NOT NULL,
            "Ibge" TEXT NULL,
            "Entrega" INTEGER NOT NULL
        );
        """;

    private const string EnderecosMysql = """
        CREATE TABLE ClientesEnderecos (
            Id char(36) NOT NULL,
            ClienteId char(36) NOT NULL,
            Apelido varchar(40) NULL,
            Logradouro varchar(120) NOT NULL,
            Numero varchar(20) NOT NULL,
            Complemento varchar(60) NULL,
            Bairro varchar(80) NOT NULL,
            Cidade varchar(80) NOT NULL,
            Uf varchar(2) NOT NULL,
            Cep varchar(8) NOT NULL,
            Ibge varchar(7) NULL,
            Entrega tinyint(1) NOT NULL,
            PRIMARY KEY (Id),
            KEY IX_ClientesEnderecos_ClienteId (ClienteId)
        );
        """;
}
