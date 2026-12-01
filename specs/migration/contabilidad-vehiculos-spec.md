# Contabilidad pendiente, vehículos y matriz final (ola 2)

Fecha: 2026-11-05. Estado: implementado en API y web con pruebas de dobles; lecturas validadas contra `.`/duke con el arnés `qa2-contabilidad-vehiculos`; **escrituras reales (633) no ejecutadas** (las ejecuta el coordinador). Antecedentes: [contabilidad-fiscal-spec.md](contabilidad-fiscal-spec.md) y su [QA real](qa/contabilidad-fiscal-qa-real-20261105.md), [SPEC 15](../15-vehiculos-taller.md).

Etiquetas: **[C]** confirmada (SQL, datos o FRX), **[I]** inferida, **[P]** pendiente.

## 1. 633 Pase a contabilidad

### Evidencia (solo SELECT / OBJECT_DEFINITION)

- Los 32 procedimientos que llaman `pa_con_registros` (ventas, devoluciones, compras, CxC, CxP, bancos, caja, nómina, depreciación) **no arman el asiento**: reciben `@Contabilidad_xml` ya construido por el cliente FoxPro y lo pasan tal cual [C]. Ningún objeto SQL contiene reglas de cuentas.
- `invdbfconfiguracioncuentas` solo tiene una fila «GENERAL» con cuentas en blanco [C]; la configuración real del pase es **`invdbfcuentas`** (número → cuenta: 10 caja, 20/21 ITBIS, 30 CxC, 50 CxP, 60/70 ventas contado/crédito, 80/81/82 devoluciones/descuentos/voucher, 99 compras, 100 flete, 101 descuento en compras…) [C].
- Asientos «PASE ... DEL DIA» en duke: 527 VE, 480 CP, 220 IG, 30 DV; `refreg` vacío, NCF vacío, usuario 34 [C]. Los documentos apuntan al asiento por `codtra` (66 014 ventas, 1 457 compras, 720 cobros, 30 devoluciones), **todos con la misma fecha que el asiento** y un asiento por clase y día; en solo 2–4 días quedaron documentos del día sin enlazar [C].
- El resto de tipos (CK, DP, TR, CB, FT, EG, ND, NC, OI, CD, IG/DV por documento) se registran con el documento en su propio SP, no por pase (0 asientos «PASE») [C].

### Reglas (un asiento por clase y día; renglones en cero se omiten y el orden se renumera, como el legacy [C])

| Clase | Renglón (config. `invdbfcuentas`) | Importe del día (documentos activos, `codtra` vacío) | Etiqueta |
| --- | --- | --- | --- |
| VE ventas (`fecfac`) | D 10 caja | Σ totfac contado (`tipfac = 0`) | C (526/527) |
| | D 81 descuentos | Σ totdes contado; Σ totdes crédito (dos renglones) | C |
| | D 30 CxC | Σ totfac crédito | C |
| | C 70 ventas crédito / C 60 ventas contado | Σ subtot crédito / contado | importe C; cuenta **I** (solo el último pase VE00000528 usa 41.01 = config. actual; los anteriores acreditaban caja/CxC) |
| | C 20 ITBIS | Σ totitb | C |
| CP compras (`fecfac`) | D 99 compras · D 21 ITBIS · D 100 flete · C 101 descuento · C 50 CxP | Σ subtot · Σ totitb · Σ totfle · Σ totdes · Σ totfac | C (474–476/476) |
| IG cobros (`feccob`) | D 10 caja · D 81 descuento · C 30 CxC | Σ (totcob − totdes) · Σ totdes · Σ totcob | C (219/220) |
| DV devoluciones (`fecdev`) | D 80 devoluciones | Σ (totdev − totitb) | importe C; cuenta **I** (pase histórico 42.01; asientos por documento recientes 42.02 = config. 80) |
| | D 20 ITBIS | Σ totitb | C |
| | C 82 voucher / C 10 caja / C 30 CxC | Σ totdev con `tipdev` 1 / 2 / 3 | C (11/16/3 pases) |

