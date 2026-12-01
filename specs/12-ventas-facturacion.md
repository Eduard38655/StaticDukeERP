# SPEC 12 — Ventas y facturación

> **Estado:** Borrador · **Depende de:** SPEC 03, SPEC 04, SPEC 05, SPEC 08 y SPEC 10 · **Fecha:** 2026-08-22
> **Objetivo:** Implementar cotizaciones, pedidos, conduces, facturas, devoluciones, vouchers y cierre de caja de ventas.

## Por qué existe esta SPEC

El prefijo y los objetos legacy mezclan responsabilidades técnicas. Esta SPEC fija un límite funcional implementable dentro de la arquitectura vigente.

## Alcance

**Incluido:**

- Cotizaciones, pedidos y prefacturas.
- Conduces y despacho.
- Facturación y formas de pago.
- Devoluciones, vouchers y cuadre de caja.
- Integración con inventario, CxC y contabilidad.

**Fuera de alcance:**

- Administración de clientes.
- Generación y envío fiscal e-CF.
- Procesos específicos de instalaciones no aprobados.

## Inventario SQL propietario

### Tablas (20)

- `dbo.invdbfconduces`
- `dbo.invdbfcotizaciones`
- `dbo.invdbfcuadrecaja`
- `dbo.invdbfcuadrecaja_detalle`
- `dbo.invdbfdetconduces`
- `dbo.invdbfdetcotizaciones`
- `dbo.invdbfdetdevventas`
- `dbo.invdbfdetpedidos`
- `dbo.invdbfdetprefactura`
- `dbo.invdbfdetventas`
- `dbo.invdbfdetventas2`
- `dbo.invdbfdevventas`
- `dbo.invdbfpedidos`
- `dbo.invdbfprefactura`
- `dbo.invdbftipopagos`
- `dbo.invdbfventas`
- `dbo.invdbfventas_copia_2025_07_31`
- `dbo.invdbfventas2`
- `dbo.invdbfvoucher`
- `dbo.invdbfvoucher_creditos`

### Vistas (15)

- `dbo.VIEW_inv_conduces`
- `dbo.view_inv_cotizaciones`
- `dbo.view_inv_detalle_cotizaciones`
- `dbo.view_inv_detalle_dev_ventas`
- `dbo.view_inv_detalle_pedidos`
- `dbo.view_Inv_detalle_Ventas`
- `dbo.View_Inv_detalle_ventas_temporal`
- `dbo.view_Inv_detalle_ventas2`
- `dbo.view_Inv_detalle_ventas3`
- `dbo.view_inv_dev_ventas`
- `dbo.view_inv_movimiento_ventas`
- `dbo.view_inv_pedidos`
- `dbo.view_inv_ventas`
- `dbo.view_inv_voucher`
- `dbo.View_invdbfanulacion`

### Procedimientos (17)

- `dbo.PA_Fac`
- `dbo.pa_inv_conduces`
- `dbo.pa_inv_conduces_cancelacion`
- `dbo.pa_inv_conduces_diesel`
- `dbo.pa_inv_cotizaciones`
- `dbo.pa_inv_cotizaciones_cancelacion`
- `dbo.pa_Inv_devoluciones_ventas`
- `dbo.pa_Inv_devoluciones_ventas_cancelacion`
- `dbo.pa_inv_factura`
- `dbo.pa_inv_factura_cancelacion`
- `dbo.pa_inv_factura_salon`
- `dbo.pa_inv_pedidos`
- `dbo.pa_inv_pedidos_cancelacion`
- `dbo.PA_Inv_Ventas`
- `dbo.pa_inv_ventas_linares`
- `dbo.pa_inv_ventas_villa_lubri`
- `dbo.pa_inv_ventas_villa_lubri_03-06-2026`

### Funciones (0)

_Ninguno._

## Modelo de datos y contratos

- `Quote`, `SalesOrder`, `Delivery`, `Invoice`, `InvoiceLine`, `SalesReturn`, `Voucher` y `TillClose`.
- Los documentos conservan cliente, moneda, impuestos, descuentos, pagos, sucursal y estado.

## Contratos públicos propuestos

- `GET /api/sales/quotes`
- `POST /api/sales/orders`
- `POST /api/sales/deliveries`
- `POST /api/sales/invoices`
- `POST /api/sales/returns`
- `POST /api/sales/till-closes`

Todos los errores HTTP usan `ProblemDetails`; los contratos TypeScript se generan con Orval y no se editan manualmente.

## Plan de implementación

El módulo de devoluciones de ventas está implementado y documentado en
[Devoluciones de ventas](12a-devoluciones-ventas.md), con registro, historial, impresión,
anulación y comprobación SQL de solo lectura. El estado global de esta SPEC comprende
también las demás capacidades de ventas.

1. Crear el módulo `Sales`.
2. Implementar cotizaciones, pedidos y conduces.
3. Añadir facturación sin acoplar la API a SQL dinámico.
4. Orquestar inventario, CxC y Contabilidad.
5. Añadir devoluciones, vouchers y cuadre de caja.
6. Crear API, cliente generado y pantallas.

## Criterios de aceptación

- [ ] Una factura valida cliente, productos, existencias y forma de pago.
- [ ] Los totales se recalculan en el servidor.
- [ ] La cancelación revierte los efectos autorizados una sola vez.
- [ ] La integración fiscal queda desacoplada para SPEC 13.
- [ ] Build y lint terminan correctamente.

## Decisiones

- Sí: separar Ventas del prefijo legacy `inv`.
- Sí: la integración e-CF se completa en SPEC 13.
- No: reutilizar variantes de procedimientos con nombre de cliente o fecha sin revisión.
- Sí: definición acelerada sin revisión detallada, solicitada por el propietario.

## Riesgos

| Riesgo | Mitigación |
| --- | --- |
| Existen procedimientos duplicados y específicos por instalación | Seleccionar un contrato canónico y retirar variantes de la aplicación. |
| Facturación afecta varios módulos | Usar una única orquestación transaccional. |

## Qué no está incluido

- Administración de clientes.
- Generación y envío fiscal e-CF.
- Procesos específicos de instalaciones no aprobados.

Cada capacidad excluida requiere otra SPEC o una revisión explícita de esta.
