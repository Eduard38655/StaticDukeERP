# Recursos humanos — especificación de migración (amplía Nómina)

> **Estado:** Implementado (QA real de escritura pendiente del coordinador) · **Fecha:** 2026-11-05 · **Depende de:** [nomina-spec.md](nomina-spec.md), [QA real de nómina](qa/nomina-qa-real-20261105.md), SPEC 14, SPEC 04 (permisos).
> Etiquetas: **C** confirmada (definición SQL / datos / FRX), **I** inferida, **P** pendiente.

## Objetivo y alcance

Completar los procesos de recursos humanos del legacy `C:\Sistema_SPS` que la primera ola dejó fuera de [nomina-spec.md](nomina-spec.md): vacaciones (solicitud → aprobación → registro/pago), licencias, permisos, ausencias, capacitación, cambio de sueldo (historial), balance del empleado, salidas/despidos con sus cartas, regalía (salario de Navidad) y cobros manuales de préstamos. Sin modificar la base de datos; los `pa_nom_*` existentes se llaman tal cual.

**Hallazgo principal (C):** los siete procedimientos `pa_nom_empleados_*` de escritura existen, pero **sus tablas destino no existen** en `duke`, `duke2` ni `duke_comun` (`OBJECT_ID` nulo, verificado con `sys.tables` en las tres bases): `nomdbfempleados_solicitud_vacaciones`, `_aprobacion_vacaciones`, `_registro_vacaciones`, `_licencia_medica`, `_permisos`, `_ausencia`, `_capacitacion` y `_cambio_sueldo`. Llamarlos provocaría el error 208 (resolución diferida de nombres), que el `TRY` del propio SP no captura y que deja abierta la transacción que el SP ya inició. Por decisión del usuario no se crean. La API los implementa completos: antes de ejecutar verifica la tabla y, si falta, responde `409 Rrhh.TablaInexistente` sin ejecutar nada. La web muestra el aviso y deshabilita el registro. Si el administrador crea las tablas con las columnas que usan los `INSERT` de los SP, los procesos funcionan sin cambiar código.

| Proceso legacy | Procedimiento / objeto | Código de permiso (sin código propio en `invdbfprogramas`) | API (`/api/payroll/hr`) | Web | Estado |
| --- | --- | --- | --- | --- | --- |
| Solicitud de vacaciones | `pa_nom_empleados_solicitud_vacaciones` | 500 crear/modificar | `vacations/requests` GET/POST, `{registro}` PUT | `/nomina/vacaciones`, perfil | Completo; sin tabla en la BD |
| Aprobación de vacaciones | `pa_nom_empleados_aprobacion_vacaciones` | 500 modificar | `vacations/requests/{registro}/approve` POST | idem | Completo; sin tabla |
| Registro (pago) de vacaciones | `pa_nom_empleados_registro_vacaciones` | 525 crear/modificar (consulta 525/500/551) | `vacations/records` GET/POST, `{registro}` PUT | idem | Completo; sin tabla |
| Derecho de vacaciones | cálculo (`fecing`, `sueemp`) | 500 consultar (alt. 525) | `vacations/entitlement/{codigoEmpleado}` | idem | Completo (I) |
| Licencias / permisos / ausencias / capacitación | `pa_nom_empleados_licencia` / `_permisos` / `_ausencia` / `_capacitacion` | 500 | `leaves/{licencias\|permisos\|ausencias\|capacitaciones}` GET/POST, `{registro}` PUT | `/nomina/novedades`, perfil | Completo; sin tablas |
| Cambio de sueldo (historial) | `pa_nom_empleados_cambio_sueldo` | 500 modificar | `salary-changes` GET/POST | `/nomina/salidas`, perfil | Completo; sin tabla |
| Balance del empleado | `pa_nom_empleados_balance` (solo lectura) | 576 (alt. 500, 526) | `employees/{codigo}/balance` | `/nomina/cobros`, perfil | Completo |
| Salida / despido | `nomdbfempleados.fecsal`, `motsal` (sin SP) | 500 modificar; consulta 500/550 | `separations` GET, `employees/{codigo}/separation` POST | `/nomina/salidas`, perfil | Completo |
| Cartas de renuncia / despido | FRX `nomrepdespidos001` / `002` | 550 imprimir | `separations?codigoEmpleado=` | `/nomina/imprimir/rrhh-carta-{renuncia,despido}` | Completo |
| Listado de salidas | `fecsal` | 550 imprimir | `separations` | `/nomina/imprimir/rrhh-salidas` | Completo |
| Regalía (salario de Navidad) | `nomdbfdetnomina2` tipo 1; `view_nom_regalia`; FRX `nomrepnomina009` | 551 imprimir | `christmas-bonus`, `christmas-bonus/receipts/{numeroNomina}` | `/nomina/regalia`, `/nomina/imprimir/rrhh-regalia[-recibos]` | Cálculo y recibos completos; guardar la nómina de regalía **P** |
| Cobro manual de préstamos | `pa_nom_cobros_prestamos_empleados` (defecto `numpre`) | 526 crear | `loan-payments` POST | `/nomina/cobros` | Implementado; el SP falla siempre (defecto heredado) |
| Estado de cuenta (`nomrepestado001`), balance a fecha (`pa_nom_prestamo_balance_Fecha`, `nomrepprestamo_balance_fecha001`), préstamos (`nomrepprestamos001-003`), cobros (`nomrepcobros001`) | — | 551 / 576 | ya existentes (`loans/*`) | `/nomina/imprimir/{estado,balances,prestamos,cobros}`; enlace al estado desde el perfil | Ya implementados en la primera ola (verificados) |
| Ponches (`nomrepponches001-002`) | — | — | `availability` lo informa | — | **No aplica**: no existe tabla de marcaciones en ninguna base |

