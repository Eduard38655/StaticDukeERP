# Nómina — especificación de migración (500–505, 525–529, 550–551, 575–576)

> **Estado:** Implementado (pendiente QA real) · **Fecha:** 2026-11-05 · **Depende de:** [SPEC 14](../14-recursos-humanos-nomina.md), SPEC 04 (permisos), contabilidad (`pa_con_registros`).
> Etiquetas: **C** confirmada (definición SQL / datos agregados), **I** inferida, **P** pendiente.

## Objetivo y alcance

Migrar el área de nómina del legacy `C:\Sistema_SPS` (FoxPro cifrado: sin código fuente; el cálculo lo hacía el cliente) a API + web, reutilizando tablas y procedimientos `pa_nom_*` existentes sin modificar la base de datos.

| Código | Programa legacy | Web | API (`/api/payroll`) | Estado |
| --- | --- | --- | --- | --- |
| 500 | EMPLEADOS (`nommanempleados`) | `/empleados`, `/empleados/nuevo`, `/empleados/:id` | `GET/POST employees`, `PUT employees/{codigo}` | Completo |
| 501 | DEPARTAMENTOS | `/nomina/catalogos` | `departments` GET/POST/PUT | Completo |
| 502 | HORARIOS | `/nomina/catalogos` | `schedules` GET/POST/PUT | Completo |
| 503 | TIPOS DE PRÉSTAMOS | `/nomina/catalogos` | `loan-types` GET/POST/PUT | Completo |
| 504 | TIPOS DE NÓMINA | `/nomina/catalogos` | `payroll-types` GET/POST/PUT | Completo |
| 505 | INGRESOS/DEDUCCIONES | `/nomina/tipos` | `income-deduction-types` GET/POST/PUT; `employees/{codigo}/fixed-items` GET/PUT | Completo |
| 525 | CREAR NÓMINA | `/nomina/proceso` | `runs/calculate` POST, `runs` GET/POST, `runs/{numero}` GET/PUT | Completo (reglas I para tippag 1/3) |
| 526 | REGISTRO DE PRÉSTAMOS | `/nomina/prestamos` | `loans` POST, `loans/{numero}` PUT | Completo sin anulación (P) |
| 527 | INGRESOS/DEDUCCIONES (proceso) | `/nomina/registros` | `records` POST, `records/{numero}` PUT | Completo sin anulación (P) |
| 528 | CIERRE DE NÓMINA | `/nomina/proceso` | `runs/{numero}/closing-preview` GET, `runs/{numero}/close` POST, `accounts` GET | Completo (asiento I) |
| 529 | TABLA DE RETENCIÓN | `/nomina/isr` | `isr-table` GET/PUT | Completo (solo mantenimiento) |
| 550 | REPORTE EMPLEADOS | `/nomina/reportes` → `/nomina/imprimir/empleados-*` | `reports/employees` | Completo |
| 551 | REPORTE NÓMINA | `/nomina/reportes` → `/nomina/imprimir/{nomina,nominas,historial,prestamos,balances,cobros,estado}` | `runs/{numero}`, `reports/payroll-history`, `loans*` | Completo; ponches no aplican |
| 575 | Consulta Ingresos/Egresos | `/nomina/registros` (lectura) | `records` GET, `records/{numero}` GET | Completo |
| 576 | Consulta PRÉSTAMOS | `/nomina/prestamos` | `loans` GET, `loans/balances`, `loans/payments`, `loans/payments/{n}`, `loans/statement/{codemp}` | Completo |

Fuera de alcance: vacaciones, permisos, licencias, ausencias, capacitación (`pa_nom_empleados_*`), cobro manual de préstamos (`pa_nom_cobros`), anulaciones (no existe SP), ponches (no existe tabla en `duke`), cartas de despido (`nomrepdespidos*`) y regalía (`view_nom_regalia`, `nomrepnomina009`).

Segunda ola: vacaciones, licencias, permisos, ausencias, capacitación, cambio de sueldo, salidas/cartas, balance, regalía y cobros manuales se implementaron en [rrhh-spec.md](rrhh-spec.md); anulaciones y ponches siguen fuera.

## Evidencia (solo lectura)

