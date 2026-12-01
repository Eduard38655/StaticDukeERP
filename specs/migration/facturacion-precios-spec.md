# Facturación pendiente, listas de precios, ProFormas y comisiones

Fecha: 2026-11-05 (ola 2). Estado: **implementado en API y web; validado con dobles y lecturas reales; escrituras reales pendientes del coordinador** (arnés `qa2-facturacion`). Prefactura y su flujo no se tocaron. No se creó ni alteró ningún objeto SQL. Investigación: solo `SELECT` y `OBJECT_DEFINITION` en `.`/duke, duke2 y duke_comun, FRX de `C:\Sistema_SPS\Reports` y `SPS_Errores.log`.

Etiquetas: **[C]** confirmada, **[I]** inferida, **[P]** pendiente.

## Alcance y estado

| Código | Proceso | Estado | API | Web |
| --- | --- | --- | --- | --- |
| 7 | Convertir cotización/pedido en factura | Completo | `GET /api/invoices/sources/{cotizacion\|pedido}/{n}`, `POST /api/invoices/conversions` (7 Crear) | `/inventario/factura-general?origen=cotizacion\|pedido&numero=` y formulario «Facturar documento» |
| 7 | Convertir conduce en factura | **Pendiente con evidencia** (ver abajo) | — | — |
| 7 | Modificar factura | Completo con `pa_inv_factura` tal cual | `GET /api/invoices/{n}/editable`, `PUT /api/invoices/{n}` (7 Modificar) | `/inventario/factura-general?modificar=`; botón «Modificar factura» en `/inventario/factura/{n}` |
| 1 / 704 [I] | Listas de precios | Completo (mantenimiento) | `GET/POST /api/price-lists`, `GET/PUT /{n}`, `POST /{n}/cancel` | `/ventas/listas-precios` |
| 1 / 704 [I] | Precios especiales 1-4 por unidad | Completo | `GET/PUT /api/price-lists/unit-prices` | pestaña «Precios especiales» |
| 1/704/7/10/11 [I] | Precio sugerido | Consulta | `GET /api/price-lists/resolve` | pestaña «Consultar precio» |
| 45 / 59 / 51 [I] | ProFormas: crear, modificar, anular, consultar, imprimir | Completo (anulación falla por defecto del SP) | `/api/proformas` (GET, GET `{n}`, `{n}/print`, `concepts`, `preview`, POST, PUT `{n}`, POST `{n}/cancel`) | `/ventas/proformas` (`?nueva=1`, `?numero=`, `&editar=1`, `&imprimir=1`) |
| 53 / 60 [I] | Comisiones por cobros (FRX 001/004/005) | Completo; 002/003 (metas) pendientes | `GET /api/commissions?from&to&sellerId&basis&rates` | `/ventas/comisiones` |
| 105 | Cierre de facturación | Sin cambios: no existe otro flujo | (ya existe consulta) | (ya existe) |

Permisos: ninguna de listas/ProFormas/comisiones tiene programa en `dbo.invdbfprogramas` [C]; se reutilizan PRODUCTOS 1 / CAMBIO DE PRECIO 704, REGISTROS DE FACTURAS CxC 45 (proceso) / 59 (consulta) / 51 (reporte) y RECIBOS DE INGRESOS 53 (reporte) / 60 (consulta) [I]. Ningún `-1`.

## 1. Factura (programa 7)

### Qué SP usa el legacy
- **[C]** `SPS_Errores.log` registra `INVPROVENTAS ... Could not find stored procedure 'pa_inv_ventas_villa_lubri'`: el formulario de facturación del escritorio llama a `pa_inv_ventas_villa_lubri` (el mismo que la web).
- **[C]** `pa_inv_ventas_villa_lubri` siempre inserta (genera número aunque `Proceso = MODIFICAR`); marca cotización (`refcot`, `numfac`), pedido (`refped`, `estped`) y prefactura; **no** marca conduces.
- **[C]** `pa_inv_factura` es el único SP con ruta de modificación (revierte inventario, borra/reinserta detalle y CxC, actualiza cabecera). Su `INSERTAR` es inutilizable: omite `totcam`, `emacli`, `desveh` (NOT NULL sin default).
- **[C]** `Duke_Comun.dbo.invdbfregistros` no tiene ningún movimiento `MODIF. VENTA` (desde 2026-02-24): la modificación nunca se ejecutó en esta instalación. Usar `pa_inv_factura MODIFICAR` es **[I]**.
- **[C]** 3 160 cotizaciones y 2 pedidos sin ninguno facturado; 0 conduces en duke (configuración 208 = 0: los conduces no rebajan inventario).

