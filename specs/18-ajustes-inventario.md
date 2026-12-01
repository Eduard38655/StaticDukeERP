# SPEC 18 — Ajustes de inventario

> **Estado:** Implementado · **Depende de:** SPEC 04, SPEC 05 y SPEC 10 · **Fecha:** 2026-10-02
> **Objetivo:** Registrar, consultar, cancelar e imprimir ajustes de entrada, salida y merma desde DukeERP.

## Comportamiento

- Pantalla `/inventario/ajustes`, con registro e historial paginado, búsqueda y filtros por fecha, tipo, almacén y estado.
- Diseño actual del ERP; tipos SQL 2 (entrada), 3 (salida) y 4 (merma), almacenes activos y unidades activas de factor 1.
- Cantidad positiva con dos decimales, costo propuesto editable, importe redondeado por renglón y total positivo; sin impuestos ni descuentos.
- Comentario obligatorio de hasta 100 caracteres y referencia opcional de hasta 15: límites efectivos del procedimiento, no solo de las tablas.
- Usuario y sucursal proceden del contexto operativo; la API calcula los importes y no acepta totales del cliente.
- Número pendiente hasta procesar. El procedimiento genera la secuencia 10, letra H, con sucursal de secuencia 1 (comportamiento legacy verificado).
- Las salidas y mermas acumulan cantidades por producto y no pueden superar el saldo del almacén. La cancelación de una entrada tampoco puede dejar saldo negativo.
- Los documentos procesados son de consulta. Nuevo inicia otro registro; F5 busca productos y F10 procesa.
- Impresión mediante navegador, incluyendo guardar PDF: media página por defecto, ticket de 80 mm o página completa. Los documentos cancelados conservan fecha y motivo.

Quedan fuera transferencias, inventario inicial, conversiones de presentaciones, creación de productos dentro del ajuste y nuevos asientos contables.

## Contratos e integración

Módulo `InventoryAdjustments` en Domain, Application e Infrastructure; controlador MVC `InventoryAdjustmentsController`; web organizada en `modules/inventoryAdjustments` con contratos Zod manuales.

- `GET /api/inventory/adjustments/options`: tipos, almacenes y disponibilidad de cancelación.
- `GET /api/inventory/adjustments/products?search=&warehouseId=1`: búsqueda limitada a 50 productos con saldo por almacén.
- `GET /api/inventory/adjustments/products/{id}/units`: unidades activas de factor 1 y costo.
- `GET /api/inventory/adjustments`: búsqueda, fechas `from`/`to`, `typeId`, `warehouseId`, `isCanceled`, `page` y `pageSize` (máximo 100).
- `GET /api/inventory/adjustments/{number}`: encabezado y renglones guardados.
- `POST /api/inventory/adjustments`: fecha, tipo, almacén, comentario, referencia y renglones de producto/unidad/cantidad/precio.
- `POST /api/inventory/adjustments/{number}/cancel`: fecha y motivo de hasta 100 caracteres.

Los errores usan `ProblemDetails`. El resultado de registro devuelve número y total. La vista de impresión consume el documento guardado, nunca el borrador.

## Descubrimiento SQL y atomicidad

Se consultó primero `MCPConnectionSql`, que confirmó Duke/duke, Duke2/duke2 y Duke_comun/duke_comun en L. El login MCP no tiene `VIEW DEFINITION` ni muestra los procedimientos. Se verificaron en la misma instancia mediante SQL directo de solo lectura las definiciones de ajustes, cancelación, registros de inventario, secuencia, existencias, tipos, auditoría y período contable; también tablas, relaciones y triggers. LocalDB no pudo abrir duke.

Se reutilizan `pa_inv_ajustes` y `pa_inv_registros`. El XML contiene tanto `Canven`/`Preven` para detalle como `Cantidad`/`Precio` para movimientos, con valores idénticos, factor 1 y tasa de impuesto 0. Los renglones se numeran en el servidor.