- Definiciones con `OBJECT_DEFINITION` (sqlcmd, `duke`, servidor local): `pa_nom_nomina`, `pa_nom_nomina_cierre`, `pa_nom_nomina_actualiza_balance_prestamos`, `pa_nom_prestamos_empleados`, `pa_nom_registros`, `pa_nom_registros_empleados`, `pa_nom_cobros`, `pa_nom_empleados_balance`, `pa_nom_prestamo_balance_Fecha`, `pa_nom_empleados_cambio_sueldo`, `pa_gen_genera_secuencia` y las 10 vistas `view_nom_*`.
- Esquema `INFORMATION_SCHEMA.COLUMNS` de las 19 tablas `nomdbf*`; sin PK salvo `nomdbfingresosdeducciones`/`NomdbfTiposPrestamos`; sin triggers ni defaults en `nomdbfcobros`.
- Filas: `nomdbfnomina` 1, `nomdbfdetnomina` 27, `nomdbfdetnomina2` 67, `nomdbfempleados` 55, `nomdbftipodebcre` 11, `nomdbfregistros` 3, `nomdbfprestamos` 3, `nomdbfisr` 0, `nomdbfcobros` 0, `nomdbfdebcrefijos` 0, `NomdbfTiposPrestamos` 0, `nomdbfingresosdeducciones` 0. `condbfregistros` con tipo `NO` = 0.
- FRX `C:\Sistema_SPS\Reports\Nomina\*.FRX` (22) leídos como DBF (EXPR/OBJTYPE) con copia .dbf/.fpt temporal.
- Verificación de todos los SELECT de la implementación contra `duke` (conteos agregados, sin datos personales).
- No se ejecutó ningún procedimiento ni escritura. Las pruebas usan dobles.

## Reglas de cálculo (servicio puro `Application/Modules/Nomina/NominaCalculator.cs`)

| # | Regla | Etiqueta / evidencia |
| --- | --- | --- |
| R1 | Sueldo del período (codtip 1) = `sueemp/2` para `tippag = 2` (quincenal). | **C**: las 22 líneas de sueldo de la nómina 1 = sueemp/2. |
| R2 | `tippag = 1` mensual (`sueemp`), `tippag = 3` semanal (`sueemp·12/52`). La API devuelve advertencia. | **I** (no hay nóminas con esos tipos; 1 empleado activo con sueldo en tippag 1). |
| R3 | AFP (codtip 3) = `round(base·poremp/100, 2)`, SFS (codtip 4) igual con su `poremp`; base = sueldo del período (no incluye horas extras); tope `toptip` si > 0. `porcia` es aporte patronal y no se descuenta. | **C** AFP 2.87 % y SFS 3.04 % reproducen los 22 empleados al centavo; empleado con 250 de horas extras cotizó solo el sueldo. Tope **I** (todos 0). |
| R4 | `sinafp`/`sinars` = 1 → AFP/SFS 0; `sinisr = 1` impide ISR. | **I** (todos 0 en datos). |
| R5 | ISR (codtip 5) no se calcula; se digita por empleado (ajuste). La tabla `nomdbfisr` solo se mantiene. | **C** decisión del usuario; tabla vacía. |
| R6 | Préstamos (codtip 2) = `min(cuopre, Σ balpre de préstamos activos con balance)` si "Descontar préstamos". | **I** (consistente con `pa_nom_nomina_actualiza_balance_prestamos` y `cuopre` que fija `pa_nom_prestamos_empleados`). |
| R7 | Ingresos/deducciones variables = Σ `canreg·monreg` de `view_nom_debcre_Variables` (registros no nulos) con `fecreg` en el período. | **I** fuerte: registro de horas extras de 250 con fecha dentro del período aparece en la nómina 1 (hoy está anulado). `totreg` = Σ canreg·monreg **C**. |
| R8 | Fijos (`nomdbfdebcrefijos`) se suman cada nómina; no se permiten fijos de AFP/SFS/préstamos. | **I** (tabla vacía, vista `view_nom_debcrefijos`). |
| R9 | Neto (`monnom`) = Σ funtip 1 − Σ funtip 2; `totnom` = Σ netos; `canemp` = empleados incluidos. | **C** 231,523.23 = 245,800 + 250 − 7,054.45 − 7,472.32. |
| R10 | Empleados elegibles: `nulo = 0`, `no_nomina ≠ 1`, `tippag` = tipo de pago, `tipnom` = tipo (0 = todos), `fecing ≤ fecfin`. Se incluyen empleados con sueldo 0 (neto 0, sin desglose). | **C** para sueldo 0 (5 empleados con monnom 0 y sin detnomina2); resto **I**. |
| R11 | Solo se guardan desgloses con valor ≠ 0. | **C**. |
| R12 | Ajustes manuales reemplazan el valor calculado; AFP/SFS se recalculan sobre el sueldo ajustado salvo ajuste explícito. No se admiten valores negativos, neto negativo ni total ≤ 0 (el SP exige `Totnom > 0`). | **I** (diseño web) / **C** total > 0. |
| R13 | Redondeo a 2 decimales alejándose de cero (FoxPro ROUND). | **I**. |
| R14 | Cabecera: `Tipnom` = tipo elegido (0 = todos), `Estnom = 0`, `Codtra = ''`, `Descot = 0`, `Nomreg = 0`, `Titingdeducibles`/`Codingdeducibles` = "0"; detalle `Numche = 0`, `Numreg = 0`. | **C** valores de la nómina 1. |
| R15 | Modificar solo si `estnom = 0` y `nulo = 0` (revalidado dentro del bloqueo). La web convierte los valores no recalculables existentes (ISR y otros tipos) en ajustes. | **I** / SPEC 14 "la nómina cerrada no admite cambios". |
| R16 | El servidor recalcula siempre al guardar; nunca usa totales del cliente. | Diseño. |

