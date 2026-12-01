# `duke` — Empresa operativa principal

> Ver [`README.md`](./README.md) para el panorama de las 3 bases y cómo regenerar este documento.
> Extraído con `sqlcmd -S . -d duke -E` (solo lectura) el 2026-09-08. 171 tablas, 124 vistas, 179 procedimientos (30 son `dt_*`, tooling de Enterprise Manager sin lógica de negocio), 5 funciones.

Es la compañía operativa con mayor volumen (2M+ líneas de detalle de venta, 531k ventas, 83k vehículos). Comparte maestros (clientes, productos, almacenes, geografía) con `duke2` a través de [`duke_comun`](./duke_comun.md) — 69 objetos de esta base referencian `duke_comun.dbo.*` por nombre de 3 partes.

## Convención de abreviaturas recurrentes

Estas columnas aparecen con el mismo significado en casi todas las tablas `*dbfregistros`/`*dbf<documento>`:

| Patrón | Significado |
|---|---|
| `cod*` / `num*` | Código/número — clave primaria o foránea (`codcli`=cliente, `codusu`=usuario, `codven`=vendedor, `codsup`=suplidor, `numreg`/`numfac`=número de documento) |
| `fec*` | Fecha (`fecreg`=fecha de registro, `fecfac`=fecha de factura, `fecven`=fecha de vencimiento) |
| `tot*` / `mon*` | Montos (`totfac`=total factura, `totitb`=total ITBIS, `moncos`=monto costo, `monimp`=monto impuesto) |
| `des*` | Descripción (`despro`=descripción de producto, `desreg`=descripción de registro) |
| `nulo` | Bandera de baja lógica (no es NULL de SQL; 1 = anulado) |
| `feccan` / `notcan` / `usucan` | Fecha / nota / usuario de **cancelación** — patrón estándar de auditoría de anulación en cada módulo transaccional |
| `codtra` | Código de transacción/terminal donde se originó el registro |
| `encf_*` | Campos de e-CF (facturación electrónica DGII): `encf_trackid`, `encf_estatus`, `encf_codigo_seguridad`, `encf_fecha_firma` |
| `sucursal` | Sucursal (agregada en columnas posteriores — muchas tablas antiguas no la tenían originalmente) |

---

## Bancos (`bandbf*`)

Cuentas bancarias, conciliación, solicitudes de cheque.

| Tabla | Filas | Propósito |
|---|---:|---|
| `bandbfbancos` | 24 | Catálogo de bancos |
| `bandbfcuentas` | 1 | Cuentas bancarias de la empresa |
| `bandbftipos` | 12 | Tipos de transacción bancaria |
| `bandbftarjetas` | 4 | Catálogo de tarjetas |
| `bandbfregistros` | 3 828 | Movimientos de cuenta (depósitos/retiros/cheques) |
| `bandbfchequesConceptos` | 2 290 | Conceptos de cheques emitidos |
| `bandbfdetconciliacion` | 104 | Detalle de conciliación bancaria |
| `bandbfconciliacion` | 1 | Cabecera de conciliación |
| `bandbfsolicitud` | 1 | Solicitudes de cheque a suplidor/CxP |
| `bandbfdetsolicitud` | 1 | Detalle de solicitud de cheque |
| `bandbfcodificar`, `bandbfdetcodificar` | 0 | Codificación contable de movimientos bancarios (sin uso) |

#### `bandbfregistros` — movimiento bancario
`numreg`, `fecreg`, `numche` (número de cheque), `codcue` (FK cuenta), `codtip` (FK tipo), `totdeb`/`totcre`, `impche` (bandera impreso), `notre1-3`, `nulo`, `codtra`, `ncfreg`/`ncfmod`, `feccan`/`notcan`/`usucan`, `estreg`, `marcar`, `regini`, `proceso`, `codusu`, `totcap`/`totint` (capital/interés si es cuota de préstamo), `cheend` (endosado), `totretisr`/`totretitb`, `sucursal`, `tipent`, `desreg`, `tasa`, `totcom`, `codsup`, `fecha_registro`.

#### `bandbfcuentas` — cuenta bancaria
`codcue`, `numcue`, `codban` (FK banco), `descue`, `dircue`, `telcue`, `gercue` (gerente), `ultche` (último cheque emitido), `balini`/`fecini` (balance inicial), `forche` (formato de cheque), `tipcue`, `nulo`, `cuecon` (cuenta contable), `codtar` (FK tarjeta), `Cuenta`, `orden`, `fornom`, `cuepri`.

#### `bandbfconciliacion` — cabecera de conciliación
`numcon`, `feccon`, `codcue`, `totcon`, `codusu`, `feccan`/`notcan`/`usucan`, `nulo`, `BalAnt`/`FecAnt` (balance/fecha anterior), `fecha_registro`, `balance_transito`, `balance_libro`, `Sucursal`.

#### `bandbfdetconciliacion` — línea conciliada
`numcon`, `numreg`, `mondeb`/`moncre`, `estreg` (conciliado/pendiente), `codtip`, `desreg`, `numche`, `nulo`.

#### `bandbfsolicitud` / `bandbfdetsolicitud` — solicitud de cheque a CxP
Cabecera: `numsol`, `fecsol`, `codsup`, `horsol`, `totsol`, `codtra`, `codusu`, `nulo`, `codcue`, `feccan`/`usucan`/`notcan`, `consol` (concepto), `Nomben` (beneficiario), `numche`, `numreg`, `totretisr`/`totretitb`, `tipsol`, `Sucursal`.
Detalle: `numsol`, `numreg`, `monpag`, `refreg`, `monretitb`, `mondes`, `monretisr`.

#### `bandbfchequesConceptos`
`numero`, `numreg`, `orden`, `fecha`, `concepto`, `monto`, `numsol`.

#### Catálogos pequeños
`bandbfbancos`(`codban`,`desban`,`rncban`,`nulo`) · `bandbftipos`(`codtip`,`destip`,`funtip`,`abrtip`,`ncftip`,`ultsec`,`vertip`,`nulo`,`cuecon`,`tipent`,`capint`,`suplidor_tarjeta`) · `bandbftarjetas`(`codtar`,`destar`,`nulo`).

### Vistas
`View_Ban_cheques`, `view_Ban_Conciliacion`, `view_ban_cuentas_Bancarias`, `view_ban_detalle_Codificar`, `view_Ban_detalle_Conciliacion`, `view_ban_Detalle_solicitud`, `view_ban_registros`, `view_ban_solicitud`.

### Procedimientos
`pa_ban_registros` (alta/edición de movimiento) · `pa_ban_conciliacion` (proceso de conciliación) · `pa_ban_codificacion_contable` (asienta a contabilidad) · `pa_ban_solicitud_cheques_cxp` / `pa_ban_solicitud_cheques_egresos` (genera solicitud de cheque desde CxP o egresos).

---

## Caja chica (`cajdbf*`)

**Sin datos en `duke`** (todas las tablas en 0 filas: `cajdbfconceptos`, `cajdbfdebcre`, `cajdbfdetreposicion`, `cajdbfgastos`, `cajdbfregistros`, `cajdbfreposicion`). El módulo existe en el esquema y tiene vistas/procedimientos completos, pero esta compañía no lo usa operativamente — verificar con el negocio antes de asumir que está fuera de alcance.

### Vistas
`View_caj_detalle_debcre`, `View_caj_reposicion`, `View_cajdbfgastos`, `view_cajdbfregistros`.

