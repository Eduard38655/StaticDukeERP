# Inventario global y trazabilidad inicial

Fecha: 2026-10-16. Clasificación: **C** confirmado por la fuente citada, **I** inferido a partir de nombres/dependencias, **P** pendiente de comprobación funcional. El inventario cubre los archivos encontrados y metadatos catalogados; no certifica todas las pantallas ni todos los procesos.

## Acceso y tipo de aplicación

`C:\Sistema_SPS` accesible en lectura: 563 archivos, 217 parejas FRX/FRT, 16 EXE (incluye instaladores), 6 DLL, 4 APP, 9 PRG (incluye herramientas VFP), 3 backups BAK y otros auxiliares. [Manifiesto con tamaños/hashes](evidence/legacy-files.json). No se restauraron backups ni ejecutaron instaladores. No se guardaron configuraciones DBF/MEM ni logs con datos de negocio. No hay SCX/SCT/VCX/VCT/PJX/MNX hallados en ese árbol; no equivale a afirmar que las fuentes no existen en otra ubicación.

REA `inspect_managed_artifact` confirma `duke4.exe`: PE32/x86, 42,164,068 bytes, sin directorio CLI; SHA-256 `ca2a15859c8673517ad3acc12706ce9f2e61a2df3c95c38dca7cd6ec997a5763`. No corresponde tratarlo como ensamblado .NET. `main.PRG` contiene sintaxis VFP, `SET ENGINEBEHAVIOR 70`, `SET REPORTBEHAVIOR 80`, rutas a Forms/Menus/programs y arranque `DO FORM invmanentrada`; esto sustenta la clasificación FoxPro, aunque no prueba que el PRG sea idéntico al compilado. Sus llamadas incluyen conexión SQL, carga de variables de empresa/sucursal/terminal, funciones y menú. Sus fuentes referidas no están disponibles aquí.

REA inspeccionó recursos PE: cuatro recursos y relaciones de iconos; los payloads no son pantallas descompiladas. `BarCodeLibrary.dll`, `qrcodelib.dll`, `libhpdf.dll` no tienen CLI. `Librerias/xFirmaRd.dll` sí es CIL AnyCPU, .NET Framework 4.7.2, assembly 1.0.0.0, MVID `c59fb9f4-0a7f-4f3e-8847-9438784ce920`; inventario estático: 2 tipos, 3 métodos, 51 llamadas. No se ejecutó firma ni contacto fiscal. Función comercial de estas DLL se infiere de sus nombres/metadata hasta rastrear sus consumidores. [Evidencia REA](evidence/rea-mcp-initial.json).

