# SPEC 09 — Proveedores y cuentas por pagar

> **Estado:** Borrador · **Depende de:** SPEC 03, SPEC 04 y SPEC 06 · **Fecha:** 2026-08-22
> **Objetivo:** Implementar proveedores, obligaciones, pagos, egresos, anticipos y notas de cuentas por pagar.

## Por qué existe esta SPEC

El prefijo y los objetos legacy mezclan responsabilidades técnicas. Esta SPEC fija un límite funcional implementable dentro de la arquitectura vigente.

## Alcance

**Incluido:**

- Proveedores y catálogos.
- Facturas y balances por pagar.
- Pagos, depósitos, anticipos y egresos.
- Notas de débito o crédito y gastos menores de CxP.

**Fuera de alcance:**

- Órdenes y recepción de compras.
- Caja chica.
- Reportes fiscales 606.

## Inventario SQL propietario

### Tablas (14)

- `dbo.cxpdbfconceptos`
- `dbo.cxpdbfdebcre`
- `dbo.cxpdbfdetdebcre`
- `dbo.cxpdbfdetmenores`
- `dbo.cxpdbfdetpagos`
- `dbo.cxpdbfdetpagos_depositos`
- `dbo.cxpdbfegresos`
- `dbo.cxpdbfgastos`
- `dbo.cxpdbfmenores`
- `dbo.cxpdbfpagos`
- `dbo.cxpdbfpagos_depositos`
- `dbo.cxpdbfregistros`
- `dbo.cxpdbfsuplidor`
- `dbo.cxpdbftipos`

### Vistas (12)

- `dbo.VIEW_cxp_cuentas_Pagar`
- `dbo.view_cxp_cxp`
- `dbo.view_cxp_debcre`
- `dbo.view_cxp_detalle_DebCre`
- `dbo.view_cxp_Detalle_menores`
- `dbo.view_cxp_detalle_Pagos`
- `dbo.view_cxp_egresos`
- `dbo.view_cxp_menores`
- `dbo.view_cxp_pagos`
- `dbo.VIEW_CXP_REGISTROS_FACTURAS`
- `dbo.VIEW_cxp_suplidores`
- `dbo.View_cxpdbfretenciones`

### Procedimientos (12)

- `dbo.pa_cxp_aplicar_depositos`
- `dbo.pa_cxp_debcre`
- `dbo.pa_cxp_egresos`
- `dbo.pa_cxp_movimientos_suplidor`
- `dbo.pa_cxp_pagos`
- `dbo.pa_cxp_pagos_adelantados`
- `dbo.pa_cxp_pagos_depositos`
- `dbo.pa_cxp_registros_cancelacion`
- `dbo.pa_cxp_registros_facturas`
- `dbo.pa_Cxp_Suplidor`
- `dbo.pa_cxp_suplidor_balance`
- `dbo.pro_cxp_balance_Fecha`

### Funciones (0)

_Ninguno._

## Modelo de datos y contratos

- `Supplier`, `Payable`, `SupplierPayment`, `PaymentAllocation`, `SupplierCreditNote`, `SupplierDeposit` y `Expense`.
- Los documentos conservan moneda, tasa, retenciones, sucursal y estado.

## Contratos públicos propuestos

- `GET /api/payables/suppliers`
- `POST /api/payables/suppliers`
- `GET /api/payables/accounts`
- `POST /api/payables/invoices`
- `POST /api/payables/payments`
- `POST /api/payables/{id}/cancel`

Todos los errores HTTP usan `ProblemDetails`; los contratos TypeScript se generan con Orval y no se editan manualmente.

## Plan de implementación

1. Restaurar dependencias maestras de proveedores y sucursales.
2. Crear el módulo `Payables`.
3. Implementar proveedores y consultas de balance.
4. Añadir facturas y notas.
5. Integrar pagos y egresos con Tesorería y Contabilidad.
6. Crear API y pantallas.

## Criterios de aceptación

- [ ] Un pago se asigna a obligaciones válidas del mismo proveedor.
- [ ] Las retenciones conservan la precisión SQL.
- [ ] Las cancelaciones registran auditoría y reversión.
- [ ] No se escriben tablas directamente desde la API.
- [ ] Build y lint terminan correctamente.

## Decisiones

- Sí: proveedores pertenecen a CxP.
- Sí: pagos bancarios dependen de Tesorería.
- Sí: definición acelerada sin revisión detallada, solicitada por el propietario.

## Riesgos

| Riesgo | Mitigación |
| --- | --- |
| Dependencias compartidas ausentes | Mantener el módulo bloqueado hasta restaurarlas. |
| Pagos parciales y anticipos cambian balances | Cubrirlos con pruebas de contrato en copia controlada. |

## Qué no está incluido

- Órdenes y recepción de compras.
- Caja chica.
- Reportes fiscales 606.

Cada capacidad excluida requiere otra SPEC o una revisión explícita de esta.

