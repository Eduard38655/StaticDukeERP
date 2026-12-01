# Procesos pendientes de inventario, ventas y compras

Fecha: 2026-11-05. Estado: **implementado en API y web; validado solo con dobles**. Prefactura no se toca. Los reportes de inventario los cubre otro grupo.

Decisión del propietario: los procedimientos existentes se llaman **tal cual**, aunque tengan defectos. Los defectos se documentan aquí y en comentarios breves, sin bloquear el proceso. No se creó ni alteró ningún objeto SQL y no se ejecutó `sql/inventory-adjustments/01-fix-cancellation.sql`. La investigación usó solo SELECT y `OBJECT_DEFINITION` en `.`/duke, duke2 y duke_comun.

## Alcance y estado

| Código legacy | Proceso | Estado | API | Web |
| --- | --- | --- | --- | --- |
| 12 (consulta 102) | Orden de compras: crear, modificar, recibir, anular, imprimir | Completo | `POST /api/purchasing/orders`, `PUT /orders/{n}`, `GET /orders/{n}/editable`, anular existente | `/inventario/ordenes-compra/editor[?numero=]`, acciones en el historial |
| 13 (consulta 37) | Compras: registrar (desde orden o libre), anular, imprimir | Completo | `POST /api/purchasing/receipts`, `POST /receipts/{n}/cancel` | `/inventario/compras/editor[?orden=]` |
| 14 (consulta 38) | Devoluciones de compras: registrar, anular, imprimir | Completo | `GET /receipts/{n}/returnable`, `POST /returns`, `POST /returns/{n}/cancel` | `/inventario/devoluciones-compra/editor[?compra=]` |
| 15 | Inventario inicial: captura, conteos, procesamiento | Completo; regla de cierre **inferida** | `GET /api/inventory/opening-balances/{n}/editable`, `POST`, `PUT /{n}`, `POST /{n}/process` | `/inventario/inventario-inicial/editor[?numero=]` |
| 101 | Cuadre de caja: nuevo cuadre | Completo; fórmula de Totcua **inferida** | `GET /api/cash-reconciliations/preview`, `POST /api/cash-reconciliations` | `/inventario/cuadre-caja/nuevo` |
| 105 | Cierre de facturación | Parcial: consulta de pendientes; el cierre se ejecuta con el cuadre (único SP que marca `faccer`) | `GET /api/billing-close/pending` | `/inventario/cierre-facturacion` |
| 9 | Ajustes: anulación | Activada por defecto con el SP tal cual | sin cambio de ruta | sin cambio |
| 7 / 100 | Facturación: anular | Anulación completa | `POST /api/invoices/{n}/cancel` | botón en `/inventario/factura/{n}` |
| 7 | Facturación: modificar y convertir desde pedido/cotización/conduce | Implementado en la ola 2 (conduce pendiente): ver [facturacion-precios-spec](facturacion-precios-spec.md) | — | — |
| 36 | Conduces: consulta, crear desde factura, anular, imprimir | Completo (la anulación falla por defecto del SP) | `/api/delivery-notes` (GET, GET `{n}`, GET `{n}/print`, GET `invoices/{factura}`, POST, POST `{n}/cancel`) | `/inventario/conduces`, `/inventario/conduces/imprimir?numero=` |
| 111 | Estadísticas (programa `invconconduce`) | Completo | `GET /api/sales-statistics` | `/inventario/estadisticas` |

Lookups operativos (12 con alternativos 13/14/15/102/37/38): `GET /api/purchasing/lookups/suppliers|products|products/{id}/units|warehouses` y `POST /api/purchasing/quote` (totales calculados en servidor). Los GET de consulta existentes de órdenes/compras/devoluciones aceptan ahora 102/37/38 (`AlternativeCodes`). Impresión de órdenes/compras/devoluciones: `/inventario/documento-compra/imprimir?tipo=&numero=` sobre el detalle guardado (nunca el borrador).

Arquitectura: `Application/Modules/InventoryProcesses` (servicios, cálculos puros, XML, puertos), `Infrastructure/Modules/InventoryProcesses` (Dapper: `SqlProcedureExecutor` + lectores), controladores `PurchasingProcessesController`, `OpeningInventoryProcessController`, `CashClosingController`, `DeliveryNotesController`, `SalesStatisticsController`, `InvoiceCancellationController`; registro DI `InventoryProcessesModuleRegistration`. Web: `src/modules/inventoryProcesses`, rutas en `routes.tsx` y permisos en `modules/security/routes/inventoryProcesses.ts`.

## Ejecución de procedimientos

