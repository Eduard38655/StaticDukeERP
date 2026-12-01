# Auditoría de procedimientos no usados (duke)

Fecha: 2026-11-05 · Alcance: los 52 procedimientos almacenados de `duke` que el código de `src/` no cita por nombre.

## Método

- Definiciones leídas con `OBJECT_DEFINITION` (copias en el scratchpad de la ola 3). **No se ejecutó ningún procedimiento ni se hizo DDL/DML**: solo `SELECT`.
- Dependencias de `sys.sql_expression_dependencies` + filas de `sys.partitions` en `duke`, `duke2`, `duke_comun` y `Utilitarios`; SQL dinámico y nombres de 3 partes revisados a mano en la definición.
- Llamadores internos: `SELECT name FROM sys.procedures WHERE OBJECT_DEFINITION(object_id) LIKE '%<nombre>[^a-z0-9_]%'`, cruzado con los SP que el código sí ejecuta.
- Equivalentes en el repo: búsqueda (Grep) de nombres de SP y tablas en `src/`. Secuencias: `invdbfsecuencias` (`numero`, `ultsec`).
- Etiquetas: **[C]** confirmado (definición/datos/código), **[I]** inferido, **[P]** pendiente.

## Resumen

| Clase | Cantidad | Significado |
|---|---|---|
| (a) NO APLICA | 30 | Otra instalación, tablas inexistentes o vacías sin uso en Villa Lubri, o tarea de servidor/operación |
| (b) REEMPLAZADO / CUBIERTO | 19 | Otro SP o consulta ya usada, llamado internamente por un SP que la web usa, o copia de respaldo |
| (c) PROCESO REAL | 3 | 2 implementados en esta ola (transferencias) + 1 **PENDIENTE** (`pa_gen_bitacora`) |

Configuración leída: `invdbfconfiguracion` 2046 (balance de cliente por empresa) = **0**; 95100 (tipo de comprobante e-NCF) = **2**; 10000 (impresoras fiscales) = **0**.

## Detalle por procedimiento

