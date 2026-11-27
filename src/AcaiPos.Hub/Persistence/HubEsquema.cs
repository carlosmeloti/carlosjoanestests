using Microsoft.EntityFrameworkCore;

namespace AcaiPos.Hub.Persistence;

internal static class HubEsquema
{
    public static async Task GarantirAsync(HubDbContext db, CancellationToken cancellationToken = default)
    {
        await db.Database.EnsureCreatedAsync(cancellationToken);
        var connection = db.Database.GetDbConnection();
        if (connection.State != System.Data.ConnectionState.Open)
            await connection.OpenAsync(cancellationToken);

        await ColunaAsync(connection, "Produtos", "Barcode", "TEXT NULL", cancellationToken);
        await ColunaAsync(connection, "Produtos", "CategoryIdsJson", "TEXT NULL", cancellationToken);
        await ColunaAsync(connection, "Produtos", "ImagemVitrine", "TEXT NULL", cancellationToken);
        await ColunaAsync(connection, "Pessoas", "Telefone", "TEXT NULL", cancellationToken);
        await ColunaAsync(connection, "Pessoas", "TelefoneSecundario", "TEXT NULL", cancellationToken);
        await ColunaAsync(connection, "Pessoas", "Foto", "BLOB NULL", cancellationToken);
        await ColunaAsync(connection, "Pessoas", "PendenteEnvio", "INTEGER NOT NULL DEFAULT 0", cancellationToken);
        await ColunaAsync(connection, "Orcamentos", "FormaPagamentoId", "TEXT NULL", cancellationToken);
        await ColunaAsync(connection, "Orcamentos", "FormaPagamentoDescricao", "TEXT NULL", cancellationToken);
        await ColunaAsync(connection, "CursorDescida", "UsuariosLidoEm", "TEXT NULL", cancellationToken);
        await ColunaAsync(connection, "CursorDescida", "UsuariosPapelLido", "INTEGER NOT NULL DEFAULT 0", cancellationToken);
        await ColunaAsync(connection, "Usuarios", "Papel", "INTEGER NOT NULL DEFAULT 0", cancellationToken);
        await ColunaAsync(connection, "Usuarios", "Permissoes", "TEXT NULL", cancellationToken);
        await ColunaAsync(connection, "OrcamentoItens", "DiscountAmount", "REAL NOT NULL DEFAULT 0", cancellationToken);
        await ExecutarAsync(connection, """
            CREATE TABLE IF NOT EXISTS "Categorias" (
                "Id" TEXT NOT NULL CONSTRAINT "PK_Categorias" PRIMARY KEY,
                "LojaId" TEXT NOT NULL,
                "Name" TEXT NOT NULL,
                "SortOrder" INTEGER NOT NULL,
                "IsActive" INTEGER NOT NULL,
                "IsDefault" INTEGER NOT NULL,
                "UpdatedAt" TEXT NULL,
                "DeletedAt" TEXT NULL
            );
            """, cancellationToken);
        await ExecutarAsync(connection, """
            CREATE TABLE IF NOT EXISTS "Usuarios" (
                "Id" TEXT NOT NULL CONSTRAINT "PK_Usuarios" PRIMARY KEY,
                "LojaId" TEXT NOT NULL,
                "Nome" TEXT NOT NULL,
                "Username" TEXT NOT NULL,
                "PinHash" TEXT NOT NULL,
                "Papel" INTEGER NOT NULL DEFAULT 0,
                "Permissoes" TEXT NULL,
                "IsActive" INTEGER NOT NULL,
                "UpdatedAt" TEXT NULL,
                "DeletedAt" TEXT NULL
            );
            """, cancellationToken);
        await ExecutarAsync(connection, """
            CREATE TABLE IF NOT EXISTS "Pedidos" (
                "Id" TEXT NOT NULL CONSTRAINT "PK_Pedidos" PRIMARY KEY,
                "LojaId" TEXT NOT NULL,
                "Canal" INTEGER NOT NULL,
                "NomePlataforma" TEXT NULL,
                "IdExterno" TEXT NULL,
                "Numero" TEXT NOT NULL,
                "Status" INTEGER NOT NULL,
                "TipoEntrega" INTEGER NOT NULL,
                "ClienteId" TEXT NULL,
                "ClienteNome" TEXT NULL,
                "VendedorId" TEXT NULL,
                "VendedorNome" TEXT NULL,
                "Telefone" TEXT NULL,
                "Endereco" TEXT NULL,
                "Observacao" TEXT NULL,
                "Subtotal" TEXT NOT NULL,
                "Desconto" TEXT NOT NULL,
                "Acrescimo" TEXT NOT NULL,
                "Total" TEXT NOT NULL,
                "FormaPagamentoId" TEXT NULL,
                "FormaPagamentoDescricao" TEXT NULL,
                "Pagamento" INTEGER NOT NULL,
                "SaleId" TEXT NULL,
                "Ticket" TEXT NULL,
                "CashRegisterId" TEXT NULL,
                "EnvioPendente" INTEGER NOT NULL,
                "MotivoCancelamento" TEXT NULL,
                "CriadoEm" TEXT NOT NULL,
                "UpdatedAt" TEXT NOT NULL
            );
            """, cancellationToken);
        await ColunaAsync(connection, "Pedidos", "LevaMaquineta", "INTEGER NOT NULL DEFAULT 0", cancellationToken);
        await ColunaAsync(connection, "Pedidos", "MomentoPix", "INTEGER NOT NULL DEFAULT 0", cancellationToken);
        await ColunaAsync(connection, "Pedidos", "CobrancaPix", "INTEGER NOT NULL DEFAULT 0", cancellationToken);
        await ColunaAsync(connection, "Pedidos", "ReferenciaPix", "TEXT NULL", cancellationToken);
        await ColunaAsync(connection, "Pedidos", "FinalizadoEm", "TEXT NULL", cancellationToken);
        await ExecutarAsync(connection, """
            CREATE TABLE IF NOT EXISTS "PessoaEnderecos" (
                "Id" TEXT NOT NULL CONSTRAINT "PK_PessoaEnderecos" PRIMARY KEY,
                "PessoaId" TEXT NOT NULL,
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
            """, cancellationToken);
        await ExecutarAsync(connection, """CREATE INDEX IF NOT EXISTS "IX_PessoaEnderecos_PessoaId" ON "PessoaEnderecos" ("PessoaId");""", cancellationToken);
        await ColunaAsync(connection, "PessoaEnderecos", "Ibge", "TEXT NULL", cancellationToken);
        await ExecutarAsync(connection, """
            CREATE TABLE IF NOT EXISTS "AjustePedido" (
                "Id" INTEGER NOT NULL CONSTRAINT "PK_AjustePedido" PRIMARY KEY,
                "AlteracaoApartirDe" INTEGER NULL
            );
            """, cancellationToken);
        await ExecutarAsync(connection, """
            CREATE TABLE IF NOT EXISTS "PedidoItens" (
                "Id" TEXT NOT NULL CONSTRAINT "PK_PedidoItens" PRIMARY KEY,
                "PedidoId" TEXT NOT NULL,
                "ProductId" TEXT NOT NULL,
                "ProductName" TEXT NOT NULL,
                "ProductSku" TEXT NOT NULL,
                "Quantity" TEXT NOT NULL,
                "UnitPrice" TEXT NOT NULL,
                "DiscountAmount" TEXT NOT NULL,
                "Observacao" TEXT NULL,
                CONSTRAINT "FK_PedidoItens_Pedidos_PedidoId" FOREIGN KEY ("PedidoId") REFERENCES "Pedidos" ("Id") ON DELETE CASCADE
            );
            """, cancellationToken);
    }

    private static async Task ColunaAsync(
        System.Data.Common.DbConnection connection,
        string tabela,
        string coluna,
        string definicao,
        CancellationToken cancellationToken)
    {
        await using var comando = connection.CreateCommand();
        comando.CommandText = $"PRAGMA table_info(\"{tabela}\");";
        await using var leitor = await comando.ExecuteReaderAsync(cancellationToken);
        while (await leitor.ReadAsync(cancellationToken))
        {
            if (string.Equals(leitor.GetString(1), coluna, StringComparison.OrdinalIgnoreCase))
                return;
        }

        await leitor.DisposeAsync();
        await ExecutarAsync(connection, $"ALTER TABLE \"{tabela}\" ADD COLUMN \"{coluna}\" {definicao};", cancellationToken);
    }

    private static async Task ExecutarAsync(
        System.Data.Common.DbConnection connection,
        string sql,
        CancellationToken cancellationToken)
    {
        await using var comando = connection.CreateCommand();
        comando.CommandText = sql;
        await comando.ExecuteNonQueryAsync(cancellationToken);
    }
}