`SqlProcedureExecutor`: transacción READ COMMITTED + `sp_getapplock` por proceso, llamada al SP con parámetros tipados, lectura de todos los resultsets. `Retorno` vacío/0/-1 con `cErrorMessage` → 409 `<Proceso>.Rejected` con el mensaje de validación del SP; `cErrorNumber` o rollback interno → 500 `ProcedureFailed` sin detalles SQL; postcondición `SELECT COUNT(*)` (documento existe/anulado) distinta de 1 → 500 `InconsistentResult` y rollback. Actor y sucursal del contexto operativo (claim `NameIdentifier` + cabecera de sucursal), nunca del cuerpo. Las anulaciones usan la sucursal del documento. El XML de contabilidad se envía vacío (`<Encabezado />`): **no se generan asientos** (pendiente, igual que la facturación general web).

## Reglas (confirmada / inferida / pendiente)

Compras y órdenes (reconstruidas de 8.892 renglones de `invdbfdetcompras` 2024-2026):
- **Confirmada (100 %)**: `Monimp = R(cantidad × precio)`; `Totfac = Subtot − Totdes + Totitb + Totfle`; `Totgra = Subtot − Totdes` con productos gravados.
- **Confirmada (93 %)**: ITBIS sumado (`Tipitb 3`): `Monitb = R((Monimp − Mondes) × tasa)`; tasa = configuración 1 (18) si `InvdbfProductos.itbpro = 1`, si no 0.
- **Confirmada con diferencia de 1 centavo**: costo unitario `Moncos = R(precio × (1+tasa) − Mondes/cantidad)` (sumado) o `R(precio − Mondes/cantidad)` (sin ITBIS/incluido), misma fórmula del costo maestro de `pa_Inv_compras`. FoxPro redondea en doble precisión (p. ej. 1002.995 → 1002.99); la API redondea en decimal (→ 1003.00). Diferencia deliberada documentada.
- **Inferida**: ITBIS incluido (`Tipitb 2`): `Monitb = R(neto − neto/(1+tasa))`, `Subtot = Σ Monimp − Σ Monitb` (reproduce la única orden guardada: 900 → 762.71 + 137.29). Sin historial de compras con este modo.
- **Confirmada**: `pa_inv_registros` lee `Cantidad`/`Precio`; el historial "COMPRAS" guarda cantidad comprada y `Moncos`; "DEV. DE COMPRA" guarda cantidad devuelta y `Predev`. `Totcxp = Totfac` (la columna es entera y trunca; CxP guarda el valor con centavos).
- **Inferida**: `Totcos = Σ R(Moncos × cantidad)`; `Codcon`/`Codgas` del suplidor; `Tipo_ncf = 11` al generar comprobante de compras.
- Precisión: cantidad 2, precio 5, descuento 2 (escalas efectivas del SP). Descuento por importe (`Pordes` calculado), como en los datos guardados.
- Devoluciones: precio, tasa y costo del renglón de compra; descuento proporcional (**inferido**); `Tipdev 3`, `Tipfac` de la compra; crédito → `Totcre = Totdev`, contado → `Totvou = Totdev` (voucher, **inferido**).
- Diferencias deliberadas: productos repetidos rechazados en compras/órdenes/devoluciones (el SP acumula `Candev` por producto); modificación de órdenes anuladas/procesadas/recibidas rechazada (OC-B01) y moneda inmutable (OC-B02).

Inventario inicial (`Duke_comun.dbo.Invdbfinventarioinicial`, tabla vacía en la base verificada):
- **Inferida**: `Canant` = último acumulado del producto en el almacén (unidades base), `Conant = 1`, `Conpro` = factor de la unidad contada, `Costo` = costo de la unidad (editable).
- **Inferida** (no existe SP de cierre; configuración 233 "USAR METODO XML EN CIERRE INVENTARIO INICIAL"): procesar registra con `pa_inv_registros` (tipo "INVENTARIO INICIAL") la diferencia Σ(Canpro × Conpro) − acumulado actual (entrada si positiva, salida si negativa) y marca `Procesado = GETDATE()` con UPDATE directo acotado, en la misma transacción y applock.

Cuadre de caja (`invdbfcuadrecaja` vacía en la base verificada):
- **Confirmada**: el SP calcula ventas del sistema y `Diferencia = Totcua − Totven`.
- **Inferida**: `Totefe = Σ denominaciones`, `Total_us = R(cantidad × tasa)`, `Totcua = Totefe − Inicaj + Totche + Tottar + Total_us + Totdep + Tototr`.

Conduces: precio con ITBIS incluido; base/ITBIS proporcionales al renglón de factura (**inferida**); cantidad ≤ `balance_conduce` (**confirmada**: 40.575 renglones pendientes).