Concepto `PASE DE {VENTAS|COMPRAS|COBROS|DEVOLUCIONES} DEL DIA:dd/MM/yyyy`, tipo = clase, referencia/NCF/conceptos 2–3 vacíos [C].

**Defecto heredado conservado [C]:** el pase de cobros no separa retenciones ISR/ITBIS (122 pases con retenciones las dejaron en caja); los cobros registrados con `pa_cxc_cobros` sí las separan.

### Bloqueos explícitos

- **Clases sin regla confirmada** (409 `Accounting.PostingRuleUnconfirmed`, sin tocar SQL): CXC (registros/notas/cheques devueltos), OI, CXP (facturas/pagos/egresos/notas), BAN, CAJ, NOM, DC (devoluciones de compra) y AI (ajustes: no hay ningún asiento AI ni SP que lo arme).
- **Documentos fuera de la regla** (el día se bloquea): moneda distinta de 1; totales que no cuadran (`totfac = subtot − totdes + totitb [+ totfle]`, 100 % de los pendientes desde 2024 cuadran [C]); compras de contado (`tipfac = 0`, ninguna desde 2022 [C]) o con retenciones/recargo; devoluciones con `tipdev` fuera de 1–3.
- Cuenta configurada en blanco, repetida, inexistente, anulada o de control; tipo de transacción inexistente/anulado; período cerrado o inexistente; descuadre. Hallazgo real: **51.01 (config. 99 compras) está anulada** en el catálogo, por lo que hoy el pase de compras se bloquea hasta corregir la configuración (código 18) [C].
- Reglas inferidas: el POST exige `aceptarReglasInferidas = true` (la web pide la casilla).

### Escritura

`pa_con_registros 'INSERTAR'` tal cual (XML `Encabezado/Codusu,Retorno,Totdeb,Totcre` + `Detalle/Codcue,Mondeb,Moncre,Orden`, `Orden` entero) dentro de una transacción con `sp_getapplock` (`DukeERP:condbfregistros:write`, el mismo de 626/632) y relectura del día con `UPDLOCK, HOLDLOCK`. Luego: postcondición (1 cabecera, totales y renglones iguales al plan) y `UPDATE <tabla> SET codtra = número` con el mismo filtro de pendientes; si las filas no coinciden con la vista previa se revierte todo. Control optimista: el cliente envía documentos y total de la vista previa (409 `Accounting.PostingChanged`). El `cErrorMessage` del SP se registra en el log (evento 6331) y al usuario se le devuelve un mensaje genérico. Si el CATCH del SP revierte la transacción externa, se captura y se informa como fallo sin cambios.

## 2. Estados financieros

- `condbfestados` (1 fila «BALANZA DE COMPROBACION», 2018), `condbfdetestados` (1 renglón vacío) y `condbfresultados` (0 filas) en duke; vacías en duke2 [C]. FRX `conrepestados001` = balanza (misma lógica que 652) y `conrepestados002` = renglones `descue` + `Resultado` (calculado por FoxPro), con `negrita`, `subrayado` y `Tipo = 'Linea'` como separador; encabezado `titulo1` y «Estados desde … hasta …», «Valores en RD$» [C]. La semántica de `tipo`/`valor` (fórmulas, cuentas, signos) **no se puede deducir** [P]: no hay datos ni código.
- Implementado [I]: **Estado de resultados** (movimientos del rango; ingresos grupo 4 = créditos − débitos, costos 5 y gastos 6 = débitos − créditos; utilidad bruta y neta) y **Balance general** (saldos acumulados a la fecha; activos 1, pasivos 2, capital 3 y resultado acumulado = 4 − 5 − 6, con diferencia y aviso). Se calculan sobre la balanza 652 (mismos filtros `nulo = 0 AND estreg = 0`, cuentas control acumulando descendientes) por grupo `grucue`; las cuentas de naturaleza contraria restan. Aviso: el cierre fiscal legacy no salda las nominales, así que el resultado acumulado incluye todos los ejercicios.
- Falta para la paridad del diseño configurable: significado de `tipo`/`valor` en `condbfdetestados` y del contenido de `condbfresultados.totdeb1..24`; un diseño de ejemplo del cliente.
- Validación de lectura: utilidad neta 2025 = SQL independiente (−44 194 348.09); activos al 31-12-2025 = SQL (−535 436 557.64); diferencia del balance 0.00. Los signos negativos reflejan los datos (pases VE históricos acreditando caja/CxC).

