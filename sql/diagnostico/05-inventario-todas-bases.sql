-- SPEC 02 — Diagnóstico de dependencias SQL legacy
-- Script 5: Inventario reutilizable para regenerar la documentación de docs/database/.
-- A diferencia de 01-04 (con -d duke fijo), este script está pensado para ejecutarse
-- contra CUALQUIERA de las 3 bases legacy (duke, duke2, duke_comun) cambiando -d.
-- Solo lectura: consultas de catálogo (sys.tables, sys.views, sys.procedures, sys.columns,
-- sys.partitions, sys.parameters, sys.sql_modules). No modifica esquema ni datos.
--
-- Ejecutar (repetir con -d duke2 y -d duke_comun):
--   sqlcmd -S . -d duke -E -C -N -i sql\diagnostico\05-inventario-todas-bases.sql
--
-- Para exportar en formato tabular simple (sin encabezados repetidos, útil para grep/awk):
--   sqlcmd -S . -d duke -E -C -h -1 -W -s"|" -i sql\diagnostico\05-inventario-todas-bases.sql

SET NOCOUNT ON;

-- 1. Tablas con su conteo de filas (para decidir cuáles documentar columna-por-columna:
--    las pobladas son "tablas de negocio", las de 0 filas son candidatas a legacy/sin uso).
SELECT
    t.name AS tabla,
    SUM(p.rows) AS filas
FROM sys.tables AS t
INNER JOIN sys.partitions AS p ON p.object_id = t.object_id AND p.index_id IN (0, 1)
WHERE t.is_ms_shipped = 0
GROUP BY t.name
ORDER BY t.name;

-- 2. Columnas de las tablas con datos (filas > 0), con tipo y nulabilidad.
--    Filtra en el cliente (awk/grep) por el nombre de tabla que interese, o quita el HAVING
--    para ver también las vacías.
SELECT
    t.name AS tabla,
    c.column_id,
    c.name AS columna,
    ty.name AS tipo_dato,
    c.max_length,
    c.is_nullable
FROM sys.tables AS t
INNER JOIN sys.columns AS c ON c.object_id = t.object_id
INNER JOIN sys.types AS ty ON ty.user_type_id = c.user_type_id
WHERE t.is_ms_shipped = 0
    AND EXISTS (
        SELECT 1 FROM sys.partitions AS p
        WHERE p.object_id = t.object_id AND p.index_id IN (0, 1)
        GROUP BY p.object_id
        HAVING SUM(p.rows) > 0
    )
ORDER BY t.name, c.column_id;

-- 3. Vistas de usuario (sin definición completa; usar sys.sql_modules.definition para el SQL).
SELECT name AS vista, create_date, modify_date
FROM sys.views
WHERE is_ms_shipped = 0
ORDER BY name;

-- 4. Procedimientos de negocio, excluyendo ruido de tooling (dt_* = stubs de source-control
--    de Enterprise Manager; sp_*diagram = diagramas de base de datos).
SELECT name AS procedimiento, create_date, modify_date
FROM sys.procedures
WHERE is_ms_shipped = 0
    AND name NOT LIKE 'dt[_]%'
    AND name NOT LIKE 'sp[_]%diagram%'
ORDER BY name;

-- 5. Definición completa de un objeto puntual (vista o proc) — ajustar el nombre y descomentar
--    para inspeccionar la lógica real antes de migrar un módulo.
-- SELECT definition FROM sys.sql_modules WHERE object_id = OBJECT_ID('dbo.pa_inv_factura');

-- 6. Referencias cross-database salientes de esta base (duke/duke2 -> duke_comun, u otras),
--    para confirmar qué objetos dependen del catálogo maestro compartido.
SELECT
    o.name AS objeto,
    o.type_desc AS tipo,
    CASE WHEN m.definition LIKE '%duke[_]comun%' THEN 1 ELSE 0 END AS referencia_duke_comun,
    CASE WHEN m.definition LIKE '%duke2%' AND DB_NAME() <> 'duke2' THEN 1 ELSE 0 END AS referencia_duke2
FROM sys.objects AS o
INNER JOIN sys.sql_modules AS m ON m.object_id = o.object_id
WHERE o.is_ms_shipped = 0
    AND (m.definition LIKE '%duke[_]comun%' OR (m.definition LIKE '%duke2%' AND DB_NAME() <> 'duke2'))
ORDER BY o.type_desc, o.name;