### Conversión cotización/pedido
`ConvertAsync` reutiliza el núcleo de `CreateGeneralAsync` (mismo cálculo, validaciones, XML y `Referencia_proceso = WEBGEN`) y solo añade `Numcot`/`Numped`; el SP marca el origen en su transacción **[C]**. Bajo el bloqueo de facturas y el de cotizaciones (`DukeERP:invdbfcotizaciones:write`) o pedidos, la API exige: origen único, no anulado, no facturado (`numfac`/`estped` vacío) y mismo cliente; si no, 404/409/400 sin llamar al SP. Las líneas se precargan en pantalla y son editables [I]. Cálculo: regla de ITBIS del proyecto (ITBIS = bruto con descuento − base), igual que pedidos y factura general.

### Conduce → factura: pendiente
**[C]** El SP del legacy no marca conduces; el único que lo hace (`pa_inv_factura INSERTAR`, nodo `Detalle_conduce`) falla por las columnas NOT NULL; en este sistema los conduces se generan **desde** facturas (`pa_inv_conduces` descuenta `balance_conduce`) y no guardan `numfac`, de modo que convertir uno en factura podría facturar dos veces. Sin datos (0 conduces). Requiere decisión del propietario.

### Modificación
- Campos modificables: productos, cantidades, precios, descuentos, vendedor, comentario, pagos de contado, vencimiento de crédito. Cliente, comprobante, condición, fecha, número y NCF se conservan (el SP no regenera NCF ni secuencia) [I].
- Bloqueos previos al SP: anulada; taller `venlub = 1` (flujo de prefactura); `faccer ≠ 0` (en cuadre); e-CF con `encf_trackid`/`encf_estatus` (enviado a DGII → nota de crédito) [I]; voucher aplicado (el SP lo volvería a rebajar) [I]; conduces (`cancon > 0`), devoluciones (`candev > 0`), abonos (`balreg ≠ totreg`) — mismas validaciones del SP **[C]**; productos repetidos; período contable cerrado o inexistente (`fun_gen_obtener_estatus_periodo_contable`) [I]. Control optimista: `originalTotal` debe seguir igual (409).
- **[C] datos:** todas las facturas anteriores a marzo 2026 tienen `cancon = canven` y quedan bloqueadas por el propio SP; las recientes con e-CF enviado también. En la práctica se modifican ventas web sin NCF o no enviadas.
- XML: el de la factura general más `Proceso = MODIFICAR`, `Numfac`, `Tipo_ncf` vacío (sus validaciones de RNC solo aplican al emitir), y los valores guardados de `Horfac`, `Codtra`, `Codusu`, `Sucursal`, `Codalm`, `Moneda`, `Tasa`, `Reffac`, `Referencia_proceso`, `Fechacobro`, etc., porque el `UPDATE` los reescribe. `@Contabilidad_xml = <Encabezado />`. Enteros sin decimales.
- Resultado: `Retorno = número` → éxito y relectura de `totfac`; `cErrorMessage` sin `cErrorNumber` → 409 con el mensaje de validación; `cErrorNumber`/excepción → 500 genérico (el mensaje del SP solo se registra en el log).

### Defectos heredados de `pa_inv_factura` MODIFICAR (se llama tal cual)
1. El reverso de inventario usa `contenido` (siempre 1, **[C]** 176 784/176 784 líneas) como cantidad: devuelve 1 unidad por línea y luego rebaja la cantidad nueva. La pantalla lo advierte; QA usa facturas con cantidades 1.
2. El balance del cliente se calcula antes de borrar la CxC anterior: `Balcli` de CxC y `cxcdbfclientes.balcli` quedan inflados por el total anterior en facturas a crédito en pesos.
3. La CxC reinsertada pierde `Ncfreg`, `Fec_ven_ncf` y `Codtra` (vacíos).
4. No genera asiento contable ni valida anulación/período.

