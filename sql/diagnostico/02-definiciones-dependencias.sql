-- SPEC 02 — Diagnóstico de dependencias SQL legacy
-- Script 2: Columnas, parámetros, definiciones y dependencias declaradas de cada objeto.
-- Solo lectura: consultas de catálogo (sys.columns, sys.parameters, sys.sql_modules,
-- sys.sql_expression_dependencies). No modifica esquema ni datos.
-- Ejecutar con: sqlcmd -S . -d duke -E -C -N -i sql\diagnostico\02-definiciones-dependencias.sql

SET NOCOUNT ON;

-- 1. Columnas de cada tabla y vista.
SELECT
    o.name AS objeto,
    o.type_desc AS tipo,
    c.column_id,
    c.name AS columna,
    t.name AS tipo_dato,
    c.max_length,
    c.is_nullable
FROM sys.objects AS o
INNER JOIN sys.columns AS c ON c.object_id = o.object_id
INNER JOIN sys.types AS t ON t.user_type_id = c.user_type_id
WHERE o.is_ms_shipped = 0
    AND o.type IN ('U', 'V')
ORDER BY o.name, c.column_id;

-- 2. Parámetros de procedimientos y funciones.
SELECT
    o.name AS objeto,
    o.type_desc AS tipo,
    p.parameter_id,
    p.name AS parametro,
    t.name AS tipo_dato,
    p.max_length,
    p.is_output
FROM sys.objects AS o
INNER JOIN sys.parameters AS p ON p.object_id = o.object_id
INNER JOIN sys.types AS t ON t.user_type_id = p.user_type_id
WHERE o.is_ms_shipped = 0
    AND o.type IN ('P', 'FN', 'IF', 'TF')
ORDER BY o.name, p.parameter_id;

-- 3. Definición completa (texto T-SQL) de cada vista, procedimiento y función.
SELECT
    o.name AS objeto,
    o.type_desc AS tipo,
    m.definition
FROM sys.objects AS o
INNER JOIN sys.sql_modules AS m ON m.object_id = o.object_id
WHERE o.is_ms_shipped = 0
ORDER BY o.type_desc, o.name;

-- 4. Dependencias declaradas capturadas por el analizador (sys.sql_expression_dependencies).
--    referenced_database_name IS NULL implica la base actual; distinto de NULL o vacío
--    apunta a una base externa (Duke_Comun, duke2, Utilitarios, etc.).
SELECT
    OBJECT_NAME(d.referencing_id) AS objeto_origen,
    o.type_desc AS tipo_origen,
    d.referenced_database_name AS base_destino,
    d.referenced_schema_name AS esquema_destino,
    d.referenced_entity_name AS objeto_destino,
    d.is_ambiguous
FROM sys.sql_expression_dependencies AS d
INNER JOIN sys.objects AS o ON o.object_id = d.referencing_id
WHERE o.is_ms_shipped = 0
ORDER BY objeto_origen, base_destino, objeto_destino;
