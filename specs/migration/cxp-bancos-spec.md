# Cuentas por pagar y Bancos — migración de procesos y reportes

Estado: implementado (pendiente QA real con base de datos). Fecha: 2026-11-05. Depende de: SPEC de CxP existente, `RequireAccess` con `AlternativeCodes`, `pa_con_registros`.

Etiquetas: **[C]** confirmada (definición SQL o datos históricos), **[I]** inferida, **[P]** pendiente.

## Objetivo y alcance

Sustituir las escrituras directas de CxP y Bancos por los procedimientos legacy, conectar la web y agregar los reportes del menú legacy.

| Código | Proceso | Estado |
|---|---|---|
| 68 | Registro de facturas (crear/modificar/cancelar) | Completo |
| 69 / 80 | Pagos de facturas (proceso, consulta, cancelación) | Completo; pagos adelantados y aplicación solo API |
| 70 / 81 | Notas de débito/crédito (crear, cancelar, consulta gated 81) | Completo |
| 71 / 82 | Recibos de egresos (crear/modificar/cancelar) | Completo (web existente adaptada) |
| 72 | Gastos menores (caja chica) | Gate 72; cancelación con bloqueo; usuario de la sesión |
| 119, 73–76 | Reportes CxP (suplidores, registros, pendientes/antigüedad/balance a fecha, estado de cuenta, pagos, notas, egresos) | Completo (formato tabular) |
| 425 | Movimientos bancarios vía `pa_ban_registros` | Completo |
| 426 | Solicitud de cheques | Crear/cancelar; aprobación no existe en legacy [C] |
| 427 | Emisión de cheques + `bandbfchequesConceptos` | Completo |
| 428 | Conciliación bancaria (`pa_ban_conciliacion`) | Completo |
| 429, 451, 452 | Reportes de bancos | Completo |
| 401 | Etiqueta web «Tipos de movimientos» | Corregida |
| 400 | Balance inicial | Ya editable por `PUT api/banks/accounts/{id}` (`balini`, `fecini`) [C]; la conciliación lo reemplaza |

Fuera de alcance: permisos 66/67 y catálogos (gastos, conceptos, retenciones) — otro agente. Compras (`api/cxp/compras*`) sin cambios.

## Procedimientos usados y XML

Los procedimientos manejan su propia transacción y pueden emitir varios conjuntos de resultados (los anidados `pa_con_registros`/`pa_ban_registros` también hacen `SELECT`). `LegacyProcedure` lee todos y usa el último; el primer `cErrorMessage` encontrado es el error. En los XML anidados se envía `Retorno = 0`.

| Proceso | Procedimiento | Notas |
|---|---|---|
| Registro de facturas | `pa_cxp_registros_facturas(@cDetalle_xml, @Contabilidad_xml)` | Secuencia 40 (letra H). Informal/exterior generan NCF (`pa_gen_genera_secuencia_ncf`). `DetalleCompra/Numfac` marca compras. |
| Cancelar registro | `pa_cxp_registros_cancelacion(@Numreg,@Notcan,@Feccan,@Usucan,@Sucursal)` | Ver defecto D1. |
| Pago | `pa_cxp_pagos(@cDetalle_xml,@Banco_xml,@Contabilidad_xml)` | Secuencia 41. Con `Codcue>0` llama `pa_ban_registros`. |
| Pago adelantado | `pa_cxp_pagos_adelantados` | Egreso `tipreg=1` con balance. |
| Aplicar adelantos | `pa_cxp_aplicar_depositos` | Se prefiere sobre `pa_cxp_pagos_depositos` (defecto D4). |
| Nota déb/créd | `pa_cxp_debcre` | Secuencias 42/43. Defecto D2. |
| Egreso | `pa_cxp_egresos(@cDetalle_xml,@Contabilidad_xml,@Numero_egreso OUTPUT)` | Secuencia 44; el cliente no envía número. |
| Solicitud de cheque | `pa_ban_solicitud_cheques_cxp` (con facturas, tipsol 1) / `_egresos` (tipsol 2) | Secuencia 60; pre-codificación en `bandbfcodificar` vía `pa_ban_codificacion_contable`. |
| Movimiento/cheque | `pa_ban_registros(@cDetalle_xml,@Contabilidad_xml,@Numreg OUT,@Numche OUT,@Numero_entrada OUT)` | Tipo 1 numera con `bandbfcuentas.ultche`. |
| Conciliación | `pa_ban_conciliacion(@cDetalle_xml)` | Actualiza `estreg`, nulos a 'C' y `balini/fecini`. |
| Reporte 74 | `pro_cxp_balance_Fecha` | Balance por factura a la fecha de corte (lectura). |