`GET availability` devuelve, por proceso, el SP, la tabla y si existe; la web lo usa para avisar y deshabilitar.

## Evidencia (solo lectura)

- `OBJECT_DEFINITION` (sqlcmd, `duke`, servidor local) de los 12 `pa_nom_empleados_*`, `pa_nom_cobros`, `pa_nom_cobros_prestamos_empleados`, `pa_nom_prestamo_balance_Fecha` y las vistas `view_nom_regalia`, `View_Nom_nomina_mes`, `view_nom_empleados`, `view_nom_det_permisos` (esta última es de permisos de usuario, no de empleados).
- `sys.tables` de `duke`, `duke2`, `duke_comun` filtrando `nomdbfempleados%`, `%vacacion%`, `%licencia%`, `%ausencia%`, `%capacit%`, `%ponch%`, `%asisten%`: solo existe `nomdbfempleados`.
- `INFORMATION_SCHEMA.COLUMNS` de `nomdbfempleados`, `nomdbfcobros` (`numpre char(10) NOT NULL`, sin default), `nomdbfdetcobros`, `nomdbfprestamos`, `view_nom_regalia`, `nomdbfdetnomina2`.
- Datos agregados: 55 empleados (26 inactivos), **todos con `fecsal = 1900-01-01` y `motsal` vacío** (la salida nunca se usó en legacy); `VacEmp` = 0 en todos; `nomdbfcobros` 0 filas; una nómina (`nomreg = 0`); regalía 2025 calculada: 35 empleados, devengado 245,800.00.
- `invdbfprogramas` 490–600: solo 500–505, 525–529, 550–551, 575–576. Ningún proceso de RR. HH. tiene código propio.
- FRX (`dbfread`, copia temporal): `nomrepdespidos001` (carta de **renuncia** voluntaria con dos firmas «NOMBRE Y FIRMA»), `nomrepdespidos002` (carta de **despido**: «Sr/a.», cargo, «Estimado empleado», tres párrafos fijos, firmas «Gerente Recursos Humanos.» y «Empleado»), `nomrepnomina009` («RECIBO DE DESCARGO DE SALARIO DE NAVIDAD AÑO», agrupado por empleado, texto de la función cliente `fun_descripcion_descargo(nomemp, cedemp, caremp, monnom, fecing, sueemp, MFecReg)`, firmas Empleado/Cédula/Gestión Humana), `nomrepponches001` (resumen: código, empleado, cantidad de ponches, horas trabajadas, totales) y `nomrepponches002` (detalle por empleado: fecha/hora entrada y salida, horas, totales).
- Ningún procedimiento ni escritura ejecutados; las pruebas usan dobles. Arnés de QA real preparado (ver QA).

## Reglas