### Procedimientos
`pa_caj_registros_facturas`, `pa_caj_gastos_menores`, `pa_caj_procesar_gastos_menores`, `pa_caj_reposicion_caja_chica`, `pa_caj_movimiento_caja_chica`, `pa_caj_debcre`.

---

## Contabilidad (`condbf*`)

Libro mayor: catálogo de cuentas, períodos fiscales, asientos.

| Tabla | Filas | Propósito |
|---|---:|---|
| `condbfdetregistros` | 15 309 | Línea de asiento contable (débito/crédito por cuenta) |
| `condbfregistros` | 5 674 | Cabecera de asiento contable |
| `condbfcatalogo` | 167 | Catálogo de cuentas contables |
| `condbfperiodos` | 156 | Períodos fiscales |
| `condbftipos` | 39 | Tipos de asiento/transacción contable |
| `condbfcierre_fiscal`, `condbfdetestados`, `condbfestados`, `condbfresultados` | 0 | Cierre fiscal y estados financieros — sin uso actual |

#### `condbfcatalogo` — cuenta contable
`codcue` (PK, jerárquico), `descue`, `tipcue`, `cuecon` (cuenta consolidada padre), `natcue` (naturaleza deudora/acreedora), `grucue` (grupo), `feccue`, `nulo`, `nivcue` (nivel jerárquico), `debini`/`creini` (balances iniciales).

#### `condbfregistros` — cabecera de asiento
`numreg`, `fecreg`, `refreg`, `codtip` (FK tipo), `totdeb`/`totcre`, `conreg`/`conreg2`/`conreg3` (concepto), `nulo`, `feccan`/`notcan`/`usucan`, `codusu`, `estreg`, `ncfreg`, `notpag`, `fecha_registro`.

#### `condbfdetregistros` — línea de asiento
`numreg`, `codcue` (FK catálogo), `mondeb`/`moncre`, `orden`, `idregistro`.

#### `condbfperiodos` — período fiscal
`numper`, `Ordper`, `desper`, `fecini`/`fecfin`, `estper` (abierto/cerrado).

#### `condbftipos` — tipo de asiento
`codtip`, `destip`, `nulo`, `ultsec`, `ver`, `numord`.

### Vistas
`view_con_registros`, `view_con_detalle_registros`, `view_con_detalle_registros2`, `View_Con_Diario`.

### Procedimientos
`pa_con_registros` (alta de asiento) · `pa_con_cierre_periodo_fiscal` · `pa_con_cambiocuentas` (reclasificación masiva) · `pa_con_genera_secuencia`.

---

## Cuentas por Cobrar (`cxcdbf*`)

El módulo más grande junto con Inventario: facturación a crédito, cobros, notas de débito/crédito, cheques posfechados, proformas.

| Tabla | Filas | Propósito |
|---|---:|---|
| `cxcdbfregistros` | 36 400 | Cabecera de factura a crédito / cuenta por cobrar |
| `cxcdbfdetcobros` | 36 107 | Aplicación de cobro a factura(s) |
| `cxcdbfcobros` | 10 618 | Cabecera de recibo de cobro |
| `cxcdbfingresos` | 1 349 | Otros ingresos (no facturación) |
| `cxcdbfbeneficiarios` | 303 | Beneficiarios de cheques |
| `cxcdbfdetdebcre` | 54 | Detalle de nota débito/crédito |
| `cxcdbfdebcre` | 53 | Cabecera de nota débito/crédito |
| `cxcdbfconfiguracion` | 5 | Parámetros del módulo |
| `cxcdbfconceptos` | 3 | Conceptos de nota débito/crédito |
| `cxcdbfingresos_tipos` | 1 | Tipos de otros ingresos |
| `cxcdbfcobros_depositos` | 1 | Depósitos aplicados a cobros |
| `cxcdbfcobrosadelantos` | 1 | Cobros anticipados |
| `cxcdbfchequesfuturos`, `cxcdbfciudades`\*, `cxcdbfclientes`\*, `cxcdbfcondiciones`\*, `cxcdbfdepositos_cobros`, `cxcdbfdetchequesfuturos`, `cxcdbfdetpagosadelantado`, `cxcdbfdetproforma`, `cxcdbfdetregistrosfacturas`, `cxcdbfproforma`, `cxcdbfrutas`\*, `cxcdbftipos`\* | 0 | Sin datos en esta compañía (\* = existen en `duke_comun`; ver nota abajo) |

> **Nota:** `cxcdbfciudades`, `cxcdbfclientes`, `cxcdbfcondiciones`, `cxcdbfrutas` y `cxcdbftipos` **también existen como tabla local vacía en `duke`** (probablemente remanente del esquema original antes de centralizar en `duke_comun`). Los procedimientos de negocio (`pa_cxc_*`) leen el maestro real desde `duke_comun.dbo.*` — no usar estas tablas locales vacías.

#### `cxcdbfregistros` — factura a crédito / CxC
`numreg`, `fecreg`, `refreg`, `codcli` (FK cliente en `duke_comun`), `codcon` (condición de pago), `totreg`, `balreg` (balance pendiente), `totitb`, `fecven`, `horreg`, `codven`, `codtra`, `ncfreg`, `notre1-3`, `nulo`, `feccan`/`notcan`/`usucan`, `totche`/`totcar` (cheque/tarjeta), `tipreg`, `codusu`, `ultpag`/`pagfut`/`regfut` (control de pago futuro), `codcue`/`codban`/`regban` (aplicación bancaria), `totcom`, `monexc`, `totalmoneda`, `tasagou`, `sistema`, `registro_sistema`, `enviada`/`dejado` (envío de factura), `sucursal`, `codanu` (tipo de anulación), `totdes`, `totgra`/`totgraesp` (montos gravados), `moneda`, `tasa`, `balcli`, `intpag`, `Fec_Ven_Ncf`, `fecha_registro`, `periodo`, `encf_trackid`/`encf_estatus`/`encf_fecha_firma`/`encf_codigo_seguridad`, `Totalisrretenido`/`Totalitbisretenido`, `Norma0707`.

#### `cxcdbfcobros` — recibo de cobro
`numcob`, `feccob`, `codcli`, `balcli`, `refcob`, `codven`, `codusu`, `horcob`, `totcob`, `totdes`, `totefe`/`totche`/`tottar`/`tottra` (desglose por forma de pago), `codtra`, `notPag`, `nulo`, `feccan`/`notcan`/`usucan`, `totcar`, `notcob`/`notcob2`/`comcob`, `chedev` (cheque devuelto), `totcom`, `faccer`, `desban`, `numche`, `numreg`, `totdep`, `totretisr`/`totretitb`, `tasa`, `sucursal`, `moneda`, `fecha_registro`, `numdep`, `Numacu`.

#### `cxcdbfdetcobros` — aplicación de cobro
`numcob`, `numreg` (factura afectada), `moncob`, `mondes`, `fecreg`, `balreg`, `monnet`, `moncar`, `moncom`, `preemp`, `monretisr`/`monretitb`.

#### `cxcdbfdebcre` / `cxcdbfdetdebcre` — nota débito/crédito
Cabecera: `numreg`, `fecreg`, `numfac` (factura relacionada), `codcli`, `TipReg` (débito/crédito), `horreg`, `refreg`, `conreg`, `totitb`, `totreg`, `ncfreg`/`ncffac`, `codven`, `codusu`, `codtra`, `balcli`, `nulo`, `feccan`/`notcan`/`usucan`, `tipcre`, `totgra`/`totexe`/`totgraesp`, `Monimp`, `tipdoc`, `moneda`, `fecha_registro`, `Tasa`, `Rnccli`, `encf_*`, `Fec_Ven_Ncf`, `sucursal`.
Detalle: `numreg`, `numfac`, `monreg`, `monitb`, `mongra`, `monexe`, `mongraesp`.

