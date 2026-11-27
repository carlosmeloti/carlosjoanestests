using System.Data;
using AcaiPos.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace AcaiPos.Api.Persistence;

public static class CashbackSchema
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

        await SemearFormaAsync(db, cancellationToken);
    }

    private static async Task GarantirSqliteAsync(System.Data.Common.DbConnection connection, CancellationToken cancellationToken)
    {
        await ExecutarAsync(connection, """
            CREATE TABLE IF NOT EXISTS "CashbackProgramas" (
                "Id" TEXT NOT NULL CONSTRAINT "PK_CashbackProgramas" PRIMARY KEY,
                "EmpresaId" TEXT NOT NULL,
                "Nome" TEXT NOT NULL,
                "Descricao" TEXT NULL,
                "Ativo" INTEGER NOT NULL,
                "BloquearResgate" INTEGER NOT NULL,
                "TratamentoFiscal" INTEGER NOT NULL,
                "CriadoEm" TEXT NOT NULL,
                "AtualizadoEm" TEXT NOT NULL
            );
            """, cancellationToken);
        await ExecutarAsync(connection, """CREATE UNIQUE INDEX IF NOT EXISTS "IX_CashbackProgramas_EmpresaId" ON "CashbackProgramas" ("EmpresaId");""", cancellationToken);
        await ExecutarAsync(connection, """
            CREATE TABLE IF NOT EXISTS "CashbackRegras" (
                "Id" TEXT NOT NULL CONSTRAINT "PK_CashbackRegras" PRIMARY KEY,
                "ProgramaId" TEXT NOT NULL,
                "Nome" TEXT NOT NULL,
                "Percentual" TEXT NOT NULL,
                "ValorMinimoCompra" TEXT NOT NULL,
                "TetoPorVenda" TEXT NULL,
                "DiasLiberacao" INTEGER NOT NULL,
                "DiasValidade" INTEGER NOT NULL,
                "PercentualMaximoResgate" TEXT NOT NULL,
                "ValorMinimoResgate" TEXT NOT NULL,
                "VigenciaInicio" TEXT NOT NULL,
                "VigenciaFim" TEXT NULL,
                "Ativa" INTEGER NOT NULL
            );
            """, cancellationToken);
        await ExecutarAsync(connection, """
            CREATE TABLE IF NOT EXISTS "CashbackCarteiras" (
                "Id" TEXT NOT NULL CONSTRAINT "PK_CashbackCarteiras" PRIMARY KEY,
                "EmpresaId" TEXT NOT NULL,
                "ClienteId" TEXT NOT NULL,
                "Pendente" TEXT NOT NULL,
                "Disponivel" TEXT NOT NULL,
                "Reservado" TEXT NOT NULL,
                "Devedor" TEXT NOT NULL,
                "CriadoEm" TEXT NOT NULL,
                "AtualizadoEm" TEXT NOT NULL
            );
            """, cancellationToken);
        await ExecutarAsync(connection, """CREATE UNIQUE INDEX IF NOT EXISTS "IX_CashbackCarteiras_EmpresaId_ClienteId" ON "CashbackCarteiras" ("EmpresaId", "ClienteId");""", cancellationToken);
        await ExecutarAsync(connection, """
            CREATE TABLE IF NOT EXISTS "CashbackCreditos" (
                "Id" TEXT NOT NULL CONSTRAINT "PK_CashbackCreditos" PRIMARY KEY,
                "CarteiraId" TEXT NOT NULL,
                "EmpresaId" TEXT NOT NULL,
                "ClienteId" TEXT NOT NULL,
                "VendaId" TEXT NOT NULL,
                "LojaId" TEXT NOT NULL,
                "RegraId" TEXT NOT NULL,
                "ValorOriginal" TEXT NOT NULL,
                "SaldoLivre" TEXT NOT NULL,
                "Reservado" TEXT NOT NULL,
                "Consumido" TEXT NOT NULL,
                "Estornado" TEXT NOT NULL,
                "Expirado" TEXT NOT NULL,
                "Percentual" TEXT NOT NULL,
                "BaseElegivel" TEXT NOT NULL,
                "LiberarEm" TEXT NOT NULL,
                "VenceEm" TEXT NOT NULL,
                "CriadoEm" TEXT NOT NULL,
                "AguardandoLiberacao" INTEGER NOT NULL
            );
            """, cancellationToken);
        await ExecutarAsync(connection, """CREATE UNIQUE INDEX IF NOT EXISTS "IX_CashbackCreditos_VendaId" ON "CashbackCreditos" ("VendaId");""", cancellationToken);
        await ExecutarAsync(connection, """
            CREATE TABLE IF NOT EXISTS "CashbackLancamentos" (
                "Id" TEXT NOT NULL CONSTRAINT "PK_CashbackLancamentos" PRIMARY KEY,
                "CarteiraId" TEXT NOT NULL,
                "EmpresaId" TEXT NOT NULL,
                "LojaId" TEXT NULL,
                "VendaId" TEXT NULL,
                "CreditoId" TEXT NULL,
                "ReservaId" TEXT NULL,
                "Tipo" INTEGER NOT NULL,
                "Valor" TEXT NOT NULL,
                "ChaveIdempotencia" TEXT NOT NULL,
                "Origem" TEXT NOT NULL,
                "UsuarioId" TEXT NULL,
                "TerminalId" TEXT NULL,
                "Motivo" TEXT NULL,
                "CriadoEm" TEXT NOT NULL
            );
            """, cancellationToken);
        await ExecutarAsync(connection, """CREATE UNIQUE INDEX IF NOT EXISTS "IX_CashbackLancamentos_ChaveIdempotencia" ON "CashbackLancamentos" ("ChaveIdempotencia");""", cancellationToken);
        await ExecutarAsync(connection, """
            CREATE TABLE IF NOT EXISTS "CashbackReservas" (
                "Id" TEXT NOT NULL CONSTRAINT "PK_CashbackReservas" PRIMARY KEY,
                "CarteiraId" TEXT NOT NULL,
                "EmpresaId" TEXT NOT NULL,
                "ClienteId" TEXT NOT NULL,
                "LojaId" TEXT NOT NULL,
                "TerminalId" TEXT NULL,
                "Valor" TEXT NOT NULL,
                "TratamentoFiscal" INTEGER NOT NULL,
                "Status" INTEGER NOT NULL,
                "ChaveIdempotencia" TEXT NOT NULL,
                "ExpiraEm" TEXT NOT NULL,
                "VendaId" TEXT NULL,
                "CriadoEm" TEXT NOT NULL
            );
            """, cancellationToken);
        await ExecutarAsync(connection, """CREATE UNIQUE INDEX IF NOT EXISTS "IX_CashbackReservas_ChaveIdempotencia" ON "CashbackReservas" ("ChaveIdempotencia");""", cancellationToken);
        await ExecutarAsync(connection, """
            CREATE TABLE IF NOT EXISTS "CashbackAlocacoes" (
                "Id" TEXT NOT NULL CONSTRAINT "PK_CashbackAlocacoes" PRIMARY KEY,
                "ReservaId" TEXT NOT NULL,
                "CreditoId" TEXT NOT NULL,
                "Valor" TEXT NOT NULL
            );
            """, cancellationToken);
        await ExecutarAsync(connection, """CREATE UNIQUE INDEX IF NOT EXISTS "IX_CashbackAlocacoes_ReservaId_CreditoId" ON "CashbackAlocacoes" ("ReservaId", "CreditoId");""", cancellationToken);
        await ExecutarAsync(connection, """
            CREATE TABLE IF NOT EXISTS "CashbackPendencias" (
                "Id" TEXT NOT NULL CONSTRAINT "PK_CashbackPendencias" PRIMARY KEY,
                "VendaId" TEXT NOT NULL,
                "Motivo" TEXT NOT NULL,
                "Tentativas" INTEGER NOT NULL,
                "CriadaEm" TEXT NOT NULL,
                "ResolvidaEm" TEXT NULL
            );
            """, cancellationToken);
        await ExecutarAsync(connection, """CREATE UNIQUE INDEX IF NOT EXISTS "IX_CashbackPendencias_VendaId" ON "CashbackPendencias" ("VendaId");""", cancellationToken);
        await ExecutarAsync(connection, """
            CREATE TABLE IF NOT EXISTS "CashbackDivergencias" (
                "Id" TEXT NOT NULL CONSTRAINT "PK_CashbackDivergencias" PRIMARY KEY,
                "VendaId" TEXT NOT NULL,
                "ReservaId" TEXT NULL,
                "LojaId" TEXT NOT NULL,
                "Valor" TEXT NOT NULL,
                "Coberto" TEXT NOT NULL,
                "Descoberto" TEXT NOT NULL,
                "CriadaEm" TEXT NOT NULL
            );
            """, cancellationToken);
        await ExecutarAsync(connection, """CREATE UNIQUE INDEX IF NOT EXISTS "IX_CashbackDivergencias_VendaId" ON "CashbackDivergencias" ("VendaId");""", cancellationToken);
        if (!await TemColunaAsync(connection, true, "CashbackCreditos", "AguardandoLiberacao", cancellationToken))
            await ExecutarAsync(connection, """ALTER TABLE "CashbackCreditos" ADD COLUMN "AguardandoLiberacao" INTEGER NOT NULL DEFAULT 0;""", cancellationToken);
        if (!await TemColunaAsync(connection, true, "Sales", "CashbackValor", cancellationToken))
            await ExecutarAsync(connection, """ALTER TABLE "Sales" ADD COLUMN "CashbackValor" TEXT NOT NULL DEFAULT '0.0';""", cancellationToken);
        if (!await TemColunaAsync(connection, true, "Sales", "CashbackReservaId", cancellationToken))
            await ExecutarAsync(connection, """ALTER TABLE "Sales" ADD COLUMN "CashbackReservaId" TEXT NULL;""", cancellationToken);
        if (!await TemColunaAsync(connection, true, "Sales", "CashbackTratamento", cancellationToken))
            await ExecutarAsync(connection, """ALTER TABLE "Sales" ADD COLUMN "CashbackTratamento" INTEGER NULL;""", cancellationToken);
    }

    private static async Task GarantirMysqlAsync(System.Data.Common.DbConnection connection, CancellationToken cancellationToken)
    {
        await ExecutarAsync(connection, """
            CREATE TABLE IF NOT EXISTS CashbackProgramas (
                Id char(36) NOT NULL,
                EmpresaId char(36) NOT NULL,
                Nome varchar(80) NOT NULL,
                Descricao varchar(240) NULL,
                Ativo tinyint(1) NOT NULL,
                BloquearResgate tinyint(1) NOT NULL,
                TratamentoFiscal int NOT NULL,
                CriadoEm datetime(6) NOT NULL,
                AtualizadoEm datetime(6) NOT NULL,
                PRIMARY KEY (Id),
                UNIQUE KEY IX_CashbackProgramas_EmpresaId (EmpresaId)
            );
            """, cancellationToken);
        await ExecutarAsync(connection, """
            CREATE TABLE IF NOT EXISTS CashbackRegras (
                Id char(36) NOT NULL,
                ProgramaId char(36) NOT NULL,
                Nome varchar(80) NOT NULL,
                Percentual decimal(18,2) NOT NULL,
                ValorMinimoCompra decimal(18,2) NOT NULL,
                TetoPorVenda decimal(18,2) NULL,
                DiasLiberacao int NOT NULL,
                DiasValidade int NOT NULL,
                PercentualMaximoResgate decimal(18,2) NOT NULL,
                ValorMinimoResgate decimal(18,2) NOT NULL,
                VigenciaInicio datetime(6) NOT NULL,
                VigenciaFim datetime(6) NULL,
                Ativa tinyint(1) NOT NULL,
                PRIMARY KEY (Id),
                KEY IX_CashbackRegras_ProgramaId (ProgramaId)
            );
            """, cancellationToken);
        await ExecutarAsync(connection, """
            CREATE TABLE IF NOT EXISTS CashbackCarteiras (
                Id char(36) NOT NULL,
                EmpresaId char(36) NOT NULL,
                ClienteId char(36) NOT NULL,
                Pendente decimal(18,2) NOT NULL,
                Disponivel decimal(18,2) NOT NULL,
                Reservado decimal(18,2) NOT NULL,
                Devedor decimal(18,2) NOT NULL,
                CriadoEm datetime(6) NOT NULL,
                AtualizadoEm datetime(6) NOT NULL,
                PRIMARY KEY (Id),
                UNIQUE KEY IX_CashbackCarteiras_EmpresaId_ClienteId (EmpresaId, ClienteId)
            );
            """, cancellationToken);
        await ExecutarAsync(connection, """
            CREATE TABLE IF NOT EXISTS CashbackCreditos (
                Id char(36) NOT NULL,
                CarteiraId char(36) NOT NULL,
                EmpresaId char(36) NOT NULL,
                ClienteId char(36) NOT NULL,
                VendaId char(36) NOT NULL,
                LojaId char(36) NOT NULL,
                RegraId char(36) NOT NULL,
                ValorOriginal decimal(18,2) NOT NULL,
                SaldoLivre decimal(18,2) NOT NULL,
                Reservado decimal(18,2) NOT NULL,
                Consumido decimal(18,2) NOT NULL,
                Estornado decimal(18,2) NOT NULL,
                Expirado decimal(18,2) NOT NULL,
                Percentual decimal(18,2) NOT NULL,
                BaseElegivel decimal(18,2) NOT NULL,
                LiberarEm datetime(6) NOT NULL,
                VenceEm datetime(6) NOT NULL,
                CriadoEm datetime(6) NOT NULL,
                AguardandoLiberacao tinyint(1) NOT NULL,
                PRIMARY KEY (Id),
                UNIQUE KEY IX_CashbackCreditos_VendaId (VendaId),
                KEY IX_CashbackCreditos_CarteiraId (CarteiraId)
            );
            """, cancellationToken);
        await ExecutarAsync(connection, """
            CREATE TABLE IF NOT EXISTS CashbackLancamentos (
                Id char(36) NOT NULL,
                CarteiraId char(36) NOT NULL,
                EmpresaId char(36) NOT NULL,
                LojaId char(36) NULL,
                VendaId char(36) NULL,
                CreditoId char(36) NULL,
                ReservaId char(36) NULL,
                Tipo int NOT NULL,
                Valor decimal(18,2) NOT NULL,
                ChaveIdempotencia varchar(80) NOT NULL,
                Origem varchar(20) NOT NULL,
                UsuarioId char(36) NULL,
                TerminalId char(36) NULL,
                Motivo varchar(240) NULL,
                CriadoEm datetime(6) NOT NULL,
                PRIMARY KEY (Id),
                UNIQUE KEY IX_CashbackLancamentos_ChaveIdempotencia (ChaveIdempotencia),
                KEY IX_CashbackLancamentos_CarteiraId (CarteiraId),
                KEY IX_CashbackLancamentos_VendaId (VendaId)
            );
            """, cancellationToken);
        await ExecutarAsync(connection, """
            CREATE TABLE IF NOT EXISTS CashbackReservas (
                Id char(36) NOT NULL,
                CarteiraId char(36) NOT NULL,
                EmpresaId char(36) NOT NULL,
                ClienteId char(36) NOT NULL,
                LojaId char(36) NOT NULL,
                TerminalId char(36) NULL,
                Valor decimal(18,2) NOT NULL,
                TratamentoFiscal int NOT NULL,
                Status int NOT NULL,
                ChaveIdempotencia varchar(80) NOT NULL,
                ExpiraEm datetime(6) NOT NULL,
                VendaId char(36) NULL,
                CriadoEm datetime(6) NOT NULL,
                PRIMARY KEY (Id),
                UNIQUE KEY IX_CashbackReservas_ChaveIdempotencia (ChaveIdempotencia),
                KEY IX_CashbackReservas_VendaId (VendaId)
            );
            """, cancellationToken);
        await ExecutarAsync(connection, """
            CREATE TABLE IF NOT EXISTS CashbackAlocacoes (
                Id char(36) NOT NULL,
                ReservaId char(36) NOT NULL,
                CreditoId char(36) NOT NULL,
                Valor decimal(18,2) NOT NULL,
                PRIMARY KEY (Id),
                UNIQUE KEY IX_CashbackAlocacoes_ReservaId_CreditoId (ReservaId, CreditoId)
            );
            """, cancellationToken);
        await ExecutarAsync(connection, """
            CREATE TABLE IF NOT EXISTS CashbackPendencias (
                Id char(36) NOT NULL,
                VendaId char(36) NOT NULL,
                Motivo varchar(240) NOT NULL,
                Tentativas int NOT NULL,
                CriadaEm datetime(6) NOT NULL,
                ResolvidaEm datetime(6) NULL,
                PRIMARY KEY (Id),
                UNIQUE KEY IX_CashbackPendencias_VendaId (VendaId)
            );
            """, cancellationToken);
        await ExecutarAsync(connection, """
            CREATE TABLE IF NOT EXISTS CashbackDivergencias (
                Id char(36) NOT NULL,
                VendaId char(36) NOT NULL,
                ReservaId char(36) NULL,
                LojaId char(36) NOT NULL,
                Valor decimal(18,2) NOT NULL,
                Coberto decimal(18,2) NOT NULL,
                Descoberto decimal(18,2) NOT NULL,
                CriadaEm datetime(6) NOT NULL,
                PRIMARY KEY (Id),
                UNIQUE KEY IX_CashbackDivergencias_VendaId (VendaId)
            );
            """, cancellationToken);
        if (!await TemColunaAsync(connection, false, "CashbackCreditos", "AguardandoLiberacao", cancellationToken))
            await ExecutarAsync(connection, "ALTER TABLE CashbackCreditos ADD COLUMN AguardandoLiberacao tinyint(1) NOT NULL DEFAULT 0;", cancellationToken);
        if (!await TemColunaAsync(connection, false, "Sales", "CashbackValor", cancellationToken))
            await ExecutarAsync(connection, "ALTER TABLE Sales ADD COLUMN CashbackValor decimal(18,2) NOT NULL DEFAULT 0;", cancellationToken);
        if (!await TemColunaAsync(connection, false, "Sales", "CashbackReservaId", cancellationToken))
            await ExecutarAsync(connection, "ALTER TABLE Sales ADD COLUMN CashbackReservaId char(36) NULL;", cancellationToken);
        if (!await TemColunaAsync(connection, false, "Sales", "CashbackTratamento", cancellationToken))
            await ExecutarAsync(connection, "ALTER TABLE Sales ADD COLUMN CashbackTratamento int NULL;", cancellationToken);
    }

    private static async Task SemearFormaAsync(CentralDbContext db, CancellationToken cancellationToken)
    {
        var empresas = await db.Empresas.Select(item => item.Id).ToListAsync(cancellationToken);
        foreach (var empresaId in empresas)
        {
            var existente = await db.FormasPagamento.FirstOrDefaultAsync(item => item.Id == FormaPagamento.IdCashback, cancellationToken);
            if (existente is not null)
            {
                if (existente.CodigoTpag != "19")
                    existente.Atualizar(existente.Descricao, false, false, existente.CorRgbBotao, existente.Ordem, true, "19");
                continue;
            }

            var forma = FormaPagamento.Criar(FormaPagamento.IdCashback, "Cashback", false, false, "#2A3642", 5, true, "19");
            db.FormasPagamento.Add(forma);
            db.Entry(forma).Property("EmpresaId").CurrentValue = empresaId;
        }

        if (db.ChangeTracker.HasChanges())
            await db.SaveChangesAsync(cancellationToken);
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

        var result = await command.ExecuteScalarAsync(cancellationToken);
        return Convert.ToInt32(result) > 0;
    }

    private static async Task ExecutarAsync(System.Data.Common.DbConnection connection, string sql, CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        await command.ExecuteNonQueryAsync(cancellationToken);
    }
}
