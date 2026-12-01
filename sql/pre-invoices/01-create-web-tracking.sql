-- DukeERP: seguimiento de altas de prefacturas desde la web.
-- Ejecutar en la base empresarial que contiene dbo.invdbfprefactura, ANTES de publicar API y Web.
-- No contiene USE ni credenciales. Confirmar la base seleccionada en SSMS antes de ejecutar.
-- Crea exclusivamente dbo.PrefacturasWeb y sus restricciones/índice propios.
-- Repetible: no altera objetos existentes ni borra datos; una estructura incompatible produce error.
SET NOCOUNT ON;
SET XACT_ABORT ON;

IF DB_NAME() IN (N'master', N'model', N'msdb', N'tempdb')
    THROW 51000, N'Selecciona la base empresarial de prefacturas antes de ejecutar este script.', 1;

IF OBJECT_ID(N'dbo.invdbfprefactura', N'U') IS NULL
    OR COL_LENGTH(N'dbo.invdbfprefactura', N'numfac') IS NULL
    OR COL_LENGTH(N'dbo.invdbfprefactura', N'codusu') IS NULL
    THROW 51001, N'La base seleccionada no contiene el contrato esperado de prefacturas.', 1;

IF OBJECT_ID(N'dbo.PrefacturasWeb') IS NOT NULL
    AND OBJECT_ID(N'dbo.PrefacturasWeb', N'U') IS NULL
    THROW 51002, N'dbo.PrefacturasWeb existe pero no es una tabla. No se modificó el objeto.', 1;