## Cierre (528)

- Llama `pa_nom_nomina_cierre(@cDetalle_xml, @Contabilidad_xml)` tal cual. `estnom` pasa a `Forpag` (1 efectivo, 2 cheque, 3 transferencia — etiquetas **I**; 0 = abierta **C**).
- `Detalle(Codemp, Monto)` = descuento de préstamos (codtip 2) por empleado (**C** lo consume `pa_nom_nomina_actualiza_balance_prestamos`).
- Asiento opcional (**I**): débito a `codcue` de cada ingreso, crédito a `codcue` de cada deducción, crédito del neto a la cuenta de pago elegida; tipo de entrada `NO`; cuadra por construcción. Hoy ningún `codcue` está configurado y no hay entradas `NO`: por eso el cierre sin asiento (Codtip vacío → el SP omite `pa_con_registros`) es el comportamiento por defecto. Si se pide asiento, la API exige cuentas existentes y activas en `condbfcatalogo`.

## SQL usado

- Escritura por SP: `pa_nom_nomina` (525), `pa_nom_nomina_cierre` (528), `pa_nom_prestamos_empleados` (526, `Contabilidad_xml` sin Codtip: sin entrada contable, como hoy), `pa_nom_registros` (527). Ejecutados sin transacción .NET (manejan la suya) y con `SqlApplicationLock` de sesión.
- Escritura Dapper directa (no hay SP) en transacción + `SqlApplicationLock`: `nomdbfempleados`, `nomdbfdepartamentos`, `nomdbfhorarios`, `NomdbfTiposPrestamos`, `nomdbftipos`, `nomdbftipodebcre`, `nomdbfdebcrefijos`, `nomdbfisr`. Código = MAX + 1.
- Lectura: tablas `nomdbf*`, `view_nom_debcre_Variables`, `pa_nom_prestamo_balance_Fecha` (solo lectura), `condbfcatalogo`.
- `pa_nom_registros_empleados` (`nomdbfingresosdeducciones`, vacía) no se usa: ninguna vista ni el cálculo lo consume (**P**).

## Defectos heredados (SP llamados tal cual)

1. `pa_nom_nomina_actualiza_balance_prestamos` inserta en `nomdbfcobros` sin la columna obligatoria `numpre` (NOT NULL, sin default): con préstamos descontados el insert falla, pero el procedimiento sigue (sin TRY/XACT_ABORT) y deja `balpre` rebajado y `nomdbfdetcobros` sin cabecera. La API informa "cierre parcial" (409) si la nómina quedó cerrada y la web advierte antes de confirmar. `pa_nom_cobros` tiene el mismo defecto.
2. `pa_nom_nomina_cierre` no abre transacción y hace `ROLLBACK`/`RAISERROR` sin transacción: un fallo puede dejar efectos parciales. La API revalida el estado después del error.
3. `actualiza_balance_prestamos` toma `Codtra` del XML (vacío) en vez del número de entrada contable: los cobros quedan sin `codtra`.
4. `actualiza_balance_prestamos` pone `balemp = 0` a todos y luego `balemp − balance` → balance negativo en la ficha del empleado.
5. `pa_nom_prestamos_empleados` calcula `balemp` con `pa_nom_empleados_balance`, que suma también préstamos anulados.
6. `pa_nom_empleados_cambio_sueldo` y similares referencian tablas inexistentes (`nomdbfempleados_cambio_sueldo`): no se usan.
7. `nomdbfdetcobros.numcob` es `char(10)` y `nomdbfcobros.numcob` `int`: las consultas comparan como texto.