#### `cxcdbfingresos` / `cxcdbfingresos_tipos` — otros ingresos
`numreg`, `fecreg`, `refreg`, `horreg`, `nomcli`, `totreg`, `codtra`, `conreg`, `nulo`, `feccan`/`notcan`/`usucan`, `codusu`, `codcli`, `balreg`, `tipreg`, `faccer`, `totefe`/`totche`/`tottar`/`tottra`, `notpag`, `numche`, `refpag`, `moneda`, `fecha_registro`, `Tasa`, `totcom`, `balcli`, `sucursal`, `numdep`, `idtipo` (FK `cxcdbfingresos_tipos`: `idtipo`, `Descripcion`, `Nulo`).

#### `cxcdbfbeneficiarios`
`codben`, `nomben`, `nulo`.

#### `cxcdbfconfiguracion`
`numero`, `descri`, `valor1`, `valor2`, `valor3`.

#### `cxcdbfconceptos`
`codcon`, `descon`, `nulo`, `ItbCon`.

### Vistas (29)
Balance y estados de cuenta: `view_cxc_balance_Cliente`, `view_cxc_balance_Fecha`, `VIEW_CXC_CUENTAS_COBRAR`, `view_cxc_cuentas_Cobrar2`, `view_cxc_cuentas_Cobrar3`, `VIEW_Cxc_Reporte_Clientes`.
Cobros/facturas: `VIEW_CXC_COBROS`, `view_cxc_cobros_det`, `view_cxc_registros_facturas`, `view_cxc_ingresos`, `view_cxc_ingresos_otros`, `view_cxc_OtrosIngresos`.
Cheques y débito/crédito: `view_cxc_cheques_Devueltos`, `view_cxc_chequesFuturos`, `view_cxc_detalle_chequesFuturos`, `view_cxc_debcre`, `view_cxc_detalle_DebCre`.
Maestros/geografía (proxys hacia `duke_comun`): `view_cxc_clientes`, `view_cxcdbfciudades`, `view_cxcdbfclientes`, `view_cxcdbfcondiciones`, `View_cxcdbfmunicipios`, `view_cxcdbfpais`, `View_cxcdbfprovincias`, `View_cxcdbfregiones`, `view_cxcdbfrutas`, `View_CxcdbfSectores`, `View_CxcdbfTasa_Itbis`, `view_cxcdbftipos`.

### Procedimientos (25)
Facturación/cobro: `pa_cxc_registros`, `pa_cxc_registros_cancelacion`, `pa_cxc_registros_detalles`, `pa_cxc_cobros`, `pa_cxc_cobros_cancelacion`, `pa_cxc_cobros_adelantado`, `pa_cxc_cobros_depositos`, `pa_cxc_recibos_ingresos`, `pa_cxc_otros_ingresos`, `pa_cxc_otros_ingresos_cancelacion`.
Notas y proformas: `pa_cxc_debcre`, `pa_cxc_debcre_cancelacion`, `pa_cxc_proforma`, `pa_cxc_proforma_cancelacion`, `pa_cxc_factura_recurrente`, `pa_cxc_factura_recurrente_iguala`.
Cheques: `pa_cxc_cheques_devueltos`, `pa_cxc_cheques_devueltos_cancelacion`, `pa_cxc_chequesfuturos`, `pa_cxc_chequesfuturos_cancelacion`.
Otros: `pa_cxc_aplicar_depositos`, `pa_cxc_depositos_por_cobros`, `pa_cxc_cliente_balance`, `pa_cxc_cliente_relacion_cumpleano` (alertas de cumpleaños), `PA_CXC_Clientes` / `SP_Cxc_Clientes` (mantenimiento de cliente, con acceso cross-DB a `duke_comun`).

---

## Cuentas por Pagar (`cxpdbf*`)

Espejo de CxC para el lado de suplidores: facturas, pagos, notas débito/crédito, egresos.

| Tabla | Filas | Propósito |
|---|---:|---|
| `cxpdbfdetpagos` | 11 607 | Aplicación de pago a factura(s) de suplidor |
| `cxpdbfregistros` | 10 711 | Cabecera de factura de suplidor / cuenta por pagar |
| `cxpdbfpagos` | 2 201 | Cabecera de pago a suplidor |
| `cxpdbfsuplidor` | 158 | Suplidor maestro (local a `duke`, distinto del catálogo compartido) |
| `cxpdbfdebcre` | 103 | Cabecera de nota débito/crédito de suplidor |
| `cxpdbfdetdebcre` | 74 | Detalle de nota débito/crédito de suplidor |
| `cxpdbfgastos` | 11 | Catálogo de gastos |
| `cxpdbfegresos` | 4 | Egresos varios (no factura) |
| `cxpdbfconceptos` | 1 | Conceptos de nota débito/crédito |
| `cxpdbftipos` | 1 | Tipos de suplidor |
| `cxpdbfchequesfuturos`\*, `cxpdbfcondiciones`, `cxpdbfdetchequesfuturos`, `cxpdbfdetmenores`, `cxpdbfdetpagos_depositos`, `cxpdbfmenores`, `cxpdbfpagos_depositos` | 0 | Sin datos (\* no existe como tabla propia; ver `bandbfsolicitud`) |

#### `cxpdbfregistros` — factura de suplidor / CxP
`numreg`, `fecreg`, `refreg`, `codsup` (FK suplidor), `totreg`, `balreg`, `ncfreg`, `codgas` (FK gasto), `codtra`, `totitb`, `horreg`, `fecven`, `codcon`, `notre1-3`, `nulo`, `ncfinf` (NCF informal), `feccan`/`notcan`/`usucan`, `codusu`, `tipreg`, `monexe`, `codisr`/`coditb` (retenciones), `totretisr`/`totretitb`, `sucursal`, `moneda`, `tasa`, `codtipret`, campos 606 de bienes/servicios (`servicio_gravado`, `servicio_exento`, `servicio_isc`, `servicio_otros`, `servicio_propina`, `servicio_itbis`, `bienes_gravado`, `bienes_exento`, `bienes_isc`, `bienes_otros`, `bienes_propina`, `bienes_itbis`), `itbiscosto`, `fecha_registro`, `itbis_proporcionalidad`, `balsup`, `encf_estatus`/`encf_codigo_seguridad`/`encf_trackid`/`encf_fecha_firma`, `Fec_Ven_Ncf`.

#### `cxpdbfpagos` / `cxpdbfdetpagos` — pago a suplidor
Cabecera: `numpag`, `fecpag`, `codsup`, `horpag`, `totpag`, `totdes`, `totretitb`/`totretisr`, `totefe`/`totche`/`tottar`/`tottra`, `codtra`, `codusu`, `nulo`, `numche`, `numreg`, `feccan`/`usucan`/`notcan`, `numsol`, `notpag`, `numtar`, `totret`, `moneda`, `sucursal`, `tasa`, `fecha_registro`.
Detalle: `numpag`, `numreg`, `monpag`, `mondes`, `monretitb`, `descue`, `monretisr`.