## 2. Listas de precios y precios especiales
- **[C]** `Duke_Comun.dbo.invdbflistaprecios` (numreg, fecreg, desreg, nulo; PK numreg) y `invdbfdetlistaprecios` (numreg, codpro, coduni, prepro, orden) están vacías; `invdbflistasproductos`/`invdbfdetlistasproductos` también (las usa el reporte de lista de productos).
- **[C]** Ningún SP, vista o función de duke/duke2/duke_comun referencia listas, `tippre` (solo `PA_CXC_Clientes`, mantenimiento) ni `preesp2-4` (solo `view_invdbfproductosUnidad`). `tippre = 0` en 49 623 clientes y NULL en 136; `preesp2` distinto de 0 en 3 unidades; `preesp ≠ precon` en 13 productos.
- **[C] datos:** precios de facturas desde abril 2026: 80 % = `precon` (que casi siempre iguala `precre`/`preesp`); el resto es precio digitado. No hay evidencia de que el legacy aplique listas o niveles en cotización/pedido/factura → **no se cambió** la captura de esos documentos; se ofrece la consulta de precio sugerido.
- Mantenimiento sin SP: transacción READ COMMITTED + `sp_getapplock` (`DukeERP:invdbflistaprecios:write`), número MAX+1, modificar = actualizar cabecera y reemplazar detalle, anular = `nulo = 1`. Validación: producto/unidad activos y existentes en `invdbfproductosunidad`, sin duplicados, precios 0–999 999 999.99 con dos decimales, hasta 2 000 líneas.
- Precios especiales: `preesp, preesp2-4` de la unidad con control optimista (valores anteriores); en la unidad base también `InvdbfProductos.preesp`, igual que Cambio de precio (704) **[C]** (cada producto tiene una sola unidad).
- Precio sugerido **[I]**: lista indicada con precio → lista; nivel del cliente 2 → crédito, 3 → especial, 4-6 → especial 2-4; si no, contado (crédito si la condición es crédito); precio 0 → contado.

## 3. ProFormas
- **[C]** `cxcdbfproforma`/`cxcdbfdetproforma` vacías en duke y duke2; `pa_cxc_proforma` (INSERTAR con MAX+1 / MODIFICAR) y `pa_cxc_proforma_cancelacion`. No hay FRX de proforma: la impresión replica columnas de la tabla. **[C] QA HTTP 2026-11-06:** `pa_cxc_proforma_cancelacion` valida la existencia en `cxcdbfregistros` (CxC), no en `cxcdbfproforma`, así que la anulación se rechaza con «El número de registro no existe» (409 `Proformas.Rejected`) salvo que coincida por casualidad un registro CxC con ese número.
- Cálculo (igual que el registro de facturas CxC del primer grupo) [I]: importe = R(cantidad × precio) − R(bruto × %desc); ITBIS 18 % sumado a líneas gravadas; total = gravado + exento + ITBIS. Gravado por defecto según `cxcdbfconceptos.ItbCon ≠ 0` (editable).
- XML: enteros sin decimales (`Numreg`, `Codcli`, `Codven`, `Sucursal`, `Moneda`, `Tipreg = 1` [I], `Orden`, `Itbpro`); `Balreg = Totreg`; vencimiento = fecha + días de la condición del cliente; notas en `Notre1-3`; `Fecha_registro` original al modificar. Ejecución con `SqlProcedureExecutor` (bloqueo `DukeERP:cxcdbfproforma:write`) y verificación `COUNT = 1`.
- Defectos tal cual: la cancelación valida existencia/anulación en **`cxcdbfregistros`** en vez de `cxcdbfproforma` → en la práctica rechaza con «El número de registro no existe» (409 con el mensaje); exige empleado y permiso 1001 para fechas anteriores; audita como `PRE FACTURA`. Numeración MAX+1 sin bloqueo propio (la API serializa con su applock). Ningún proceso SQL llena `numfac` (conversión de proforma en factura: [P]).

