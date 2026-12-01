# Reportes FRX de Cuentas por pagar, Bancos y Caja chica — cobertura completa (ola 3)

Estado: implementado; QA real de solo lectura ejecutada contra `duke` local (2026-11-05). Depende de: [cxp-bancos-spec.md](cxp-bancos-spec.md) (reportes de la ola 1, `ReporteTabular`), proceso 72 de caja chica (`CajaChicaController`).

Etiquetas: **[C]** confirmada (FRX, definición SQL o datos), **[I]** inferida, **[P]** pendiente.

## Objetivo y alcance

Cerrar la brecha FRX por FRX de `C:\Sistema_SPS\Reports\PorPagar` (32), `\Bancos` (10) y `\CajaChica` (9). Cada FRX se leyó con `dbfread` (`EXPR`, `OBJTYPE`, bandas de grupo, variables `TOTALTYPE/RESETTOTAL`, condiciones «print when») y se comparó con el reporte web existente. Los reportes son de solo lectura; no se modificó la base de datos.

Resultado: **17 COMPLETO, 9 AJUSTADO, 23 NUEVO, 2 NO APLICA** (51).

## Contrato común

`ReporteTabular` (ola 1) se amplía sin romper clientes:

- `formato`: nombre del FRX que reproduce (trazabilidad; también nombra el CSV).
- `pie` en el reporte y en cada grupo: líneas `{ etiqueta, valor, tipo }` (`moneda` | `porcentaje`) para bandas *summary/group footer* que no son la suma de una columna (porcentajes de antigüedad, «Bal. anterior / Más créditos / Menos débitos / Balance», «Más facturas / Menos pagos…»).
- `ReporteFiltro` añade `orden` (suplidores: `codigo` | `nombre`) y `numero` (documento único: factura CxP, gasto menor, nota de caja chica).
- Cálculos puros en `Application/Modules/CxpReportes/ReportesFrx.cs` (porcentajes, acumulados, pies, totales por tipo de gasto, resumen por cuenta).
- Las filas anuladas se muestran tachadas y no suman (`IIf(Nulo=0, …)` de los FRX). Excepción documentada: `cajrepgastos001/002` suman `totreg` sin condición de nulo en el FRX; la web aplica la misma regla que el resto (no suman) [I].

## Tabla de correspondencia

### PorPagar (32)

