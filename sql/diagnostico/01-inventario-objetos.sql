-- SPEC 02 — Diagnóstico de dependencias SQL legacy
-- Script 1: Inventario de objetos de usuario en la base `duke`.
-- Solo lectura: consultas de catálogo (sys.objects). No modifica esquema ni datos.
-- Ejecutar con: sqlcmd -S . -d duke -E -C -N -i sql\diagnostico\01-inventario-objetos.sql

SET NOCOUNT ON;

-- 1. Totales por tipo de objeto (debe sumar 445: 168 tablas, 124 vistas, 148 procs, 5 funciones)
SELECT
    o.type_desc,
    COUNT(*) AS total
FROM sys.objects AS o
WHERE o.is_ms_shipped = 0
    AND o.type IN ('U', 'V', 'P', 'FN', 'IF', 'TF', 'AF', 'FS')
GROUP BY o.type_desc
ORDER BY o.type_desc;

-- 2. Inventario completo: base, esquema, nombre, tipo y módulo propietario inferido por convención de nombres.
--    Convención observada: tablas `<mod>dbf<nombre>`; vistas `view[_]<mod>...`;
--    procedimientos `pa_<mod>_...`; funciones `fun_<mod>_...` o `<algo>_<mod>`.
SELECT
    DB_NAME() AS base,
    s.name AS esquema,
    o.name AS nombre,
    o.type_desc AS tipo,
    LOWER(
        CASE
            WHEN o.type = 'U' THEN LEFT(o.name, 3)
            WHEN o.type = 'V' AND o.name LIKE 'view[_]%' THEN SUBSTRING(o.name, 6, 3)
            WHEN o.type = 'V' THEN LEFT(o.name, 3)
            WHEN o.type = 'P' AND o.name LIKE 'pa[_]%' THEN SUBSTRING(o.name, 4, CHARINDEX('_', o.name + '_', 4) - 4)
            WHEN o.type IN ('FN', 'IF', 'TF') AND o.name LIKE 'fun[_]%' THEN SUBSTRING(o.name, 5, CHARINDEX('_', o.name + '_', 5) - 5)
            WHEN o.type IN ('FN', 'IF', 'TF') AND CHARINDEX('_', o.name) > 0 THEN SUBSTRING(o.name, CHARINDEX('_', o.name) + 1, 100)
            ELSE 'otr'
        END
    ) AS modulo_propietario,
    o.create_date,
    o.modify_date
FROM sys.objects AS o
INNER JOIN sys.schemas AS s ON s.schema_id = o.schema_id
WHERE o.is_ms_shipped = 0
    AND o.type IN ('U', 'V', 'P', 'FN', 'IF', 'TF', 'AF', 'FS')
ORDER BY o.type_desc, modulo_propietario, o.name;

-- 3. Distribución por módulo propietario y tipo (insumo para la matriz de preparación).
SELECT
    modulo_propietario,
    SUM(CASE WHEN tipo = 'USER_TABLE' THEN 1 ELSE 0 END) AS tablas,
    SUM(CASE WHEN tipo = 'VIEW' THEN 1 ELSE 0 END) AS vistas,
    SUM(CASE WHEN tipo = 'SQL_STORED_PROCEDURE' THEN 1 ELSE 0 END) AS procedimientos,
    SUM(CASE WHEN tipo LIKE '%FUNCTION%' THEN 1 ELSE 0 END) AS funciones,
    COUNT(*) AS total
FROM (
    SELECT
        o.type_desc AS tipo,
        LOWER(
            CASE
                WHEN o.type = 'U' THEN LEFT(o.name, 3)
                WHEN o.type = 'V' AND o.name LIKE 'view[_]%' THEN SUBSTRING(o.name, 6, 3)
                WHEN o.type = 'V' THEN LEFT(o.name, 3)
                WHEN o.type = 'P' AND o.name LIKE 'pa[_]%' THEN SUBSTRING(o.name, 4, CHARINDEX('_', o.name + '_', 4) - 4)
                WHEN o.type IN ('FN', 'IF', 'TF') AND o.name LIKE 'fun[_]%' THEN SUBSTRING(o.name, 5, CHARINDEX('_', o.name + '_', 5) - 5)
                WHEN o.type IN ('FN', 'IF', 'TF') AND CHARINDEX('_', o.name) > 0 THEN SUBSTRING(o.name, CHARINDEX('_', o.name) + 1, 100)
                ELSE 'otr'
            END
        ) AS modulo_propietario
    FROM sys.objects AS o
    WHERE o.is_ms_shipped = 0
        AND o.type IN ('U', 'V', 'P', 'FN', 'IF', 'TF', 'AF', 'FS')
) AS clasificado
GROUP BY modulo_propietario
ORDER BY total DESC;