#### `cxpdbfdebcre` / `cxpdbfdetdebcre` — nota débito/crédito de suplidor
Cabecera: `numreg`, `fecreg`, `codsup`, `codusu`, `horreg`, `totreg`, `codtra`, `conreg`, `ncf`, `nulo`, `tipreg`, `refreg`, `totitb`, `feccan`/`usucan`/`notcan`, `debcom`, `totimp`, `sucursal`, `moneda`, `tasa`, `fecha_registro`.
Detalle: `numreg`, `numfac`, `monreg`, `monitb`, `monimp`, `monbalreg`, y el mismo desglose 606 de bienes/servicios que `cxpdbfregistros`.

#### `cxpdbfsuplidor` — suplidor
`codsup`, `nomsup`, `dirsup`, `telsup`, `codciu`, `codtip`, `codcon`, `rncsup`, `celsup`, `faxsup`, `emasup`, `repsup`, `noitbi` (exento ITBIS), `balsup`, `codgas`, `nulo`, `Fecing`, `cuecon`/`cuegas` (cuentas contables), `RetIsr`/`retItbis` (retiene por defecto), `refsup`, `codtipret`, `suptar`, `ObsSup`.

#### `cxpdbfegresos`
`numreg`, `fecreg`, `refreg`, `horreg`, `nomsup`, `totreg`, `codtra`, `conreg`, `nulo`, `feccan`/`notcan`/`usucan`, `codusu`, `comreg`, `fecha_registro`, `Tasa`, `Moneda`, `codsup`, `balreg`, `tipreg`, `totefe`/`totche`/`tottar`/`tottra`, `numche`, `numregban`, `numsol`, `tototr`, `Sucursal`, `Faccer`.

#### Catálogos pequeños
`cxpdbfgastos`(`codgas`,`desgas`,`nulo`,`itbis_proporcionalidad`) · `cxpdbfconceptos`(`codcon`,`descon`,`nulo`) · `cxpdbftipos`(`codtip`,`destip`,`nulo`).

### Vistas
`VIEW_cxp_cuentas_Pagar`, `view_cxp_cxp`, `VIEW_CXP_REGISTROS_FACTURAS`, `VIEW_cxp_suplidores`, `view_cxp_pagos`, `view_cxp_detalle_Pagos`, `view_cxp_egresos`, `view_cxp_debcre`, `view_cxp_detalle_DebCre`, `view_cxp_menores`, `view_cxp_Detalle_menores`, `View_cxpdbfretenciones`.

### Procedimientos
Facturación/pago: `pa_cxp_registros_facturas`, `pa_cxp_registros_cancelacion`, `pa_cxp_pagos`, `pa_cxp_pagos_adelantados`, `pa_cxp_pagos_depositos`, `pa_cxp_aplicar_depositos`, `pa_cxp_egresos`.
Notas y suplidor: `pa_cxp_debcre`, `pa_Cxp_Suplidor`, `pa_cxp_suplidor_balance`, `pa_cxp_movimientos_suplidor`.

---

## General (`gendbf*`)

Auditoría, bitácora, e-CF/NCF (facturación electrónica DGII), tasa de cambio.

| Tabla | Filas | Propósito |
|---|---:|---|
| `gendbfbitacora` | 11 564 | Bitácora de acciones de usuario (quién hizo qué, cuándo, desde qué PC) |
| `gendbfencf_respuesta` | 7 938 | Respuesta de la DGII por cada e-CF emitido |
| `gendbfencf_log` | 7 916 | Log de intercambio con el servicio e-CF |
| `gendbfauditorias` | 3 980 | Auditoría de bajo nivel (instrucción SQL ejecutada) |
| `gendbfencf_token` | 905 | Tokens de autenticación con el servicio e-CF de la DGII |
| `gendbftasa_dolar` | 117 | Histórico de tasa de cambio |
| `gendbfauditoria_cancelacion` | 57 | Auditoría específica de cancelaciones/anulaciones |
| `gendbfncf` | 11 | Secuencias de NCF (comprobante fiscal clásico, pre e-CF) |
| `gendbfAlerta_terminales`, `correo_mensajeria`, `gendbfencf_error`, `gendbfformatos_Reporte`, `gendbfmensajeria`, `gendbfncf_saltos` | 0 | Sin datos |

#### `gendbfbitacora` — bitácora de auditoría de usuario
`idbitacora`, `fecha`, `hora`, `idusuario`, `nombre_pc`, `modulo`, `proceso`, `evento`, `descripcion`, `documento`, `detalle`, `Detalle_xml`.

#### `gendbfauditorias` — auditoría de instrucción
`registro`, `fecha`, `hora`, `usuario`, `sucursal`, `PC`, `ip`, `instruccion` (SQL ejecutado, `nvarchar(max)`).

#### `gendbfauditoria_cancelacion` — auditoría de anulaciones
`idauditoria`, `idusuario`, `idmodulo`, `proceso`, `funcion`, `fecha`, `hora`, `nota`, `documento`, `codigo`.

#### `gendbfencf_respuesta` / `gendbfencf_log` / `gendbfencf_token` — e-CF (DGII)
`gendbfencf_respuesta`: `idregistro`, `documento`, `trackid`, `id_encf`, `Origen`, `estado`, `encf`, `url`, `error`, `mensaje`, `idusuario`, `fecha`, `fecha_ultima_actualizacion`, `codigo_seguridad`, `fecha_firma`, `xml`/`xml_resumen`, `secuencia_utilizada`, `fecha_recepcion`.
`gendbfencf_log`: `idRegistro`, `fecha`, `hora`, `documento`, `idtoken`, `encf`, `archivo`, `ambiente` (certificación/producción), `secuenciaUtilizada`, `trakid`, `TipoDocumento`, `codigo_respuesta`, `datos_respuesta`, `estatus_respuesta`, `mensaje_respuesta`.
`gendbfencf_token`: `id`, `fecha`, `hora`, `token`, `expira`.

#### `gendbfncf` — secuencia NCF clásico
`numero`, `tipo_ncf`, `descripcion`, `serie`, `secuencia`, `final`, `Fec_Ven_Ncf`, `UsoVentas`, `alerta_restando`.

#### `gendbftasa_dolar`
`Id`, `fecha`, `hora`, `tasa`, `fuente`.

### Vistas
Ninguna vista propia de este módulo — las tablas `gendbf*` se consultan directamente desde procedimientos de otros módulos.

### Procedimientos
`pa_gen_bitacora`, `pa_gen_auditoria_cancelacion`, `pa_gen_configuracion`, `pa_gen_permisos`, `pa_gen_permisos_usuarios`, `pa_gen_genera_secuencia`, `pa_gen_genera_secuencia_ncf`, `pa_gen_genera_secuencia_eNCF`, `PA_gen_encf_respuesta`, `PA_gen_Actualiza_Rnc_DGII`, `Pa_gen_llena_DGII`, `Pa_Gen_Llena_Tabla_RNC_DGII` (estos dos últimos también existen en `duke_comun` como `Llena_DGII`).

---

## Inventario / Ventas / Compras (`invdbf*`)

El módulo más grande por lejos: ventas al detalle (2M+ filas), compras, cotizaciones, ajustes, órdenes, pedidos, devoluciones, terminales/POS, y los maestros locales que actúan como caché o extensión de los de `duke_comun`.