| # | Regla | Etiqueta / evidencia |
| --- | --- | --- |
| V1 | Servicio = meses completos entre `fecing` y la fecha de corte (si el día de corte es menor que el de ingreso no cuenta el mes, salvo fin de mes). | **I** |
| V2 | Días de vacaciones: 14 días laborables tras 1 año, 18 tras 5 años (Código de Trabajo art. 177); proporcional por meses completos con menos de un año: 5 meses = 6 días … 11 meses = 12 días; menos de 5 = 0 (art. 180). | **I** (ley; el legacy calculaba en el cliente y no hay datos) |
| V3 | Sueldo diario = `round(sueemp / 23.83, 2)`; `sueemp` es mensual (R1 de nómina **C**). Monto = días × sueldo diario. | **I** |
| V4 | Período devengado (`Inicio_devengado`/`Final_devengado`, que el SP recibe como `@cFecha_inicio/@cFecha_final`) = último año de servicio cumplido; con menos de un año, ingreso → fecha de corte. `Ano_vacaciones` = año del final del período. | **C** mapeo de parámetros; **I** período |
| V5 | Registro (pago): solo solicitudes aprobadas y activas, una por solicitud. El servidor calcula todo a la fecha de inicio de las vacaciones: `Dias_vacaciones` = días solicitados, `Balance_acumulado` = días correspondientes − solicitados, `Ultimo_salario` = sueldo redondeado a entero (el parámetro es `int`). `Dias_previos`/`Dias_posterior` se digitan (0 por defecto). | **I**; semántica de días previos/posteriores **P** |
| V6 | Días solicitados entre 1 y los días calendario del rango; la web sugiere días laborables lunes–viernes (editable). | **I** |
| V7 | Solo se modifican solicitudes no aprobadas y activas; la aprobación exige empleado autorizante activo. | **I** / SP marca `Solicitud_aprobada = 1` **C** |
| N1 | Licencias/permisos: descripción, días > 0 e id de tipo > 0; capacitación: descripción, horas > 0, centro e id > 0; ausencias: id > 0 y momento del día 1–3 (el SP rechaza `<= 0`). | **C** validaciones de los SP (`@n = ''` equivale a 0) |
| N2 | Los id de tipo no tienen catálogo en la base: la web ofrece valores fijos (licencia médica/maternidad/paternidad/otra, permiso con/sin sueldo, ausencia justificada/injustificada, capacitación interna/externa; medio día 1 completo, 2 mañana, 3 tarde). | **I** / **P** catálogo real |
| S1 | Cambio de sueldo: nuevo sueldo > 0 y distinto del actual, autorizante activo, motivo obligatorio; `Sueldo_actual` lo lee el servidor de la ficha; el SP actualiza `sueemp`. Usa el mismo bloqueo que el mantenimiento de empleados. | **C** SP / **I** validaciones |
| D1 | Salida: `fecsal` ≥ `fecing`, `motsal` obligatorio (≤ 200), por defecto `nulo = 1` (opcional). Escritura Dapper directa en transacción con `SqlApplicationLock` (no hay SP). `fecsal = 1900-01-01` = sin salida. | **C** columnas / **I** inactivación |
| D2 | Cartas: textos fijos de los FRX; la de renuncia la firma el empleado («ATENTAMENTE» + nombre). | **C** textos; **I** firmante (FRX imprime `nomusu`) |
| B1 | Balance: se muestran `balemp` (ficha), el `@Balance` de `pa_nom_empleados_balance` (Σ `balpre`, incluye anulados) y Σ `balpre` de préstamos activos. | **C** |
| R1 | Regalía = `round(Σ valor tipo 1 SUELDO / 12, 2)` de nóminas `nulo = 0` y `nomreg = 0` con `fecini` en el año (art. 219: salario ordinario). Es una consulta de referencia: no guarda nada. | **I** (sin nóminas de regalía en datos) |
| R2 | Recibos: `view_nom_regalia` de la nómina elegida, una fila por empleado con `monnom`. El texto de `fun_descripcion_descargo` no es legible: redacción inferida con los mismos datos. | **C** fuente / **I** texto |
| C1 | Cobro manual: préstamos del empleado, activos, monto > 0 y ≤ `balpre`, sin repetir; efectivo+cheque+tarjeta = total (o todo en efectivo); referencia ≤ 10. XML `Encabezado(Nomemp, Feccob, Codemp, Codusu, Totcob, Numref, Totefe, Totche, Tottar)` + `Detalle(Numpre, Moncob, Fecpre, Balpre = monto)` porque el SP guarda `balpre − Balpre`. `Contabilidad_xml` sin `Codtip` (sin asiento, como préstamos). | **C** SP / **I** forma de pago |

