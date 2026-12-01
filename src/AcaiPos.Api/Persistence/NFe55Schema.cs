using System.Data;
using Microsoft.EntityFrameworkCore;

namespace AcaiPos.Api.Persistence;

public static class NFe55Schema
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
            CREATE TABLE IF NOT EXISTS "SequenciasNFe55" (
                "Id" TEXT NOT NULL CONSTRAINT "PK_SequenciasNFe55" PRIMARY KEY,
                "EmpresaId" TEXT NOT NULL,
                "CnpjEmitente" TEXT NOT NULL,
                "Serie" INTEGER NOT NULL,
                "Ambiente" INTEGER NOT NULL,
                "ProximoNumero" INTEGER NOT NULL
            );
            """, cancellationToken);
        await ExecutarAsync(connection, """
            CREATE UNIQUE INDEX IF NOT EXISTS "IX_SequenciasNFe55_Empresa_Cnpj_Serie_Ambiente"
            ON "SequenciasNFe55" ("EmpresaId", "CnpjEmitente", "Serie", "Ambiente");
            """, cancellationToken);
        await ExecutarAsync(connection, """
            CREATE TABLE IF NOT EXISTS "EmissoesNFe55" (
                "Id" TEXT NOT NULL CONSTRAINT "PK_EmissoesNFe55" PRIMARY KEY,
                "EmpresaId" TEXT NOT NULL,
                "LojaId" TEXT NOT NULL,
                "CnpjEmitente" TEXT NOT NULL,
                "Serie" INTEGER NOT NULL,
                "Numero" INTEGER NULL,
                "Ambiente" INTEGER NOT NULL,
                "Estado" INTEGER NOT NULL,
                "CriadaEmUtc" TEXT NOT NULL,
                "Cnf" TEXT NULL,
                "Chave" TEXT NULL,
                "DhEmiTexto" TEXT NULL,
                "HashComando" TEXT NULL,
                "XmlRascunho" TEXT NULL
            );
            """, cancellationToken);
        await ExecutarAsync(connection, """
            CREATE UNIQUE INDEX IF NOT EXISTS "IX_EmissoesNFe55_Cnpj_Serie_Numero_Ambiente"
            ON "EmissoesNFe55" ("CnpjEmitente", "Serie", "Numero", "Ambiente");
            """, cancellationToken);
        await ColunaAsync(connection, true, "EmissoesNFe55", "Cnf", """ALTER TABLE "EmissoesNFe55" ADD COLUMN "Cnf" TEXT NULL;""", cancellationToken);
        await ColunaAsync(connection, true, "EmissoesNFe55", "Chave", """ALTER TABLE "EmissoesNFe55" ADD COLUMN "Chave" TEXT NULL;""", cancellationToken);
        await ColunaAsync(connection, true, "EmissoesNFe55", "DhEmiTexto", """ALTER TABLE "EmissoesNFe55" ADD COLUMN "DhEmiTexto" TEXT NULL;""", cancellationToken);
        await ColunaAsync(connection, true, "EmissoesNFe55", "HashComando", """ALTER TABLE "EmissoesNFe55" ADD COLUMN "HashComando" TEXT NULL;""", cancellationToken);
        await ColunaAsync(connection, true, "EmissoesNFe55", "XmlRascunho", """ALTER TABLE "EmissoesNFe55" ADD COLUMN "XmlRascunho" TEXT NULL;""", cancellationToken);
        await ExecutarAsync(connection, """
            CREATE TABLE IF NOT EXISTS "TentativasEmissaoNFe55" (
                "Id" TEXT NOT NULL CONSTRAINT "PK_TentativasEmissaoNFe55" PRIMARY KEY,
                "EmissaoId" TEXT NOT NULL,
                "EmpresaId" TEXT NOT NULL,
                "CnpjEmitente" TEXT NOT NULL,
                "Serie" INTEGER NOT NULL,
                "Numero" INTEGER NOT NULL,
                "Ambiente" INTEGER NOT NULL,
                "Ordem" INTEGER NOT NULL,
                "Situacao" INTEGER NOT NULL,
                "PosseId" TEXT NULL,
                "PosseAteUtc" TEXT NULL,
                "CriadaEmUtc" TEXT NOT NULL,
                "XmlAssinado" TEXT NULL,
                "HashXmlAssinado" TEXT NULL,
                CONSTRAINT "FK_TentativasEmissaoNFe55_EmissoesNFe55_EmissaoId"
                    FOREIGN KEY ("EmissaoId") REFERENCES "EmissoesNFe55" ("Id")
            );
            """, cancellationToken);
        await ExecutarAsync(connection, """
            CREATE UNIQUE INDEX IF NOT EXISTS "IX_TentativasEmissaoNFe55_Emissao_Ordem"
            ON "TentativasEmissaoNFe55" ("EmissaoId", "Ordem");
            """, cancellationToken);
        await ExecutarAsync(connection, """
            CREATE UNIQUE INDEX IF NOT EXISTS "IX_TentativasEmissaoNFe55_Cnpj_Serie_Numero_Ambiente"
            ON "TentativasEmissaoNFe55" ("CnpjEmitente", "Serie", "Numero", "Ambiente");
            """, cancellationToken);
        await ColunaAsync(connection, true, "TentativasEmissaoNFe55", "XmlAssinado", """ALTER TABLE "TentativasEmissaoNFe55" ADD COLUMN "XmlAssinado" TEXT NULL;""", cancellationToken);
        await ColunaAsync(connection, true, "TentativasEmissaoNFe55", "HashXmlAssinado", """ALTER TABLE "TentativasEmissaoNFe55" ADD COLUMN "HashXmlAssinado" TEXT NULL;""", cancellationToken);
        await ColunaAsync(connection, true, "TentativasEmissaoNFe55", "CStat", """ALTER TABLE "TentativasEmissaoNFe55" ADD COLUMN "CStat" TEXT NULL;""", cancellationToken);
        await ColunaAsync(connection, true, "TentativasEmissaoNFe55", "XMotivo", """ALTER TABLE "TentativasEmissaoNFe55" ADD COLUMN "XMotivo" TEXT NULL;""", cancellationToken);
        await ColunaAsync(connection, true, "TentativasEmissaoNFe55", "NProt", """ALTER TABLE "TentativasEmissaoNFe55" ADD COLUMN "NProt" TEXT NULL;""", cancellationToken);
        await ColunaAsync(connection, true, "TentativasEmissaoNFe55", "NRec", """ALTER TABLE "TentativasEmissaoNFe55" ADD COLUMN "NRec" TEXT NULL;""", cancellationToken);
        await ColunaAsync(connection, true, "TentativasEmissaoNFe55", "TMedSegundos", """ALTER TABLE "TentativasEmissaoNFe55" ADD COLUMN "TMedSegundos" INTEGER NULL;""", cancellationToken);
        await ColunaAsync(connection, true, "TentativasEmissaoNFe55", "XmlRetorno", """ALTER TABLE "TentativasEmissaoNFe55" ADD COLUMN "XmlRetorno" TEXT NULL;""", cancellationToken);
        await ColunaAsync(connection, true, "TentativasEmissaoNFe55", "XmlProc", """ALTER TABLE "TentativasEmissaoNFe55" ADD COLUMN "XmlProc" TEXT NULL;""", cancellationToken);
        await ColunaAsync(connection, true, "TentativasEmissaoNFe55", "ProximaConsultaReciboUtc", """ALTER TABLE "TentativasEmissaoNFe55" ADD COLUMN "ProximaConsultaReciboUtc" TEXT NULL;""", cancellationToken);
        await ExecutarAsync(connection, """
            CREATE TABLE IF NOT EXISTS "CertificadosNFe55" (
                "Id" TEXT NOT NULL CONSTRAINT "PK_CertificadosNFe55" PRIMARY KEY,
                "EmpresaId" TEXT NOT NULL,
                "Cnpj" TEXT NOT NULL,
                "PfxCifrado" BLOB NOT NULL,
                "SenhaCifrada" BLOB NOT NULL,
                "NotBeforeUtc" TEXT NOT NULL,
                "NotAfterUtc" TEXT NOT NULL,
                "Ativo" INTEGER NOT NULL
            );
            """, cancellationToken);
        await ExecutarAsync(connection, """
            CREATE UNIQUE INDEX IF NOT EXISTS "IX_CertificadosNFe55_Empresa_Cnpj"
            ON "CertificadosNFe55" ("EmpresaId", "Cnpj");
            """, cancellationToken);
    }

    private static async Task GarantirMysqlAsync(System.Data.Common.DbConnection connection, CancellationToken cancellationToken)
    {
        await ExecutarAsync(connection, """
            CREATE TABLE IF NOT EXISTS SequenciasNFe55 (
                Id char(36) NOT NULL,
                EmpresaId char(36) NOT NULL,
                CnpjEmitente varchar(14) NOT NULL,
                Serie int NOT NULL,
                Ambiente int NOT NULL,
                ProximoNumero bigint NOT NULL,
                PRIMARY KEY (Id),
                UNIQUE KEY IX_SequenciasNFe55_Empresa_Cnpj_Serie_Ambiente (EmpresaId, CnpjEmitente, Serie, Ambiente)
            );
            """, cancellationToken);
        await ExecutarAsync(connection, """
            CREATE TABLE IF NOT EXISTS EmissoesNFe55 (
                Id char(36) NOT NULL,
                EmpresaId char(36) NOT NULL,
                LojaId char(36) NOT NULL,
                CnpjEmitente varchar(14) NOT NULL,
                Serie int NOT NULL,
                Numero bigint NULL,
                Ambiente int NOT NULL,
                Estado int NOT NULL,
                CriadaEmUtc datetime(6) NOT NULL,
                Cnf varchar(8) NULL,
                Chave varchar(44) NULL,
                DhEmiTexto varchar(25) NULL,
                HashComando char(64) NULL,
                XmlRascunho longtext NULL,
                PRIMARY KEY (Id),
                UNIQUE KEY IX_EmissoesNFe55_Cnpj_Serie_Numero_Ambiente (CnpjEmitente, Serie, Numero, Ambiente),
                KEY IX_EmissoesNFe55_EmpresaId (EmpresaId)
            );
            """, cancellationToken);
        await ColunaAsync(connection, false, "EmissoesNFe55", "Cnf", "ALTER TABLE EmissoesNFe55 ADD COLUMN Cnf varchar(8) NULL;", cancellationToken);
        await ColunaAsync(connection, false, "EmissoesNFe55", "Chave", "ALTER TABLE EmissoesNFe55 ADD COLUMN Chave varchar(44) NULL;", cancellationToken);
        await ColunaAsync(connection, false, "EmissoesNFe55", "DhEmiTexto", "ALTER TABLE EmissoesNFe55 ADD COLUMN DhEmiTexto varchar(25) NULL;", cancellationToken);
        await ColunaAsync(connection, false, "EmissoesNFe55", "HashComando", "ALTER TABLE EmissoesNFe55 ADD COLUMN HashComando char(64) NULL;", cancellationToken);
        await ColunaAsync(connection, false, "EmissoesNFe55", "XmlRascunho", "ALTER TABLE EmissoesNFe55 ADD COLUMN XmlRascunho longtext NULL;", cancellationToken);
        await ExecutarAsync(connection, """
            CREATE TABLE IF NOT EXISTS TentativasEmissaoNFe55 (
                Id char(36) NOT NULL,
                EmissaoId char(36) NOT NULL,
                EmpresaId char(36) NOT NULL,
                CnpjEmitente varchar(14) NOT NULL,
                Serie int NOT NULL,
                Numero bigint NOT NULL,
                Ambiente int NOT NULL,
                Ordem int NOT NULL,
                Situacao int NOT NULL,
                PosseId varchar(80) NULL,
                PosseAteUtc datetime(6) NULL,
                CriadaEmUtc datetime(6) NOT NULL,
                XmlAssinado longtext NULL,
                HashXmlAssinado char(64) NULL,
                PRIMARY KEY (Id),
                UNIQUE KEY IX_TentativasEmissaoNFe55_Emissao_Ordem (EmissaoId, Ordem),
                UNIQUE KEY IX_TentativasEmissaoNFe55_Cnpj_Serie_Numero_Ambiente (CnpjEmitente, Serie, Numero, Ambiente),
                CONSTRAINT FK_TentativasEmissaoNFe55_EmissoesNFe55_EmissaoId
                    FOREIGN KEY (EmissaoId) REFERENCES EmissoesNFe55 (Id)
            );
            """, cancellationToken);
        await ColunaAsync(connection, false, "TentativasEmissaoNFe55", "XmlAssinado", "ALTER TABLE TentativasEmissaoNFe55 ADD COLUMN XmlAssinado longtext NULL;", cancellationToken);
        await ColunaAsync(connection, false, "TentativasEmissaoNFe55", "HashXmlAssinado", "ALTER TABLE TentativasEmissaoNFe55 ADD COLUMN HashXmlAssinado char(64) NULL;", cancellationToken);
        await ColunaAsync(connection, false, "TentativasEmissaoNFe55", "CStat", "ALTER TABLE TentativasEmissaoNFe55 ADD COLUMN CStat varchar(4) NULL;", cancellationToken);
        await ColunaAsync(connection, false, "TentativasEmissaoNFe55", "XMotivo", "ALTER TABLE TentativasEmissaoNFe55 ADD COLUMN XMotivo text NULL;", cancellationToken);
        await ColunaAsync(connection, false, "TentativasEmissaoNFe55", "NProt", "ALTER TABLE TentativasEmissaoNFe55 ADD COLUMN NProt varchar(17) NULL;", cancellationToken);
        await ColunaAsync(connection, false, "TentativasEmissaoNFe55", "NRec", "ALTER TABLE TentativasEmissaoNFe55 ADD COLUMN NRec varchar(15) NULL;", cancellationToken);
        await ColunaAsync(connection, false, "TentativasEmissaoNFe55", "TMedSegundos", "ALTER TABLE TentativasEmissaoNFe55 ADD COLUMN TMedSegundos int NULL;", cancellationToken);
        await ColunaAsync(connection, false, "TentativasEmissaoNFe55", "XmlRetorno", "ALTER TABLE TentativasEmissaoNFe55 ADD COLUMN XmlRetorno longtext NULL;", cancellationToken);
        await ColunaAsync(connection, false, "TentativasEmissaoNFe55", "XmlProc", "ALTER TABLE TentativasEmissaoNFe55 ADD COLUMN XmlProc longtext NULL;", cancellationToken);
        await ColunaAsync(connection, false, "TentativasEmissaoNFe55", "ProximaConsultaReciboUtc", "ALTER TABLE TentativasEmissaoNFe55 ADD COLUMN ProximaConsultaReciboUtc datetime(6) NULL;", cancellationToken);
        await ExecutarAsync(connection, """
            CREATE TABLE IF NOT EXISTS CertificadosNFe55 (
                Id char(36) NOT NULL,
                EmpresaId char(36) NOT NULL,
                Cnpj varchar(14) NOT NULL,
                PfxCifrado longblob NOT NULL,
                SenhaCifrada longblob NOT NULL,
                NotBeforeUtc datetime(6) NOT NULL,
                NotAfterUtc datetime(6) NOT NULL,
                Ativo tinyint(1) NOT NULL,
                PRIMARY KEY (Id),
                UNIQUE KEY IX_CertificadosNFe55_Empresa_Cnpj (EmpresaId, Cnpj)
            );
            """, cancellationToken);
    }

    private static async Task ColunaAsync(System.Data.Common.DbConnection connection, bool sqlite, string tabela, string coluna, string sql, CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        if (sqlite)
            command.CommandText = $"SELECT COUNT(*) FROM pragma_table_info('{tabela}') WHERE name = '{coluna}';";
        else
            command.CommandText = $"SELECT COUNT(*) FROM information_schema.COLUMNS WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = '{tabela}' AND COLUMN_NAME = '{coluna}';";
        var resultado = await command.ExecuteScalarAsync(cancellationToken);
        if (Convert.ToInt32(resultado) == 0)
            await ExecutarAsync(connection, sql, cancellationToken);
    }

    private static async Task ExecutarAsync(System.Data.Common.DbConnection connection, string sql, CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        await command.ExecuteNonQueryAsync(cancellationToken);
    }
}