| Tabla | Filas | Propósito |
|---|---:|---|
| `invdbfdetventas` | 2 021 512 | Línea de factura de venta — la tabla más grande del sistema |
| `invdbfventas` | 531 709 | Cabecera de factura de venta |
| `invdbfventas_copia_2025_07_31` | 501 114 | **Snapshot histórico** de `invdbfventas` (backup previo a una operación de limpieza) — no usar en lógica nueva |
| `invdbfdetprefactura` | 300 874 | Línea de prefactura (POS antes de facturar) |
| `invdbftipopagos` | 162 078 | Forma de pago aplicada a cada factura (efectivo/cheque/tarjeta) |
| `invdbfprefactura` | 69 597 | Cabecera de prefactura POS |
| `invdbfdetcompras` | 51 704 | Línea de factura de compra |
| `invdbfdetajustes` | 25 150 | Línea de ajuste de inventario |
| `InvdbfdetinventarioInicial` | 6 083 | Línea de inventario inicial (carga histórica) |
| `invdbfcompras` | 10 655 | Cabecera de factura de compra |
| `invdbfdetcotizaciones` | 13 592 | Línea de cotización |
| `invdbfajustes` | 3 772 | Cabecera de ajuste de inventario |
| `invdbfinventarios` | 3 561 | Existencia/costo actual por producto (snapshot vivo) |
| `invdbfcotizaciones` | 3 160 | Cabecera de cotización (incluye datos de vehículo — taller) |
| `invdbfconfiguracion` | 669 | Parámetros del módulo |
| `invdbfreportes` | 328 | Catálogo de reportes registrados |
| `invdbfdetdevventas` | 349 | Línea de devolución de venta |
| `Invdbfsecuencias` | 34 | Secuencias de numeración por documento/sucursal |
| `invdbfdetdevcompras` | 43 | Línea de devolución de compra |
| `invdbfvoucher` | 38 | Vouchers de cliente (crédito a favor) |
| `invdbfcuentas` | 66 | Cuentas contables usadas por el módulo |
| `invdbfdevventas` | 223 | Cabecera de devolución de venta |
| `invdbfprogramas` | 166 | Catálogo de programas/menús del sistema legacy |
| `invdbfdetventas2` | 95 | Variante/histórico de línea de venta (uso puntual) |
| `invdbfdevcompras` | 32 | Cabecera de devolución de compra |
| `invdbfvoucher_creditos` | 12 | Créditos aplicados desde voucher |
| `invdbftipos` | 4 | Tipos de documento de inventario |
| `invdbfdetpedidos` | 4 | Línea de pedido de cliente |
| `invdbfpedidos` | 2 | Cabecera de pedido de cliente |
| `invdbfitbis` | 2 | Vigencias históricas de tasa de ITBIS |
| `invdbfmonedas` | 1 | Catálogo de monedas |
| `invdbfncf` | 9 | Configuración de NCF por tipo/sucursal (a nivel de módulo Inventario) |
| `invdbfordenes` | 1 | Cabecera de orden de compra |
| `invdbfdetordenes` | 1 | Línea de orden de compra |
| `invdbfconfiguracioncuentas` | 1 | Cuentas contables por tipo de transacción |
| `invdbfsucursal` | 1 | Datos de sucursal (copia local; ver también `duke_comun.invdbfsucursal`) |
| `invdbfcomponentes`, `invdbfconduces`, `invdbfdepartamentos`, `invdbfdetconduces`, `InvDbfDetTransferencia`, `InvdbfinventarioInicial`, `invdbfmarcas`, `InvdbfProductos`, `invdbfterminales`, `InvDbfTransferencia`, `invdbfunidades`, `invdbfventas2` | 0 | Sin datos en `duke` — el maestro real de productos/marcas/departamentos/unidades vive en `duke_comun`; conduces y transferencias no se usan en esta compañía |

#### `invdbfventas` — cabecera de factura de venta (97 columnas activas, `column_id` llega hasta 99 por columnas eliminadas históricamente — la tabla de negocio más ancha)
Núcleo: `numfac`, `fecfac`, `reffac`, `totfac`, `totdes`, `codcli`, `codcon`, `tipfac`, `codven`, `horfac`, `venfac` (vencimiento), `totitb`, `totefe`/`totche`/`tottar`/`totvou` (desglose de pago), `nomcli`/`rnccli`/`emacli`/`telcli`/`dircli` (snapshot de datos del cliente al momento de facturar), `totfle`, `codusu`, `totcos`, `ncffac`, `comfac`, `subtot`, `nulo`, `codtra`, `feccan`/`notcan`/`usucan`, `notPag`, `faccob`, `medpon`, `totdev`, `numvou`, `totade` (adelanto).
Taller/vehículo (uso en cotizaciones/facturación de servicio): `numpla` (placa), `desveh`, `kmscam`, `tiecam`, `emp001-003` (empleados/mecánicos asociados).
Fiscal/e-CF: `codanu` (tipo de anulación → `duke_comun.invdbfanulacion`), `concepto`, `factura`, `moneda`, `Tasa`, `Fec_Ven_Ncf`, `Norma0707`, `Totalisrretenido`/`Totalitbisretenido`, `encf_trackid`/`encf_estatus`/`encf_codigo_seguridad`/`encf_fecha_firma`.
Envío/logística: `envio_nombre`, `envio_direccion`, `envio_sector`, `envio_telefono`, `Producto_despacho`.
Otros: `venlub`, `creaut`, `cerrado`, `cancuo`, `devuelta`, `totret`, `faccer`, `codrut`, `codalm`, `codtrans`, `numorden`, `pascos`, `totgra`/`totgra2`/`totgraesp`/`totexe`, `balcli`, `fechacobro`, `contraentrega`, `referencia_proceso`, `sucursal`, `numdep`, `totcom`, `Numcaj`, `fecha_registro`, `Numnif`, `Porley`, `Tototr`, `Tardebito`, `Totcar`, `Donacion`, `Propina`.

> `invdbfventas_copia_2025_07_31` tiene el mismo esquema (subconjunto de 69 columnas, sin los campos más nuevos) — es un respaldo puntual, no una tabla viva.

#### `invdbfdetventas` — línea de factura de venta
`numfac` (FK cabecera), `codpro` (FK producto), `canven`, `preven`, `mondes`, `coduni`, `monitb`, `moncos`, `monimp`, `numord`, `pordes`, `candev` (cantidad devuelta), `itbpro`, `despro` (snapshot de descripción), `codven`, `contenido`, `cosdev`, `mongraesp`, `conuni`, `cancon` (cantidad consignada), `moncom`, `Montoisrretenido`/`Montoitbisretenido`, `balance_conduce`, `tasitb`, `Nota1-6`, `Moncar`.

#### `invdbfprefactura` / `invdbfdetprefactura` — prefactura POS (taller/vehículos)
Cabecera: `numfac`, `factura` (número final una vez facturada), `fecfac`, `reffac`, `totfac`, `totdes`, `codcli`, `horfac`, `totitb`, `nomcli`, `rnccli`, `codusu`, `comfac`, `subtot`, `nulo`, `feccan`/`notcan`/`usucan`, `numpla`, `desveh`, `fosa` (bahía de taller), `kmscam`, `tiecam`, `emp001-003`, `cierre`, `kms_anterior`.
Detalle: mismas columnas que `invdbfdetventas` sin los campos fiscales extendidos.