## Defectos heredados (SP llamados tal cual)

1. **Tablas inexistentes** de los siete `pa_nom_empleados_*` de escritura (ver arriba). La API no ejecuta el SP si falta la tabla; si se ejecutara y aun así fallara con error de SQL, la API hace `IF @@TRANCOUNT > 0 ROLLBACK` en la misma conexión.
2. **`pa_nom_cobros_prestamos_empleados` y `pa_nom_cobros`** insertan `nomdbfcobros` sin `numpre` (`NOT NULL`, sin default): el `INSERT` falla, el `CATCH` revierte y devuelve `Retorno 0` con el mensaje. La API responde `409 Rrhh.CobroDefectoHeredado` («el cobro no se registró y los balances no cambiaron») y la web lo advierte antes de confirmar. Se usa `pa_nom_cobros_prestamos_empleados` (detalle por préstamo y rebaja de `balpre`); `pa_nom_cobros` no se usa: valida nodos `Fecpre/Totpre` pero inserta `Feccob/Totcob`, lee el detalle del `Encabezado` y resta a `balemp` el balance total.
3. `pa_nom_empleados_ausencia` en `MODIFICAR` asigna `@cFecha_ausencia = @cFecha_ausencia` (variable, no columna): la fecha de ausencia no se actualiza al modificar. La web lo indica.
4. `pa_nom_empleados_cambio_sueldo` en `MODIFICAR` no hace nada (código comentado) y luego evalúa `@@ROWCOUNT`: solo se expone `INSERTAR`.
5. `pa_nom_empleados_balance` suma préstamos anulados (ya documentado en nómina, defecto 5).
6. Los SP de licencia/permisos/capacitación validan enteros contra `''` (equivale a 0); `@cprograma` mal etiquetado («perACITACION»); sin efecto funcional.
7. El SP de aprobación verifica `@@ROWCOUNT` solo del `UPDATE` de la solicitud: una aprobación de una solicitud inexistente revierte; la API valida antes.

## SQL usado

- Escritura por SP (sin transacción .NET, `sp_getapplock` de sesión por tabla): los siete `pa_nom_empleados_*` (parámetros escalares tipados: `date`, `int`, `numeric(18,2|4)`, `nvarchar(100)`), `pa_nom_cobros_prestamos_empleados` (XML). Resultados leídos con `ProcedureResultReader`; `Retorno > 0` sin `cErrorMessage` = éxito; `-1` + mensaje = rechazo de validación; `0` + `cErrorNumber` = error revertido. El `cErrorMessage` se registra en el log del servidor (`LoggerMessage` 5301) y no se expone al usuario.
- Escritura Dapper directa: `UPDATE nomdbfempleados SET fecsal, motsal, nulo` (transacción + bloqueo `DukeERP:nomdbfempleados:write`).
- Lectura: `OBJECT_ID`, tablas legacy (con `CAST` de cada columna porque su tipo real no se puede verificar), `nomdbfempleados`, `nomdbfdepartamentos`, `nomdbfprestamos`, `nomdbfnomina`/`nomdbfdetnomina2`, `view_nom_regalia`, `pa_nom_empleados_balance` (`OUTPUT`).
- Lección de QA aplicada: los tipos de columna de las tablas inexistentes **no pudieron verificarse** (`INFORMATION_SCHEMA` vacío); se siguen los tipos de los parámetros del SP. Revalidar si se crean las tablas.

## Contratos API

`HumanResourcesController` (`api/payroll/hr`), DTOs en `Application/Modules/Nomina/RrhhModels.cs`, puerto `INominaRrhh`, reglas `RrhhCalculos`/`RrhhValidaciones`, errores `RrhhErrors` (400 `Rrhh.Validacion`/`Rrhh.ProcedimientoRechazo`, 404, 409 `Rrhh.TablaInexistente`/`Rrhh.CobroDefectoHeredado`/`Rrhh.Ocupado`/`Rrhh.SolicitudAprobada`, 500 `Rrhh.ProcedimientoFallo`). Las escrituras devuelven `{ registro, numero }`. Las listas de tablas opcionales devuelven `{ disponible, tabla, registros }`. `Codusu` lo fija `AuthenticatedActorFilter`. Registro DI en `NominaModuleRegistration`.