| FRX | Fuente SQL | Endpoint / formato web | Estado | Nota |
|---|---|---|---|---|
| cxprepsuplidores001 | `cxpdbfsuplidor` | `GET api/cxp/reports/suppliers?modo=listado&orden=` | AJUSTADO | Formato propio: Código, Nombre, Dirección, Teléfono; cantidad de suplidores. Orden código/nombre separado del formato. |
| cxprepsuplidores002 | `cxpdbfsuplidor` | `suppliers?modo=datos` (por defecto) | AJUSTADO | Columnas exactas del FRX (+RNC, Gasto); se quitaron Tipo y Balance, que no están en el FRX. |
| cxprepsuplidores003 | `cxpdbfsuplidor` + `cxpdbftipos` + `Duke_Comun.dbo.cxcdbfcondiciones/cxcdbfciudades` (como `VIEW_cxp_suplidores`) | `suppliers?modo=plantilla` | NUEVO | Ficha: RNC, dirección + ciudad, tel., cel., fax, condición, `balsup`, tipo, representante. `balsup` tal cual (puede estar afectado por D2). |
| CXPREPREGISTROS001 | `cxpdbfregistros` (+ suplidor, gasto) | `invoice-records?modo=detalle` | COMPLETO | Monto = totreg − totitb, ITBIS, retenciones, neto; «TOTALES POR TIPO DE GASTO» en el resumen. |
| cxprepregistros001_02 | idem | `invoice-records?modo=detalle` | COMPLETO | Mismo diseño con Referencia (la web la incluye siempre). `formato` = `cxprepregistros001_02`. |
| cxprepregistros002 | — | — | NO APLICA | Usa `TipGas`, `MonItb`, `MonReg`: no existen en ninguna tabla ni vista de `duke`/`duke2` (`INFORMATION_SCHEMA.COLUMNS`). FRX de 2008 (versión DBF). Cubierto por CXPREPREGISTROS001. |
| cxprepregistros003 | — | — | NO APLICA | Mismo diseño y expresiones que cxprepregistros002 (mismos campos inexistentes). |
| cxprepantigueda001 | `pro_cxp_balance_Fecha` | `pending?modo=antiguedad` | AJUSTADO | Añadidos código y la fila de porcentajes `round(tramo / total × 100, 2)` + «100 %» (`pie`). |
| cxprepantigueda002 | `pro_cxp_balance_Fecha` | `pending?modo=estado` | NUEVO | «Estado de cuentas»: Documento, Referencia, Fecha, Fecha venc., NCF, Monto y Balance con total general de ambos. |
| cxprepbalancefecha001 | `pro_cxp_balance_Fecha` | `pending?modo=resumen` | COMPLETO | Código, suplidor, facturas, balance. |
| cxprepbalancefecha002 | `pro_cxp_balance_Fecha` | `pending?modo=detalle` | AJUSTADO | Añadida la columna «Días» = `IIf(Dias>0,Dias,0)` con `dias = DATEDIFF(day, fecreg, @AlaFecha)` [C]. |
| cxprepbalancefecha003 | `pro_cxp_balance_Fecha` | `pending?modo=antiguedad` | COMPLETO | Tramos `Dias<16`, 16–30, 31–45, 46–60, 61–90, >90 [C]. |
| cxprepcxp001 | `pro_cxp_balance_Fecha` | `pending?modo=detalle&desde=` | AJUSTADO | El FRX imprime «Desde … Hasta …»: fecha inicial opcional filtra la fecha de la factura [I]; «Días venc.» = corte − vencimiento [I]. |
| cxprepcxp002 | `pro_cxp_balance_Fecha` | `pending?modo=antiguedad&desde=` | AJUSTADO | Igual que 001 con antigüedad (nombre + teléfono). |
| cxprepcxp003 | `pro_cxp_balance_Fecha` | `pending?modo=resumen` | COMPLETO | Código, suplidor, teléfono, facturas, balance. |
| cxprepcxp004 | `pro_cxp_balance_Fecha` | `pending?modo=resumen` | COMPLETO | Versión texto de cxprepcxp003. |
| cxprepdebcre001 | `cxpdbfdebcre` | `notes?modo=listado&tipo=` | COMPLETO | Título por tipo (débito/crédito), Importe, Itbis, Monto sin nulos. |
| cxprepdebcre002 | `cxpdbfdebcre` + `cxpdbfdetdebcre` + `cxpdbfregistros` | `notes?modo=detallado` | COMPLETO | Factura y NCF modificado. |
| cxprepEGRESOS001 | `cxpdbfegresos` | `expenses?modo=egresos` | COMPLETO | Columna Tipo adicional. |
| cxprepestado001 | `cxpdbfregistros`, `cxpdbfpagos`, `cxpdbfdebcre`, `cxpdbfpagos_depositos` | `statement?suplidor=` | AJUSTADO | Pie «Bal. anterior / Más créditos / Menos débitos / Balance» por suplidor. |
| cxprephistorialsuplidor001 | idem estado | `GET api/cxp/reports/supplier-history?modo=estado` | NUEVO | Mismo cálculo que cxprepestado001. Sus rótulos «Más Débitos / Menos Créditos» son los de CxC y contradicen el cálculo; se usa la semántica de cxprepestado001 [I]. |
| cxprephistorialsuplidor002 | `pro_cxp_balance_Fecha` | `supplier-history?modo=pendientes` | NUEVO | Fecha, Documento, Referencia, Vence, Días venc., Monto, Pendiente y «Total» = acumulado del pendiente [I]. |
| cxprephistorialsuplidor003 | `cxpdbfpagos` | `supplier-history?modo=pagos` | NUEVO | Pagos del suplidor sin columna Suplidor (va en el encabezado). |
| cxprephistorialsuplidor004 | `cxpdbfregistros` | `supplier-history?modo=registros` | NUEVO | Fecha, Documento, Referencia, NCF, Nota, Total. `notreg` no existe: Nota = `notre1 + notre2 + notre3` [I]. |
| cxprepmenores001 | `cxpdbfmenores` + `cxpdbfgastos` (`view_cxp_menores`) | `GET api/cxp/reports/minor-expenses?modo=listado` | NUEVO | Tabla vacía en duke/duke2 (el legacy vigente usa `cajdbf*`); operativo igualmente. |
| cxprepmenores01 | `cxpdbfmenores` + `cxpdbfdetmenores` (`view_cxp_Detalle_menores`) | `minor-expenses?modo=comprobante&numero=` | NUEVO | Comprobante: líneas cuenta/descripción/monto, observación, total, usuario (`nomdbfempleados.nomusu`). |
| cxprepmovimientos001 | `cxpdbfregistros` + `cxpdbfdetpagos` + `cxpdbfdetdebcre` + `cxpdbfdetpagos_depositos` | `GET api/cxp/reports/invoice-movements?numero=` | NUEVO | Factura (crédito), pagos (`monpag` bruto), notas y aplicaciones (débito); acumulado = Σ(crédito − débito) activos. QA: acumulado final = `balreg` de la factura. |
| cxprepmovimientos_suplidor001 | `pa_cxp_movimientos_suplidor` (tal cual) | `GET api/cxp/reports/supplier-movements` | NUEVO | Pie «Bal. anterior, Más facturas, Menos pagos, Más notas crédito, Menos notas de débito, Balance»; balance anterior = mismo SP hasta el día anterior [I]; «Balance con anterior» adicional [I]. Rótulos Débito/Crédito cruzados como en el FRX. |
| cxpreppagoadelantado001 | `cxpdbfegresos` (`tipreg = 1`) | `expenses?modo=adelantos` | NUEVO | Documento, Fecha, Referencia, Suplidor, Monto, Balance. Sin datos en duke (4 egresos tipreg 0). |
| cxpreppagos001 | `cxpdbfpagos` | `payments?modo=listado` | COMPLETO | Importe = totpag + totdes + retenciones. |
| cxpreppagos002 | `cxpdbfpagos` + `cxpdbfdetpagos` + `bandbfregistros/cuentas/bancos` | `payments?modo=detallado` | AJUSTADO | Encabezado de pago: «Con cheque No · Cta No · Banco» si totche + tottra > 0, «Pago en efectivo» si totefe > 0, y la nota. |
| cxpreppagos003 | `cxpdbfpagos` | `payments?modo=suplidor` | COMPLETO | Grupo suplidor con RNC, dirección y teléfono. |

