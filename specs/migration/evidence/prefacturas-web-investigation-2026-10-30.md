# Investigación de procedencia web de prefacturas

Fecha: 2026-10-30. Investigación de metadatos y artefactos de solo lectura. No se ejecutó DDL, procedimiento de escritura, login ni guardado comercial durante esta investigación. No se consultaron filas de clientes ni credenciales como evidencia.

## Entorno SQL

- Se cargó `appsettings.Development.json` y se aplicó el override de User Secrets en memoria. Solo se emitieron servidor/base, nunca la conexión ni credenciales.
- Conexión efectiva investigada: alias `Duke`, servidor `L`, base `duke`. MCPConnectionSql `listar_conexiones_sql` devolvió ese mismo destino disponible; conexión directa confirmó `@@SERVERNAME = L`, `DB_NAME() = duke`.
- MCP también anuncia `Duke2` y `Duke_comun` en `L`; no se usaron como evidencia de equivalencia de las conexiones Development de esos alias.
- Herramientas actuales: `listar_conexiones_sql`, `describir_tabla` (prefactura, detalle, empleados, autenticación), `listar_relaciones`, `listar_triggers`, `listar_procedimientos`.
- MCP no devolvió relaciones, triggers ni procedimientos en Duke. Se complementó consultando `sys.objects`, `sys.schemas`, `sys.indexes`, `sys.triggers` y `sys.sql_expression_dependencies` directamente en el destino Development.

## Hallazgos confirmados

| Objeto/fuente | Hallazgo | Límite |
| --- | --- | --- |
| `dbo.invdbfprefactura` | `numfac int`, `codusu int`, `fecfac datetime`, `horfac char(10)`; heap sin PK/índice único. | El esquema no etiqueta origen web. |
| `dbo.invdbfdetprefactura` | `numfac int`; sin PK expuesta. | No requiere cambios. |
| `dbo.nomdbfautenticacion` | `codemp int` PK; `AuthenticationRepository` relaciona con empleados. | Solo metadatos; no se leyeron hashes ni valores de cuentas. |
| `dbo.nomdbfempleados` | `CodEmp int`, `nomemp nvarchar`; sin PK expuesta. | Nombre puede cambiar o faltar posteriormente. |
| `dbo.PrefacturasWeb` | No existe en el catálogo actual. | Requiere script nuevo autorizado específicamente. |
| Triggers | No hay triggers directos de encabezado/detalle en `sys.triggers`. | No describe todos los efectos de procesos ajenos. |
| Dependencias SQL | Referencias encontradas en `pa_inv_ventas_villa_lubri` y `pa_inv_ventas_villa_lubri_03-06-2026`. | La facturación existente se conserva; esta investigación no ejecutó ni reprodujo esos procesos. |
| `PreInvoiceService.CreateAsync` | Alta directa Dapper en una transacción y bloqueo compartido; numeración `MAX(numfac)+1`. | Concurrencia heredada con clientes ajenos al bloqueo no se amplía. |
| `OperationalContextAccessor` | Usuario desde claim autenticado; sucursal/terminal desde cabeceras. | La base efectiva la decide `SqlConnectionFactory`, no la cabecera de empresa. |
| `OrdersQueries.DeletebyId` | Contiene DELETE de prefacturas mayores de 24 horas; controlador actual lo marca `NonAction`. | No prueba una ruta DELETE pública ni una eliminación real; señala posibilidad de borrado/reutilización que el seguimiento no debe impedir. |
| React/Mobile | Las dos altas usan actualmente `/api/pre-invoices`. | Hace falta una entrada diferenciada para la web. |

## REA y legacy

Se leyeron las instrucciones instaladas [reverse-engineer-anything](C:/Users/ce_19/.agents/skills/reverse-engineer-anything/SKILL.md) y la [documentación oficial de REA](https://github.com/morluto/rea). El análisis concreto usa el ejecutable legacy seleccionado por las instrucciones del repositorio; no se abrió una sesión nativa ni se ejecutó el programa.

Llamada real: `inspect_pe_resources({path: 'C:\\Sistema_SPS\\duke4.exe'})`, parser `rea-pe-resources` versión `1`.

- Evidencia: `ev_69de3ea29649132a6122ceed741977a7ce56e232aa052ba26e74c608f3ff707c`.
- Artefacto: `C:\Sistema_SPS\duke4.exe`, PE32 x86, 42 164 068 bytes.
- SHA-256: `ca2a15859c8673517ad3acc12706ce9f2e61a2df3c95c38dca7cd6ec997a5763`.
- Árbol de recursos completo dentro de esa operación: 12 entradas examinadas, 4 recursos. Coincide con [la investigación previa](foxpro-static-probe-2026-10-18.md).
- Límite: inventario estático de recursos PE; no decompila reglas FoxPro, no demuestra flujos de prefactura ni comportamiento runtime. La nueva tabla refleja un requisito nuevo explícito; no cambia reglas comerciales deducidas del legacy.

## Decisiones de contrato

Nueva entrada web, misma transacción comercial, usuario de sesión, identidad empresarial por `DB_NAME()`, fecha UTC del servidor y registro por evento con PK independiente. Índice empresa/número no único para tolerar potencial reutilización de la numeración existente. Sin copia de líneas/importes ni claves foráneas contra heaps legacy. Contrato de implementación y aceptación en [SPEC 12f](../../12f-prefacturas-web.md).