## Pantallas (web `src/modules/nomina`)

- Nuevas pestañas en `/nomina`: **Cobros de préstamos** (526), **Vacaciones** (500/525), **Licencias y ausencias** (500), **Sueldos y salidas** (500), **Regalía** (551). El código 500 se añadió a `codigosNomina` para que un usuario solo con «Empleados» abra el área (las pestañas se filtran por permiso).
- Perfil del empleado `/empleados/:id`: nueva pestaña **Recursos humanos** (`EmpleadoRrhh`) con subpestañas vacaciones (derecho + solicitudes + pagos), licencias/ausencias, sueldo y salida (historial, registro y cartas), balance y enlace al estado de cuenta.
- Impresión `/nomina/imprimir/rrhh-*` (`RrhhPrintPage`): regalía, recibos de descargo (salto de página por empleado), cartas de renuncia/despido y listado de salidas. Permisos de ruta: cartas/salidas 550, regalía 551.
- Mobile/tablet: `SearchableSelect`/`SelectorEmpleado` con hoja táctil, objetivos de 44 px, tablas con desplazamiento horizontal, estados de carga/vacío/error, avisos de disponibilidad, confirmación explícita en salida y cobro, botones deshabilitados durante el envío y datos conservados tras error.

## QA

- Automatizado sin BD: `RrhhTests` (15 pruebas: reglas de vacaciones y regalía, liquidación con enteros, validaciones, nombres y tipos de parámetros contra las firmas de los 8 SP, XML de cobro, interpretación de `Retorno`/`cErrorMessage`/`cErrorNumber`, permisos y rutas) y `rrhhLogic.test.ts` (reglas espejo, validaciones de formularios, contratos Zod, permisos de impresión).
- Arnés de QA real (fuera del repo, `scratchpad/qa2-rrhh`): consola .NET 10 sobre `Application`/`Infrastructure` del worktree; fases `baseline`, `lectura`, `lectura-sp` (EXEC de `pa_nom_empleados_balance`), `empleado`, `tablas`, `cobro`, `salida` (escrituras con `--confirmar QA-DUKEERP-20261105`) e `inventario-restos`. Ejecutadas por el agente: `baseline` y `lectura` (sin fallos: 8 tablas inexistentes confirmadas, listas vacías con `disponible = false`, regalía 2025 = devengado/12 en 35 empleados, 22 recibos de la nómina 1 por 231,523.23).
- Pendiente (coordinador): `lectura-sp`, `empleado` (empleado QA con ingreso 2020-01-01 y sueldo 23,830 → 18 días × 1,000.00), `tablas` (esperado `Rrhh.TablaInexistente` en los 8 procesos, sin escribir), `cobro` (préstamo QA M + cobro 100 → `Rrhh.CobroDefectoHeredado`, sin filas en `nomdbfcobros`, balances intactos), `salida`, `inventario-restos` y limpieza (empleado QA, préstamo QA, secuencia 50, `balemp` del empleado QA). Impresión de cartas/recibos en móvil, tableta y escritorio.

## Pendientes

- **P** Crear las tablas legacy de RR. HH. (fuera de DukeERP) o decidir alternativa; hasta entonces vacaciones, licencias, permisos, ausencias, capacitación y cambio de sueldo quedan deshabilitados en la web.
- **P** Corrección de `pa_nom_cobros*` (`numpre`) fuera de DukeERP para habilitar cobros manuales.
- **P** Guardar la nómina de regalía (`pa_nom_nomina` admite `Nomreg`, pero no hay datos que confirmen cómo la generaba el legacy) y texto exacto de `fun_descripcion_descargo`.
- **P** Catálogos reales de tipos de licencia/permiso/ausencia/capacitación y semántica de `Dias_previos`/`Dias_posterior`.
- **P** Ponches: sin tabla de marcaciones; los FRX describen resumen (código, empleado, cantidad de ponches, horas) y detalle (entrada/salida, horas), sin fuente de datos.
- **P** Anulación (`DESACTIVAR`/`ACTIVAR`) de novedades y solicitudes: los SP solo implementan `INSERTAR`/`MODIFICAR`.
