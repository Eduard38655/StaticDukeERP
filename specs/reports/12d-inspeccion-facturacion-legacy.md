# Inspección de facturación legacy

Fecha: 2026-10-16. Estado: inspección completada; implementación web pendiente.

Actualización: la implementación posterior se documenta en
[Facturación general](../12d-facturacion-general.md). Por instrucción del
propietario no se permiten cambios a la base; la propuesta de corrección SQL
se retiró sin aplicarse. Se utiliza la variante existente de la web.

## Objetivo acordado

Facturación general por cliente y productos, sin exigir vehículo, con e-NCF o sin
NCF. Primera entrega: captura directa, contado o crédito, consulta e impresión.
Anulación, modificación y conversión desde pedidos, cotizaciones y conduces quedan
para otra entrega. El flujo existente de taller y prefacturas debe conservarse.

## Evidencia y límites

- Se inspeccionaron `C:\Sistema_SPS`, su `main.PRG`, los contratos y servicios web,
  y las definiciones SQL en la instancia local `L`, base `duke`.
- `main.PRG` referencia `C:\Fuentes\SPS 3.0\Sps_S\` y módulos externos. Esa carpeta
  no está disponible. En la instalación se encontraron el ejecutable FoxPro,
  reportes y respaldos; no los formularios SCX/SCT de facturación. No se ha
  verificado visualmente el flujo del programa de escritorio.
- MCPConnectionSql confirmó las conexiones locales `Duke`, `Duke2` y
  `Duke_comun`. La descripción de procedimientos falló; se utilizó SQL Server
  directamente para consultas de metadatos y definiciones, sin ejecutar procesos
  de negocio. MCP no reportó claves foráneas ni triggers en `duke`.
- La base de producción no se inspeccionó para esta funcionalidad. El diagnóstico
  local no demuestra que su procedimiento tenga la misma versión.
- No se modificaron bases de datos, datos comerciales, secuencias ni documentos
  fiscales durante esta revisión.

## Hallazgos confirmados

### Factura general

`dbo.pa_inv_factura` recibe `@cDetalle_xml` y `@Contabilidad_xml`. Admite
`INSERTAR` y `MODIFICAR`; genera el número según contado/crédito y sucursal.
Invoca la generación de NCF únicamente cuando `Tipo_ncf` no está vacío. Una venta
sin NCF conserva número interno y sus efectos comerciales; no es una venta
exenta de ITBIS por ese motivo.

El procedimiento maneja su propia transacción: factura, detalle, inventario y
CxC cuando aplica. La contabilización depende de que se suministre un XML
contable válido con `Codtip`; no debe afirmarse que basta el XML comercial para
registrar contabilidad. También contempla documentos de origen, fuera del alcance
de esta primera entrega.

La versión local omite tres columnas `NOT NULL` sin valor predeterminado al
insertar `invdbfventas`: `totcam`, `emacli` y `desveh`. La consulta de metadatos y la
lista de columnas del `INSERT` confirman el defecto; no se ejecutó una factura
para provocarlo. El nombre `Montoisrsretenido` que aparece en el `SELECT` es un
alias; la lista de destino usa correctamente `Montoisrretenido`.

Se preparó inicialmente una consulta que previsualizaba una corrección de esos
tres campos. No se ejecutó su propuesta de `ALTER PROCEDURE`. Ese archivo se
retiró al establecerse la restricción de trabajar sin modificar la base.

### Diferencias con la web actual

- `InvoiceService` y `FacturaView` implementan el flujo de taller y requieren
  vehículo y un tipo de e-NCF. Usan `pa_inv_ventas_villa_lubri`, no
  `pa_inv_factura`.
- La variante de taller también omite generar un NCF si `Tipo_ncf` está vacío,
  pero la aplicación rechaza ese valor. Su salida de validaciones SQL está
  comentada: la API debe validar antes de ejecutarla.
- El XML general lee `Numpre`; la variante de taller lee `Prefactura`. No se
  deben intercambiar los contratos sin adaptar y verificar los nodos.
- Ambos procedimientos insertan el total completo de una factura a crédito en
  CxC. La web calcula un reparto entre crédito disponible y cobro inmediato, que
  no se refleja en esa inserción. Para la factura general debe definirse una
  política coherente antes de habilitar cobros parciales con crédito.
- Los pedidos ya tienen captura de clientes/productos y cálculo con precios que
  incluyen ITBIS. Su tratamiento de descuentos difiere del flujo de taller:
  reutilizar los componentes requiere mantener iguales los cálculos de pantalla,
  API, XML, persistencia e impresión.

### Comprobantes e impresión

- La configuración local `95100 = 2` selecciona e-NCF; `13053 = 250000` es el
  umbral configurado de identificación para consumo. Son datos observados en
  esta instalación, no una validación normativa ni valores para fijar en código.
- `pa_gen_genera_secuencia_ncf` selecciona un rango vigente y disponible para
  e-NCF. No se invocó durante la inspección ni se consumieron secuencias.
- Registrar una factura con número e-NCF no demuestra firma, envío ni aceptación
  fiscal. El alcance de esos procesos debe contrastarse con SPEC 13.
- La impresión web actual muestra datos de empresa de ejemplo. Debe obtener los
  datos reales antes de utilizarse para entregar facturas a clientes. Para ventas
  sin NCF debe mostrar esa condición y omitir vencimiento fiscal y datos de
  vehículo vacíos.

## Siguiente implementación propuesta

La recomendación inicial de corregir el procedimiento general queda descartada
por la restricción del propietario. Se adaptó la variante existente de la web
sin modificarla en SQL, considerando sus diferencias de contabilidad y validación.

Añadir una captura general independiente de la de taller, con SlimSelect para
clientes, vendedor, productos y comprobante; creación de cliente desde el
desplegable cuando el usuario tenga permiso. Mantener los permisos existentes de
facturación (`7`) e historial/impresión (`100`), sin ampliar permisos de clientes.

Recalcular totales en el servidor; validar referencias activas, cantidades,
descuentos, existencias, condición, crédito y pagos antes de invocar SQL. Sin NCF
no se exige identificación por reglas de comprobante y no se eliminan impuestos.
Con e-NCF se conservan las validaciones y configuración fiscal verificadas.

Probar contado, crédito, productos gravados/exentos, descuentos y redondeo,
identificación por tipo de comprobante, pagos insuficientes y vuelto, secuencias
agotadas, fallos sin efectos parciales y recuperación de una factura ya guardada
si falla su lectura posterior. Proteger el flujo existente de prefacturas.
No ejecutar pruebas que escriban en producción o consuman secuencias reales.

## Validación de esta revisión

- La consulta de previsualización se ejecutó en `L.duke` y devolvió la definición
  propuesta. Se volvió a consultar la huella del procedimiento original y no
  cambió. La propuesta no se ejecutó.
- `npm run test`: 172 pruebas backend y 150 frontend correctas; 5 pruebas SQL
  optativas omitidas por la configuración de la suite.
- `npm run build`: backend y frontend compilan correctamente; Vite advierte sobre paquetes grandes.
- `npm run lint:web`: termina correctamente, con advertencias en código existente.
- No se modificó código de la aplicación. El cambio previo de `MenuBar.tsx` se
  conserva ajeno a esta inspección.
