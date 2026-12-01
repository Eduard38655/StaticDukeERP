-- SPEC 02 — Diagnóstico de dependencias SQL legacy
-- Script 4: Detecta referencias a bases externas ausentes (Duke_Comun, duke2, Utilitarios)
-- y usos de SQL dinámico (sp_executesql, EXEC/EXECUTE(...)) en las definiciones existentes.
-- Solo lectura: consultas de catálogo (sys.sql_modules). No modifica esquema ni datos.
-- Ejecutar con: sqlcmd -S . -d duke -E -C -N -i sql\diagnostico\04-dependencias-externas.sql

SET NOCOUNT ON;

-- 1. Conteo de módulos que referencian cada base externa requerida y ausente.
SELECT 'Duke_Comun' AS base_externa, COUNT(*) AS modulos_afectados
    FROM sys.sql_modules WHERE definition LIKE '%Duke[_]Comun%'
UNION ALL
SELECT 'duke2', COUNT(*)
    FROM sys.sql_modules WHERE definition LIKE '%duke2%'
UNION ALL
SELECT 'Utilitarios', COUNT(*)
    FROM sys.sql_modules WHERE definition LIKE '%Utilitarios%';

-- 2. Objetos que referencian cada base externa, con el nombre de base tal como aparece en el texto.
SELECT
    o.name AS objeto,
    o.type_desc AS tipo,
    CASE WHEN m.definition LIKE '%Duke[_]Comun%' THEN 'Duke_Comun ' ELSE '' END
    + CASE WHEN m.definition LIKE '%duke2%' THEN 'duke2 ' ELSE '' END
    + CASE WHEN m.definition LIKE '%Utilitarios%' THEN 'Utilitarios' ELSE '' END AS bases_externas_referenciadas
FROM sys.objects AS o
INNER JOIN sys.sql_modules AS m ON m.object_id = o.object_id
WHERE o.is_ms_shipped = 0
    AND (
        m.definition LIKE '%Duke[_]Comun%'
        OR m.definition LIKE '%duke2%'
        OR m.definition LIKE '%Utilitarios%'
    )
ORDER BY o.type_desc, o.name;

-- 3. Objetos que usan SQL dinámico (sp_executesql o EXEC/EXECUTE de una cadena),
--    los cuales pueden ocultar dependencias que el analizador estático no detecta.
SELECT
    o.name AS objeto,
    o.type_desc AS tipo,
    CASE WHEN m.definition LIKE '%sp_executesql%' THEN 1 ELSE 0 END AS usa_sp_executesql,
    CASE WHEN m.definition LIKE '%EXEC(%' OR m.definition LIKE '%EXECUTE(%' THEN 1 ELSE 0 END AS usa_exec_cadena
FROM sys.objects AS o
INNER JOIN sys.sql_modules AS m ON m.object_id = o.object_id
WHERE o.is_ms_shipped = 0
    AND (
        m.definition LIKE '%sp_executesql%'
        OR m.definition LIKE '%EXEC(%'
        OR m.definition LIKE '%EXECUTE(%'
    )
ORDER BY o.type_desc, o.name;

-- 4. Subsistemas incompletos bloqueados: procedimientos cuyo prefijo de módulo es
--    act, pre, equ o sin (sin SPEC dueña definida en el catálogo actual de specs/).
SELECT
    o.name AS procedimiento,
    SUBSTRING(o.name, 4, CHARINDEX('_', o.name + '_', 4) - 4) AS modulo
FROM sys.objects AS o
WHERE o.is_ms_shipped = 0
    AND o.type = 'P'
    AND o.name LIKE 'pa[_]%'
    AND SUBSTRING(o.name, 4, CHARINDEX('_', o.name + '_', 4) - 4) IN ('act', 'pre', 'equ', 'sin')
ORDER BY modulo, procedimiento;