La existencia visible usa `View_inv_productos_almacen`. Antes de escribir se captura el último movimiento de cada producto/almacén con `UPDLOCK, HOLDLOCK` dentro de una transacción serializable. Si ese movimiento está anulado o requiere recálculo, se rechaza la operación. Esto evita usar un saldo distinto del que consume el procedimiento legacy.

El servicio verifica todos los resultsets del procedimiento, la persistencia del encabezado/detalle, la cantidad de movimientos y el saldo resultante por producto. Se revierte toda la transacción ante inconsistencia. Un rollback interno legacy puede terminar la transacción externa; se trata el error SQL y se comprueba la conexión de la transacción antes de intentar rollback nuevamente.

Las lecturas de documentos conservan el detalle aunque falte un maestro: la vista legacy de detalle usa INNER JOIN y podría ocultar renglones; se leen las tablas verificadas con LEFT JOIN para las etiquetas.

## Corrección y activación de cancelación

El procedimiento inspeccionado usa `Candev` en lugar de `Canven`, conserva la dirección original y registra `CANC. DEV. VENTAS`. El script [01-fix-cancellation.sql](../sql/inventory-adjustments/01-fix-cancellation.sql) corrige cantidad, dirección inversa y descripción, conservando las validaciones legacy de empleado, período contable, permisos, auditoría y asiento existente. La transición a cancelado exige `Nulo = 0` en el UPDATE para impedir una segunda reversión incluso cuando un cliente legacy haya leído el estado antes de adquirir el bloqueo.

El script está preparado para revisión y **no se ejecuta automáticamente**. La cancelación permanece desactivada por defecto. Para activarla, primero aplicar y verificar el script en una base explícitamente autorizada; después configurar `InventoryAdjustments__CancellationEnabled=true`. La API también exige poder leer en el procedimiento el marcador `DukeERP_AdjustmentCancellation_v1`; si falta el marcador o `VIEW DEFINITION`, permanece desactivada aunque la configuración sea true.

La cancelación bloquea el encabezado, exige la sucursal del contexto, impide una segunda reversión, valida el saldo y comprueba movimientos y estado antes de confirmar.

## Configuración local y validación

No se incorporan cadenas de conexión reales al código. Para apuntar la API a L usar una variable local `ConnectionStrings__Duke` con servidor L, base duke y autenticación Windows, o los user secrets del proyecto API. No es necesario cambiar la conexión compartida en archivos versionados.

- Pruebas de precisión, redondeo por renglón, saldo y XML bajo cultura española.
- Validación de solicitudes y contexto sin abrir conexión SQL; rutas API y `ProblemDetails`.
- Vitest para contratos, conflictos SQL, filtros, productos repetidos y fecha de Santo Domingo.
- `AdjustmentSqlReadOnlyTests` ejecuta consultas reales sin registrar ni cancelar datos; requiere `DUKEERP_SQL_READONLY_CONNECTION`.
- `npm run test`, `npm run build`, `npm run lint:web`.

Se verificaron en navegador el registro con F10, selección inicial de almacén/unidad, estado guardado, historial, consulta, cancelación con respuestas simuladas, los tres formatos con documentos cortos y de 32 renglones, y vista móvil de 390 px. Las solicitudes de escritura de esa prueba se interceptaron; no llegaron a SQL. Capturas con datos ficticios: [Registro](reports/inventory-adjustments-register.png), [Historial](reports/inventory-adjustments-history.png), [Cancelación](reports/inventory-adjustments-cancel.png), [Ticket](reports/inventory-adjustments-print-ticket.png).

Antes de activar cancelación en un entorno real, probar en una base autorizada: crear los tres tipos, saldo exacto/insuficiente, producto repetido, solicitudes concurrentes, rollback por fallo de movimiento, cancelación de cada tipo, doble cancelación, período cerrado y permiso de fecha anterior. Las pruebas operativas de escritura están pendientes de ese entorno autorizado; no se modifican datos reales durante la validación de esta entrega.
