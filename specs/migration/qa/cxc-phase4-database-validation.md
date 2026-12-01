# Fase 4 CxC: servicio real contra SQL de solo lectura

Fecha: 30-oct-2026. Endpoint local autorizado verificado como servidor `L`; bases `duke`, `duke2` y maestro `Duke_Comun`. Autenticación integrada. Ninguna escritura, login real, cambio de configuración o cambio estructural.

Se ejecutó `CxcReportService` real con `CxcReportQueries` y `SqlConnectionFactory`, sin Reader falso. Se compararon conteos y límites de crédito con SELECT independientes por `sqlcmd -E`. La fuente del ejecutor está en [cxc-phase4-probe.cs.txt](../evidence/cxc-phase4-probe.cs.txt); no imprime nombres, RNC, contactos, documentos ni cadenas de conexión.

## Resultados [C]

Cliente: códigos del 1 al 5000, estatus Todos, sin filtro de moneda. Los importes son límites de crédito de clientes activos, no balances de cuentas por cobrar.

| Base | Filtro | Filas servicio = SQL | Activos servicio = SQL | Límite crédito servicio = SQL |
| --- | --- | ---: | ---: | ---: |
| duke | Todos | 5000 | 4995 | 1385765,00 |
| duke | Activos | 4995 | 4995 | 1385765,00 |
| duke | Con movimiento CxC | 126 | 124 | 1355662,00 |
| duke | Sin movimiento CxC | 4874 | 4871 | 30103,00 |
| duke2 | Todos | 5000 | 4995 | 1385765,00 |
| duke2 | Activos | 4995 | 4995 | 1385765,00 |
| duke2 | Con movimiento CxC | 958 | 956 | 805511,00 |
| duke2 | Sin movimiento CxC | 4042 | 4039 | 580254,00 |

- [C] Se conservan los 27 clientes del rango que carecen de al menos un catálogo de ciudad/condición/ruta/tipo/vendedor. Las columnas ausentes llegan como texto vacío; no hay error de materialización de records Dapper ni pérdida por INNER JOIN.
- [C] Búsqueda de nombre por el carácter literal `%`: 0 filas, igual a SQL con `LIKE '%^%%' ESCAPE '^'`; el carácter no se interpreta como comodín.
- [C] Selección de cliente código 1: 1 fila activa, límite 0,00 en ambas bases. Sólo se registran aquí los agregados.
- [C] Sin rango de códigos, estatus Todos: el servicio devuelve `Cxc.ReportTooLarge` en ambas bases (más de 5000 clientes). El rango de exactamente 5000 filas sí funciona.
- [C] Catálogos reales: 3 condiciones y 5 códigos NCF; ejecución correcta en ambas bases.
- [C] Acuerdos 01/01/2026–30/10/2026, estatus Todos, situación Todos: 0 filas, 0 activos y monto 0,00 en ambas bases, igual a SQL directo sobre `Duke_Comun.dbo.cxcdbfnotas`.
- [C] Acuerdos `Situation=open`: `Cxc.InvalidFilter` y 0 aperturas de conexión adicionales. No llega a SQL.

## Reproducción

Copiar el ejecutor a `Program.cs` de un proyecto consola temporal `net10.0`, con `ImplicitUsings` y `Nullable` habilitados y referencia al `.csproj` de Infrastructure. Configurar `DUKE_READONLY_SQL_SERVER` únicamente en el proceso con el endpoint Development previamente verificado. El ejecutor arma la conexión integrada en memoria y solicita `ApplicationIntent.ReadOnly`.

```powershell
dotnet restore <proyecto-temporal> --ignore-failed-sources -p:NuGetAudit=false
dotnet run --no-restore --project <proyecto-temporal> -p:OutputPath=<salida-temporal>
```

Consultas independientes utilizadas para reconciliar (ejecutar con `sqlcmd` en cada empresa):

```sql
SET NOCOUNT ON;
SELECT COUNT(*) AS Filas,
    SUM(CASE WHEN nulo = 0 THEN 1 ELSE 0 END) AS Activos,
    SUM(CASE WHEN nulo = 0 THEN limcre ELSE 0 END) AS LimiteCredito
FROM Duke_Comun.dbo.cxcdbfclientes
WHERE codcli BETWEEN 1 AND 5000;

WITH clientes AS (
    SELECT c.nulo, c.limcre,
        CASE WHEN EXISTS (SELECT 1 FROM dbo.cxcdbfregistros r
            WHERE r.codcli = c.codcli AND r.nulo = 0) THEN 1 ELSE 0 END AS Movimiento
    FROM Duke_Comun.dbo.cxcdbfclientes c
    WHERE c.codcli BETWEEN 1 AND 5000
)
SELECT Movimiento, COUNT(*) AS Filas,
    SUM(CASE WHEN nulo = 0 THEN 1 ELSE 0 END) AS Activos,
    SUM(CASE WHEN nulo = 0 THEN limcre ELSE 0 END) AS LimiteCredito
FROM clientes GROUP BY Movimiento;

SELECT COUNT(*) AS Filas,
    COALESCE(SUM(CASE WHEN nulo = 0 THEN monto ELSE 0 END), 0) AS Monto
FROM Duke_Comun.dbo.cxcdbfnotas
WHERE fecreg >= '20260101' AND fecreg < '20261031';
```

## Límites [P]

La tabla de acuerdos está vacía: no se probó materialización de una fila real ni el significado de `estacu`; se cubren filas sintéticas en las pruebas automatizadas. La interpretación legacy de «sin movimientos» sigue pendiente de comparación con una impresión del formato 009. Esta validación cubre Clientes y Acuerdos con situación Todos; no demuestra reglas aún pendientes de Dejados e Histórico.
