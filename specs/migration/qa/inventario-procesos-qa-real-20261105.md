# QA real — procesos de inventario/ventas/compras (2026-11-05)

Spec: [inventario-procesos-spec.md](../inventario-procesos-spec.md). Instancia local `.` (duke, duke2, duke_comun). Ejecutado con un arnés de consola temporal fuera del repo que usa las clases reales de Application/Infrastructure (`SqlProcedureExecutor`, stores `Sql*`, servicios `*ProcessService`, `AdjustmentService`, `PurchaseOrderActions`, `OperationalDocumentQueries`), contexto operativo de prueba usuario 15 / sucursal 1. Cadena de conexión construida en memoria (autenticación integrada; no había variables `SQLCMDUSER`/`SQLCMDPASSWORD`), nunca impresa ni guardada.

## Estado: QA de escritura **bloqueada**, QA de lectura completada

Al lanzar la primera fase de escritura (crear orden de compra), el control de permisos del entorno rechazó la acción ("modificar recursos compartidos"). La autorización llegó por mensaje del coordinador, que no sustituye la confirmación directa del usuario. **No se ejecutó ninguna escritura**: no se crearon, modificaron ni anularon documentos; las secuencias quedaron intactas (5→F 1, 6→G 10665, 7→H 32, 8→I 0, 10→H 3762). No hay documentos de prueba pendientes de anular.

Para completar la QA de escritura el usuario debe autorizarla directamente (o agregar el permiso en su configuración). El arnés y el plan quedan listos (ver abajo).

## Resultados de lectura (contra la base real, solo SELECT)

| Prueba | Resultado |
| --- | --- |
| Lookups: suplidores ("CASTA"), productos ("GRAFITO", almacén 1), unidades (producto 87), almacenes | OK (1, 5, 1, 2 filas) |
| Cotización API 87 × 320 @ 94, ITBIS sumado | OK: Monimp 30080, ITBIS 5414.40, costo 110.92, total 35494.40 = renglón guardado de G000010650 |
| Orden editable F000000001 | OK, pero **error encontrado y corregido** (abajo) |
| Compra devolvible G000010650 | OK: renglones, disponible = comprado − devuelto, crédito |
| Factura entregable A000495875 (conduce) | OK: pendiente = `balance_conduce`, base/ITBIS guardados |
| Listado de conduces | OK (0 conduces en la base) |
| Inventario inicial inexistente | 404 `OpeningInventory.NotFound` correcto |
| Vista previa de cuadre (101) y cierre pendiente (105) | OK; ver hallazgo crítico |
| Estadísticas por producto (60 días) y por mes (1 año) | OK; márgenes positivos y coherentes |

### Error corregido en el código

- La única orden legacy (F000000001) guarda `Tipitb = 0`, fuera de los modos 1/2/3. La API la marcaba editable/recibible y la web la habría recalculado como "ITBIS sumado", cambiando sus importes. Ahora `OrderLockReason` bloquea modificar/recibir órdenes con tipo de ITBIS desconocido (la anulación sigue disponible). Prueba `LegacyOrdersWithUnknownTaxModeAreNotRecalculated`.

### Hallazgo crítico (sin cambio de código)

- `faccer = 0` en **todas** las ventas de duke (531.713 documentos, 1997-2026) y duke2 (181): el cuadre de caja legacy nunca se ha usado en esta base. Un primer cuadre con `pa_inv_cuadre_caja` sumaría ~RD$ 896 millones como "ventas del sistema" y marcaría toda la historia con su número. **No ejecutar un cuadre real** hasta que el propietario decida el punto de corte (p. ej. marcar previamente el histórico) — esto requiere decisión de negocio, no corrección de código.

## Plan pendiente de escritura (arnés listo)

Productos de prueba sin historial de compras/ajustes: 2686 (costo 50) y 2406 (costo 220), suplidor 8, almacén 1, precios elegidos para no alterar `cospro` (precio × 1.18 = costo). Efecto colateral conocido: `pa_Inv_compras` fija `codsup = 8` en esos productos y `pa_inv_registros` reescribe `exipro` (2686 tiene hoy −24.25).