## 3. Vehículos (SPEC 15)

- `view_veh_historial_Uso` (tal cual): productos facturados (`invdbfdetventas`) a vehículos (`invdbfventas.numpla = vehdbfvehiculos.plaveh`) con modelo/año [C]. Se agrupa por producto con número de usos y existencia.
- Historial por vehículo: facturas activas con su placa (`invdbfventas.kmscam` = km del **próximo** cambio, `tiecam` = fecha del próximo cambio, como en pre-factura/factura [C]) y sus productos (Duke_Comun).
- Alertas: última factura activa por placa (vehículo activo; placa repetida en 27 casos → código mayor [I]). Fecha de vencimiento por criterio, devuelto en cada alerta: 1) `tiecam` de la factura [C]; 2) último servicio + «Tiempo» del vehículo (código 1..6 = 1, 2, 3, 6, 8, 10 meses, 30 días por mes, igual que la pre-factura) [C]; 3) último servicio + meses del ciclo de `vehdbfcambios` elegido (o el primero activo) [I]. Sin lectura de odómetro actual no hay alerta por km [P]; se muestra el km del próximo cambio. `vehdbfvehiculos.tipcam` (1..11) no referencia `vehdbfcambios` (1 fila) y `alerta` está en 0 en todos [P].
- Lectura real: 4 162 alertas en la ventana −90/+15 días (3 886 por fecha registrada = SQL independiente; 276 por tiempo del vehículo); historial de uso modelo 66/2017 = vista (9 101 usos).

## 4. Permisos revisados

- `OrdersController` (`/api/orders`, listado de pre-facturas de `/transacciones`): -1 → **0** (sesión válida), igual que `PreInvoicesController` sobre `invdbfprefactura`; la pre-factura no tiene programa en `invdbfprogramas` [C]. Ruta web `/transacciones` → 0.
- `WhereHouseController` (almacenes de Duke_Comun): **sigue en -1**; no existe programa de almacenes en `invdbfprogramas` y habilitarlo abriría escrituras sobre datos maestros compartidos sin permiso legacy verificable (comentario en el controlador).
- Ruta web `/caja-chica`: -1 → 72 (la API ya usaba 72).
- Retenciones CxP y monedas de bancos: fuera de este grupo (otro agente).

## Contratos API

| Método y ruta | Permiso |
| --- | --- |
| `GET /api/accounting/postings/rules` | 633 Consultar |
| `GET /api/accounting/postings/preview?class=VE&date=AAAA-MM-DD` | 633 Consultar |
| `POST /api/accounting/postings` `{clase, fecha, documentosEsperados, totalEsperado, aceptarReglasInferidas}` → `{entryNumber, documents, total}` | 633 Crear |
| `GET /api/accounting/reports/income-statement?from&to&level` · `balance-sheet?asOf&level` | 652 Imprimir (alt. 653, 655) [I: sin programa propio] |
| `GET /api/vehiculos/{id}/historial?max=50` | 120 Consultar |
| `GET /api/vehiculos/historial-uso?modelId&year&departmentId` | 120 Consultar (alt. 121–123) |
| `GET /api/vehiculos/alertas?days=15&overdueDays=90&cycleId&search&page&pageSize` | 120 Consultar (alt. 125) |

