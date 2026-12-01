# QA por HTTP y pantalla por pantalla — 2026-11-06

Autorización directa del usuario en la sesión: escrituras QA en la instancia local `Server=.` con limpieza, sin cambiar estructura. API levantada por el agente (`dotnet run`, puerto 5030) y web en Vite (5173). Sesión real con el usuario CW36 (144 de 166 permisos), cabeceras `X-Duke-Sucursal: 1` y `X-Duke-Terminal: 1`, CSRF real. Marca de datos `QA-DUKEERP-20261106`; producto de prueba 27 (775 unidades en almacén 1).

## Método

1. **Barrido de GET** a partir del OpenAPI: 261 endpoints sin parámetros de ruta, con rangos de fechas y período reales.
2. **Rastreo de pantallas** con Edge sin interfaz por CDP: 69 rutas del menú más las subrutas de CxC, Bancos, Catálogos y los editores (130 pantallas). Por pantalla se registran las respuestas 4xx/5xx de la API, las excepciones, los errores de consola y las alertas visibles.
3. **Escrituras por HTTP** con los mismos cuerpos que envía la web. Antes de cada prueba se toma una foto de las tres bases (conteo y hash por tabla); después se compara, se limpian las filas exactas y se verifica que la foto vuelva a coincidir.

## Errores encontrados y corregidos

| # | Síntoma | Causa | Corrección |
|---|---|---|---|
| 1 | Todos los procesos que usan `ProcessRules.ResolveActor` responden «El usuario y la sucursal del contexto operativo no son válidos»: cierre de facturación, ajustes, transferencias, órdenes de compra, compras, devoluciones de compra, conduces, inventario inicial, proformas y anulaciones de documentos. | `OperationalContextAccessor` devolvía siempre `Validado = false` y nada validaba las cabeceras. Los tests usaban contextos falsos ya validados y la QA del 05-11 usó arneses sobre Application, así que no se detectó. | Nuevo filtro global `OperationalContextValidationFilter`: valida sucursal y terminal con `ValidateContextAsync` (caché de 5 min por sucursal/terminal) y el accessor devuelve `Validado = true` solo si las cabeceras son las validadas. Prueba de regresión `OperationalContextTests`. |
| 2 | `/plataforma` y cualquier validación de contexto: «El terminal indicado en el contexto operativo no existe». | `PlatformQueries` leía `dbo.invdbfterminales` sin calificar; en `duke` está vacía (36 filas en `duke_comun`). | Calificado como `Duke_Comun.dbo.invdbfterminales`. |
| 3 | `GET /api/accounting/journal-entries` sin fechas → 500. | `DateTime.MinValue` llegaba a SQL Server. | 400 `Accounting.InvalidFilter` si faltan fechas o el rango está invertido. |
| 4 | `/reportes/overview` con usuario sin permiso de Nómina: excepción no manejada (403). | El filtro de empleados usaba el listado de Nómina (`obtenerEmpleados`). | Usa `/api/reports/employees` (permiso 21) y, si falla, deja la lista vacía. |
| 5 | Avisos de React por claves duplicadas en todas las pantallas. | «Facturación» y «Facturas emitidas» aparecen en dos grupos del menú; el riel usaba solo la ruta como clave. | Clave `rail-${grupo}-${ruta}`. |

## Resultado de pantallas y lecturas

- 261 GET: sin errores 500 tras la corrección 3. Los 503 del primer barrido eran tiempos de espera por consultas pesadas en paralelo (CxC 85 s, inventario a la fecha 75 s); en solitario `/api/invoices` tarda ~2 s y `/api/sales-returns/invoices` ~3.6 s.
- 130 pantallas: todas cargan sin errores de API. Quedaron con «Acceso denegado» por permisos de CW36 (no se pudieron probar): Nómina, Empleados, Almacén, Utilitarios (5), Bancos › Monedas y Procesos, Catálogos › Cuentas de inventario y Sucursales.
- Las excepciones «intermediateBody» y «message channel closed» vienen del navegador sin interfaz, no de la aplicación.

## Escrituras por HTTP (todas limpiadas)

| Proceso | Resultado |
|---|---|
| Ajuste de inventario: crear, leer, anular (H000003763) | OK. La anulación escribe kárdex «CANC. DEV. VENTAS» con cantidad 0 (defecto heredado documentado). |
| Transferencia: crear, leer, listar, anular (A000000001) | OK; la existencia vuelve sola. |
| Orden de compra: crear, editable, modificar, estado de revisión (F000000002) | OK. |
| Compra desde orden: crear, anular (G000010666) | OK. Al anular, la orden queda vinculada y sin poder anularse (OC-B06). **Nuevo:** el suplidor queda con el monto anulado en `balsup` y el producto no recupera `cospro`/`codsup`. |
| Devolución de compra: crear, anular (H000000033) | Crear OK. **Nuevo:** anular falla con 500 (`CHK_invdbfdetcompras_candev`, el SP no filtra la compra). Anular la compra con devolución se rechaza (409, esperado). |
| Conduce: crear, leer, imprimir, anular (I000000001) | Crear OK; anular falla siempre (defecto documentado). |
| Inventario inicial: crear, listar, detalle, editable, revisión, modificar, procesar (0000000001) | OK (+1 en kárdex). |
| Proforma: vista previa, crear, listar, leer, imprimir, modificar, anular (1) | Todo OK salvo anular. **Nuevo:** `pa_cxc_proforma_cancelacion` valida contra `cxcdbfregistros` y rechaza (409). |
| Factura general sin comprobante: crear, leer, imprimir, editable, anular (A000495876) | Crear OK; anular rechazada por la lógica invertida de `numnif` (defecto documentado). |
| Cotización y pedido: crear, modificar, imprimir, anular (E000003161, G000000003) | OK. |

Limpieza en transacciones con verificación de filas: documentos, detalles, kárdex, auditorías de cancelación, CxP y notas, secuencias 1/4/5/6/7/8/9/10/70, `exipro`/`cospro`/`codsup` del producto 27, `balsup` del suplidor 32 (0) y `balance_conduce` de A000495875 (1). Se respetaron los registros reales con el mismo número (kárdex de julio con G000010666 y CxP H000000033 de 2022). **Estado final: foto idéntica a la base y 0 restos QA en las tres bases.**

## Aprendido

- `CHECKSUM_AGG(BINARY_CHECKSUM(*))`, e incluso la suma de `BINARY_CHECKSUM`, no detectan dos filas que cambian a la vez (por ejemplo dos secuencias +1). La foto fiable usa MD5 por fila en tablas de menos de 100 000 filas y conteo + checksum en las grandes.
- La QA por arnés sobre Application no cubre el contexto HTTP (cabeceras, filtro, CSRF): hace falta QA por HTTP real.

## Pendiente

- Escrituras por HTTP no probadas en esta sesión: prefacturas y facturación de taller, devoluciones de ventas, procesos de CxC, CxP, Bancos y Caja chica, asientos y pases contables, catálogos, clientes, suplidores, vehículos, usuarios, listas de precios y comisiones.
- Pantallas bloqueadas por permisos de CW36 (ver arriba): hace falta un usuario con esos permisos.