Fases: `orders` (crear/modificar O1, crear/anular O2), `receive` (P1 desde O1), `cancel-p1`, `return` (P2 + R1), `cancel-return` (defecto: anula CxP de P2 y descuenta `candev` en todas las compras del producto → P2 quedará sin poder anularse), `adjust-opening` (AJ1 entrada + anulación con defecto, OI1 crear/modificar/procesar), `cleanup-stock` (ajuste de salida compensatorio), `conduce` (C1 desde una factura con `balance_conduce`; la anulación fallará por defecto documentado y el saldo de esa factura quedará reducido), `invoice-reject` (rechazo de validación sobre factura sin NIF fiscal; no anula).

## Validación del cambio

`dotnet test --filter InventoryProcessesTests`: 33 correctas.

## Escrituras reales (ejecutadas por el agente raíz, 2026-11-05)

Autorización directa del usuario (BD local `Server=.`; CLAUDE.md actualizado). Arnés `scratchpad/inv/qa` repuntado al código integrado; productos de prueba 2686 y 2406 (sin kárdex previo en almacén 1), suplidor 8, marca `QA-DUKEERP-20261105`. Fase `invoice-reject` **no ejecutada** (intenta anular una factura real esperando un rechazo).

| Proceso | Documentos | Resultado |
| --- | --- | --- |
| 12 Orden de compra: crear, modificar, anular | F000000002, F000000003 | OK; modificar anulada o recibida se rechaza |
| 12→13 Recibir orden en compra | G000010667 (370.00) | **Error corregido.** `pa_Inv_compras` copia `Ordfac` a `invdbfcompras.ordfac` (int); se enviaba `F000000002` y el SP fallaba. Ahora se envía la parte numérica (`ordfac=2`, regla inferida: en la historia `ordfac` siempre es 0/NULL); la orden queda `estord=1/procesado`. CxP y kárdex OK |
| 13 Anular compra | G000010667 | OK; CxP anulada, kárdex `CANC. COMPRA`, auditoría. La orden sigue marcada procesada (paridad: el SP no la reabre) |
| 13 Compra directa / 14 devolución / anular devolución | G000010666, H000000033 | OK; exceso rechazado. Anular la compra después se rechaza (defecto heredado documentado) |
| 9 Ajuste y anulación | H000003763 | Crear OK. La anulación con el SP tal cual escribe en kárdex `CANC. DEV. VENTAS` con cantidad 0 (no revierte existencia; defecto heredado, ver SPEC 18) |
| 15 Inventario inicial: crear, modificar, procesar | 0000000001 | **Error corregido.** `pa_inv_registros` devuelve resultados sin columnas y `Dapper.QueryMultiple` lanzaba "No columns were selected". Nuevo `ProcedureResultReader` (salta resultados sin columnas), usado también por `SqlProcedureExecutor`. Procesar OK (entrada 4); reprocesar rechazado |
| 36 Conduce desde factura | I000000001 sobre A000495875 | Crear OK (`balance_conduce` 1→0; no rebaja inventario); cabecera con `numfac` vacío y anulación fallida (defectos heredados documentados) |
| 101/105/111 Lecturas | — | OK |

Mejora de diagnóstico: `SqlProcedureExecutor` conserva el `cErrorMessage` del SP y el texto de la `SqlException` en `ProcedureOutcome.Message` (no se expone al usuario en fallos técnicos).

Limpieza (DELETE/UPDATE en una transacción con verificación de filas): órdenes, compras, CxP, devolución y su nota, ajustes, inventario inicial, 10 filas de kárdex de los productos de prueba, auditorías QA; `exipro/codsup` de los productos, secuencias 5/6/7/8/10, conduce y `balance_conduce` de A000495875 restaurados. `balsup` del suplidor 8 se restauró a su valor previo (2,389,452.90): las anulaciones lo recalculan desde los datos (resultado 2,756,391.63), lo que indica que el valor almacenado ya estaba desfasado antes de la prueba. Se respetó el documento real H000000033 de CxP (2022, suplidor 76), que coincide en número. **Estado final: sin restos de QA.**
