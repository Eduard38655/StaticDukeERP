# SPEC 08 — Clientes y cuentas por cobrar

> **Estado:** Borrador · **Depende de:** SPEC 03, SPEC 04 y SPEC 06 · **Fecha:** 2026-08-22
> **Objetivo:** Implementar clientes, cuentas por cobrar, cobros, notas, depósitos, cheques futuros e ingresos con contratos verticales.

## Por qué existe esta SPEC

El prefijo y los objetos legacy mezclan responsabilidades técnicas. Esta SPEC fija un límite funcional implementable dentro de la arquitectura vigente.

## Alcance

**Incluido:**

- Clientes y catálogos relacionados.
- Documentos y balances por cobrar.
- Cobros, anticipos, depósitos y cheques futuros.
- Notas de débito o crédito, proformas e ingresos.

**Fuera de alcance:**

- Facturación de productos.
- Contabilidad general interna.
- Reportes fiscales 607 y 608.

## Inventario SQL propietario

### Tablas (25)

- `dbo.cxcdbfbeneficiarios`
- `dbo.cxcdbfchequesfuturos`
- `dbo.cxcdbfciudades`
- `dbo.cxcdbfclientes`
- `dbo.cxcdbfcobros`
- `dbo.cxcdbfcobros_depositos`
- `dbo.cxcdbfcobrosadelantos`
- `dbo.cxcdbfconceptos`
- `dbo.cxcdbfcondiciones`
- `dbo.cxcdbfconfiguracion`
- `dbo.cxcdbfdebcre`
- `dbo.cxcdbfdepositos_cobros`
- `dbo.cxcdbfdetchequesfuturos`
- `dbo.cxcdbfdetcobros`
- `dbo.cxcdbfdetdebcre`
- `dbo.cxcdbfdetdepositos_cobros`
- `dbo.cxcdbfdetpagosadelantado`
- `dbo.cxcdbfdetproforma`
- `dbo.cxcdbfdetregistrosfacturas`
- `dbo.cxcdbfingresos`
- `dbo.cxcdbfingresos_tipos`
- `dbo.cxcdbfproforma`
- `dbo.cxcdbfregistros`
- `dbo.cxcdbfrutas`
- `dbo.cxcdbftipos`

### Vistas (30)

- `dbo.view_cxc_balance_Cliente`
- `dbo.view_cxc_balance_Fecha`
- `dbo.view_cxc_cheques_Devueltos`
- `dbo.view_cxc_chequesFuturos`
- `dbo.view_cxc_clientes`
- `dbo.VIEW_CXC_COBROS`
- `dbo.view_cxc_cobros_det`
- `dbo.VIEW_CXC_CUENTAS_COBRAR`
- `dbo.view_cxc_cuentas_Cobrar2`
- `dbo.view_cxc_cuentas_Cobrar3`
- `dbo.view_cxc_debcre`
- `dbo.view_cxc_detalle_chequesFuturos`
- `dbo.view_cxc_detalle_DebCre`
- `dbo.view_cxc_ingresos`
- `dbo.view_cxc_ingresos_otros`
- `dbo.view_cxc_OtrosIngresos`
- `dbo.view_cxc_registros_facturas`
- `dbo.VIEW_Cxc_Reporte_Clientes`
- `dbo.view_cxcdbfciudades`
- `dbo.view_cxcdbfclientes`
- `dbo.view_cxcdbfcondiciones`
- `dbo.View_cxcdbfmunicipios`
- `dbo.view_cxcdbfpais`
- `dbo.View_cxcdbfprovincias`
- `dbo.View_cxcdbfregiones`
- `dbo.view_cxcdbfrutas`
- `dbo.View_CxcdbfSectores`
- `dbo.View_CxcdbfTasa_Itbis`
- `dbo.view_cxcdbftipos`
- `dbo.VIEW_NotaDebCre`

### Procedimientos (29)

- `dbo.Balance`
- `dbo.getclientes`
- `dbo.pa_cxc_aplicar_depositos`
- `dbo.pa_cxc_cheques_devueltos`
- `dbo.pa_cxc_cheques_devueltos_cancelacion`
- `dbo.pa_cxc_chequesfuturos`
- `dbo.pa_cxc_chequesfuturos_cancelacion`
- `dbo.pa_cxc_cliente_balance`
- `dbo.pa_cxc_cliente_relacion_cumpleano`
- `dbo.PA_CXC_Clientes`
- `dbo.pa_cxc_cobros`
- `dbo.pa_cxc_cobros_adelantado`
- `dbo.pa_cxc_cobros_cancelacion`
- `dbo.pa_cxc_cobros_depositos`
- `dbo.pa_cxc_debcre`
- `dbo.pa_cxc_debcre_cancelacion`
- `dbo.pa_cxc_depositos_por_cobros`
- `dbo.pa_cxc_factura_recurrente`
- `dbo.pa_cxc_factura_recurrente_iguala`
- `dbo.pa_cxc_otros_ingresos`
- `dbo.pa_cxc_otros_ingresos_cancelacion`
- `dbo.pa_cxc_proforma`
- `dbo.pa_cxc_proforma_cancelacion`
- `dbo.pa_cxc_recibos_ingresos`
- `dbo.pa_cxc_registros`
- `dbo.pa_cxc_registros_cancelacion`
- `dbo.pa_cxc_registros_detalles`
- `dbo.pro_cxc_balance_Fecha`
- `dbo.SP_Cxc_Clientes`

### Funciones (0)

_Ninguno._

## Modelo de datos y contratos

- `Customer`, `Receivable`, `Collection`, `CollectionAllocation`, `CustomerCreditNote`, `FutureCheck`, `CustomerDeposit` y `OtherIncome`.
- Los balances se calculan en SQL y no en React.

## Contratos públicos propuestos

- `GET /api/receivables/customers`
- `POST /api/receivables/customers`
- `GET /api/receivables/accounts`
- `POST /api/receivables/collections`
- `POST /api/receivables/credit-notes`
- `POST /api/receivables/{id}/cancel`

Todos los errores HTTP usan `ProblemDetails`; los contratos TypeScript se generan con Orval y no se editan manualmente.

## Plan de implementación

1. Restaurar dependencias maestras de clientes.
2. Crear el módulo `Receivables`.
3. Implementar clientes y consultas de balance.
4. Añadir documentos y notas.
5. Añadir cobros, asignaciones, depósitos y cheques futuros.
6. Crear endpoints, cliente Orval y pantallas.

## Criterios de aceptación

- [ ] Los cobros no exceden el balance aplicable salvo anticipos explícitos.
- [ ] Las cancelaciones revierten los efectos mediante procedimientos aprobados.
- [ ] Las vistas maestras de clientes compilan antes de habilitar el módulo.
- [ ] No se aceptan condiciones SQL libres.
- [ ] Build y lint terminan correctamente.

## Decisiones

- Sí: clientes pertenecen a CxC y son consumidos por otros módulos.
- No: recalcular balances en memoria.
- Sí: definición acelerada sin revisión detallada, solicitada por el propietario.

## Riesgos

| Riesgo | Mitigación |
| --- | --- |
| Muchas vistas dependen de `Duke_Comun` | Bloquear el módulo hasta restaurar la base. |
| Los cobros impactan bancos y contabilidad | Validar idempotencia y transacciones. |

## Qué no está incluido

- Facturación de productos.
- Contabilidad general interna.
- Reportes fiscales 607 y 608.

Cada capacidad excluida requiere otra SPEC o una revisión explícita de esta.

