# Facturación general con e-NCF y sin NCF

Estado: implementada en código. Fecha: 2026-10-16. Relacionada: SPEC 12 y SPEC 13.

## Alcance y acceso

- Captura directa por cliente y productos, sin exigir vehículo. Contado con
  efectivo, tarjeta y cheque; crédito con el total completo pendiente en CxC.
- Ruta `/inventario/factura-general`, permiso `7`; creación de cliente desde el
  SlimSelect con permiso `39`. Historial e impresión conservan el permiso `100`.
- Se conserva la captura de taller y conversión de prefacturas existentes.
- No incluye modificación, anulación, documentos de origen, firma ni envío e-CF.
  Asignar un número e-NCF no significa que el documento haya sido aceptado por DGII.

## Persistencia sin cambios a la base

Por instrucción del propietario, no se modifica esquema, procedimientos,
configuración ni datos durante desarrollo o pruebas. Las inspecciones de esta
etapa utilizan exclusivamente consultas de MCPConnectionSql. Las definiciones
de procedimientos no pudieron exponerse nuevamente por MCP; se conserva como
evidencia el contrato inspeccionado en la etapa anterior, documentado en
`reports/12d-inspeccion-facturacion-legacy.md`. No se recurrió a conexión directa
tras esta instrucción.

En la revisión de cierre, MCP indicó que su login no dispone de
`VIEW DEFINITION` para las vistas de ventas. No se concedieron permisos ni se
cambió la conexión para eludir esa limitación.

Se reutiliza `dbo.pa_inv_ventas_villa_lubri`, que ya utiliza la web y cuyo contrato
XML se había inspeccionado. No se usa ni se corrige `pa_inv_factura`. La propuesta
SQL anterior se retiró; no se aplicó ninguna corrección a la base.

La venta general envía `Venlub=0`, `Prefactura=0`, campos de vehículo vacíos y
`Referencia_proceso=WEBGEN`. El marcador permite imprimir sus cálculos sin cambiar
el tratamiento de facturas históricas. El procedimiento sigue siendo responsable
de la numeración, secuencia fiscal, inventario y CxC, dentro de su transacción.
La variante reutilizada no genera una entrada contable: no se presenta esta
capacidad como implementada ni se escribe contabilidad por separado.

Las validaciones de la API preceden la llamada al procedimiento, pues su salida
de validaciones SQL está deshabilitada. La aplicación comparte el bloqueo de
sesión existente con el flujo de taller. Ese bloqueo coordina esta aplicación;
no garantiza exclusión con sesiones del programa de escritorio que no lo usen.

## Contrato y reglas

`POST /api/invoices/general` recibe `CreateGeneralInvoiceCommand`: cliente,
vendedor, `ncfType` obligatorio (cadena vacía explícita para sin NCF), condición,
RNC opcional, vencimiento a crédito, comentario, pagos y líneas. El endpoint
requiere creación con permiso `7` y devuelve `201` con el número confirmado.

- Cliente, vendedor y productos deben estar activos. Se valida la existencia
  disponible del catálogo de productos compartido, como fuente de la captura.
- Se recalculan importes en el servidor; no se aceptan totales del navegador.
  El precio incluye ITBIS. Base y descuento se redondean a centavos; el impuesto
  completa el precio descontado. Subtotal menos descuento más ITBIS da el total.
- Sin NCF mantiene el impuesto y omite la validación fiscal del RNC. Con e-NCF
  se reutilizan los tipos y validaciones existentes, incluido el umbral de
  identificación configurado para consumo y la consulta al padrón.
- Los tipos 44/46 eliminan el impuesto incluido. Para clientes `noitbi=1`, se
  conserva el tratamiento de pedidos: el precio se toma sin impuesto.
- Contado exige pagos por el total exacto. La pantalla descuenta el vuelto del
  efectivo que envía; tarjeta y cheque no pueden superar el total.
- Crédito exige vencimiento y crédito disponible suficiente. No admite pagos
  iniciales: el procedimiento registra el total completo en CxC. Esto evita el
  reparto incoherente entre cobro y saldo detectado durante la inspección.
- Se admiten hasta 200 líneas, productos sin duplicados, cantidades positivas,
  precios no negativos y descuentos entre 0 y 100; comentario máximo 200.

La respuesta añade `detailsPending`. Si el procedimiento confirma la creación y
falla la lectura posterior, la API conserva el número y devuelve éxito con esa
marca; la pantalla indica consultar la factura y bloquea repetir la emisión.
No hay reintentos automáticos de la escritura. La protección de la pantalla no
equivale a idempotencia durable ante cortes de red entre el cliente y la API.

## Consulta e impresión

Se reutilizan listado e impresión existentes. El listado identifica los
documentos sin NCF y la impresión omite vencimiento fiscal y datos de taller para
ventas generales. Las fechas se muestran como fechas de calendario, evitando el
desplazamiento al día anterior al interpretar una fecha ISO sin hora.

La consulta del detalle usa `GET /api/invoices/{number}` y
`/inventario/factura/{number}`, con permiso de consulta `100`. La ruta `/print`
y la pantalla `/imprimir` conservan el permiso de impresión. Cambiar de consulta
a impresión exige completar la nueva solicitud autorizada antes de imprimir;
no se reutiliza como respuesta de impresión el detalle cargado anteriormente.
El historial descarta solicitudes canceladas y permite repetir la misma búsqueda
tras un error, sin mostrar filas antiguas como resultado de la nueva consulta.

El contrato de impresión añade `company` e `isWorkshop`. El emisor se obtiene
por consulta de `Duke_Comun.dbo.invdbfempresas`: debe existir una única empresa
activa con nombre y RNC. Si falta o hay varias, se permite consultar, se informa
la ambigüedad y se deshabilita la impresión de la aplicación; no se inventa un
emisor ni se usa el primero arbitrariamente.

## Validación y límites

- Pruebas ADO.NET en memoria del servicio real y su contrato XML: con/sin NCF,
  contado/crédito, impuestos y descuentos, stock, crédito y pagos insuficientes,
  fallo del procedimiento y fallo de relectura después de confirmar.
- Pruebas frontend de totales, exenciones, vuelto, fechas y permisos.
- Prueba de navegador con todas las peticiones API simuladas: emisión contado
  sin NCF, crédito con e-NCF, impresión, segunda emisión bloqueada y ancho móvil
  de 390 px sin desbordamiento horizontal. No se inició el backend para ella.
- Prueba de cierre en navegador con API simulada: consulta sin permiso de
  impresión, reintento del historial, búsquedas fuera de orden y fallo de
  impresión sin imprimir datos anteriores. Sin solicitudes de escritura.
- `npm run test`: 186 pruebas backend y 160 frontend correctas; 5 pruebas SQL
  optativas omitidas. `npm run lint:web` termina sin errores y conserva
  advertencias de código existente. Se ejecutó también `npm run build`.
- No se emitieron facturas reales, no se consumieron secuencias y no se ejecutó
  ninguna escritura de negocio o DDL en SQL Server. No hay despliegue incluido.
- La emisión contra SQL real y las condiciones de la instalación de producción
  no se validaron, respetando la restricción de consultas únicamente.
