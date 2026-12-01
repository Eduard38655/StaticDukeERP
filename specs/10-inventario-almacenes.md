# SPEC 10 — Inventario y almacenes

> **Estado:** Borrador · **Depende de:** SPEC 03, SPEC 04 y SPEC 05 · **Fecha:** 2026-08-22
> **Objetivo:** Implementar existencias, movimientos, ajustes, inventario inicial y transferencias entre almacenes.

## Por qué existe esta SPEC

El prefijo y los objetos legacy mezclan responsabilidades técnicas. Esta SPEC fija un límite funcional implementable dentro de la arquitectura vigente.

## Alcance

**Incluido:**

- Existencia actual y por fecha.
- Movimientos de inventario.
- Ajustes y cancelaciones.
- Inventario inicial.
- Transferencias entre almacenes.

**Fuera de alcance:**

- Compras, ventas y devoluciones comerciales.
- Definición del catálogo de productos.
- Costeo avanzado no presente en SQL.

## Inventario SQL propietario

### Tablas (7)

- `dbo.invdbfajustes`
- `dbo.invdbfdetajustes`
- `dbo.InvdbfdetinventarioInicial`
- `dbo.InvDbfDetTransferencia`
- `dbo.InvdbfinventarioInicial`
- `dbo.invdbfinventarios`
- `dbo.InvDbfTransferencia`

### Vistas (6)

- `dbo.view_inv_ajustes`
- `dbo.view_inv_detalle_ajustes`
- `dbo.view_inv_inventario_fecha`
- `dbo.view_inv_Inventarios`
- `dbo.View_inv_movimientos2`
- `dbo.View_invdbfalmacenes`

### Procedimientos (9)

- `dbo.pa_inv_actualiza_existencia`
- `dbo.pa_inv_ajustes`
- `dbo.pa_inv_ajustes_cancelacion`
- `dbo.pa_inv_existencia_almacen`
- `dbo.pa_inv_inventario_fecha`
- `dbo.pa_Inv_inventario_inicial`
- `dbo.pa_inv_movimientos_inventario`
- `dbo.pa_Inv_transferencias`
- `dbo.pa_Inv_transferencias_cancelacion`

### Funciones (0)

_Ninguno._

## Modelo de datos y contratos

- `StockBalance`, `InventoryMovement`, `InventoryAdjustment`, `OpeningInventory` y `StockTransfer`.
- Todo movimiento conserva producto, unidad, almacén, cantidad, costo, fecha, usuario y estado.

## Contratos públicos propuestos

- `GET /api/inventory/stock`
- `GET /api/inventory/movements`
- `POST /api/inventory/adjustments`
- `POST /api/inventory/opening-balances`
- `POST /api/inventory/transfers`
- `POST /api/inventory/{id}/cancel`

Todos los errores HTTP usan `ProblemDetails`; los contratos TypeScript se generan con Orval y no se editan manualmente.

## Plan de implementación

1. Restaurar los maestros compartidos de producto y almacén.
2. Crear el módulo `Inventory`.
3. Implementar consultas de existencia y movimientos.
4. Añadir ajustes e inventario inicial.
5. Añadir transferencias y cancelaciones.
6. Crear endpoints, cliente y pantallas.

## Criterios de aceptación

- [ ] Ningún movimiento usa un producto o almacén inexistente.
- [ ] Las transferencias cuadran origen y destino.
- [ ] Las cancelaciones no duplican movimientos.
- [ ] El módulo no actualiza existencia con SQL ad hoc.
- [ ] Build y lint terminan correctamente.

## Decisiones

- Sí: el inventario es propietario de existencias, no del catálogo.
- Sí: usar procedimientos para cualquier mutación.
- Sí: definición acelerada sin revisión detallada, solicitada por el propietario.

## Riesgos

| Riesgo | Mitigación |
| --- | --- |
| Las existencias pueden derivarse de múltiples tablas | Definir una única consulta autorizada por caso de uso. |
| Procedimientos referencian `duke2` | Bloquear esas variantes hasta restaurar la dependencia. |

## Qué no está incluido

- Compras, ventas y devoluciones comerciales.
- Definición del catálogo de productos.
- Costeo avanzado no presente en SQL.

Cada capacidad excluida requiere otra SPEC o una revisión explícita de esta.