Versión6.5.0 observada en dos paquetes locales npm `rea-agents`; skill instalada42. Inicialmente el cliente rechazaba abrir sesiones/observar ventanas. Tras el cambio de permisos del usuario, `binary_session` confirmó servidor/paquete6.5.0, 207 herramientas y skill esperada42; `open_binary` admitió el mismo ejecutable/hash. `inspect_artifact` sólo inventarió el nodo raíz PE, sin hijos. `binary_overview` y búsqueda de cadenas devolvieron provider_unavailable (Ghidra/IDA no configurados, Hopper no compatible con Windows); observación nativa de UI requiere macOS según capacidades de esta versión. [Diagnóstico vigente](evidence/rea-after-target-inspections.json). Se consultó [repositorio oficial REA](https://github.com/morluto/rea) y las instrucciones instaladas. No se instaló/configuró motor ni se ejecutó código legacy.

Existe proceso `duke4` abierto. La observación REA de su ventana fue rechazada antes de ejecutar; no se tomaron capturas de pantallas comerciales ni se hicieron clics. Un escaneo ordinario de identificadores ASCII del ejecutable no devolvió candidatos; no se presenta como descompilación ni como ausencia de módulos.

## Mapa funcional y matriz módulo/proceso/SQL/web

El diccionario existente `dbo.invdbfprogramas` permitió inventariar **166 entradas configuradas** en ocho módulos de menú y 29 submenús (no 166 pantallas ejecutadas). La [matriz detallada](legacy-process-web-matrix.csv) relaciona cada código/título/programa con su evidencia de configuración, objetos/familias SQL y referencias de API/web actuales. Coincidencias estáticas: 41 códigos aparecen en atributos de controladores y 35 en mapas de rutas/acciones. Estos conteos no son porcentajes de migración: una pantalla puede compartir permisos, una ruta abarcar varios procesos y una coincidencia no implica paridad comercial. Las vinculaciones SQL no verificadas están marcadas como candidatas, sin inventar contratos.

Los nombres de reportes son evidencia de documentos disponibles, no de pantallas operativas. Las rutas API/web se verificaron estáticamente en los diagnósticos especializados. Los objetos enumerados existen en el catálogo directo; la relación funcional de áreas fuera del foco es una hipótesis organizativa hasta revisar definiciones y pantallas.

| Módulo/proceso | Evidencia legacy/documentos | Objetos SQL verificados por nombre | Equivalente DukeERP y cobertura |
| --- | --- | --- | --- |
| Acceso, empresa, sucursal, terminal, permisos | `main.PRG` llama variables/empresa/sucursales y `invmanentrada` (C fuente, P runtime) | `invdbfsucursal`, `nomdbfempleados`, `nomdbfpermisos`, `nomdbfpermisos2`, autenticación y auditoría; catálogos comunes | Users/Platform/Security, sesión y guard web (C código); navegación forzada a prefactura detectada, corrección 1A. |
| Pedidos de venta | `Reports/Inventario/invreppedidos001.FRX/FRT` (C documento) | `invdbfpedidos`, `invdbfdetpedidos`, `view_inv_pedidos`, `view_inv_detalle_pedidos`, `pa_inv_pedidos`, cancelación y secuencia 9 | SalesOrders, `/api/sales-orders`, `/inventario/pedido` e impresión (C código); reglas/runtime y persistencia pendientes. |
| Cotizaciones | `Reports/Inventario/invrepcotizaciones001.FRX/FRT` (C documento) | `invdbfcotizaciones`, detalle, vistas de cotización, `pa_inv_cotizaciones`, cancelación y secuencia 4 | Quotes, `/api/quotes`, `/inventario/cotizacion` e impresión (C código); variantes de ITBIS y alcance especial pendientes. |
| Facturación, prefacturas, conduces, devoluciones, caja de ventas | Reportes `invrepventas*`, `invrepdetventas*`; 53 FRX en Inventario (C archivos, I procesos) | `invdbfventas`, detalle/ventas2, prefactura/detalle, conduces/detalle, devoluciones/detalle, vouchers, cuadre; `pa_inv_factura`, cancelación, variantes por instalación | Invoices/PreInvoices/SalesReturns presentes; rutas de factura/general/prefactura/devoluciones (C código). Conduces/vouchers/cuadre integral P. QA baseline de prefactura tiene fallos. |
| Productos, listas/precios, unidades, impuestos | `invrepproductos001` y PRG barcode (C archivos) | `Duke_Comun`: `InvdbfProductos`, productosunidad, unidades, listas/detlistas/precios, tasa ITBIS, departamentos, marcas | Inventory/Unit/Departments/Marca y catálogos API/web presentes (C código). Política comercial de listas/precios especiales y tipos ITBIS P. |
| Existencias, almacenes, ajustes, transferencias | `invrepcuadre*`, familias inventario (C archivos, I proceso) | `invdbfinventarios`, ajustes/detalle, inventario inicial, transferencia/detalle, almacenes comunes; procedimientos correspondientes | Inventory/InventoryAdjustments/WhereHouse presentes. Ajustes con UI y evidencia anterior. Transferencias y conciliación integral P. |
| Compras, órdenes y devoluciones | `invrepdetcompras001`; nombres SQL (C/I) | compras/detalle, órdenes/detalle, devolución compras/detalle; `pa_Inv_compras`, `pa_inv_ordenes_compras`, cancelaciones | Orders y consultas inventario presentes; cobertura transaccional completa P (no confundir Orders de compra con SalesOrders). |
| Clientes y CxC | 80 FRX PorCobrar: balances, antigüedad, historial, cobros, registros (C documentos) | `cxcdbf*`, clientes/condiciones/rutas comunes, cobros/detalle, cheques futuros, débitos/créditos, proforma, depósitos/adelantos; SP `pa_cxc_*` | Customers y catálogos presentes; flujo CxC completo P. Dependencia esencial de pedidos/cotizaciones. |
| Proveedores y CxP | 32 FRX PorPagar: antigüedad, historial, registros (C documentos) | `cxpdbf*`, suplidor, registros, pagos/detalles, débitos/créditos, menores, egresos; SP `pa_cxp_*` | Suplidores/Cxp y rutas de cuentas por pagar/egresos presentes; cobertura comercial global P. |
| Bancos y tesorería | 10 FRX Bancos (C documentos) | `bandbf*`: cuentas, conciliación/detalle, solicitudes/detalle, registros, codificación; SP `pa_ban_*` | Banks y rutas bancos/movimientos presentes; conciliación y ciclo completo P. |
| Caja chica | 9 FRX CajaChica (C documentos) | `cajdbf*`, gastos/reposición/registros/detalles; SP `pa_caj_*` | CajaChica y ruta existentes; seguridad y cobertura efectiva P. |
| Contabilidad | 10 FRX Contabilidad: estados, registros, balanza (C documentos) | `condbf*`: catálogo, registros/detalle, períodos, estados/resultados/cierre; SP `pa_con_*` y función de estado del período | Accounting y servicios/consultas presentes; ciclo contable completo P. Cancelaciones dependen de período. |
| Empleados y nómina | 22 FRX Nomina (C documentos) | `nomdbf*`: empleados, nómina/detalle, cobros/préstamos, deducciones, horarios, permisos; SP `pa_nom_*` | Employee y rutas empleados presentes; nómina/préstamos/vacaciones completos P. |
| Vehículos y taller | Nombres de DLL/SQL y registros de vehículos (I proceso) | `vehdbf*`: vehículos, cambios, aceites, modelos/marcas/color | Vehiculos/MantenimientoVehiculo/CicloCambio y catálogos presentes; restantes procesos P. |
| Fiscal NCF/e-CF, firma y correo | xFirmaRd CIL, barcode/PDF y archivos fiscales/logs (C artefactos; logs no exportados) | `ncfdbf*`, secuencias, respuestas/error/token encf y SP `pa_ncf_*`/`pa_gen_*` | Servicios/documentos fiscales en proyecto, equivalencia de firma/envío/contingencias P. No enviar documentos ni inspeccionar secretos. |
| Reportes, auditoría, backup y utilitarios | 217 parejas FRX/FRT, utilitarios SQL/backup/instaladores (C archivos) | `invdbfreportes`, formatos, auditorías/bitácora, Backup_Manual y utilitarios | Reports y páginas técnicas presentes; formatos exactos/impresoras operativas P. No ejecutar backup/mantenimiento ni utilitarios. |
| Áreas residuales act/pre/equ/sin | Nombres SP y dependencias históricas (I alcance) | `pa_act_depreciacion`, `pa_pre_*`, `pa_equ_*`, `pa_sin_registros_tickets` | Sin equivalencia completa demostrada; confirmar pertenencia real a esta instalación y dependencias antes de planificar. |

Existe un FRX adicional directamente bajo `Reports/invrepventas01.FRX`; los conteos por carpeta no lo incluyen en Inventario. La familia de prefijo `inv` mezcla ventas, compras, inventario y catálogos; no representa un único módulo de dominio.

## SQL: cobertura real

MCP: conexiones `Duke/duke`, `Duke2/duke2`, `Duke_comun/duke_comun`, servidor informado `L`, disponibles, versión 17.0.1145.4. Inventarios MCP: respectivamente 172/162/46 tablas, 124/88/0 vistas, 0/6/0 SP y 0/1/0 funciones; relaciones y triggers devuelven cero. Los procedimientos focales fallan al describirse.

Fallback directo de lectura (`sqlcmd -S L -E -C`, autenticación integrada): identidad `L`, misma versión; 171/161/45 tablas de usuario (excluye `dtproperties` de sistema), 124/88/0 vistas, 149/119/6 SP y 5/6/0 funciones. Cero FK; 42/36/18 PK; se conservaron columnas, tipos, escala, nullabilidad, defaults, índices, CHECK y dependencias de catálogo. No hay triggers de usuario en los catálogos exportados. Las relaciones lógicas no declaradas requieren fuente/definición, y el SQL dinámico no queda agotado por `sys.sql_expression_dependencies`.

Se inspeccionaron las definiciones de pedidos/cotizaciones, cancelaciones, numeración, período y auditoría; no se ejecutó ninguno. Todas las otras definiciones/procesos requieren profundización antes de implementar. La presencia de una vista no certifica que compile; no se repite como vigente el resultado de compilación de agosto ni se declara completo ese control.

## Dependencias del foco

Cliente/condición/ruta/producto/unidad comunes → documento y detalle en base operativa → secuencia existente → consulta/impresión. Cancelación → usuario/permiso de fechas anteriores/período contable → cambio de estado y auditoría. Facturación consume número de pedido/cotización y puede cambiar el estado; el detalle completo de esa conversión aún está pendiente. Los SP focales de alta/edición no calculan los importes recibidos en XML: la autoridad del cálculo debe estar en backend, una vez resuelta la fórmula aplicable.

No existe evidencia suficiente para afirmar cobertura funcional total. [Plan y cuestiones abiertas](README.md), [traspaso focal](orders-quotes-spec.md).

## Cobertura al 2026-11-05 (ola 1 + ola 2)

La [matriz](legacy-process-web-matrix.csv) se regeneró con [`build_process_status.py`](build_process_status.py). El script hace solo análisis estático: no consulta SQL ni ejecuta la aplicación. Conserva las columnas originales y agrega `estado_2026_11_05` y `referencia_spec`. También actualiza las referencias de API y web a partir del código actual y reemplaza la columna `coverage` por una nota breve. Estos conteos sustituyen a los de coincidencias estáticas (41 en API y 35 en web) de la sección anterior. Las 166 filas son los programas de `dbo.invdbfprogramas`. Lo que no tiene código configurado se resume al final.

| Módulo | COMPLETO | PARCIAL | FALTA | EXCLUIDO | Total |
| --- | ---: | ---: | ---: | ---: | ---: |
| Inventario/ventas/compras/catálogos | 51 (1 en curso) | 2 (en curso) | 0 | 0 | 53 |
| Clientes/CxC | 31 | 0 | 0 | 0 | 31 |
| Proveedores/CxP | 16 | 2 | 0 | 0 | 18 |
| Bancos | 15 | 0 | 0 | 0 | 15 |
| Nómina | 15 | 0 | 0 | 0 | 15 |
| Contabilidad | 15 | 0 | 0 | 0 | 15 |
| Utilitarios | 5 | 0 | 0 | 3 | 8 |
| Fiscal | 11 (1 en curso) | 0 | 0 | 0 | 11 |
| **Total** | **159** (2 en curso) | **4** (2 en curso) | **0** | **3** | **166** |

Llevan el sufijo «(en curso ola 2)» las piezas que otros agentes de la ola 2 están implementando: facturación (7, 100, 105) y e-CF (800). Ya integradas por otros agentes de la ola 2 y anotadas en `coverage`/`referencia_spec` (diccionario `INTEGRADOS_OLA2`): usuarios y seguridad ([usuarios-seguridad-spec.md](usuarios-seguridad-spec.md): 16 usuarios del sistema, retenciones de CxP con 64 y monedas de bancos con 705, que dejan de estar en `RequireAccess(-1)`) y RR. HH. ([rrhh-spec.md](rrhh-spec.md): vacaciones, licencias, salidas, regalía y cobros bajo 500/525/526/550/551/576). Esos dos documentos viven en sus ramas (`worktree-agent-a6cb1af18e0232125`, `worktree-agent-a142c5744933da171`) hasta la integración.

### Método

1. **API.** Se leen los atributos `[RequireAccess(...)]` de `Controllers/*.cs`, sea el código literal o una constante (`const int`). También se leen `AlternativeCodes`, en la forma `[a, b]` o `new[] { ... }`.
2. **Web.** Se leen `modules/security/access.ts` y `routes/*.ts`. Se recogen los mapas `ruta → [códigos]`, los mapas de impresión `ruta → código`, las constantes referidas (`codigosNomina`, `contabilidadExtraCodes`) y las rutas compuestas (`/cuentas-x-cobrar/<proceso>`). También se recogen los patrones regex y las comparaciones `=== "/ruta"` de las funciones de acceso. Si un código no tiene ruta, se acepta como evidencia web un `<Access code={N}>` en un componente; así ocurre con 401 y 403, que son pestañas de `/bancos`.
3. **Estado por defecto.** Si hay API y web, el estado es COMPLETO. Si solo hay una de las dos, es PARCIAL. Si no hay ninguna, es FALTA.
4. **Ajustes manuales.** El diccionario `AJUSTES` del script recoge las decisiones tomadas al leer las specs de `specs/migration/*-spec.md` y los informes `qa/*-qa-real-20261105.md`. Un proceso pasa a PARCIAL cuando falta una parte esencial de la escritura o cuando solo existe la consulta.
   - La falta de QA real, por sí sola, no baja el estado; se anota en `coverage`.
   - Un SP heredado llamado tal cual con un defecto documentado tampoco baja el estado; se anota la salvedad.
5. **Ola 2 de contabilidad y vehículos** ([spec](contabilidad-vehiculos-spec.md)). Controladores nuevos (ya presentes en esta rama):
   - `AccountingPostingController` (633);
   - `FinancialStatementsController` (652);
   - `VehicleServiceController` (120/125).

### PARCIAL

| Código | Proceso | Motivo |
| --- | --- | --- |
| 7 (en curso ola 2) | Facturación (proceso) | Existen la factura general y la anulación. Faltan modificar la factura y convertir pedido, cotización o conduce: requieren `pa_inv_factura MODIFICAR`, que no está especificado ([inventario-procesos](inventario-procesos-spec.md)). |
| 105 (en curso ola 2) | Cierre de facturación | Solo consulta de pendientes. El cierre lo hace el cuadre, que es el único SP que marca `faccer`, y `invdbfventas.cerrado` no se escribe nunca. |
| 66 | Tipos de gastos (CxP) | La API está desbloqueada, pero no hay pantalla web. Defecto de `nulo = 3` y código manual en `CxpQueries` ([catálogos](catalogos-utilitarios-spec.md) §6). |
| 67 | Conceptos (CxP) | Igual que 66. |

No hay códigos en FALTA.

### EXCLUIDO

Por decisión del usuario ([catálogos](catalogos-utilitarios-spec.md) §1): 701 Configurar impresoras, 702 Agenda telefónica y 703 Backup.

### COMPLETO con salvedades

Estas salvedades no bajan el estado; el detalle está en la columna `coverage`.

- **101 Cuadre de caja.** No ejecutar un cuadre real hasta decidir el punto de corte: `faccer = 0` en todo el histórico.
- **528 Cierre de nómina.** El SP heredado invierte `balemp` en toda la plantilla. No habilitarlo en producción sin una decisión.
- **68 Cancelar registro de CxP.** Lo bloquea el defecto D1 del SP.
- **Anulaciones que fallan por defectos del SP:**
  - 36: la anulación de conduces;
  - 104: la anulación de cheques futuros;
  - 9: la anulación de ajustes, que no revierte la existencia.
- **827 (608).** No se puede regenerar un 608 que ya existe.
- **10/11 Cotizaciones y pedidos.** Está cubierta la fase 1A. Quedan fuera las conversiones y los precios especiales de la fase 1B.
- **526/527.** No tienen anulación porque no existe SP.
- **704/705.** Quedan pendientes el recálculo de márgenes y el registro manual de tasas.
- **633 Pase a contabilidad (ola 2).** Ofrece vista previa y posteo con `pa_con_registros` para las clases VE/CP/IG/DV, con reglas confirmadas con asientos históricos. Las demás clases se bloquean de forma explícita porque registran el asiento en su propio SP.

### Fuera de la matriz (sin programa en `invdbfprogramas`)

- **Prefactura (código 0)**: COMPLETO según [SPEC 12f](../12f-prefacturas-web.md) y [SPEC 12g](../12g-menu-cw7.md). `OrdersController` (`/api/orders`, el listado de prefacturas de `/transacciones`) pasa de -1 a 0 en la ola 2.
- **Estados financieros (ola 2)**: reportes nuevos bajo 652 (Imprimir), `GET /api/accounting/reports/income-statement` y `/balance-sheet`.
- **Historial de uso y alertas de mantenimiento de vehículos (ola 2)**: `api/vehiculos/{id}/historial`, `api/vehiculos/historial-uso` y `api/vehiculos/alertas` (120/125), en pestañas de `/vehiculos`.
- **`WhereHouseController` (almacenes)**: sigue en -1 porque no existe un programa de almacenes.
- **Pendientes sin código propio**:
  - CxC Dejados e Histórico de pagos: faltan reglas;
  - CxC ProFormas y Comisiones: fase 5;
  - Nómina: vacaciones, permisos, licencias y cobros manuales — integrados en ola 2 por RR. HH. (sus SP escriben en tablas que no existen: la API responde `Rrhh.TablaInexistente`);
  - Movimientos de productos: se aceptan los códigos 29 o 19.

Para regenerar la matriz: `python specs/migration/build_process_status.py`. Imprime el número de filas y los conteos por estado. El script anterior, `build_process_matrix.py`, se conserva como referencia histórica.