Errores ProblemDetails: `Accounting.PostingRuleUnconfirmed|PostingClassUnknown|PostingBlocked|PostingChanged|PostingInferredRulesNotAccepted|PostingWriteFailed|PostingVerificationFailed|InvalidFilter`, `Vehiculos.InvalidFilter|CycleNotFound|AmbiguousIdentity`, `Vehiculo.NotFound`. DI: `ContabilidadVehiculosModuleRegistration`.

## Pantallas web

- `/contabilidad` → «Pase a contabilidad»: pendientes por día/clase, «Vista previa» (VE/CP/IG/DV) con cuentas, importes, etiqueta Confirmada/Inferida (evidencia en el título), bloqueos y notas; posteo con casillas de aceptación de reglas inferidas y confirmación, doble envío bloqueado; panel desplegable con las reglas y las clases bloqueadas.
- «Reportes contables» → «Estados financieros»; impresión en `/contabilidad/reportes/{estado-resultados|balance-general}/imprimir` (652/653/655 imprimir).
- `/vehiculos` → pestañas «Historial de uso» (búsqueda de vehículo con `SearchableSelect`, servicios y productos; productos por modelo/año) y «Alertas de cambio» (anticipación, atraso, ciclo de respaldo, búsqueda, paginación, criterio por alerta).
- Módulo `src/modules/contabilidadVehiculos`, permisos de impresión en `modules/security/routes/contabilidadVehiculos.ts`.

## QA

- Backend `ContabilidadVehiculosTests` (36 casos, sin SQL): asiento VE00000524 reproducido, omisión/renumeración, DV por `tipdev`, IG, 8 bloqueos de CP, cuenta de control, clases bloqueadas sin tocar el store, control optimista y reglas inferidas, XML del SP, sentencia de enlace, estados (signos, totales, diferencia), alertas (criterios, ventana, paginación), historial, permisos HTTP de los 7 endpoints y `/api/orders` con código 0.
- Web `contabilidadVehiculos.test.ts`: guardas de posteo, contratos Zod, filtros, rutas de impresión y permisos revisados.
- Arnés real `scratchpad/qa2-contabilidad-vehiculos` (consola .NET 10 con Application/Infrastructure de este worktree; cadena en memoria). Fases de lectura ejecutadas, sin fallos: `baseline` (ultsec VE 528 / CP 483 / IG 773 / DV 52, pendientes y config.), `reglas`, `vista-previa` (VE, CP, IG, DV: documentos y débitos = SQL independiente, cuadre), `bloqueos`, `estados`, `vehiculos`. Escrituras preparadas, **no ejecutadas**: `postear --clase X --fecha F [--aceptar-inferidas] --confirmar QA-DUKEERP-20261105` (rechazos sin escritura, posteo, cabecera/renglones/enlaces, ultsec +1, segundo pase bloqueado) y `revertir --confirmar ...` (desenlaza conservando NULL/'' originales, borra detalle y cabecera, restaura `ultsec`); `inventario-restos` compara con el baseline. Candidatos sugeridos: IG 2026-07-25 (4 cobros, sin reglas inferidas) y DV 2026-05-12 (1 devolución, regla inferida). CP queda bloqueado por la cuenta 51.01 anulada.

## Pendientes honestos

- QA real de escritura del 633 (coordinador).
- Cuentas de ventas (60/70) y devoluciones (80) del pase: inferidas de la configuración actual; confirmar con contabilidad.
- Retenciones en el pase de cobros (defecto legacy conservado).
- Diseño configurable de estados (`condbfdetestados.tipo/valor`, `condbfresultados`) [P].
- Alertas por kilometraje (sin odómetro actual), semántica de `tipcam`/`alerta` [P].
- duke2 no se validó (no tiene Vehículos; pase sin datos de prueba).