## 4. Comisiones (CxC)
- **[C]** No existen tablas/vistas/SP de comisiones; `moncom`/`totcom` están en 0 en ventas, cobros y detalle. FRX `CXCREPCOMISIONES001` (listado por cobro: cobro, fecha, cliente, factura, fecha factura, días, cobrado, %, `moncob × tasa_comision/100`), `004` (cálculo por vendedor con tramos 0-30, 31-45, 46-60, 61-90, más de 90, comisión, incentivo, cheques devueltos), `005` (cobros con y sin ITBIS), `002/003` (cumplimiento de metas de ventas/cobros).
- Implementado: cobros activos (`cxcdbfcobros` + `cxcdbfdetcobros`, vendedor del cobro [I]) en el rango, días = fecha del cobro − fecha de la factura (negativos → 0), tramos de los FRX **[C]**, cobro sin ITBIS = cobro × (1 − ITBIS/total de la factura) [I], porcentaje único o por tramo indicado por el usuario [I] (`tasa_comision` no existe en la base), cheques devueltos = Σ `cxcdbfregistros.totreg` con `tipreg = 5` del vendedor [I]. Tope 20 000 filas con aviso.
- **[P]** Incentivo (`totalextra`), % logrado y reportes 002/003: las metas no existen en ninguna base.
- Lectura real: julio 2026, total cobrado 897 410.20 = suma independiente de `moncob`.

## 5. Cierre de facturación (105)
**[C]** Reverificado: `invdbfventas.faccer = 0` en las 531 713 facturas y `cerrado` NULL/vacío; el único SP que escribe `faccer` es `pa_inv_cuadre_caja` (y su anulación); `cerrado` solo lo recibe `pa_inv_ventas_villa_lubri` desde el XML al insertar. No hay otro flujo legacy de cierre: se mantiene la consulta de pendientes y el cierre vía cuadre (101).

## Arquitectura
Application: `Modules/Invoices/InvoiceEditingModels.cs` (`IInvoiceEditing`), `Modules/Facturacion/{PriceLists,Proformas,Commissions}.cs`. Infrastructure: `Modules/Invoices/InvoiceEditingService.cs` (parcial de `InvoiceService`; `GeneralInvoiceService.cs` pasa a `CreateGeneralCoreAsync` con origen opcional), `Modules/Facturacion/{PriceListStore,ProformaStore,CommissionQueries}.cs`. API: `Controllers/{InvoiceEditing,PriceLists,Proformas,Commissions}Controller.cs`, `Modules/Facturacion/FacturacionModuleRegistration.cs` (una línea en `Program.cs`). Web: `src/modules/facturacion` (API Zod, lógica pura, páginas, rutas, menú), `modules/security/routes/facturacion.ts`; cambios de una línea en `App.tsx`, `access.ts`, `MenuBar.tsx`, `InvoicePrintView.tsx`; `GeneralInvoicePage.tsx` admite los modos `?origen=` y `?modificar=`.

## QA
- Backend: `FacturacionPreciosTests` (dobles ADO.NET): marca de origen con el mismo SP y liberación de ambos bloqueos; rechazos de origen anulado/facturado/otro cliente sin llamar al SP; XML MODIFICAR con valores preservados y enteros; bloqueos y control optimista; mensaje del SP conservado y error técnico oculto; derivación del tipo NCF; precio sugerido; validación de listas; totales y XML de ProForma; parámetros de anulación; tramos y tasas de comisión; permisos legacy por acción.
- Web: `facturacion.test.ts` (modos de URL, borrador de líneas, contratos Zod, cálculo de ProForma, porcentajes y rangos, validación de listas, permisos de rutas).
- Lecturas reales con el arnés (`lectura`): origen de cotización y pedido facturables; factura legacy bloqueada por conduces; factura e-CF reciente bloqueada por envío DGII; conceptos; comisiones cuadradas.
- Arnés `scratchpad/qa2-facturacion`: `baseline`, `lectura`, `inventario-restos` (solo SELECT) y escrituras con `--confirmar QA-DUKEERP-20261105`: `convertir-cotizacion`/`convertir-pedido` (sin NCF, contado: no consume e-NCF, sí secuencia de factura contado), `modificar-factura` (por defecto la factura creada), `lista-precios`, `precios-especiales`, `proforma`. Candidatas impresas solo con números (cotización `E000003160`, pedido `G000000002`).
