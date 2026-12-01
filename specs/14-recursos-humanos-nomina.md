# SPEC 14 — Recursos humanos y nómina

> **Estado:** Parcialmente implementado (nómina, préstamos, catálogos, reportes) · **Depende de:** SPEC 03 y SPEC 04 · **Fecha:** 2026-08-22 · **Actualizado:** 2026-11-05
> **Objetivo:** Implementar empleados, incidencias, préstamos, permisos laborales y procesamiento de nómina integrado con contabilidad.

## Estado de implementación (2026-11-05)

Detalle, reglas etiquetadas y defectos heredados en [specs/migration/nomina-spec.md](migration/nomina-spec.md).

- Módulo implementado como `Nomina` (no `HumanResources`) en Application/Infrastructure y `PayrollController` en `api/payroll`; web en `src/Presentation/Web/src/modules/nomina` (`/nomina/*`, `/empleados/nuevo`).
- Implementado: empleados (alta/modificación), departamentos, horarios, tipos de préstamo y de nómina, tipos de ingreso/deducción y fijos, tabla ISR, registros variables, préstamos, crear/modificar nómina (cálculo en la API), cierre (con asiento opcional), consultas y reportes 550/551.
- Contratos reales: ver la spec de migración; los contratos propuestos abajo (`/api/hr/*`, Orval) quedan obsoletos. Los contratos TypeScript se mantienen a mano con Zod.
- Pendiente: permisos laborales, vacaciones, licencias, ausencias, anulaciones y cobros manuales.

## Por qué existe esta SPEC

El prefijo y los objetos legacy mezclan responsabilidades técnicas. Esta SPEC fija un límite funcional implementable dentro de la arquitectura vigente.

## Alcance

**Incluido:**

- Empleados, departamentos, horarios y tipos.
- Ingresos, deducciones e incidencias.
- Préstamos y cobros a empleados.
- Permisos, vacaciones, licencias y ausencias.
- Cálculo, consulta y cierre de nómina.

**Fuera de alcance:**

- Permisos de acceso a programas, propiedad de SPEC 04.
- Reclutamiento y evaluación.
- Cambiar fórmulas legales sin aprobación.

## Inventario SQL propietario

### Tablas (19)

- `dbo.nomdbfcobros`
- `dbo.nomdbfdebcrefijos`
- `dbo.nomdbfdepartamentos`
- `dbo.nomdbfdetcobros`
- `dbo.nomdbfdetdebcre`
- `dbo.nomdbfdetingresosdeducciones`
- `dbo.nomdbfdetnomina`
- `dbo.nomdbfdetnomina2`
- `dbo.nomdbfdetregistros`
- `dbo.nomdbfempleados`
- `dbo.nomdbfhorarios`
- `dbo.nomdbfingresosdeducciones`
- `dbo.nomdbfisr`
- `dbo.nomdbfnomina`
- `dbo.nomdbfprestamos`
- `dbo.nomdbfregistros`
- `dbo.nomdbftipodebcre`
- `dbo.nomdbftipos`
- `dbo.NomdbfTiposPrestamos`

### Vistas (10)

- `dbo.view_nom_debcre_Variables`
- `dbo.view_nom_debcrefijos`
- `dbo.view_nom_detalle_registros`
- `dbo.view_nom_empleados`
- `dbo.view_Nom_nomdbfPrestamos`
- `dbo.view_nom_nomina`
- `dbo.View_Nom_nomina_mes`
- `dbo.view_nom_regalia`
- `dbo.view_nom_registros`
- `dbo.View_Nomdbfnomina2`

### Procedimientos (18)

- `dbo.pa_nom_cobros`
- `dbo.pa_nom_cobros_prestamos_empleados`
- `dbo.pa_nom_empleados_aprobacion_vacaciones`
- `dbo.pa_nom_empleados_ausencia`
- `dbo.pa_nom_empleados_balance`
- `dbo.pa_nom_empleados_cambio_sueldo`
- `dbo.pa_nom_empleados_capacitacion`
- `dbo.pa_nom_empleados_licencia`
- `dbo.pa_nom_empleados_permisos`
- `dbo.pa_nom_empleados_registro_vacaciones`
- `dbo.pa_nom_empleados_solicitud_vacaciones`
- `dbo.pa_nom_nomina`
- `dbo.pa_nom_nomina_actualiza_balance_prestamos`
- `dbo.pa_nom_nomina_cierre`
- `dbo.pa_nom_prestamo_balance_Fecha`
- `dbo.pa_nom_prestamos_empleados`
- `dbo.pa_nom_registros`
- `dbo.pa_nom_registros_empleados`

### Funciones (0)

_Ninguno._

## Modelo de datos y contratos

- `Employee`, `WorkSchedule`, `PayrollRun`, `PayrollLine`, `IncomeDeduction`, `EmployeeLoan`, `LeaveRequest` y `VacationBalance`.
- Los datos sensibles se separan de las respuestas de listado.

## Contratos públicos propuestos

- `GET /api/hr/employees`
- `POST /api/hr/employees`
- `POST /api/hr/incidents`
- `POST /api/hr/loans`
- `POST /api/hr/leave-requests`
- `POST /api/hr/payroll-runs`
- `POST /api/hr/payroll-runs/{id}/close`

Todos los errores HTTP usan `ProblemDetails`; los contratos TypeScript se generan con Orval y no se editan manualmente.

## Plan de implementación

1. Crear el módulo `HumanResources`.
2. Implementar empleados y catálogos.
3. Añadir incidencias, ingresos y deducciones.
4. Añadir préstamos y balances.
5. Añadir permisos laborales y vacaciones.
6. Implementar nómina y cierre contable; después crear UI.

## Criterios de aceptación

- [x] La API protege salario, identificación y datos personales (selectores sin sueldo; reportes con sueldo exigen imprimir 550).
- [x] La nómina cerrada no admite cambios.
- [ ] Los préstamos mantienen balance verificable (defecto heredado en `pa_nom_nomina_actualiza_balance_prestamos`, ver spec de migración).
- [x] El cierre genera asientos balanceados (opcional; requiere cuentas configuradas).
- [ ] Build y lint terminan correctamente.

## Decisiones

- Sí: empleados pertenecen a RRHH aunque sean referenciados por seguridad.
- Sí: permisos funcionales del sistema quedan en SPEC 04.
- Sí: definición acelerada sin revisión detallada, solicitada por el propietario.

## Riesgos

| Riesgo | Mitigación |
| --- | --- |
| Datos personales y salariales sensibles | Aplicar autorización y minimización de respuestas. |
| Cálculos legales no están documentados fuera de SQL | Caracterizar procedimientos antes de reproducir reglas. |

## Qué no está incluido

- Permisos de acceso a programas, propiedad de SPEC 04.
- Reclutamiento y evaluación.
- Cambiar fórmulas legales sin aprobación.

Cada capacidad excluida requiere otra SPEC o una revisión explícita de esta.

