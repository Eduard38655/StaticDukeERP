# SPEC 03 — Contabilidad general

> **Estado:** Implementado · **Depende de:** SPEC 01 y SPEC 02 · **Fecha:** 2026-08-22
> **Objetivo:** Implementar el módulo vertical de contabilidad general sobre el catálogo, períodos, asientos y cierres fiscales existentes en `duke`.

## Por qué existe esta SPEC

Contabilidad es el primer módulo ejecutable porque sus vistas principales compilan con dependencias locales y sirve de base para los procesos financieros posteriores.

## Alcance

**Incluido:**

- Catálogo y tipos de cuentas.
- Períodos contables y consulta de su estado.
- Asientos contables y sus detalles.
- Diario contable y cierre fiscal.
- API, cliente React y validaciones del módulo.

**Fuera de alcance:**

- Bancos, caja, CxC y CxP.
- Rediseñar el plan de cuentas.
- Modificar tablas o procedimientos sin aprobación SQL separada.

## Inventario SQL propietario

### Tablas (11)

- `dbo.condbfcatalogo`
- `dbo.condbfcierre_fiscal`
- `dbo.condbfdetestados`
- `dbo.condbfdetregistros`
- `dbo.condbfestados`
- `dbo.condbfperiodos`
- `dbo.condbfregistros`
- `dbo.condbfresultados`
- `dbo.condbftipos`
- `dbo.invdbfconfiguracioncuentas`
- `dbo.invdbfcuentas`

### Vistas (4)

- `dbo.view_con_detalle_registros`
- `dbo.view_con_detalle_registros2`
- `dbo.View_Con_Diario`
- `dbo.view_con_registros`

### Procedimientos (4)

- `dbo.pa_con_cambiocuentas`
- `dbo.pa_con_cierre_periodo_fiscal`
- `dbo.pa_con_genera_secuencia`
- `dbo.pa_con_registros`

### Funciones (1)

- `dbo.fun_gen_obtener_estatus_periodo_contable`

## Modelo de datos y contratos

- `Account`: código, descripción, tipo, naturaleza, grupo y nivel.
- `AccountingPeriod`: número, fechas y estado.
- `JournalEntry`: número, fecha, referencia, concepto, débitos, créditos y estado.
- `JournalEntryLine`: cuenta, débito, crédito y orden.
- `FiscalClose`: período, totales, cuenta de cierre y observaciones.

## Contratos públicos propuestos

- `GET /api/accounting/accounts`
- `GET /api/accounting/entry-types`
- `GET /api/accounting/periods`
- `GET /api/accounting/journal-entries`
- `POST /api/accounting/journal-entries`
- `POST /api/accounting/fiscal-closes`

Todos los errores HTTP usan `ProblemDetails`; los contratos TypeScript se generan con Orval y no se editan manualmente.

> **Nota de implementación (Paso 2):** `GET /api/accounting/entry-types` se agregó a este contrato
> porque `dbo.condbftipos` es una de las 11 tablas propietarias de esta SPEC y el Paso 2 del plan
> requiere implementar su consulta ("catálogo, tipos y períodos"), aunque el contrato original no lo
> enumeraba. Decisión confirmada con el propietario antes de implementar.

## Plan de implementación

1. Crear `Accounting` en Domain, Application, Infrastructure, API y Web.
2. Implementar consultas del catálogo, tipos y períodos.
3. Implementar diario y detalle mediante las vistas existentes.
4. Encapsular `pa_con_registros` con comandos tipados y transacción controlada.
5. Añadir el cierre fiscal como capacidad separada con validación de período.
6. Publicar endpoints, generar el cliente Orval y crear la pantalla contable.

## Criterios de aceptación

- [x] Las cuatro vistas contables compilan en la instancia base.
- [x] Débitos y créditos de un asiento deben cuadrar antes de persistir.
- [x] Un período cerrado rechaza nuevos asientos.
- [x] La API no acepta condiciones SQL libres.
- [x] `npm run build` y `npm run lint:web` finalizan correctamente.

Verificado el 2026-08-23 contra la instancia local `duke`:

- Las 4 vistas (`view_con_detalle_registros`, `view_con_detalle_registros2`,
  `View_Con_Diario`, `view_con_registros`) compilan con `SELECT TOP (0)`.
- El cuadre débito/crédito se valida en `AccountingCommandService` antes de
  llamar a `pa_con_registros`; confirmado vía HTTP (`Accounting.JournalEntryUnbalanced`, 400).
- El rechazo por período cerrado se probó con un doble de prueba sobre la
  clase real `AccountingCommandService` (sin tocar `duke`, ya que no existe
  ningún período cerrado en los datos actuales): con estado `Cerrado` devuelve
  `Accounting.PeriodClosed` y el escritor nunca se invoca.
- Todas las consultas de `AccountingQueries`/`JournalEntryWriter`/`FiscalCloseWriter`
  usan SQL estático parametrizado o `CommandType.StoredProcedure`; no hay
  concatenación de condiciones.
- `npm run build` y `npm run lint:web` finalizan con código de salida 0.

**Hallazgo de plataforma corregido en esta rama (fuera del alcance formal de
esta SPEC, pero bloqueaba la verificación):** la API no tenía CORS configurado,
por lo que ninguna pantalla Web podía llamar a la API cuando se ejecutan en
puertos separados (5173/5030), incluida la pantalla técnica de SPEC 01. Se
agregó una política de CORS restringida a `Development` en `Program.cs`.

## Decisiones

- **Sí:** comenzar por catálogos y consultas antes de habilitar escrituras.
- **Sí:** Dapper solo en Infrastructure.
- **No:** ejecutar cierres durante pruebas sobre `duke`.
- **Sí:** definición acelerada sin revisión detallada, solicitada por el propietario.

## Riesgos

| Riesgo | Mitigación |
| --- | --- |
| Muchas tablas carecen de claves declaradas | Usar identificadores naturales documentados y pruebas de contrato. |
| El cierre fiscal tiene impacto irreversible | Validarlo únicamente en una copia no productiva. |

## Qué no está incluido

- Bancos, caja, CxC y CxP.
- Rediseñar el plan de cuentas.
- Modificar tablas o procedimientos sin aprobación SQL separada.

Cada capacidad excluida requiere otra SPEC o una revisión explícita de esta.

