using System.Data;
using Microsoft.EntityFrameworkCore;

namespace AcaiPos.Api.Persistence;

public static class EntradaNFeSchema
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
            CREATE TABLE IF NOT EXISTS "Fornecedores" (
                "Id" TEXT NOT NULL CONSTRAINT "PK_Fornecedores" PRIMARY KEY,
                "EmpresaId" TEXT NOT NULL,
                "Cnpj" TEXT NOT NULL,
                "Nome" TEXT NOT NULL,
                "Fantasia" TEXT NULL,
                "InscricaoEstadual" TEXT NULL,
                "Endereco" TEXT NULL,
                "Bairro" TEXT NULL,
                "Municipio" TEXT NULL,
                "Uf" TEXT NULL,
                "Cep" TEXT NULL,
                "Telefone" TEXT NULL
            );
            """, cancellationToken);
        await ExecutarAsync(connection, """CREATE UNIQUE INDEX IF NOT EXISTS "IX_Fornecedores_EmpresaId_Cnpj" ON "Fornecedores" ("EmpresaId", "Cnpj");""", cancellationToken);
        await ExecutarAsync(connection, """
            CREATE TABLE IF NOT EXISTS "VinculosProdutoFornecedor" (
                "Id" TEXT NOT NULL CONSTRAINT "PK_VinculosProdutoFornecedor" PRIMARY KEY,
                "FornecedorId" TEXT NOT NULL,
                "CodigoFornecedor" TEXT NOT NULL,
                "ProductId" TEXT NOT NULL
            );
            """, cancellationToken);
        await ExecutarAsync(connection, """CREATE UNIQUE INDEX IF NOT EXISTS "IX_VinculosProdutoFornecedor_Fornecedor_Codigo" ON "VinculosProdutoFornecedor" ("FornecedorId", "CodigoFornecedor");""", cancellationToken);
        await ExecutarAsync(connection, """CREATE INDEX IF NOT EXISTS "IX_VinculosProdutoFornecedor_ProductId" ON "VinculosProdutoFornecedor" ("ProductId");""", cancellationToken);
        await ExecutarAsync(connection, """
            CREATE TABLE IF NOT EXISTS "EntradasNFe" (
                "Id" TEXT NOT NULL CONSTRAINT "PK_EntradasNFe" PRIMARY KEY,
                "LojaId" TEXT NOT NULL,
                "EmpresaId" TEXT NOT NULL,
                "FornecedorId" TEXT NOT NULL,
                "OperadorId" TEXT NULL,
                "Chave" TEXT NOT NULL,
                "ChaveAtiva" TEXT NULL,
                "Numero" TEXT NOT NULL,
                "Serie" TEXT NOT NULL,
                "Emissao" TEXT NOT NULL,
                "Total" TEXT NOT NULL,
                "Situacao" INTEGER NOT NULL,
                "RecebidaEm" TEXT NOT NULL,
                "EstornadaEm" TEXT NULL
            );
            """, cancellationToken);
        await ExecutarAsync(connection, """CREATE UNIQUE INDEX IF NOT EXISTS "IX_EntradasNFe_ChaveAtiva" ON "EntradasNFe" ("ChaveAtiva");""", cancellationToken);
        await ExecutarAsync(connection, """CREATE INDEX IF NOT EXISTS "IX_EntradasNFe_LojaId_Chave" ON "EntradasNFe" ("LojaId", "Chave");""", cancellationToken);
        await ExecutarAsync(connection, """
            CREATE TABLE IF NOT EXISTS "ItensEntradaNFe" (
                "Id" TEXT NOT NULL CONSTRAINT "PK_ItensEntradaNFe" PRIMARY KEY,
                "EntradaId" TEXT NOT NULL,
                "Numero" INTEGER NOT NULL,
                "CodigoFornecedor" TEXT NOT NULL,
                "Descricao" TEXT NOT NULL,
                "ProductId" TEXT NOT NULL,
                "Quantidade" TEXT NOT NULL,
                "CustoUnitario" TEXT NOT NULL,
                "ProdutoCriado" INTEGER NOT NULL,
                "AtualizouPreco" INTEGER NOT NULL,
                "AtualizouCusto" INTEGER NOT NULL,
                "PrecoAnterior" TEXT NULL,
                "CustoAnterior" TEXT NULL,
                CONSTRAINT "FK_ItensEntradaNFe_EntradasNFe_EntradaId" FOREIGN KEY ("EntradaId") REFERENCES "EntradasNFe" ("Id") ON DELETE CASCADE
            );
            """, cancellationToken);
        await ExecutarAsync(connection, """CREATE INDEX IF NOT EXISTS "IX_ItensEntradaNFe_EntradaId" ON "ItensEntradaNFe" ("EntradaId");""", cancellationToken);
        await ExecutarAsync(connection, """CREATE INDEX IF NOT EXISTS "IX_ItensEntradaNFe_ProductId" ON "ItensEntradaNFe" ("ProductId");""", cancellationToken);
    }

    private static async Task GarantirMysqlAsync(System.Data.Common.DbConnection connection, CancellationToken cancellationToken)
    {
        await ExecutarAsync(connection, """
            CREATE TABLE IF NOT EXISTS Fornecedores (
                Id char(36) NOT NULL,
                EmpresaId char(36) NOT NULL,
                Cnpj varchar(14) NOT NULL,
                Nome varchar(120) NOT NULL,
                Fantasia varchar(120) NULL,
                InscricaoEstadual varchar(20) NULL,
                Endereco varchar(160) NULL,
                Bairro varchar(80) NULL,
                Municipio varchar(80) NULL,
                Uf varchar(2) NULL,
                Cep varchar(8) NULL,
                Telefone varchar(14) NULL,
                PRIMARY KEY (Id),
                UNIQUE KEY IX_Fornecedores_EmpresaId_Cnpj (EmpresaId, Cnpj)
            );
            """, cancellationToken);
        await ExecutarAsync(connection, """
            CREATE TABLE IF NOT EXISTS VinculosProdutoFornecedor (
                Id char(36) NOT NULL,
                FornecedorId char(36) NOT NULL,
                CodigoFornecedor varchar(60) NOT NULL,
                ProductId char(36) NOT NULL,
                PRIMARY KEY (Id),
                UNIQUE KEY IX_VinculosProdutoFornecedor_Fornecedor_Codigo (FornecedorId, CodigoFornecedor),
                KEY IX_VinculosProdutoFornecedor_ProductId (ProductId)
            );
            """, cancellationToken);
        await ExecutarAsync(connection, """
            CREATE TABLE IF NOT EXISTS EntradasNFe (
                Id char(36) NOT NULL,
                LojaId char(36) NOT NULL,
                EmpresaId char(36) NOT NULL,
                FornecedorId char(36) NOT NULL,
                OperadorId char(36) NULL,
                Chave varchar(44) NOT NULL,
                ChaveAtiva varchar(44) NULL,
                Numero varchar(9) NOT NULL,
                Serie varchar(3) NOT NULL,
                Emissao datetime(6) NOT NULL,
                Total decimal(18,2) NOT NULL,
                Situacao int NOT NULL,
                RecebidaEm datetime(6) NOT NULL,
                EstornadaEm datetime(6) NULL,
                PRIMARY KEY (Id),
                UNIQUE KEY IX_EntradasNFe_ChaveAtiva (ChaveAtiva),
                KEY IX_EntradasNFe_LojaId_Chave (LojaId, Chave)
            );
            """, cancellationToken);
        await ExecutarAsync(connection, """
            CREATE TABLE IF NOT EXISTS ItensEntradaNFe (
                Id char(36) NOT NULL,
                EntradaId char(36) NOT NULL,
                Numero int NOT NULL,
                CodigoFornecedor varchar(60) NOT NULL,
                Descricao varchar(120) NOT NULL,
                ProductId char(36) NOT NULL,
                Quantidade decimal(18,3) NOT NULL,
                CustoUnitario decimal(18,2) NOT NULL,
                ProdutoCriado tinyint(1) NOT NULL,
                AtualizouPreco tinyint(1) NOT NULL,
                AtualizouCusto tinyint(1) NOT NULL,
                PrecoAnterior decimal(18,2) NULL,
                CustoAnterior decimal(18,2) NULL,
                PRIMARY KEY (Id),
                KEY IX_ItensEntradaNFe_EntradaId (EntradaId),
                KEY IX_ItensEntradaNFe_ProductId (ProductId),
                CONSTRAINT FK_ItensEntradaNFe_EntradasNFe_EntradaId FOREIGN KEY (EntradaId) REFERENCES EntradasNFe (Id) ON DELETE CASCADE
            );
            """, cancellationToken);
    }

    private static async Task ExecutarAsync(System.Data.Common.DbConnection connection, string sql, CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        await command.ExecuteNonQueryAsync(cancellationToken);
    }
}