Escrituras sin procedimiento (transacción Dapper + `sp_getapplock`): cancelación de pagos, notas, egresos, solicitudes, movimientos bancarios y gastos de caja chica; inserción de `bandbfchequesConceptos`.

## Reglas

- [C] `Totreg` = suma de los 12 importes 606; `Totitb` = ITBIS servicios + bienes; `Monexe` = exento (562/562 registros tipreg 2 desde 2025). `Balreg = Totreg` al insertar. `Tipreg = 2`, `Codisr = Coditb = 1` en registros nuevos [I].
- [C] Fecha del registro ≤ hoy + 10 días (SP). NCF con formato B+10 o E+12 [I, mejora]; no se permite NCF duplicado activo del mismo suplidor [I, mejora].
- [C] Pago: detalle `Monpag` bruto rebaja `balreg`; `Totpag` = Σmonpag − Σdescuentos − Σretenciones (349 pagos con descuento); `Efe+Che+Tar+Tra = Totpag` (SP). Pago no futuro. Una sola forma bancaria (cheque o transferencia) por pago [I: el pago guarda un solo numreg/numche].
- [I] Concepto bancario: «Saldo Fac. X» si se liquida, «Abono Fac. X Por Y» si es parcial (muestras de `bandbfregistros.notre1`).
- [C] Asiento opcional: la mayoría de registros no tienen `codtra`; los asientos FT/CK existentes debitan ITBIS (213.01.01) y gasto del suplidor, acreditan `cxpdbfsuplidor.cuecon`; los CK debitan suplidor y acreditan la cuenta contable del banco. La web sugiere y el usuario ajusta; la API exige cuadre y que los débitos igualen el importe del documento.
- [C] Nota tipo 1 (débito) rebaja balance; tipo 2 (crédito) lo aumenta (`pa_cxp_debcre`, `pro_cxp_balance_Fecha`).
- [I] Cancelación de pago: `nulo=1`, se restituye `balreg`, se recalcula `balsup` y se audita (módulo 3, «PAGOS DE FACTURAS»), igual que los 2 casos de `gendbfauditoria_cancelacion`; el movimiento bancario y su entrada contable quedan activos (evidencia I000002104/I000002123) y se cancelan desde Bancos.
- [I] Cancelación de nota: réplica de `pa_cxc_debcre_cancelacion` (revierte balance, anula `condbfregistros`, audita «DEBITO/CREDITO CXP»). Una nota de crédito cuya factura ya se pagó no se cancela.
- [I] Cancelación de movimiento bancario: `nulo=1` con fecha/motivo/usuario, anula su entrada contable y libera la solicitud asociada; prohibida si está conciliado (`fun_ban_verificar_es_conciliado` o `estreg='C'`) o el periodo contable está cerrado.
- [C] `bandbftipos.funtip`: 1 = entrada (débito), 2 = salida (crédito).
- [C] Conciliación: `Totcon = BalAnt + Σdébitos conciliados − Σcréditos conciliados` (numcon 1: 2,327,306.41 + 5,439,588.89 − 4,865,744.36 = 2,901,150.94). La fecha debe ser posterior a `fecini`. Las líneas no marcadas quedan 'T'.
- [I] Balance anterior del reporte 429 = `balini` + movimientos activos no conciliados anteriores a la fecha inicial.
- [I] `bandbfchequesConceptos`: hasta 3 líneas de ≤100 caracteres, monto 0 (2,185 cheques).
- [I] Caja chica (72): `cxpdbfmenores` está vacía y sin procedimiento; el legacy vigente usa `cajdbf*`/`pa_caj_*` y la carpeta `Reports\CajaChica`. Cancelación de gasto: `nulo=1` solo si no fue procesado (sin `ncfreg`).
- [P] Módulo de auditoría para Bancos (no hay `idmodulo` conocido): las cancelaciones bancarias no se auditan.
- [P] Proceso de gastos menores a registro con NCF (`pa_caj_procesar_gastos_menores`) no expuesto.

## Defectos heredados (se llaman tal cual)

