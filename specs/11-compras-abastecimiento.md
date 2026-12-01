# SPEC 11 — Compras y abastecimiento

> **Estado:** Borrador · **Depende de:** SPEC 03, SPEC 04, SPEC 05, SPEC 09 y SPEC 10 · **Fecha:** 2026-08-22
> **Objetivo:** Implementar órdenes, compras, recepción y devoluciones de compra integradas con proveedores, inventario y contabilidad.

## Por qué existe esta SPEC

El prefijo y los objetos legacy mezclan responsabilidades técnicas. Esta SPEC fija un límite funcional implementable dentro de la arquitectura vigente.

## Alcance

**Incluido:**

- Órdenes de compra y detalles.
- Compras y recepción.
- Devoluciones de compra.
- Actualización coordinada de inventario y CxP.

**Fuera de alcance:**

- Pagos a proveedores.
- Configuración del catálogo de productos.
- Reportes fiscales 606.

## Inventario SQL propietario

### Tablas (6)

- `dbo.invdbfcompras`
- `dbo.invdbfdetcompras`
- `dbo.invdbfdetdevcompras`
- `dbo.invdbfdetordenes`
- `dbo.invdbfdevcompras`
- `dbo.invdbfordenes`

### Vistas (7)

- `dbo.view_inv_compras`
- `dbo.view_inv_detalle_compras`
- `dbo.view_inv_detalle_dev_compras`
- `dbo.view_inv_detalle_ordenes`
- `dbo.view_inv_dev_Compras`
- `dbo.view_inv_movimiento_compras`
- `dbo.view_inv_ordenes`

### Procedimientos (7)

- `dbo.pa_Inv_compras`
- `dbo.pa_Inv_compras_cancelacion`
- `dbo.pa_Inv_devoluciones_compras`
- `dbo.pa_Inv_devoluciones_compras_cancelacion`
- `dbo.pa_inv_ordenes_compras`
- `dbo.pa_inv_ordenes_compras_cancelacion`
- `dbo.pa_inv_ordenes_compras_cementero`

### Funciones (0)

_Ninguno._

## Modelo de datos y contratos

- `PurchaseOrder`, `PurchaseOrderLine`, `PurchaseReceipt`, `PurchaseLine`, `PurchaseReturn` y `PurchaseReturnLine`.
- Los documentos conservan proveedor, moneda, tasa, impuestos, NCF, sucursal y estado.

## Contratos públicos propuestos

- `GET /api/purchasing/orders`
- `POST /api/purchasing/orders`
- `POST /api/purchasing/receipts`
- `POST /api/purchasing/returns`
- `POST /api/purchasing/{id}/cancel`

Todos los errores HTTP usan `ProblemDetails`; los contratos TypeScript se generan con Orval y no se editan manualmente.

## Plan de implementación

1. Crear el módulo `Purchasing`.
2. Implementar órdenes y sus consultas.
3. Añadir recepción de compras.
4. Orquestar inventario, CxP y Contabilidad.
5. Añadir devoluciones y cancelaciones.
6. Crear API y experiencia React.

## Criterios de aceptación

- [ ] Una recepción referencia proveedor y productos válidos.
- [ ] Los totales del encabezado coinciden con los detalles.
- [ ] Inventario y CxP cambian dentro de la misma transacción.
- [ ] Una devolución no excede lo recibido disponible.
- [ ] Build y lint terminan correctamente.

## Decisiones

- Sí: separar Compras del prefijo legacy `inv`.
- No: mezclar pagos dentro del módulo.
- Sí: definición acelerada sin revisión detallada, solicitada por el propietario.

## Riesgos

| Riesgo | Mitigación |
| --- | --- |
| Procedimientos actualizan varios dominios | Proteger con transacciones e idempotencia. |
| Vistas de detalle dependen de `Duke_Comun` | No habilitar el módulo antes de restaurarla. |

## Qué no está incluido

- Pagos a proveedores.
- Configuración del catálogo de productos.
- Reportes fiscales 606.

Cada capacidad excluida requiere otra SPEC o una revisión explícita de esta.