Estadísticas: ventas = Σ `monimp` (sin ITBIS), costo = Σ `moncos × canven` (**inferida**: `moncos` es costo unitario en la mayoría de renglones, aunque una minoría guarda el total), margen = ventas − costo; facturas no anuladas de `view_inv_movimiento_ventas`.

## Defectos heredados de los SP (se llaman tal cual)

- `pa_inv_ordenes_compras`: MODIFICAR reabre la orden y no actualiza moneda (OC-B01/B02, mitigados en API); secuencia 5 por sucursal del XML y solo existe la fila de sucursal 1.
- `pa_Inv_compras`: marca la orden por `Numord` pero no actualiza `canrec`; con `Generarncf_informal` depende de `pa_gen_genera_secuencia_ncf`.
- `pa_Inv_compras_cancelacion`: intenta liberar la orden con `UPDATE invdbfordenes SET numord='' WHERE numord=@Numfac` (OC-B06); rechaza compras con `refreg` no vacío; revierte inventario con `precom`, no `moncos`. **[C] QA HTTP 2026-11-06:** recalcula `cxpdbfsuplidor.balsup` con `pa_cxp_suplidor_balance` *antes* de anular el registro CxP, así que el suplidor queda con el monto de la compra anulada en su balance; tampoco restaura `cospro` ni `codsup` del producto.
- `pa_Inv_devoluciones_compras`: actualiza `Candev`/`Cosdev` por producto en todos los renglones de la compra.
- `pa_Inv_devoluciones_compras_cancelacion`: arma el XML desde `invdbfdetdevventas` (tabla de ventas), revierte compra sin filtrar número, resta costo redondeado y **anula toda la CxP de la compra original** (`cxpdbfregistros.nulo=1, balreg=0`). **[C] QA HTTP 2026-11-06:** como el `UPDATE invdbfdetcompras` no filtra la compra, resta `candev` en todas las compras del producto y choca con `CHK_invdbfdetcompras_candev`: la anulación falla (500 `PurchaseReturns.ProcedureFailed`, SQL 547) siempre que el producto tenga otra compra sin devolución; la restricción evita la corrupción y el SP revierte todo.
- `pa_inv_ajustes_cancelacion`: revierte con `Candev` en vez de `Canven`, en la misma dirección del ajuste, con tipo "CANC. DEV. VENTAS". La API ya no exige el marcador `DukeERP_AdjustmentCancellation_v1` ni movimientos inversos exactos; sí bloquea encabezado, exige sucursal y confirma `Nulo = 1`. Configurable con `InventoryAdjustments:CancellationEnabled` (por defecto `true`).
- `pa_inv_factura_cancelacion`: rechaza facturas **sin** `numnif` (lógica invertida respecto del mensaje de impresora fiscal); exige empleado, período abierto y permiso 9 para fechas anteriores.
- `pa_inv_conduces`: no guarda `numfac` en el encabezado; descuenta `balance_conduce` pero no `cancon`; secuencia 8 con sucursal 1.
- `pa_inv_conduces_cancelacion`: lee `invdbfdetconduce` (no existe), columnas `Cantra/pretra`, y revierte por `con.numfac` (vacío) → **la anulación falla siempre** con error técnico (500 `DeliveryNotes.ProcedureFailed`); revierte inventario aunque la configuración 208 no lo rebaje.
- `pa_inv_cuadre_caja`: número MAX+1; el detalle incluye anulados; marca `faccer` en ventas de crédito de duke/duke2 (sin filtro `tipfac`) y en ingresos de duke sin filtro `codcli`.

## Pendientes honestos

- Facturación 7: modificar factura y convertir pedido/cotización/conduce requieren `pa_inv_factura` (MODIFICAR, `Numcot`/`Numped`/`Detalle_conduce`), con un XML distinto del de `pa_inv_ventas_villa_lubri` que usa la web; SPEC 12d descartó `pa_inv_factura`. Requiere decisión y especificación de cálculo.
- 105: `invdbfventas.cerrado` nunca se escribe en ningún SP ni tiene datos; no se inventó un cierre distinto del cuadre.
- Asientos contables de compras/devoluciones (XML de contabilidad vacío).
- QA real (escrituras) a cargo del coordinador tras integrar; pruebas actuales solo con dobles.

## QA

- Backend: `InventoryProcessesTests` (32 casos): reproducción de renglones históricos, XML invariante bajo es-ES, validaciones antes del SP, bloqueos OC-B01/B02, devoluciones, parámetros exactos de cada SP de anulación, clasificación de resultados, movimientos de inventario inicial, cuadre, conduces, estadísticas y permisos legacy por acción. Ajustes actualizados.
- Web: `inventoryProcesses.test.ts` (precisión, cuadre, fechas, rutas/permisos, contratos Zod, anulaciones sin actor del navegador) y `access.test.ts` adaptado.
