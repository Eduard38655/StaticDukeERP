-- ============================================
-- DIAGNÓSTICO DE CONSULTAS SQL
-- ============================================

-- 1. VERIFICAR SI LA TABLA EXISTE Y ESTRUCTURA
USE [TU_BASE_DATOS]; -- Reemplaza con el nombre de tu BD
GO

SELECT 'TABLA nomdbfempleados' as Verificacion;
SELECT * FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_NAME = 'nomdbfempleados';
GO

-- 2. VER ESTRUCTURA DE COLUMNAS
SELECT 'COLUMNAS DE nomdbfempleados' as Info;
SELECT COLUMN_NAME, DATA_TYPE, IS_NULLABLE, CHARACTER_MAXIMUM_LENGTH 
FROM INFORMATION_SCHEMA.COLUMNS 
WHERE TABLE_NAME = 'nomdbfempleados'
ORDER BY ORDINAL_POSITION;
GO

-- 3. VER PRIMEROS 10 REGISTROS SIN FILTRO
SELECT 'TOP 10 REGISTROS SIN FILTRO' as Info;
SELECT TOP 10 
	CodEmp, 
	nomemp, 
	claemp,
	DATALENGTH(nomemp) as nomemp_length,
	DATALENGTH(claemp) as claemp_length,
	'|' + nomemp + '|' as nomemp_with_pipes,
	'|' + claemp + '|' as claemp_with_pipes
FROM dbo.nomdbfempleados;
GO

-- 4. PROBAR CON TRIM
SELECT 'PRUEBA CON TRIM' as Info;
SELECT TOP 10 
	CodEmp, 
	TRIM(nomemp) as nomemp_trimmed, 
	TRIM(claemp) as claemp_trimmed
FROM dbo.nomdbfempleados;
GO

-- 5. CONTAR REGISTROS TOTALES
SELECT 'TOTAL DE REGISTROS' as Info;
SELECT COUNT(*) as Total FROM dbo.nomdbfempleados;
GO

-- 6. BUSCAR USUARIOS QUE CONTENGAN UNA CADENA (reemplaza 'admin' con un usuario conocido)
SELECT 'BUSCAR USUARIOS (usa un usuario conocido)' as Info;
SELECT TOP 20 
	CodEmp, 
	nomemp, 
	claemp
FROM dbo.nomdbfempleados
WHERE nomemp LIKE '%tuusuario%';  -- Reemplaza 'tuusuario' con un usuario que sepas que existe
GO

-- 7. PROBAR LA CONSULTA EXACTA DEL CÓDIGO (reemplaza valores)
SELECT 'PRUEBA CONSULTA EXACTA' as Info;
SELECT TOP 1
	e.CodEmp AS EmployeeCode,
	TRIM(e.nomemp) AS UserName
FROM dbo.nomdbfempleados e
WHERE TRIM(e.nomemp) = 'admin'      -- Reemplaza 'admin' con usuario real
  AND TRIM(e.claemp) = '1234';       -- Reemplaza '1234' con contraseña real
GO

-- 8. VERIFICAR SI HAY ESPACIOS AL INICIO/FINAL
SELECT 'VERIFICAR ESPACIOS' as Info;
SELECT TOP 10 
	'>' + nomemp + '<' as username_check,
	'>' + claemp + '<' as password_check
FROM dbo.nomdbfempleados;
GO

-- 9. VERIFICAR LA TABLA DE PERMISOS
SELECT 'TABLA nomdbfpermisos - ESTRUCTURA' as Info;
SELECT COLUMN_NAME, DATA_TYPE, IS_NULLABLE
FROM INFORMATION_SCHEMA.COLUMNS 
WHERE TABLE_NAME = 'nomdbfpermisos'
ORDER BY ORDINAL_POSITION;
GO

-- 10. VER PERMISOS DE UN USUARIO (después de que sepas su CodEmp)
SELECT 'PERMISOS PARA UN USUARIO' as Info;
SELECT TOP 20 
	p.numreg,
	p.desreg,
	p.permod,
	p.percan,
	p.percre,
	e.CodEmp,
	e.caremp
FROM dbo.nomdbfpermisos p
INNER JOIN dbo.nomdbfempleados e ON e.CodEmp = p.codusu
WHERE e.CodEmp = 1;  -- Reemplaza 1 con un CodEmp que sepas que existe
GO