### Bancos (10)

| FRX | Fuente SQL | Endpoint / formato web | Estado | Nota |
|---|---|---|---|---|
| banrepCHEQUES001 | `bandbfregistros` (codtip 1) | `GET api/banks/reports/checks?modo=listado` | COMPLETO | |
| banrepcheques002 | idem + cuentas/bancos | `checks?modo=cuenta` | COMPLETO | Grupo «numcue Cta. -> cuecon» y banco. |
| banrepcheques003 | idem | `checks?modo=conceptos` | NUEVO | Concepto = notre1 + notre2 + notre3, por cuenta. |
| banrepregistros001 | `bandbfregistros` + `bandbftipos` + `bandbfcuentas` | `movements?modo=detalle` | COMPLETO | Balance anterior + acumulado (regla [I] de la ola 1). |
| banrepregistros002 | idem | `movements?modo=ncf` | AJUSTADO | Formato propio «por NCF» (Fecha, Registro, Descripción, NCF, Tipo, Débito, Crédito, Acumulado). No filtra por NCF (el FRX no lo hace) [C]. |
| banrepregistros003 | idem | `movements?modo=resumen` | COMPLETO | Totales por tipo dentro de cada cuenta. |
| banrepregistros004 | idem | `movements?modo=cuentas` | NUEVO | Cuenta, Bal. anterior, Débitos, Créditos, Balance = anterior + débitos − créditos [I]. |
| banrepregistros005 | idem | `movements?modo=detalle` | COMPLETO | Mismo contenido que 001 (columna CK). |
| banrepsolicitud001 | `bandbfsolicitud` + cuentas | `check-requests?modo=listado` | COMPLETO | |
| banrepsolicitud002 | idem + bancos | `check-requests?modo=cuenta` | NUEVO | Grupo por cuenta (número + banco), total y cantidad por cuenta y general. |

