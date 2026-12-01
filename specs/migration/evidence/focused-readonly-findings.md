# Hallazgos focales de lectura

Fecha: 2026-10-16. Destino SQL directo: servidor/base `L/duke`, autenticación Windows integrada; MCP consultado previamente, alias Duke. Fuente: SELECT vía sqlcmd, sin ejecución de SP, DML, DDL ni cambios de configuración. Esta evidencia complementa los JSON y distingue resultado de consulta de comportamiento de UI.

## Procesos y permisos existentes

`SELECT numreg,desreg,nompro,nommen FROM dbo.invdbfprogramas WHERE numreg IN (10,11,35,116,39)` devolvió:

| Código | Descripción | Programa | Menú |
| --- | --- | --- | --- |
| 10 | COTIZACIONES | INVPROCOTIZACIONES | invpro |
| 11 | PEDIDOS | INVPROPEDIDOS | invpro |
| 35 | COTIZACIONES | invconcotizaciones | invcon |
| 39 | CLIENTES | cxcmanclientes | cxcarc |
| 116 | PEDIDOS | invconpedidos | invcon |

Esto cruza procesos configurados con códigos API/web; no prueba ejecución de las pantallas FoxPro. El alta/modificación usa registro, consulta/anulación/impresión usa consulta conforme a código actual. No se exportaron permisos de usuarios reales.

## Formatos y numeración

Consulta de `invdbfreportes` filtrada a INVPROPEDIDOS/INVPROCOTIZACIONES:

| ID | Título | Reporte configurado | Proceso |
| --- | --- | --- | --- |
| 6 | 1-> Cotizaciones | INVREPCOTIZACIONES01.FRX | INVPROCOTIZACIONES |
| 7 | 2-> Cotizaciones Pequeño | INVREPCOTIZACIONES02.FRX | INVPROCOTIZACIONES |
| 113 | 3-> Página Completa | INVREPCOTIZACIONES03.FRX | INVPROCOTIZACIONES |
| 8 | 1-> Pedidos | INVREPPEDIDOS01.FRX | INVPROPEDIDOS |
| 9 | 2-> Pedidos | INVREPPEDIDOS02.FRX | INVPROPEDIDOS |

Archivos hallados en el árbol: `invrepcotizaciones001.FRX/FRT`, `invreppedidos001.FRX/FRT`. Los nombres configurados no coinciden literalmente con esos archivos (cantidad de ceros/sufijos); no se declara reproducción exacta de los reportes legacy por esa coincidencia de familia. La salida HTML web existente debe verificar tamaño/contenido por separado, sin asumir que interpreta FRX.

`SELECT numero,letra,sucursal FROM dbo.Invdbfsecuencias WHERE numero IN (4,9)` devolvió secuencia4/letraE/sucursal1 y secuencia9/letraG/sucursal1. No se leyó ni modificó ultsec en este registro de evidencia. El SP existente concatena letra y nueve dígitos, ver definición exportada; su ejecución no fue probada.

## Vistas y restricciones

`SELECT TOP(0) * FROM dbo.[view_inv_pedidos|view_inv_detalle_pedidos|view_inv_cotizaciones|view_inv_detalle_cotizaciones]` se ejecutó individualmente para las cuatro vistas sin error y sin filas. Esto sólo confirma compilación/contrato en el entorno observado, no velocidad, datos ni completitud de su información. Las vistas de cabecera no exponen todos los campos del contrato web actual; la reutilización requiere comparar sus columnas antes de reemplazar SELECT existentes.

El catálogo directo confirma ausencia de PK y FK focales. Cotización cabecera y detalle sí tienen índices no únicos `IDX_invdbfcotizaciones` y `IDX_invdbfdetcotizaciones`. No extrapolar la afirmación histórica de cero índices a estas tablas. Pedido cabecera/detalle no tiene índices devueltos por esa consulta.

Columnas de cantidad/precio/descuento (`canven/preven/pordes`) son numeric(18,2); los SP las convierten a la misma escala. `conuni/contenido` son numeric(18,4). Las columnas numpla/desveh de cabecera de cotización son NOT NULL sin default y no aparecen en el INSERT del SP; el código actual cubre ambas en su INSERT transaccional. No se intentó probar el fallo mediante alta real.

## Agregados monetarios anónimos

Consultas SELECT únicamente sobre importes, sin nombres, códigos de cliente, números de documento ni datos fiscales. Reproducibilidad de última muestra: `TOP(5000) ... FROM invdbfdetcotizaciones ORDER BY numcot DESC,numord`; empates en esa ordenación pueden afectar el borde de muestra si existen.

| Medida | Resultado |
| --- | --- |
| Líneas inspeccionadas cotización | 5,000 |
| Con monitb>0 | 4,987 |
| Coinciden con ROUND((monimp-mondes)*.18,2) | 4,401 |
| Coinciden con ROUND(ROUND(canven*preven,2)*(1-pordes/100.0)-(monimp-mondes),2) | 4,955 |
| Documentos de cotización en tabla | 3,160 |
| Con nulo=0 | 3,160 |
| Con Norma0707 distinta de cero | 0 |

Agrupando quantity1/price395/discount0 y monitb>0 en toda la tabla:

| Base | Descuento | Impuesto | Cantidad de líneas |
| --- | --- | --- | --- |
| 334.75 | 0 | 60.25 | 324 |
| 334.75 | 0 | 60.26 | 39 |
| 395.00 | 0 | 54.48 | 1 |
| 395.00 | 0 | 60.25 | 35 |

Pedidos: cuatro líneas con impuesto>0; ninguna coincide con las dos fórmulas comparadas usando su base/descuento guardados. Los datos no identifican por sí mismos regla correcta, pantalla/versión de origen ni motivo de excepción. No se cambió ningún cálculo productivo a partir de mayorías. Hace falta código fuente o evidencia adicional que resuelva la variante aplicable.

## REA

Actualización posterior al cambio de permisos del usuario: apertura de artefacto y consulta de sesión ya funcionan. Servidor/paquete6.5.0, catálogo207 herramientas, skill42 confirmados. `inspect_artifact` devuelve un nodo PE sin hijos. Sigue pendiente análisis profundo por proveedores no configurados/no compatibles, y la observación de ventanas nativas no está disponible en Windows en esta versión. Ver [evidencia vigente](rea-after-target-inspections.json). El párrafo siguiente conserva el fallo inicial y no describe la situación final de apertura.

Inspecciones PE/CLI y recursos funcionan. Operaciones `open_binary`, `binary_session` y `observe_native_ui` fueron rechazadas por el cliente con el texto `MCP tool call requires approval, but approval policy is never`, antes de análisis nativo/observación. No se atribuyen resultados a esas operaciones ni se cambió configuración de permisos.

En xFirmaRd la vista de miembros confirmó clase `xFirmaRd.XFirma`, método público `FirmarXml(string,string,string,bool): string`, método `Firma(class:81,string,string): void` y constructor; ver [páginas REA](rea-firma-member-pages.json). Es metadata/CIL estático, sin firma de prueba, carga de certificado, resolución runtime ni llamadas de red.
