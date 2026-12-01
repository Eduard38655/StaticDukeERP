# Cuentas por cobrar — procesos y consultas

> **Estado:** Implementado para la empresa `duke` (API + web, pruebas con dobles) · **Depende de:** [SPEC 08](../08-clientes-cuentas-por-cobrar.md), [SPEC 19](../19-autenticacion-autorizacion.md), [reportes CxC](cxc-reports-spec.md) · **Fecha:** 2026-11-05
> **Objetivo:** migrar al web los procesos del menú legacy «Ctas por Cobrar → Procesos» (crear, consultar, imprimir y anular) y sus consultas, grabando siempre con los procedimientos `pa_cxc_*` existentes.

Etiquetas: **[C]** confirmado con evidencia (definición del procedimiento o datos históricos), **[I]** inferido, **[P]** pendiente.

## Evidencia y método

- Definiciones completas con `OBJECT_DEFINITION` (sólo lectura, `sqlcmd` al servidor local `.`) de: `pa_cxc_registros`, `pa_cxc_registros_detalles`, `pa_cxc_registros_cancelacion`, `pa_cxc_cobros`, `pa_cxc_recibos_ingresos`, `pa_cxc_cobros_cancelacion`, `pa_cxc_cobros_depositos`, `pa_cxc_depositos_por_cobros`, `pa_cxc_debcre`, `pa_cxc_debcre_cancelacion`, `pa_cxc_otros_ingresos`, `pa_cxc_otros_ingresos_cancelacion`, `pa_cxc_cheques_devueltos`, `pa_cxc_cheques_devueltos_cancelacion`, `pa_cxc_chequesfuturos`, `pa_cxc_chequesfuturos_cancelacion`, `pa_cxc_cobros_adelantado`, `pa_cxc_aplicar_depositos`, `pa_con_registros`, `pa_gen_genera_secuencia`, `pa_gen_genera_secuencia_ncf`, `pa_gen_auditoria_cancelacion`, `pa_cxc_cliente_balance`. No se guardaron en el repositorio.
- Consultas agregadas `SELECT` sobre `duke` (`cxcdbf*`, `condbfregistros`/`condbfdetregistros`, `invdbfconfiguracion`, `condbftipos`, `bandbfcuentas`) y `duke_comun` (clientes, condiciones).
- FRX `C:\Sistema_SPS\Reports\PorCobrar\` leídos con `dbfread` (copiados como DBF/FPT al directorio temporal): `CXCREPCOBROS01` (recibo de ingreso), `CXCREPCOBROADELANTADO01` (cobro por adelantado), `CXCREPFACTURAS01` (factura CxC), `cxcrepregistros002`, `cxcrepcobros002`.
- No se ejecutó ningún procedimiento ni sentencia de escritura. Los SELECT de detalle de la API se validaron una vez en sólo lectura contra `duke` con una prueba temporal que se eliminó (cheque devuelto H000000013, cobro D000010608, nota C000000220, otro ingreso G000002524, anticipo J000000001).

## Alcance

| Proceso | Código proceso / consulta | Crear | Anular | Impresión |
| --- | --- | --- | --- | --- |
| Registros de facturas | 45 / 59 | `pa_cxc_registros_detalles` | `pa_cxc_registros_cancelacion` | `CXCREPFACTURAS01` |
| Recibos de ingresos | 46 / 60 | `pa_cxc_cobros` | `pa_cxc_cobros_cancelacion` | `CXCREPCOBROS01` |
| Notas de débito / crédito | 47 / 61 | `pa_cxc_debcre` | `pa_cxc_debcre_cancelacion` | inferida (sin FRX de documento) |
| Otros ingresos | 48 / 62 | `pa_cxc_otros_ingresos` | `pa_cxc_otros_ingresos_cancelacion` | inferida |
| Cheques devueltos | 49 / 63 | `pa_cxc_cheques_devueltos` | `pa_cxc_cheques_devueltos_cancelacion` | inferida |
| Cheques futuros | 104 / 109 | `pa_cxc_chequesfuturos` | `pa_cxc_chequesfuturos_cancelacion` (defectuoso) | inferida |
| Cobros por adelantado | 106 / 110 | `pa_cxc_cobros_adelantado`; aplicar: `pa_cxc_aplicar_depositos` | Dapper (no existe procedimiento) | `CXCREPCOBROADELANTADO01` |

Fuera de alcance: depósitos por cobros (`pa_cxc_depositos_por_cobros`, `pa_cxc_cobros_depositos`) — no son procesos del menú pedido y su reporte ya existe; anulación de aplicaciones de anticipos (no hay procedimiento ni evidencia); proformas y facturas recurrentes.

**Empresa `duke2` [P]:** no tiene `pa_cxc_cobros`, `pa_cxc_registros_detalles`, `pa_cxc_cheques_devueltos` ni `pa_cxc_chequesfuturos`, y su `cxcdbfregistros` no tiene `codban/codcue/regban` (ni `cxcdbfcobros.comcob`, `cxcdbfchequesfuturos.refcob`). Las consultas de detalle y esos procesos fallarán allí; queda pendiente una variante por empresa.

## Reglas

### Generales
- **[C]** Cada procedimiento devuelve `Retorno` (número) o `cErrorMessage`; los anidados (`pa_con_registros`, secuencias) pueden devolver conjuntos propios. La API recorre todos los conjuntos y toma el último con `Retorno`.
- **[C]** `Contabilidad_xml` sin `Codtip` hace que el procedimiento omita el asiento; con líneas se manda `Retorno=0` para que `pa_con_registros` no devuelva su propio resultado.
- **[C]** Secuencias: 30 registros (letra C), 31 cobros (D), 32 notas de débito, 33 notas de crédito, 34 otros ingresos (G), 35 cheques devueltos (H), 36 cheques futuros, 37 cobros por adelantado (J), 61 aplicación de anticipos (T).
- **[C]** Anulaciones legacy: exigen empleado existente, motivo, periodo contable abierto (`fun_gen_obtener_estatus_periodo_contable`) y permiso 1001 de `nomdbfpermisos2` para fechas anteriores; anulan el asiento (`condbfregistros.nulo=1`), revierten balances y auditan en `gendbfauditoria_cancelacion`.
- **[C]** Bloqueo: la API toma `sp_getapplock` de sesión por cliente (`DukeERP:Cxc:Cliente:{codigo}`) y revalida balances antes de llamar al procedimiento; otros ingresos usan un bloqueo propio.
- **[C]** Totales: la API recalcula todo con los datos de SQL; el cliente sólo envía montos aplicados y formas de pago.
- **[C]** Usuario y sucursal salen del contexto operativo de la sesión, nunca del cuerpo.

### 46 Recibos de ingresos
- **[C]** Neto por factura (`monnet`) = `moncob − mondes − monretisr − monretitb + moncar` (6 930 de 6 930 detalles desde 2024). `moncob` rebaja `balreg`.
- **[C]** `totcob` = Σ netos = Σ formas de pago (`totefe+totche+tottar+tottra`, 2 434 de 2 480). La API exige igualdad exacta.
- **[C]** No se puede aplicar más que `balreg` de la factura; descuento + retenciones no superan lo aplicado. Facturas del cliente en la moneda del cobro, `nulo=0`, `balreg>0`.
- **[C]** `Balreg` del detalle = balance después del pago; balance anterior del recibo = `BalCli + totcob + totdes − totcar + retenciones` (FRX).
- **[C]** Sin asiento contable: los cobros con `codtra` sólo existen entre 2022-01 y 2025-06-10; desde entonces 0, y la configuración 2039 «Pedir codificación en cobros» = 0.
- **[I]** Se usa `pa_cxc_cobros` (no `pa_cxc_recibos_ingresos`): es la versión vigente (cheques futuros, retenciones en el balance, secuencia por sucursal).
- **[I]** `Notpag` vacío se completa con las formas de pago («Efectivo», «Cheque»…), como los datos legacy.
- **[P]** Aplicación de un cheque futuro al cobro (`Chefut`): soportado en el XML pero la pantalla no lo ofrece todavía.

### 47 Notas de débito / crédito
- **[C]** Una sola factura por nota (configuraciones 26 y 2001 = 0). Crédito ≤ balance; débito sin tope.
- **[C]** ITBIS: con «Afecta ITBIS», ITBIS y exento proporcionales a la factura (`monreg × totitb/totreg`); sin él, todo exento. Las 34 notas manuales históricas siguen uno de los dos modos.
- **[C]** NCF: tipo 34/33 si la factura es electrónica (E…), 04/03 si es B/A; `Ncffac` = NCF de la factura; `tipcre=1`, `tipdoc=1`.
- **[C]** Codificación propuesta de crédito (NC): Db 42.01 gravado+exento, Db 213.01.01 ITBIS, Cr 111.03.01 total (notas de 2025-2026). **[I]** Débito (ND) espejo con Cr 41.03: sin histórico, editable.

### 45 Registros de facturas
- **[C]** Se usa `pa_cxc_registros_detalles`: `pa_cxc_registros` llama `pa_gen_genera_secuencia_ncf` con parámetros inexistentes y falla siempre que hay NCF.
- **[I]** Importe = cantidad × precio − descuento; ITBIS 18 % sólo en conceptos gravados; vence = fecha + días de la condición del cliente si no se indica.
- **[C]** NCF: tipos con `UsoVentas=1` de `ncfdbfencf_tipos` (configuración 95100 = 2) o `gendbfncf`. **[C/API]** Crédito fiscal exige RNC; consumo exige RNC desde `invdbfconfiguracion` 13053 (RD$250 000). La regla está escrita en el procedimiento pero es inefectiva (ver defectos), así que la aplica la API.
- **[P]** Sin registros `tipreg=1` en `duke` ni codificación histórica: no se propone asiento (tipo RG disponible si el usuario agrega cuentas). Anulación sólo si `balreg = totreg`.

### 48 Otros ingresos
- **[C]** Total = formas de pago; `Nomcli` texto libre; tipo de `cxcdbfingresos_tipos`. El procedimiento da de alta el beneficiario si no existe.
- **[C]** Codificación OI: Db 111.01.01 total (57/57). **[I]** Cr 42.01 (52 de 57; 41.03 en 4): se propone la más frecuente y es editable.

### 49 Cheques devueltos
- **[C]** Total = cheque + cargo; `balreg = totreg`; `tipreg=5`; inserta además el movimiento bancario (`bandbfregistros`, `Estreg='T'`).
- **[C]** Codificación CD (4/4): Db 111.03.01 total, Cr `bandbfcuentas.cuecon` de la cuenta de depósito por el cheque, Cr 41.03 por el cargo.
- **[C/API]** Anulación sólo si no tiene cobros aplicados (`balreg = totreg`); el procedimiento no lo verifica.

### 104 Cheques futuros
- **[C]** Compromete `pagfut` de cada factura; la API impide superar `balreg − pagfut`. `Numche` es `int` en el INSERT: máximo 2 147 483 647.
- **[C/API]** Anulación sólo si no fue cobrado (`estcob` vacío).

### 106 Cobros por adelantado
- **[C]** Grabado en `cxcdbfingresos` con secuencia 37 y `balreg = totreg`. Sin asiento histórico (0 de 3): no se propone; tipo CA si el usuario agrega cuentas.
- **[C]** Aplicación (`pa_cxc_aplicar_depositos`): cada línea anticipo→factura; lo aplicado no supera el balance del anticipo ni el de la factura; misma moneda. **[I]** `Balance_deposito`/`Totdep` = balance restante de los anticipos (T000000001 aplicó todo y quedó en 0).
- **[I] Anulación (Dapper):** sin procedimiento. Se replica el patrón de las demás anulaciones: mismas validaciones (empleado, periodo, permiso 1001), sólo si no tiene aplicaciones (`balreg = totreg`); `nulo=1`, `feccan/notcan/usucan`, `balreg=0` (como `J000000003` del legacy), anula el asiento si existe y audita con `pa_gen_auditoria_cancelacion` («COBRO POR ADELANTADO»), todo en una transacción con bloqueo del cliente. El legacy no dejó auditoría en ese caso.

## Defectos heredados de los procedimientos (se llaman tal cual)

1. `pa_cxc_registros` y `pa_cxc_registros_detalles`, `pa_cxc_cheques_devueltos`, `pa_cxc_cobros_adelantado`: nunca asignan `@nCodcli` (ni `@Rnccli`) desde el XML; `Balcli` se calcula con cliente NULL y las validaciones de RNC no se cumplen nunca.
2. `pa_cxc_registros` en modo MODIFICAR lee `codtra` de `cxpdbfregistros` (CxP), y llama la secuencia NCF con parámetros inexistentes.
3. `pa_cxc_registros_detalles`: `mongra`, `monexe` y `mongraesp` del detalle toman el mismo valor `Mongraesp` (se envía 0).
4. `pa_cxc_chequesfuturos_cancelacion`: llama `pa_gen_auditoria_cancelacion` con `@idingreso` (no existe) y por eso siempre termina en error y revierte; además suma `pagfut` en vez de restarlo. La web avisa del defecto y muestra el mensaje del procedimiento.
5. `pa_cxc_cheques_devueltos` no actualiza el balance del cliente; su anulación no verifica cobros aplicados (la API sí).
6. `pa_cxc_registros`/`_detalles`, `pa_cxc_cobros_adelantado`: el concepto que pasan a contabilidad se trunca a 20 caracteres (`varchar(20)`).
7. `pa_cxc_otros_ingresos`/`pa_cxc_cobros_adelantado`: con `Codtra` vacío detectan la fila de contabilidad con número en blanco que existe en `duke` y pasan «MODIFICAR»; `pa_con_registros` lo corrige a «INSERTAR» porque el número viene vacío.

## Contratos HTTP (`/api/cxc/processes`)

| Método y ruta | Permiso |
| --- | --- |
| `GET catalogs` (bancos, cuentas bancarias, tipos NCF, tipos de ingreso, monedas, vendedores) | cualquiera de los 14 códigos |
| `GET customers/{id}/pending-invoices?currency=` | 46, 47, 104 o 106 |
| `GET customers/{id}/advances` | 106 o 110 |
| `POST {kind}/preview` y `POST {kind}` (201) | proceso + Crear |
| `GET {kind}/{number}` | consulta o proceso + Consultar |
| `POST {kind}/{number}/cancel` `{date, reason}` | proceso + Cancelar |
| `POST advances/applications` | 106 + Crear |

`kind`: `invoice-records`, `collections`, `notes`, `other-income`, `returned-checks`, `future-checks`, `advances`. `accounting: null` usa la codificación propuesta; `[]` graba sin asiento. Errores `ProblemDetails`: `Cxc.InvalidDocument` (400), `Cxc.CustomerNotFound`/`Cxc.DocumentNotFound` (404), `Cxc.InvoiceNotAvailable`, `Cxc.ExceedsBalance`, `Cxc.CannotCancel` (409), `Cxc.AccountingNotBalanced`, `Cxc.AccountingAccountInvalid`, `Cxc.InvalidContext` (400), `Cxc.ProcedureFailed` (500, mensaje del procedimiento).

**Consultas (listas):** reutilizan los endpoints de reportes, que ahora aceptan también los códigos de consulta y proceso: registros 51 + 59/45 (sólo `tipreg=1`), cobros 53 + 60/46, notas 54 + 61/47, otros ingresos 57 + 62/48; cheques devueltos, anticipos y cheques futuros ya aceptaban 63/49, 110/106 y 109/104. Catálogos y búsqueda de clientes de reportes aceptan además 59, 61, 62, 45, 46, 47 y 48.

## Interfaz web

- Menú «Cuentas por cobrar» (Financiero) → `/cuentas-x-cobrar`: tarjetas de los procesos autorizados (Consultar, Nuevo, Aplicar a facturas).
- `/cuentas-x-cobrar/{registros-facturas|recibos-ingresos|notas-debito-credito|otros-ingresos|cheques-devueltos|cheques-futuros|cobros-adelantado}`: consulta con rango (máx. 366 días), cliente (SlimSelect remoto), estatus y tipo de nota; tarjetas en móvil y tabla en escritorio.
- `…/nuevo`: formulario por proceso; facturas pendientes con «Saldar» y validación de balance en línea; «Distribuir el pago» a las más antiguas; «Revisar» pide la vista previa al servidor (totales y codificación editable) y «Grabar» crea; botones deshabilitados durante el envío y datos conservados tras error.
- `…/{número}` y `…/{número}/imprimir`: documento con formato de los FRX (encabezado, cliente, detalle, formas de pago, suma en letras, balance anterior/actual en recibos, asiento) e impresión del navegador; anular con diálogo de fecha y motivo.
- `/cuentas-x-cobrar/cobros-adelantado/aplicar`: anticipos con balance y facturas del cliente.
- Permisos web en `modules/security/routes/cxc.ts` (`cxcRoutes`, `cxcRouteAccess`, `cxcActionPairs` integrados en `access.ts`).

## QA

- Backend `CxcProcessesTests` (35 casos): reglas de neto/retenciones, tope de balance y de `pagfut`, notas proporcional/exenta y NCF, totales de registro, codificación de cheque devuelto, aplicación de anticipos, cuadre contable, XML de cobro y de contabilidad, servicio con dobles (totales del servidor, cuentas inactivas, contexto inválido), 401/403/201/409 por código y capacidad, detalle por consulta o proceso, listas de reportes con 59–62. Ninguna prueba abre SQL.
- Frontend `cxcProcesses.test.ts`: neto, validaciones, distribución, codificación, suma en letras, contratos Zod, rutas/permisos y comando enviado.
- QA real 2026-11-05 ([informe](qa/cxc-procesos-qa-real-20261105.md)): consultas y detalles correctos contra `duke`; las escrituras reales fueron bloqueadas por el control de permisos del entorno y siguen pendientes.
- **[P]** Sin prueba de escritura real (decisión del brief: no ejecutar procedimientos); falta QA autenticada en navegador a 390/768/1440 px y comparar impresiones con el legacy.