| Procedimiento | Qué hace (1 línea) | Tablas y datos (existencia/filas) | Clase | Reemplazo o motivo / evidencia |
|---|---|---|---|---|
| `pa_act_depreciacion` | Calcula y asienta la depreciación de activos fijos (`pa_con_registros`). | `actdbfactivos`, `actdbfdepreciacion`, `actdbfdetdepreciacion`: **no existen** en duke/duke2/duke_comun. | (a) | [C] Módulo de activos fijos no instalado. |
| `pa_ban_codificacion_contable` | Graba la codificación contable de solicitudes de cheque (`bandbfcodificar`/det) y crea el tipo contable si falta. | `bandbfcodificar` 0, `bandbfdetcodificar` 0 (duke2 0). | (b) | [C] Lo llaman `pa_ban_solicitud_cheques_cxp` y `pa_ban_solicitud_cheques_egresos`, que la web ejecuta en `Infrastructure/.../CxpProcesos/CxpProcesses.cs`. |
| `pa_caj_debcre` | Notas de débito/crédito de caja chica con asiento contable. | `CajdbfDebCre` 0, `cajdbfregistros` 0 (duke y duke2). | (a) | [C] Sin datos de caja chica; [I] sin uso en Villa Lubri. Ver Pendientes. |
| `pa_caj_movimiento_caja_chica` | Reporte de movimientos de caja chica (facturas, N/C, reposiciones). | `cajdbfregistros` 0, `cajdbfreposicion` 0, `cajdbfdetreposicion` 0, `cajdbfdebcre` 0. | (a) | [C] Tablas vacías en duke y duke2; [I] reporte sin datos. |
| `PA_Comprime_Backup` | Comprime `.bak` con 7-Zip vía `xp_cmdshell` (ruta `E:\Backup_Sps\Backup_Transporte_Espinal\`). | Ninguna tabla de negocio. | (a) | [C] Tarea de servidor de otra instalación (Transporte Espinal). |
| `pa_con_cambiocuentas` | Reemplaza una cuenta contable por otra en todo `condbfdetregistros`, con auditoría. | `condbfcambiocuentas`/`_Detalle`: **no existen**; `condbfdetregistros` 15 317. | (a) | [C] `specs/migration/accounting-sql-contracts.md` § «Cambio de cuentas y pase»: no implementable sin crear objetos. |
| `pa_con_genera_secuencia` | Incrementa `condbftipos.ultsec` y arma el número de asiento. | `condbftipos` 41. | (b) | [C] Lo llaman `pa_con_registros` (usado por la web vía los SP contables) y `pa_ban_codificacion_contable`. |
| `pa_cxc_cliente_balance` | Saldo del cliente por moneda (OUTPUT): suma `balreg` con `nulo = 0`; con config 2046 = 0 suma `duke` + `duke2`. | `cxcdbfregistros` duke 36 402, duke2 1 885; config 2046 = 0. | (b) | [C] Lectura auxiliar invocada por 24 SP de escritura, entre ellos `pa_inv_ventas_villa_lubri`, `pa_inv_factura`, `pa_cxc_cobros`, `pa_cxc_debcre`, `pa_cxc_aplicar_depositos` y `pa_Inv_devoluciones_ventas`, que la web usa. La web lee el saldo de `Duke_Comun.dbo.cxcdbfclientes.balcli` (`Invoices/InvoiceService.cs`, `GeneralInvoiceService.cs`, `InvoiceEditingService.cs`) y los saldos por documento de `cxcdbfregistros.balreg` (`Cxc/CxcReportQueries.cs`, `Cxc/CxcProcessStore.cs`). |
| `pa_cxc_cliente_relacion_cumpleano` | Lista clientes por mes/día de cumpleaños, con balance y última factura. | `view_cxcdbfclientes`; clientes con `mesnac`/`dianac` > 0 en duke_comun: **1**. | (a) | [C] Prácticamente sin datos de nacimiento; [I] reporte sin uso. (El cumpleaños de **empleados** ya existe en `modules/nomina`.) |
| `pa_cxc_clientes` | Alta/modificación de cliente (XML) en `duke_comun..cxcdbfclientes` + correos. | `cxcdbfclientes` 49 759; `cxcdbfclientes_correos` 0. | (b) | [C] `Customers/CustomerQueries.cs` inserta/actualiza `duke_comun.dbo.cxcdbfclientes` directamente. |
| `pa_cxc_cobros_depositos` | Aplica cobros adelantados (depósitos) a facturas, secuencia 61. | `cxcdbfcobros_depositos` 2, `cxcdbfcobrosadelantos` 2. | (b) | [C] Misma secuencia 61 y mismas tablas que `pa_cxc_aplicar_depositos`, que usa `Cxc/CxcProcessStore.cs`. |
| `pa_cxc_factura_recurrente` | Factura recurrente CxC masiva por cursor (secuencia 30, NCF y asiento «FT»). | Secuencia 30 `ultsec` = 1; `cxcdbfdetregistrosfacturas` 2 filas / 1 documento; `cxcdbfregistros` con prefijo C: 1. | (a) | [I] Sin uso real. El registro unitario de facturas CxC ya está cubierto por `pa_cxc_registros_detalles` (`CxcProcessStore.cs`). |
| `pa_cxc_factura_recurrente_iguala` | Variante de la anterior con cuentas de CxC/prima en US$ e ingreso/ITBIS en RD$. | Igual que la anterior. | (a) | [I] Igual que la anterior (variante «iguala» sin uso). |
| `pa_cxc_recibos_ingresos` | Recibo de cobro: encabezado, detalle y rebaja de `balreg` (secuencia 31). | `cxcdbfcobros` 10 619, `cxcdbfdetcobros` 36 108. | (b) | [C] Misma secuencia 31 y mismas tablas que `pa_cxc_cobros`, que la web ejecuta (`Cxc/CxcProcessStore.cs`). [I] variante anterior. |
| `pa_cxp_movimientos_suplidor` | Movimientos del suplidor: facturas, pagos y N/D-N/C por fecha y moneda. | `cxpdbfregistros` 10 711, `cxpdbfpagos` 2 201, `CxpdbfDebCre` 103, `cxpdbfsuplidor` 158. | (b) | [C] Lo cubre el estado de cuenta `CxpReportes/CxpBancosReports.cs` `StatementAsync`; defecto D5 en `cxp-bancos-spec.md` (rotula tipreg 1 al revés). |
| `pa_cxp_pagos_depositos` | Aplica pagos adelantados (egresos) a facturas CxP (secuencia 46). | `cxpdbfpagos_depositos` 0, `cxpdbfdetpagos_depositos` 0, `cxpdbfegresos` 4. | (b) | [C] Reemplazado por `pa_cxp_aplicar_depositos` (`CxpProcesos/CxpProcesses.cs`); D4 en `cxp-bancos-spec.md`: llama `pa_con_registros` sin parámetros obligatorios. |
| `pa_Cxp_Suplidor` | Alta/modificación de suplidor por parámetros. | `CxpdbfSuplidor` 158. | (b) | [C] `Suplidores/SuplidorQueries.cs` inserta/actualiza `dbo.cxpdbfsuplidor`. Su único llamador (`pa_caj_registros_facturas`) no lo ejecuta la web. |
| `pa_cxp_suplidor_balance` | Saldo del suplidor por moneda (OUTPUT): `SUM(balreg)` **sin filtrar `nulo`**. | `cxpdbfregistros` 10 711. | (b) | [C] Lo llaman `pa_cxp_pagos`, `pa_cxp_aplicar_depositos`, `pa_cxp_registros_facturas`, `pa_Inv_compras_cancelacion` y `pa_Inv_devoluciones_compras_cancelacion` (usados). La web calcula el saldo en `CxpProcesos/CxpProcesses.cs` (l. 89, con `nulo = 0`), `Cxp/CxpQueries.cs` y `CxpReportes/CxpBancosReports.cs`. |
| `pa_equ_cuadre_combustibles_cancelacion` | Cancela el cuadre de combustibles de equipos. | `equdbfcuadrecombustibles`, `equdbfTanques`, `equdbfvehiculos`: **no existen**. | (a) | [C] Módulo de combustible de otra instalación. |
| `PA_Fac` | `SELECT invdbfventas.*` por rango de números y cliente. | `invdbfventas` 531 713. | (b) | [I] Consulta trivial cubierta por los listados de facturas (`Invoices/InvoiceService.cs`). |
| `PA_gen_Actualiza_Rnc_DGII` | Descarga `DGII_RNC.zip` de dgii.gov.do con `xp_cmdshell`/PowerShell y carga `Utilitarios..DGII_RNC`. | `Utilitarios..DGII_RNC` 2 773 005. | (a) | [C] Excluido por regla: nunca descargar ni usar `xp_cmdshell`. |
| `pa_gen_bitacora` | Inserta un evento en la bitácora general (`gendbfbitacora`): usuario, PC, módulo, proceso, evento y detalle XML. | `gendbfbitacora` **11 564** (INV/FACTURACION 11 385; CXP pagos 120; ajustes 37; devoluciones 22; 14-mar a 27-jul-2026). | **(c) PENDIENTE** | [C] Ningún SP lo llama y `src/` solo **lee** la tabla (`Platform/PlatformQueries.cs`). [I] El cliente FoxPro lo invoca al facturar, pagar CxP, ajustar y devolver, y la web no deja ese rastro. |
| `pa_gen_genera_secuencia_eNCF` | Secuencia e-NCF en `gendbfsecuencia_eNCF`. | `gendbfsecuencia_eNCF`: **no existe**. | (a) | [C] Versión obsoleta; la secuencia e-CF actual sale de `ncfdbfencf_secuencia` dentro de `pa_gen_genera_secuencia_ncf`. |
| `pa_gen_genera_secuencia_ncf` | Siguiente NCF: si config 95100 = 2 usa `ncfdbfencf_secuencia` (vigente y `secuencia < fin`); si no, usa `gendbfncf`. | `ncfdbfencf_secuencia` 10, `ncfdbfencf_tipos` 10, `gendbfncf` 11. | (b) | [C] Lo invocan internamente `pa_inv_ventas_villa_lubri`, `pa_inv_factura`, `pa_cxc_registros_detalles`, `pa_cxc_debcre`, `pa_Inv_compras`, `pa_cxp_registros_facturas` y `pa_Inv_devoluciones_ventas` (usados por la web). |
| `Pa_gen_llena_DGII` | `BULK INSERT` de un archivo del servidor (ruta por parámetro) y `MERGE` a `Utilitarios..DGII_RNC`. | `DGII_RNC` 2 773 005. | (a) | [C] Importación: tarea de servidor fuera de la web. Consulta del padrón cubierta (b): `Customers/CustomerQueries.cs`, `Invoices/InvoiceService.cs`, `Views/clientes/useRncLookup.ts`. |
| `Pa_Gen_Llena_Tabla_RNC_DGII` | `BULK INSERT` desde `C:\TXT\Descargas\TMP\DGII_RNC.txt` e inserción de los RNC nuevos. | Igual. | (a) | [C] Igual que el anterior. |
| `pa_gen_permisos` | `MERGE` de permisos de usuario (`nomdbfpermisos` y `nomdbfpermisos2`) desde XML. | `nomdbfpermisos` 2 672, `nomdbfpermisos2` 378. | (b) | [C] La web usa `pa_gen_permisos_usuarios` (`Catalogos/PermisosUsuarioStore.cs`). |
| `pa_inv_actualiza_existencia` | Recalcula `duke_comun..invdbfproductos.exipro` sumando compras, ventas, devoluciones y ajustes de duke + duke2. | Productos 3 679; ventas detalle 2 021 518 (duke) y 381 (duke2), etc. | (a) | [I] Utilidad de mantenimiento/reparación, no un proceso de usuario. Omite transferencias, conduces, inventario inicial y el kardex `invdbfregistros`, así que puede dar existencias erróneas. |
| `pa_inv_conduces_diesel` | Conduce de salida, variante «diesel» (rebaja por `numord`). | `invdbfconduces` 0, `invdbfdetconduces` 0; secuencia 8 `ultsec` 0. | (a) | [C] La web usa `pa_inv_conduces` (`InventoryProcesses/SqlDeliveryNoteStore.cs`); variante de otra instalación. |
| `pa_inv_existencia_almacen` | Su cuerpo activo solo devuelve `exipro` del maestro e ignora `@almacen` (lo demás está comentado). | `duke_comun..InvdbfProductos` 3 679. | (b) | [C] La existencia por almacén la da «Inventario a la fecha» (`pa_inv_inventario_fecha`, `/api/inventory/reports/stock-as-of`); ver `backend-remaining-coverage.md`. |
| `pa_inv_factura_salon` | Facturación variante «salón» (vouchers, conduces, pedidos, cotizaciones). | Tablas comunes de ventas; `invdbfventas2` 0, `invdbfconduces` 0. | (a) | [C] Variante de otra instalación; la web factura con `pa_inv_ventas_villa_lubri`. |
| `pa_inv_ordenes_compras_cementero` | Orden de compra variante «cementero» (secuencia 5). | `invdbfordenes` 1, `invdbfdetordenes` 1. | (a) | [C] La web usa `pa_inv_ordenes_compras` (`InventoryProcesses/SqlPurchasingProcessStore.cs`, misma secuencia 5). |
| `PA_Inv_Productos` | SQL dinámico `SELECT ... FROM invdbfproductos WHERE ` + condición libre. | `duke..invdbfproductos` **0** (el maestro real está en duke_comun). | (b) | [C] Inyectable y sin datos (tabla local vacía). Búsqueda de productos cubierta por `Inventory/InventoryQueries.cs` sobre `Duke_Comun.dbo.invdbfproductos`. |
| `pa_Inv_transferencias` | Transferencia entre almacenes: encabezado, detalle, secuencia 70 «A» y salida vía `pa_inv_registros`. | `Invdbftransferencia` 0, `InvDbfdetTransferencia` 0 (duke2 0); secuencia 70 `ultsec` 0. | (c) IMPLEMENTADO | [C] Ola 3: API `/api/inventory/transfers` (listar, consultar, crear) y web `/inventario/transferencias`; arnés QA `scratchpad\qa3-transferencias`. Ver defectos. |
| `pa_Inv_transferencias_cancelacion` | Anula la transferencia: devuelve la entrada al almacén de origen y registra auditoría de cancelación. | Igual; `nomdbfpermisos2` 378; `condbfregistros` 5 677. | (c) IMPLEMENTADO | [C] Ola 3: `/api/inventory/transfers` (anular). Exige permiso 9 de `nomdbfpermisos2` para fechas anteriores y período contable abierto. |
| `PA_Inv_Ventas` | Facturación antigua (parámetros sueltos, secuencia por tipo de factura, kardex `duke_comun..invdbfregistros`, `invdbfventas2`). | `invdbfventas2` 0; `duke_comun..invdbfregistros` 50 216. | (b) | [C] Versión antigua reemplazada por `pa_inv_ventas_villa_lubri` (`Invoices/InvoiceService.cs`, `GeneralInvoiceService.cs`). |
| `pa_inv_ventas_linares` | Facturación variante «Linares». | Tablas comunes de ventas; `cxcdbfrncclientes` 0. | (a) | [C] Otra instalación. |
| `pa_inv_ventas_villa_lubri_03-06-2026` | Copia con fecha de `pa_inv_ventas_villa_lubri`. | Mismas tablas. | (b) | [C] Respaldo; la web usa `pa_inv_ventas_villa_lubri`. |
| `pa_ncf_Detalle_operaciones` | Documentos (ventas, devoluciones, compras B11/E41, CxC, N/C y otros) por prefijos de NCF y rango de fechas. | `invdbfventas` 531 713, `invdbfdevventas` 223, `invdbfCOMPRAS` 10 655, `cxcdbfregistros` 36 402, `cxcdbfdebcre` 54, `cajdbfregistros` 0. | (b) | [I] Cubierto por la consulta e-CF (`Ecf/EcfSql.cs`, réplica de `pa_ncf_Consulta_Estatus`, filtro por tipo) y por el detalle 606/607/608 (`NCF/FiscalGenerationSql.cs`). Config 95100 = 2: solo se emiten e-CF. |
| `Pa_ncf_Email_Baja_Existencia_encf` | Correo (`sp_send_dbmail`) cuando quedan pocas secuencias e-NCF. | `ncfdbflog_alerta` 0; `gendbfencf_respuesta` 7 938. | (a) | [C] Tarea de servidor (Database Mail, perfil `PerfilCorreoGmail`); log de alertas vacío. |
| `Pa_ncf_Email_vencimiento_encf` | Correo por vencimiento de secuencias e-NCF. | `ncfdbfencf_secuencia` 10; `ncfdbflog_alerta` 0. | (a) | [C] Igual que el anterior. |
| `Pa_NCF_Email_vencimiento_p12` | Correo por vencimiento del certificado `.p12`. | `ncfdbflog_alerta` 0. | (a) | [C] Igual que el anterior. |
| `pa_nom_registros_empleados` | Registro de ingresos/deducciones por empleado (encabezado + detalle XML). | `nomdbfingresosdeducciones` 0, `nomdbfdetingresosdeducciones` 0 (duke y duke2). | (a) | [C] Tablas vacías; [I] sin uso. Las cita `specs/14-recursos-humanos-nomina.md`; queda para cuando se defina nómina. |
| `pa_pre_cargar_mora` | Carga mora de préstamos según configuración. | `predbfprestamos`, `predbfdetprestamos`, `predbfmora`: **no existen**. | (a) | [C] Módulo de préstamos (casino) no instalado. |
| `pa_pre_cargar_mora_cacino` | Mora del 10 % cada 15 días, variante casino. | Igual: **no existen**. | (a) | [C] Igual que el anterior. |
| `pa_pre_cliente_balance` | Saldo de préstamos del cliente (OUTPUT). | Igual: **no existen**. | (a) | [C] Solo lo llaman `pa_pre_cobros` y `pa_pre_prestamos_casinos`, que también son (a). |
| `pa_pre_cobros` | Cobro de cuotas de préstamos. | `predbfcobros`/det: **no existen**. | (a) | [C] Igual que el anterior. |
| `pa_pre_nota_credito` | Nota de crédito de préstamos. | `predbfnota_credito`/det: **no existen**. | (a) | [C] Igual que el anterior. |
| `pa_pre_prestamos_casinos` | Alta de préstamos de casino (secuencia 50). | `predbfprestamos`/det/registros: **no existen**. | (a) | [C] Además, la secuencia 50 en duke es «PRESTAMOS NOMINA» (`ultsec` 6): habría colisión. |
| `pa_sin_registros_tickets` | Tickets de vehículos con NCF (secuencia 121). | `vehdbfregistros`/det: **no existen**; secuencia 121 no existe en `invdbfsecuencias`. | (a) | [C] Otra instalación. |
| `pro_Agrega_registro_Configuracion` | Inserta o actualiza la definición de un parámetro en `invdbfconfiguracion`. | `invdbfconfiguracion` 669. | (a) | [I] Script de instalación/versión del proveedor. La edición de valores la cubre `pa_gen_configuracion` (`Catalogos/ConfiguracionStore.cs`). |
| `usp_ConsultarEmpleados` | `SELECT` de empleados por código o nombre. | `nomdbfempleados` 55. | (b) | [C] Lecturas equivalentes en `Employee/EmployeeQueries.cs` y `Catalogos/CatalogoMapeos.cs`. |

## Defectos heredados relevantes

- **Transferencias (`pa_Inv_transferencias`)** [C]:
  - Solo registra la **salida** del almacén de origen (`pa_inv_registros` con `@Entrada_salida = 2`). No registra la entrada en el destino y no existe ningún SP de recepción, aunque las columnas `Esttra`, `Usurec`, `Fecrec` y `Horrec` existen y se llenan desde el XML.
  - La secuencia se genera siempre con `@nIdsucursal = 1`.
  - `pa_inv_registros` lee los nodos `Cantidad`/`Precio`, mientras que el `INSERT` del detalle lee `Cantra`/`Pretra`. La API envía ambos.
- **Cancelación de transferencias** [C]:
  - Devuelve la **entrada** al almacén de origen con tipo `'CANC. TRANSF.'`.
  - Rechaza las transferencias recibidas (`Esttra = 1`).
  - Exige período contable abierto (`fun_gen_obtener_estatus_periodo_contable`) y el permiso 9 de `nomdbfpermisos2` para fechas anteriores a hoy.
- **`pa_cxc_cliente_balance`** [C]: con la config 2046 = 0 suma el saldo de `duke..cxcdbfregistros` + `duke2..cxcdbfregistros`. Con cualquier otro valor usa solo la base local. El `balcli` que se graba en los documentos incluye entonces la segunda empresa.
- **`pa_cxp_suplidor_balance`** [C]: no filtra `nulo`, a diferencia de la web (`CxpProcesses.cs` l. 89 filtra `nulo = 0`). `CxpProcesses.cs` l. 812, que replica `balsup` con `moneda = 1`, tampoco filtra `nulo`, igual que el legado.
- **`PA_Inv_Productos`** [C]: SQL dinámico concatenado (inyectable) y sobre la tabla local `duke..invdbfproductos`, que está vacía.
- **`pa_inv_actualiza_existencia`** [C]: recalcula `exipro` sin transferencias, conduces ni inventario inicial; no usarlo como fuente de existencias.
- **`pa_cxp_pagos_depositos`** (D4) y **`pa_cxp_movimientos_suplidor`** (D5): ya documentados en `cxp-bancos-spec.md`.

## Pendientes

1. **[P] `pa_gen_bitacora` / `gendbfbitacora` (nueva (c) PENDIENTE)**: la tabla tiene 11 564 eventos reales del cliente FoxPro, casi todos de facturación (14-mar a 27-jul-2026). La web la muestra en Plataforma pero no escribe en ella al facturar, pagar CxP, ajustar ni devolver. Falta decidir si la web debe seguir alimentando la bitácora legacy (llamando `pa_gen_bitacora` con `Modulo`/`Proceso`/`Evento`/`Documento`) o si su propia auditoría la sustituye. No se implementó.
2. **[P] Caja chica**: `pa_caj_debcre` (N/D-N/C) y `pa_caj_movimiento_caja_chica` (reporte) quedan como (a) porque las tablas están vacías. Si Villa Lubri empieza a usar caja chica, serán procesos faltantes junto a los gastos y reposiciones que ya existen en `CajaChica/CajaChicaQueries.cs`.
3. **[P] Recepción de transferencias**: el legado no tiene SP de recepción ni entrada en el destino. Antes de dar por completo el flujo, la decisión de negocio (entrada en el destino al crear o al recibir) requiere confirmación del usuario.
4. **[P] Saldo de cliente multiempresa**: confirmar que `balcli` y el límite de crédito que usa la web deben incluir duke2, que es lo que hace el legado con 2046 = 0.
