# SPEC 07 — Caja chica y gastos menores

> **Estado:** Borrador · **Depende de:** SPEC 03, SPEC 04, SPEC 06 y SPEC 09 · **Fecha:** 2026-08-22
> **Objetivo:** Implementar gastos menores, movimientos y reposiciones de caja chica integrados con contabilidad, bancos y proveedores.

## Por qué existe esta SPEC

El prefijo y los objetos legacy mezclan responsabilidades técnicas. Esta SPEC fija un límite funcional implementable dentro de la arquitectura vigente.

## Alcance

**Incluido:**

- Conceptos de caja.
- Gastos y documentos de soporte.
- Movimientos, reposiciones y detalles.
- Cancelación y contabilización.

**Fuera de alcance:**

- Caja de ventas o POS.
- Pagos generales a proveedores.
- Envíos fiscales.

## Inventario SQL propietario

### Tablas (6)

- `dbo.cajdbfconceptos`
- `dbo.cajdbfdebcre`
- `dbo.cajdbfdetreposicion`
- `dbo.cajdbfgastos`
- `dbo.cajdbfregistros`
- `dbo.cajdbfreposicion`

### Vistas (4)

- `dbo.View_caj_detalle_debcre`
- `dbo.View_caj_reposicion`
- `dbo.View_cajdbfgastos`
- `dbo.view_cajdbfregistros`

### Procedimientos (6)

- `dbo.pa_caj_debcre`
- `dbo.pa_caj_gastos_menores`
- `dbo.pa_caj_movimiento_caja_chica`
- `dbo.pa_caj_procesar_gastos_menores`
- `dbo.pa_caj_registros_facturas`
- `dbo.pa_caj_reposicion_caja_chica`

### Funciones (0)

_Ninguno._

## Modelo de datos y contratos

- `PettyCashExpense`, `PettyCashMovement`, `PettyCashReplenishment` y `ExpenseConcept`.
- Cada documento conserva sucursal, usuario, NCF, impuestos, retenciones y estado de cancelación.

## Contratos públicos propuestos

- `GET /api/petty-cash/expenses`
- `POST /api/petty-cash/expenses`
- `GET /api/petty-cash/replenishments`
- `POST /api/petty-cash/replenishments`
- `POST /api/petty-cash/{id}/cancel`

Todos los errores HTTP usan `ProblemDetails`; los contratos TypeScript se generan con Orval y no se editan manualmente.

## Plan de implementación

1. Crear el módulo `PettyCash`.
2. Implementar catálogos y consultas existentes.
3. Modelar gastos e impuestos.
4. Integrar contabilización, egresos y registros bancarios.
5. Añadir reposiciones y cancelaciones.
6. Crear endpoints y flujo React.

## Criterios de aceptación

- [ ] Una reposición solo incluye gastos elegibles.
- [ ] Los totales del detalle coinciden con el encabezado.
- [ ] Cada cancelación conserva auditoría.
- [ ] No se ejecutan pruebas de escritura en `duke`.
- [ ] Build y lint terminan correctamente.

## Decisiones

- Sí: separar caja chica de caja POS.
- Sí: reutilizar contratos de Contabilidad y Tesorería.
- Sí: definición acelerada sin revisión detallada, solicitada por el propietario.

## Riesgos

| Riesgo | Mitigación |
| --- | --- |
| Proceso distribuido entre caja, CxP, bancos y contabilidad | Mantener la orquestación en Application y una transacción SQL controlada. |

## Qué no está incluido

- Caja de ventas o POS.
- Pagos generales a proveedores.
- Envíos fiscales.

Cada capacidad excluida requiere otra SPEC o una revisión explícita de esta.