#### `invdbfcompras` / `invdbfdetcompras` — factura de compra
Cabecera: `numfac`, `fecfac`, `reffac`, `totfac`, `totdes`, `codsup`, `codcon`, `tipfac`, `horfac`, `venfac`, `totitb`, `totfle`, `codusu`, `totcos`, `ncffac`, `comfac`, `subtot`, `nulo`, `codtra`, `feccan`/`notcan`/`usucan`, `codgas`, `codalm`, `ordfac`, `sucursal`, `totcxp`, `tasa`, `moneda`, `cierre`, `sumfle`, `totdev`, `tipitb`, `confac`, `refreg`, `encf_trackid`/`encf_estatus`/`encf_codigo_seguridad`/`encf_fecha_firma`, `totgra`/`totgraesp`/`totexe`, `Fec_Ven_Ncf`, `Totalisrretenido`/`Totalitbisretenido`, `fecha_registro`, `TotalRecargo`, `Conduce`, `Fecrec`.
Detalle: `numfac`, `codpro`, `cancom`, `precom`, `mondes`, `coduni`, `monitb`, `moncos`, `monimp`, `numord`, `pordes`, `candev`, `conuni`, `contenido`, `cosdev`, `tasa_itbis`, `Montoisrretenido`/`Montoitbisretenido`, `Recargomonto`/`Recargoporcentaje`, `Canent` (cantidad entregada).

#### `invdbfajustes` / `invdbfdetajustes` — ajuste de inventario
Cabecera: `numaju`, `fecaju`, `refaju`, `totaju`, `codaju` (motivo → `duke_comun.InvdbfMotivos`), `horaju`, `totitb`, `codusu`, `totcos`, `comaju`, `subtot`, `nulo`, `codtra`, `feccan`/`notcan`/`usucan`, `sistema`, `codfic`, `codalm`, `Sucursal`.
Detalle: `numaju`, `codpro`, `canven`, `preven`, `mondes`, `coduni`, `monitb`, `moncos`, `monimp`, `numord`, `pordes`, `candev`, `contenido`, `conuni`.

#### `invdbfcotizaciones` / `invdbfdetcotizaciones` — cotización (uso en taller)
Cabecera: `numcot`, `feccot`, `refcot`, `totcot`, `totdes`, `codcli`, `codcon`, `tipcot`, `codven`, `horcot`, `vencot`, `totitb`, `nomcli`, `totfle`, `codusu`, `totcos`, `comcot`, `subtot`, `nulo`, `feccan`/`notcan`/`usucan`, `dircli`/`telcli`, `numpla`, `desveh`, `numfac` (si se convirtió a factura), `moneda`, `Sucursal`, `Rnccli`, `Norma0707`, `totgraesp`.
Detalle: igual patrón que `invdbfdetventas` reducido: `numcot`, `codpro`, `canven`, `preven`, `mondes`, `coduni`, `monitb`, `moncos`, `monimp`, `numord`, `pordes`, `conuni`, `contenido`, `Despro`, `mongraesp`.

#### `invdbfinventarios` — existencia/costo vivo
`codpro`, `invini` (existencia), `locpro`, `cospro`.

#### `invdbfdevventas` / `invdbfdetdevventas` y `invdbfdevcompras` / `invdbfdetdevcompras` — devoluciones
Estructura espejo de ventas/compras con `numdev`, `fecdev`, `refdev`, `codcli`/`codsup`, `totdev`, `totitb`, `ncfdev`, `codtra`, `feccan`/`usucan`/`notcan`, `tipdev`, `ncffac` (factura original), más campos fiscales (`totgra`, `totexe`, `Tasa`, `Moneda`, `Fec_Ven_Ncf`, `encf_*`) en devoluciones de venta.

#### `invdbfvoucher` / `invdbfvoucher_creditos`
`invdbfvoucher`: `numvou`, `fecvou`, `codcli`, `monvou`, `balvou`, `horvou`, `codusu`, `feccan`/`usucan`/`notcan`, `nulo`, `nomcli`, `notvou`.
`invdbfvoucher_creditos`: `idregistro`, `fecha`, `idvoucher`, `numfac`, `idsucursal`, `idmoneda`, `total`, `codusu`, `nulo`, `feccan`/`usucan`/`notcan`, `fecha_registro`.

#### `invdbftipopagos` — desglose de forma de pago por factura
`numreg`, `refreg`, `fecreg`, `tipreg`, `codcli`, `codban`, `numche`, `monreg`, `tiptar`, `numtar`, `numapr` (número de aprobación de tarjeta), `nulo`.

#### `invdbfordenes` / `invdbfdetordenes` y `invdbfpedidos` / `invdbfdetpedidos` — órdenes de compra y pedidos de cliente
Ambas cabeceras siguen el mismo patrón que compras/ventas (`numord`/`numped`, `fecord`/`fecped`, `tot*`, `cod*`, `feccan`/`notcan`/`usucan`) con muy poco volumen actual (1-4 filas) en `duke`.

#### Catálogos y configuración
`invdbfconfiguracion` (`numero`, `descri`, `valor1-3`, `tipo_dato`, `modulo`, `ver`, `usuario`, `texto_combo`) · `invdbfconfiguracioncuentas` (`codtip`, `destip`, `cueinv`, `cuecos`, `nulo`) · `invdbfcuentas` (`numero`, `descri`, `codcue`, `sucursal`, `moneda`) · `invdbfmonedas` (`codmon`, `desmon`, `abrmon`, `tasmon`, `nulo`, `codigo_iso`) · `invdbfncf` (`numero`, `descri`, `inicio`, `ultimo`, `hasta`, `sucursal`) · `invdbftipos` (`codtip`, `destip`, `funtip`, `nulo`) · `invdbfitbis` (`numero`, `desde`, `hasta`, `tasa1`, `tasa2`) · `Invdbfsecuencias` (`numero`, `Letra`, `descri`, `ultsec`, `sucursal`) · `invdbfsucursal` (`codsuc`, `dessuc`, `nulo`, `nomemp`, `diremp`, `telemp`) · `invdbfprogramas`/`invdbfreportes` (metadatos del menú/reportes del sistema legacy — poco relevantes para la migración).

### Vistas (44)
Documentos: `view_inv_ventas`, `view_Inv_detalle_Ventas`, `view_Inv_detalle_ventas2/3`, `View_Inv_detalle_ventas_temporal`, `view_inv_compras`, `view_inv_detalle_compras`, `view_inv_ajustes`, `view_inv_detalle_ajustes`, `view_inv_cotizaciones`, `view_inv_detalle_cotizaciones`, `view_inv_ordenes`, `view_inv_detalle_ordenes`, `view_inv_pedidos`, `view_inv_detalle_pedidos`, `view_inv_dev_Compras`, `view_inv_detalle_dev_compras`, `view_inv_dev_ventas`, `view_inv_detalle_dev_ventas`, `VIEW_inv_conduces`, `view_inv_voucher`.
Existencia/movimiento: `view_inv_Inventarios`, `view_inv_inventario_fecha`, `view_inv_movimiento_compras`, `view_inv_movimiento_ventas`, `View_inv_movimientos2`, `View_inv_productos_almacen`.
Maestros (proxys hacia `duke_comun`): `VIEW_INV_PRODUCTOS`, `view_invdbfproductos`, `view_invdbfproductosUnidad`, `view_inv_productos_Unidades`, `view_invdbfmarcas`, `view_invdbfdepartamentos`, `view_invdbfunidades`, `View_invdbfalmacenes`, `view_invdbfempresas`, `view_invdbfsucursal`, `View_invdbfanulacion`, `View_invdbflocalizacion`, `view_invdbfmonedas`, `view_invdbfrncdgii`, `view_invdbfsql`.
Terminales/permisos: `view_Inv_terminales`, `view_inv_det_Terminales`, `view_Inv_Permisos`.