- **D1** `pa_cxp_registros_cancelacion` lee fecha, `codtra` y balance de `cxcdbfregistros` (CxC). Para números CxP sin homónimo en CxC el estado del periodo resulta −1 y responde «El periodo contable no existe»: la cancelación de registros queda bloqueada por el procedimiento. La API prevalida contra `cxpdbfregistros` (existencia, nulo, balance = total, periodo). **Requiere decisión del usuario.**
- **D2** `pa_cxp_debcre` con moneda 1 sobrescribe `cxpdbfsuplidor.balsup` con ±Totreg (parte de 0).
- **D3** `pa_cxp_egresos` declara el concepto como `varchar(20)` para validación y `Concepto2` del asiento (trunca); la columna recibe el texto completo. En MODIFICAR fija `Codsup=0`, `Balreg=0`.
- **D4** `pa_cxp_pagos_depositos` llama `pa_con_registros` sin `@cproceso/@Fecha/...`; por eso la aplicación de adelantos usa `pa_cxp_aplicar_depositos`.
- **D5** `pa_cxp_movimientos_suplidor` rotula tipreg 1 como «NOTA DE CREDITO» (contrario a `pa_cxp_debcre`); el estado de cuenta web usa la semántica de `pa_cxp_debcre`.
- **D6** `CajaChicaQueries.CrearReposicionAsync` leía el primer conjunto de resultados (podía ser el de `pa_con_registros`); ahora lee el último.

## Contratos API

`api/cxp/procesos` (CxpProcessesController): `GET contexto`, `GET cuentas-contables?search`, `GET suplidores/{id}`, `GET suplidores/{id}/facturas-pendientes|facturas|adelantos`, `GET/PUT registros/{n}`, `POST registros`, `POST registros/{n}/cancel`, `GET pagos`, `GET pagos/{n}`, `POST pagos`, `POST pagos/{n}/cancel`, `POST pagos-adelantados`, `POST pagos-adelantados/aplicaciones`, `POST notas`, `POST notas/{n}/cancel`, `POST egresos`, `PUT egresos/{n}`, `POST egresos/{n}/cancel`.

`api/banks/procesos` (BankProcessesController): `POST movimientos` (tipos ≠ 1), `PUT movimientos/{n}`, `POST movimientos/{n}/cancel`, `POST cheques`, `POST solicitudes`, `PUT solicitudes/{n}`, `POST solicitudes/{n}/cancel`, `GET conciliacion/preparar?cuenta&fecha`, `POST conciliacion`.

Reportes (`ReporteTabular`: columnas, grupos con totales, total general, resumen; filas nulas con `_nulo`): `api/cxp/reports/suppliers|invoice-records|pending|statement|payments|notes|expenses`, `api/banks/reports/movements|check-requests|checks`.

Escrituras devuelven `201/200` con `{ numero, numeroEntrada?, registroBanco?, advertencia? }`; errores `ProblemDetails` (400 validación/SP, 404, 409 conflicto/cancelado/conciliado/bloqueo ocupado). El usuario siempre sale del claim de sesión.

Rutas eliminadas (escritura directa): `POST/PUT/DELETE api/cxp/registros`, `api/cxp/egresos`, `api/cxp/facturas`, `POST/PUT/DELETE api/banks/registers`.

Permisos: 68–72, 425–428 por capacidad; consultas 79–82 con alternativos de su proceso; 81 para notas; 476 para solicitudes; reportes 119, 73–76, 82, 429, 451, 452.

## Pantallas

- CxP (`/cuentas-x-pagar`): pestañas Pagos (nuevo formulario 69 con facturas pendientes, saldar, descuentos/retenciones, forma de pago, cuenta bancaria, concepto sugerido y asiento opcional), Historial de pagos (80, detalle y cancelación), Registro de facturas (nuevo/modificar/cancelar 68), Notas (alta 70 + cancelación), Pagos adelantados (consulta existente).
- Egresos (`/cuentas-x-pagar/egresos`): formulario existente adaptado a `pa_cxp_egresos`; número de solo lectura.
- Bancos: Movimientos (diálogo 425 + cancelación con motivo), «Nueva solicitud» (426), «Emitir cheque» (427), «Conciliar» (428); etiqueta «Tipos de movimientos».
- Reportes: `/cuentas-x-pagar/reportes`, `/bancos/reportes` (filtros, formatos, impresión y CSV).

## QA

Automático (sin BD): `CxpBancosProcesosTests` (reglas, nodos XML exigidos por cada SP, interpretación de resultados, reportes, rutas/permisos, HTTP con dobles y usuario de sesión) y `modules/cxpBancos/cxpBancos.test.ts`.

Pendiente QA real (coordinador): registro FT con y sin asiento; registro informal (NCF generado); modificación con pagos; cancelación (D1); pago con cheque (número y conceptos), transferencia y efectivo; cancelación de pago; nota débito/crédito y cancelación; egreso y modificación; solicitud CxP/egreso; cheque desde solicitud; conciliación; reportes contra FRX.