### CajaChica (9) — `api/petty-cash/reports/*`, permiso 72

| FRX | Fuente SQL | Endpoint / formato web | Estado | Nota |
|---|---|---|---|---|
| cajrepgastos001 | `View_cajdbfgastos` | `expenses?modo=listado` | NUEVO | Registro, Fecha, Beneficiario, Concepto, Total. |
| cajrepgastos002 | `View_cajdbfgastos` | `expenses?modo=detallado` | NUEVO | + Referencia, NCF, Cuenta. |
| cajrepregistros001 | `view_cajdbfregistros` | `invoices?modo=listado` | NUEVO | Fecha, Número, Cuenta, NCF, Proveedor, Subtotal (monimp), ITBIS, Total. |
| cajrepregistros002 | `view_cajdbfregistros` | `invoices?modo=detallado` | NUEVO | Monto = totreg − totitb; totales por tipo de gasto. |
| cajrepregistros003 | `view_cajdbfregistros` | `invoices?modo=retenciones` | NUEVO | Monto (monimp), ITBIS, Ret. ISR, Ret. ITBIS, Total; totales por tipo de gasto. |
| cajrepregistros004 | `view_cajdbfregistros` + `View_cajdbfgastos` | `invoices?modo=gastos` | NUEVO | Gastos procesados en cada factura de caja chica. `cajdbfdetregistros` (que inserta `pa_caj_procesar_gastos_menores`) no existe; vínculo por NCF, que el SP copia a `cajdbfgastos.ncfreg` [I]. |
| cajreprEPOSICION001 | `View_caj_reposicion` | `replenishments?modo=listado` | NUEVO | Número (5 dígitos), Fecha, Banco, Cuenta, Cheque, Total. |
| cajreprEPOSICION002 | `View_caj_reposicion` + `cajdbfdetreposicion` + suplidor | `replenishments?modo=detallado` | NUEVO | Encabezado de reposición (cheque, cuenta, banco); Registro, Fecha, NCF, Suplidor, Monto. |
| cajrepdebcre01 | `View_caj_detalle_debcre` + `cajdbfregistros` + `nomdbfempleados` | `credit-notes?numero=` o por rango | NUEVO | Una nota por grupo: encabezado (registro, fecha/hora, NCF, referencia, suplidor, concepto, usuario) y la factura afectada (balance actual, importe, itbis, total). Sin el bloque `_Codificacion` (codificación contable) [P]. |

Todas las tablas `cajdbf*`, `cxpdbfmenores` y `cxpdbfdetmenores` tienen 0 filas en `duke` y `duke2`: los reportes se validaron compilando y ejecutando su SQL (0 filas).

## Reglas

- [C] Antigüedad: `dias = DATEDIFF(day, fecreg, @AlaFecha)` (`pro_cxp_balance_Fecha`); tramos de los FRX; los días negativos caen en el primer tramo y se muestran como 0.
- [C] Porcentajes de antigüedad (cxprepantigueda001): `round(tramo / total × 100, 2)`; con total 0 la web muestra 0 (el FRX dividiría entre cero).
- [C] Estado de cuenta: facturas y notas de crédito suman; pagos, notas de débito y aplicaciones restan (semántica de `pa_cxp_debcre`, D5 de la ola 1).
- [C] `pa_cxp_movimientos_suplidor` invierte esa semántica para notas (tipreg 1 = «NOTA DE CREDITO» crédito); el reporte cxprepmovimientos_suplidor001 lo usa tal cual (paridad). Por eso su «Bal. anterior» difiere del estado de cuenta cuando hay notas.
- [I] Balance anterior de movimientos por suplidor: el mismo SP sin fecha inicial y hasta el día anterior a «Desde», Σ(crédito − débito) por suplidor; el subtítulo muestra además Σ balreg (equivalente a `balregant`).
- [I] Balance de banrepregistros004 = anterior + débitos − créditos activos (el FRX imprime la suma de la variable «Balanceo»).