### Procedimientos (34)
Documentos principales: `PA_Inv_Ventas` (factura de venta — el proceso más crítico del sistema), `pa_inv_factura`, `pa_inv_factura_cancelacion`, `pa_inv_factura_salon`, `pa_Inv_compras`, `pa_Inv_compras_cancelacion`, `pa_inv_cotizaciones`, `pa_inv_cotizaciones_cancelacion`, `pa_inv_ajustes`, `pa_inv_ajustes_cancelacion`, `pa_inv_ordenes_compras`, `pa_inv_ordenes_compras_cancelacion`, `pa_inv_ordenes_compras_cementero` (variante de negocio), `pa_inv_pedidos`, `pa_inv_pedidos_cancelacion`, `pa_Inv_devoluciones_compras(_cancelacion)`, `pa_Inv_devoluciones_ventas(_cancelacion)`.
Inventario/existencia: `pa_inv_actualiza_existencia`, `pa_inv_existencia_almacen`, `pa_inv_movimientos_inventario`, `pa_inv_inventario_fecha`, `pa_Inv_inventario_inicial`, `pa_Inv_transferencias(_cancelacion)`.
Maestro de producto: `PA_Inv_Productos` (con acceso cross-DB a `duke_comun`).
Conduces/diesel/caja: `pa_inv_conduces`, `pa_inv_conduces_cancelacion`, `pa_inv_conduces_diesel`, `pa_inv_cuadre_caja`, `pa_inv_cuadre_caja_cancelacion`.
Variantes específicas de negocio: `pa_inv_ventas_linares`, `pa_inv_ventas_villa_lubri`, `pa_inv_ventas_villa_lubri_03-06-2026`, `inv_ventas_utilidad_producto` (cálculo de utilidad por producto), `pa_inv_registros`.

---

## NCF / e-CF adicional (`ncfdbf*`)

Reportes fiscales 606/607/608 y retenciones — complementa `gendbf*`.

| Tabla | Filas | Propósito |
|---|---:|---|
| `ncfdbfencf_secuencia` | 10 | Secuencias de e-CF autorizadas por la DGII |
| `ncfdbfencf_tipos` | 10 | Catálogo de tipos de e-CF |
| `ncfdbftiposretencion` | 8 | Tipos de retención fiscal |
| `ncfdbf606`, `ncfdbf607`, `ncfdbf608`, `ncfdbfbot_Envio`, `ncfdbfdet606`, `ncfdbfdet607`, `ncfdbfdet608`, `ncfdbflog_alerta` | 0 | Reportes 606 (compras)/607 (ventas)/608 (anulados) — se generan bajo demanda, no se persisten |

#### `ncfdbfencf_secuencia`
`id_registro`, `Fecha`, `hora`, `numero_solicitud`, `numero_autorizacion`, `Tipo_ncf`, `Serie`, `ncf_aprobados`, `inicio`, `fin`, `secuencia`, `fec_ven_ncf`, `usuario`, `fecha_registro`, `nulo`.

#### `ncfdbfencf_tipos`
`tipo_NCF`, `serie`, `descripcion`, `UsoVentas`, `alerta_restando`, `Pedir_fecha`, `NoEnviar`.

#### `ncfdbftiposretencion`
`codtip`, `destip`, `nulo`.

### Vistas
`view_ncf_606`, `View_ncf_detalle_606`, `View_ncfdbf607`, `View_ncf_detalle_607`, `View_ncf608`, `View_ncf_detalle_608`, `View_ncf_Creditos`.

### Procedimientos
`pa_ncf_606`, `pa_ncf_607`, `pa_ncf_608`, `pa_ncf_Detalle_operaciones`, `pa_ncf_Resumen_operaciones`, `pa_ncf_Consulta_Estatus`, `pa_ncf_encf_registro_secuencia`, `Pa_ncf_Email_vencimiento_encf`, `Pa_ncf_Email_Baja_Existencia_encf`, `Pa_NCF_Email_vencimiento_p12` (alertas de vencimiento de certificado digital).

---

## Nómina (`nomdbf*`)

Empleados, horarios, préstamos, nómina, autenticación de usuarios del sistema.

| Tabla | Filas | Propósito |
|---|---:|---|
| `nomdbfpermisos` | 2 672 | Permisos por usuario y opción de menú |
| `nomdbfpermisos2` | 378 | Permisos por empleado y parámetro (esquema alterno) |
| `nomdbfempleados` | 55 | Empleado maestro |
| `nomdbfdetnomina2` | 67 | Detalle de ingresos/deducciones por nómina (esquema nuevo) |
| `nomdbfautenticacion` | 29 | Credenciales de acceso al sistema (hash, bloqueo, MFA-ready) |
| `nomdbfdetnomina` | 27 | Detalle de nómina por empleado (esquema clásico) |
| `nomdbftipodebcre` | 11 | Tipos de ingreso/deducción de nómina |
| `nomdbfautenticacion_auditoria` | 8 | Auditoría de eventos de autenticación |
| `nomdbfdepartamentos` | 7 | Departamentos de empleados (RRHH, distinto de `invdbfdepartamentos`) |
| `nomdbfdetregistros` | 7 | Detalle de asistencia/registro de tiempo |
| `nomdbftipos` | 5 | Tipos de nómina |
| `nomdbfprestamos` | 3 | Préstamos a empleados |
| `nomdbfregistros` | 3 | Cabecera de registro de asistencia |
| `nomdbfhorarios` | 2 | Horarios de trabajo |
| `nomdbfnomina` | 1 | Cabecera de corrida de nómina |
| `nomdbfcobros`, `nomdbfdebcrefijos`, `nomdbfdetcobros`, `nomdbfdetdebcre`, `nomdbfdetingresosdeducciones`, `nomdbfingresosdeducciones`, `nomdbfisr`, `NomdbfTiposPrestamos` | 0 | Sin datos |

#### `nomdbfempleados`
`CodEmp`, `nomemp`, `diremp`, `telemp`, `cedemp` (cédula), `celemp`, `coddep` (FK depto RRHH), `codhor` (FK horario), `claemp` (clave/código interno), `caremp` (cargo), `sueemp` (sueldo), `venemp` (vendedor asociado), `tipnom` (tipo de nómina), `tippag` (tipo de pago), `refemp`, `cueban` (cuenta bancaria), `cuopre` (cuota de préstamo), `fecing`, `fecnac`, `sinafp`/`sinars`/`sinisr` (exenciones), `nulo`, `balemp`, `empmec` (es mecánico — enlaza con taller/vehículos), `VacEmp`, `codalm`, `disemp`, `nomusu`/`pantalla` (usuario de sistema asociado), `no_nomina`, `motsal` (motivo de salida), `EmaEmp`, `fecsal`, `Carnet`, `tipemp`, `codnac`, `codcar`.

#### `nomdbfautenticacion` — credenciales de acceso
`codemp` (FK empleado), `nomusu_normalizado`, `password_hash`, `intentos_fallidos`, `esta_bloqueado`, `debe_cambiar_clave`, `version_seguridad` (uniqueidentifier), `clave_cambiada_utc`, `bloqueado_utc`, `actualizado_por`, `actualizado_utc`, `row_version` (timestamp). Es la tabla más "moderna" del esquema (tipos `datetime2`, `bit`, `uniqueidentifier`) — probablemente una adición posterior al resto del legacy.

#### `nomdbfautenticacion_auditoria`
`id`, `codemp`, `actor_codemp`, `evento`, `direccion_ip`, `fecha_utc`.