## Contratos API

Controlador `PayrollController` (`api/payroll`), DTOs en `Application/Modules/Nomina/NominaModels.cs`, errores `ProblemDetails` vía `NominaErrors` (400 validación, 404, 409 conflicto/ocupado/cierre parcial, 500 fallo de SP). `Codusu` de préstamos y cierre lo reemplaza `AuthenticatedActorFilter`. Permisos `[RequireAccess]` por código legacy con `AlternativeCodes` para lecturas compartidas (p. ej. `employees` GET: 500 o 525/526/527/550/576; `income-deduction-types` GET: 505 o 500/525/527/528/551/575). El listado de empleados para selectores no devuelve sueldo ni datos personales; los reportes con sueldo exigen imprimir 550.

## Pantallas (web `src/modules/nomina`)

- `NominaPage` con pestañas filtradas por permiso; `ProcesoNomina` (cálculo, ajustes por empleado, ISR digitable, exclusión, guardar/modificar, cierre con vista previa de asiento y préstamos), `RegistrosNomina`, `PrestamosNomina` (registro + consultas 576), `CatalogosNomina`, `TiposNomina` (+ fijos por empleado), `IsrNomina`, `ReportesNomina`, `NominaPrintPage`.
- `EditEmployeeView` ahora usa `EmpleadoForm` (botón "Guardar Cambios" enlazado al formulario); `EmpleadosView` tiene "Nuevo empleado".
- Reportes replican FRX: empleados001 (listado), 002 (con sueldo, firmas), 003 (plantilla), 004 (cumpleaños); nomina001 (general por período), 003 (firmas), 004 (sobres), 005 (volantes por tipo), 006 (distribución de monedas), 007 (detalle por empleado), 008 (pagos por cuenta); prestamos001/002/003, prestamo_balance_fecha001, estado001, cobros001. Columnas: Sueldo = codtip 1, Extras = demás ingresos, AFP, SFS, ISR, Préstamos, Otros = demás deducciones (**I** por expresiones `MtotIng = Sueldo + Extras`, `MtotDed = Afp+Ars+Isr+Prest+Otros`).
- Mobile/tablet: selectores `SearchableSelect` con hoja táctil, tablas con scroll horizontal, objetivos de 44 px, estados de carga/vacío/error, botones deshabilitados durante el envío y datos conservados tras error.

## QA

Automatizado (sin BD): `NominaTests` (11 pruebas: reproducción de la nómina 1 con valores agregados, exenciones, préstamos, ISR manual, validaciones, tope, asiento, XML de los 4 SP, servicio con dobles, permisos y rutas) y `nominaLogic.test.ts` (columnas FRX, monedas, estado acumulado, quincenas, validaciones, contratos Zod, permisos de rutas).

Pendiente QA real (coordinador): crear nómina quincenal y comparar contra nómina 1; modificar y cerrar sin asiento; cierre con préstamo (esperar defecto 1); préstamo nuevo/modificado (secuencia M); registro variable dentro/fuera de período cerrado; altas/modificación de empleado y catálogos; impresión de cada reporte en móvil/tablet/escritorio.

## Pendientes

- **P** semántica real de `tippag` 1 y 3 y de `estnom` > 0 (forma de pago).
- **P** cuentas contables de nómina (`codcue`) y cuenta de pago: sin configuración en datos.
- **P** anulación de nóminas, préstamos y registros (no hay SP; no se implementó escritura directa).
- **P** cobros manuales de préstamos (`pa_nom_cobros`, defectuoso) y `pa_nom_registros_empleados`.
- **P** el borrado físico existente `DELETE /employees/delete-users/{id}` (código previo) debería sustituirse por inactivación.

## Hallazgo de QA real (2026-11-05)

- **Defecto heredado crítico en el cierre (528):** `pa_nom_nomina_actualiza_balance_prestamos` pone `balemp = 0` a toda la plantilla y luego resta los balances de préstamos, invirtiendo el signo del balance de cualquier empleado con préstamo (observado: 10,000.00 → −10,000.00 en un empleado ajeno a la nómina). Se llama tal cual por decisión del usuario; no habilitar el cierre en producción sin decisión explícita del propietario. Ver [QA real](qa/nomina-qa-real-20261105.md).