## Defectos heredados

- **D7** `pa_cxp_movimientos_suplidor` filtra el tipo de suplidor con `sup.codtip >= @codtip` (no `=`). Se llama tal cual.
- **D8** Rótulos del FRX cxprepmovimientos_suplidor001 cruzados: bajo «Crédito» imprime el campo `debito` y bajo «Débito» el campo `credito`. La web replica el diseño (clave `debito` con título «Crédito»).
- **D9** `pa_caj_procesar_gastos_menores` inserta en `cajdbfdetregistros`, tabla inexistente en duke/duke2: el proceso fallaría; el reporte 004 usa el NCF como vínculo.
- **D10** cxprephistorialsuplidor001 usa rótulos de CxC («Más Débitos / Menos Créditos»).

## Pantallas y menú

- `/cuentas-x-pagar/reportes`: nuevos «Historial de suplidor», «Movimientos por suplidor», «Movimientos por factura» y formatos nuevos (plantilla de suplidores, estado de cuentas 002, pagos adelantados); selector de formato con el FRX entre paréntesis, orden de suplidores, fecha inicial opcional en pendientes, número de factura.
- `/bancos/reportes`: formatos «Por NCF», «Resumen por cuenta», «Por cuentas» (solicitudes) y «Cheques y conceptos».
- `/caja-chica/reportes` (nuevo, permiso 72; menú «Reportes de caja chica» junto a «Caja chica»): gastos, registros de facturas, reposiciones, notas de crédito y gastos menores (CxP).
- Vista previa, impresión (`window.print`) con pies de grupo/reporte y «Formato legacy: …», CSV con líneas de pie.

## Contratos API nuevos

`GET api/cxp/reports/supplier-history` (74; alternativos 119, 79, 80), `supplier-movements` (74; 119), `invoice-movements` (74; 79), `minor-expenses` (72); `GET api/petty-cash/reports/expenses|invoices|replenishments|credit-notes` (72). Errores `ProblemDetails` (400 validación de rango/suplidor/número).

## QA

- Automático: `CxpBancosCajaReportesFrxTests` (porcentajes, acumulados, pies, resumen por cuenta, totales por gasto, rutas y permisos, enlace de `numero`/`incluirNulos`, 401/403 sin SQL) y `modules/cxpBancos/reportesDefiniciones.test.ts` (cobertura FRX, validaciones, filtros enviados, contrato con `pie`/`formato`, CSV).
- Real (solo lectura, arnés `scratchpad/qa3-cxpbancaja`, duke local, 2026-01-01 a 2026-06-30): 45 ejecuciones (todos los endpoints y formatos) sin error; cuadres contra SQL independiente: registros neto 31 094 960.91 (= Σ totales por gasto), pagos neto 21 397 667.24, cheques 21 015 561.84, débitos/créditos bancarios, historial de registros del suplidor 8 (2 849 478.85), movimientos por suplidor «Más facturas»/«Menos pagos», Σ % antigüedad = 100, pie del estado = acumulado final, acumulado de la factura G000010545 = su `balreg`.

## Pendientes

- [P] Bloque de codificación contable (`_Codificacion`) de cajrepdebcre01 y firmas «Realizado/Revisado por» de cxprepmenores01 (solo impresión).
- [P] Validar con usuarios los formatos [I] (fecha inicial de cxprepcxp00x, «Total» de historial 002, balance anterior de movimientos por suplidor) y los reportes de caja chica cuando existan datos.