#### `nomdbfnomina` / `nomdbfdetnomina` / `nomdbfdetnomina2` — corrida de nómina
Cabecera: `numnom`, `fecini`/`fecfin`, `totnom`, `canemp`, `codtra`, `estnom`, `nulo`, `notnom`, `descot`, `Nomreg`, `Notcan`/`Usucan`/`Feccan`, `Titingdeducibles`/`Codingdeducibles` (metadatos de columnas dinámicas de ingresos/deducciones), `Tipnom`.
Detalle clásico: `numnom`, `codemp`, `monnom`, `numche`, `numreg`.
Detalle nuevo (por tipo de ingreso/deducción): `numnom`, `codemp`, `codtip` (FK `nomdbftipodebcre`), `valor`.

#### `nomdbfprestamos`
`numpre`, `fecpre`, `codemp`, `totpre`, `balpre`, `nulo`, `codtra`, `notpre`, `codusu`, `feccan`/`usucan`/`notcan`, `horpre`, `codtip`.

#### `nomdbftipodebcre` — tipo de ingreso/deducción
`codtip`, `destip`, `nomrep`/`telrep`/`celrep` (representante, para retenciones a terceros), `poremp`/`porcia` (% empleado/compañía), `toptip` (tope), `codcue`, `nulo`, `funtip`, `Cotizable_isr`/`CotizableIsr`, `AplDed`.

#### `nomdbfpermisos` / `nomdbfpermisos2`
`nomdbfpermisos`: `numreg`, `codusu`, `desreg` (opción de menú), `perusu`/`percre`/`permod`/`percan`/`perimp`/`percod` (banderas CRUD por opción).
`nomdbfpermisos2`: `codemp`, `numero`, `descri`, `valor`.

#### Catálogos pequeños
`nomdbfdepartamentos`(`Coddep`,`desdep`,`nulo`) · `nomdbfhorarios`(`CodHor`,`DesHor`,`entman`,`enttar`,`salman`,`saltar`,`nulo`) · `nomdbftipos`(`CodTip`,`destip`,`nulo`) · `nomdbfregistros`/`nomdbfdetregistros` (asistencia: `numreg`,`fecreg`,`totreg`,`codtip`,`nulo`,`feccan`/`notcan`/`usucan`,`horreg`,`canemp` / `numreg`,`codemp`,`canreg`,`monreg`,`ordreg`).

### Vistas
`view_nom_empleados`, `view_nom_nomina`, `View_Nom_nomina_mes`, `View_Nomdbfnomina2`, `view_nom_regalia`, `view_nom_registros`, `view_nom_detalle_registros`, `view_nom_det_permisos`, `view_nom_debcrefijos`, `view_nom_debcre_Variables`, `view_Nom_nomdbfPrestamos`.

### Procedimientos
Nómina/pago: `pa_nom_nomina`, `pa_nom_nomina_cierre`, `pa_nom_nomina_actualiza_balance_prestamos`, `pa_nom_registros`, `pa_nom_registros_empleados`, `pa_nom_cobros`.
Empleado/RRHH: `pa_nom_empleados_balance`, `pa_nom_empleados_cambio_sueldo`, `pa_nom_empleados_ausencia`, `pa_nom_empleados_licencia`, `pa_nom_empleados_permisos`, `pa_nom_empleados_capacitacion`, `pa_nom_empleados_solicitud_vacaciones`, `pa_nom_empleados_aprobacion_vacaciones`, `pa_nom_empleados_registro_vacaciones`, `usp_ConsultarEmpleados`.
Préstamos: `pa_nom_prestamos_empleados`, `pa_nom_prestamo_balance_Fecha`, `pa_nom_cobros_prestamos_empleados`.

---

## Vehículos / Taller (`vehdbf*`)

Ya en migración activa en DukeERP (`Views/VehiculosView.tsx`, entidades `Marca`/`Modelo`/`Color`/`TipoAnulacion`). Referencia rápida — para el detalle SQL usado por esos módulos ver `sql/vehiculos/`.

| Tabla | Filas | Propósito |
|---|---:|---|
| `vehdbfvehiculos` | 83 684 | Vehículo/equipo de cliente registrado (para servicio de taller) |
| `vehdbfmodelos` | 1 633 | Modelo por marca |
| `vehdbfaceites` | 1 277 | Especificación de aceite/producto recomendado por modelo y año |
| `vehdbfmarcas` | 164 | Marca de vehículo |
| `vehdbfcolor` | 50 | Catálogo de colores |
| `vehdbfcambios` | 1 | Catálogo de "cambio de aceite" (intervalo en km/millas/tiempo) |

#### `vehdbfvehiculos`
`codveh`, `plaveh` (placa), `codmar` (FK marca), `codmod` (FK modelo), `codcol` (FK color), `anoveh` (año), `codcli` (FK cliente en `duke_comun`), `nulo`, `desveh`, `kmscam`/`tiecam` (kilometraje/tiempo del último cambio), `tipcam`, `alerta`.

#### `vehdbfmodelos`
`codmar` (FK marca), `codmod`, `desmod`, `nulo`.

#### `vehdbfaceites`
`codmod` (FK modelo), `anoveh`/`anofin` (rango de año aplicable), `codpro` (FK producto en `duke_comun`), `canpro` (cantidad requerida), `coddep` (FK departamento).

#### Catálogos pequeños
`vehdbfmarcas`(`codmar`,`desmar`,`nulo`) · `vehdbfcolor`(`codcol`,`descol`,`nulo`) · `vehdbfcambios`(`codcam`,`descam`,`kmscam`,`milcam`,`tiecam`,`nulo`).

### Vistas
`view_vehdbfvehiculos`, `view_veh_historial_Uso`, `view_vehdbfaceites`.

### Procedimientos
Ninguno con prefijo `veh_` en el catálogo actual — la lógica de alta/edición de vehículo se maneja desde los procedimientos `pa_inv_*` (cotización/factura de taller) y directamente desde DukeERP (`Application/Modules/Vehiculos`, `Marca`, `Modelo`, `Color`, `TipoAnulacion`).

---

## Otros procedimientos y subsistemas incompletos

Procedimientos que no encajan en un prefijo `pa_<mod>_` de 3 letras de los módulos anteriores — ver también `sql/diagnostico/04-dependencias-externas.sql` (sección 4), que ya los señalaba como subsistemas sin SPEC dueña:

| Prefijo | Procedimientos | Área |
|---|---|---|
| `pre` | `pa_pre_cargar_mora`, `pa_pre_cargar_mora_cacino`, `pa_pre_cliente_balance`, `pa_pre_cobros`, `pa_pre_nota_credito`, `pa_pre_prestamos_casinos` | Préstamos/cobranza a casinos (línea de negocio específica, sin tablas propias identificadas — usa `cxc*`/`nom*`) |
| `act` | `pa_act_depreciacion` | Depreciación de activos fijos |
| `equ` | `pa_equ_cuadre_combustibles_cancelacion` | Cuadre de combustibles (flota) |
| `sin` | `pa_sin_registros_tickets` | Registro de tickets (sistema de tickets/incidencias) |
| — | `Actualiza_Configuracion`, `Backup_Manual`, `PA_Comprime_Backup`, `Balance`, `getclientes`, `PA_Fac`, `pro_Agrega_registro_Configuracion`, `SPR_Agrega_registro_Configuracion`, `pro_cxc_balance_Fecha`, `pro_cxp_balance_Fecha` | Utilidades genéricas (configuración, backup, balances) |

## Vistas sin categorizar

`VIEW_NotaDebCre` — vista genérica de notas débito/crédito que combina CxC y CxP.
