-- SPEC 02 — Diagnóstico de dependencias SQL legacy
-- Script 3: Valida la compilación de cada vista mediante `SELECT TOP (0) * FROM <vista>`.
-- Solo lectura: cada intento devuelve cero filas o falla con un error de metadatos
-- (objeto/base inexistente). No modifica esquema ni datos, no ejecuta DML.
-- Ejecutar con: sqlcmd -S . -d duke -E -C -N -i sql\diagnostico\03-compilar-vistas.sql

SET NOCOUNT ON;

DECLARE @name sysname;
DECLARE @sql nvarchar(max);
DECLARE @ok int = 0;
DECLARE @bad int = 0;

DECLARE @resultado TABLE (
    vista sysname NOT NULL,
    estado varchar(10) NOT NULL,
    mensaje_error nvarchar(400) NULL
);

DECLARE vistas CURSOR LOCAL FAST_FORWARD FOR
    SELECT name FROM sys.views WHERE is_ms_shipped = 0 ORDER BY name;

OPEN vistas;
FETCH NEXT FROM vistas INTO @name;

WHILE @@FETCH_STATUS = 0
BEGIN
    BEGIN TRY
        SET @sql = N'SELECT TOP (0) * FROM ' + QUOTENAME(@name) + N';';
        EXEC sp_executesql @sql;
        SET @ok += 1;
        INSERT INTO @resultado (vista, estado, mensaje_error) VALUES (@name, 'OK', NULL);
    END TRY
    BEGIN CATCH
        SET @bad += 1;
        INSERT INTO @resultado (vista, estado, mensaje_error)
            VALUES (@name, 'ROTA', ERROR_MESSAGE());
    END CATCH

    FETCH NEXT FROM vistas INTO @name;
END

CLOSE vistas;
DEALLOCATE vistas;

-- Resumen (esperado: 124 vistas, 50 OK, 74 ROTA).
SELECT
    COUNT(*) AS total_vistas,
    @ok AS vistas_ok,
    @bad AS vistas_rotas
FROM @resultado;

-- Detalle completo: cada vista, su estado y el mensaje de error de compilación si falló.
SELECT vista, estado, mensaje_error
FROM @resultado
ORDER BY estado DESC, vista;