BEGIN TRY
    BEGIN TRANSACTION;

    IF OBJECT_ID(N'dbo.PrefacturasWeb', N'U') IS NULL
    BEGIN
        CREATE TABLE dbo.PrefacturasWeb
        (
            Id bigint IDENTITY(1, 1) NOT NULL
                CONSTRAINT PK_PrefacturasWeb PRIMARY KEY CLUSTERED,
            Empresa sysname NOT NULL
                CONSTRAINT DF_PrefacturasWeb_Empresa DEFAULT (DB_NAME()),
            NumeroPrefactura int NOT NULL,
            UsuarioCreador int NOT NULL,
            FechaCreacionUtc datetime2(3) NOT NULL
                CONSTRAINT DF_PrefacturasWeb_FechaCreacionUtc DEFAULT (SYSUTCDATETIME()),
            CONSTRAINT CK_PrefacturasWeb_NumeroPositivo CHECK (NumeroPrefactura > 0),
            CONSTRAINT CK_PrefacturasWeb_UsuarioPositivo CHECK (UsuarioCreador > 0)
        );

        -- No es único: MAX(numfac)+1 puede reutilizar un número eliminado del sistema comercial.
        CREATE NONCLUSTERED INDEX IX_PrefacturasWeb_Empresa_Numero
            ON dbo.PrefacturasWeb (Empresa, NumeroPrefactura)
            INCLUDE (UsuarioCreador, FechaCreacionUtc);
    END;

    DECLARE @TableId int = OBJECT_ID(N'dbo.PrefacturasWeb', N'U');

    IF (SELECT COUNT(*) FROM sys.columns WHERE object_id = @TableId) <> 5
        OR EXISTS
        (
            SELECT Expected.Nombre, Expected.Tipo, Expected.Longitud, Expected.Escala,
                   Expected.PermiteNulos, Expected.EsIdentidad
            FROM (VALUES
                (N'Id',               127,   8, 0, 0, 1),
                (N'Empresa',          231, 256, 0, 0, 0),
                (N'NumeroPrefactura',   56,   4, 0, 0, 0),
                (N'UsuarioCreador',     56,   4, 0, 0, 0),
                (N'FechaCreacionUtc',   42,   7, 3, 0, 0)
            ) AS Expected(Nombre, Tipo, Longitud, Escala, PermiteNulos, EsIdentidad)
            EXCEPT
            SELECT name, system_type_id, max_length, scale, is_nullable, is_identity
            FROM sys.columns
            WHERE object_id = @TableId AND is_computed = 0
        )
        THROW 51003, N'dbo.PrefacturasWeb tiene columnas incompatibles. No se modificó la tabla existente.', 1;

    IF NOT EXISTS
    (
        SELECT 1 FROM sys.identity_columns
        WHERE object_id = @TableId AND name = N'Id'
          AND CONVERT(bigint, seed_value) = 1 AND CONVERT(bigint, increment_value) = 1
    )
        THROW 51004, N'dbo.PrefacturasWeb necesita Id IDENTITY(1,1). Revisa la instalación.', 1;

    IF NOT EXISTS
    (
        SELECT 1
        FROM sys.indexes AS i
        INNER JOIN sys.index_columns AS ic ON ic.object_id = i.object_id AND ic.index_id = i.index_id
        INNER JOIN sys.columns AS c ON c.object_id = ic.object_id AND c.column_id = ic.column_id
        WHERE i.object_id = @TableId AND i.is_primary_key = 1 AND i.is_disabled = 0
          AND c.name = N'Id' AND ic.key_ordinal = 1
          AND (SELECT COUNT(*) FROM sys.index_columns AS k
               WHERE k.object_id = i.object_id AND k.index_id = i.index_id AND k.key_ordinal > 0) = 1
    )
        THROW 51005, N'dbo.PrefacturasWeb necesita una clave primaria únicamente sobre Id.', 1;

    IF NOT EXISTS
    (
        SELECT 1
        FROM sys.default_constraints AS d
        INNER JOIN sys.columns AS c ON c.object_id = d.parent_object_id AND c.column_id = d.parent_column_id
        WHERE d.parent_object_id = @TableId AND c.name = N'FechaCreacionUtc'
          AND REPLACE(REPLACE(REPLACE(LOWER(d.definition), N'(', N''), N')', N''), N' ', N'') = N'sysutcdatetime'
    )
        THROW 51006, N'FechaCreacionUtc debe tener DEFAULT SYSUTCDATETIME(). Revisa la instalación.', 1;

    IF NOT EXISTS
    (
        SELECT 1 FROM sys.indexes AS i
        WHERE i.object_id = @TableId AND i.name = N'IX_PrefacturasWeb_Empresa_Numero'
          AND i.is_unique = 0 AND i.is_disabled = 0 AND i.has_filter = 0
          AND (SELECT COUNT(*) FROM sys.index_columns AS k
               WHERE k.object_id = i.object_id AND k.index_id = i.index_id AND k.key_ordinal > 0) = 2
          AND EXISTS
          (
              SELECT 1 FROM sys.index_columns AS ic
              INNER JOIN sys.columns AS c ON c.object_id = ic.object_id AND c.column_id = ic.column_id
              WHERE ic.object_id = i.object_id AND ic.index_id = i.index_id AND ic.key_ordinal = 1 AND c.name = N'Empresa'
          )
          AND EXISTS
          (
              SELECT 1 FROM sys.index_columns AS ic
              INNER JOIN sys.columns AS c ON c.object_id = ic.object_id AND c.column_id = ic.column_id
              WHERE ic.object_id = i.object_id AND ic.index_id = i.index_id AND ic.key_ordinal = 2 AND c.name = N'NumeroPrefactura'
          )
    )
        OR EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = @TableId AND is_unique = 1 AND is_primary_key = 0)
        OR EXISTS (SELECT 1 FROM sys.foreign_keys WHERE parent_object_id = @TableId)
        THROW 51007, N'dbo.PrefacturasWeb requiere el índice no único por empresa/número, sin otras claves únicas ni FK.', 1;

    COMMIT TRANSACTION;
    SELECT DB_NAME() AS BaseInstalada, N'dbo.PrefacturasWeb' AS Tabla, N'Contrato verificado' AS Resultado;
END TRY
BEGIN CATCH
    IF XACT_STATE() <> 0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;
