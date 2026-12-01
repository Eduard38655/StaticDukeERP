# Devoluciones de ventas

> **Estado:** Implementada · **Fecha:** 2026-10-02 · **Relacionado:** SPEC 12

El módulo permite devolver artículos desde una factura activa, consultar el historial,
imprimir el comprobante y anular una devolución con fecha y motivo.

## Comportamiento

- Contado: reembolso completo en efectivo o voucher. Crédito: nota de crédito contra la factura.
- Cantidades positivas, únicas por renglón y no mayores que el saldo disponible.
- Cantidades con hasta dos decimales: aunque las tablas permiten seis, los procedimientos
  verificados leen `Candev` y `Cantidad` como `numeric(18,2)`.
- Importes recalculados en el servidor; distribución acumulada de centavos entre devoluciones parciales.
- ITBIS opcional y asiento contable opcional, balanceado, con cuentas activas.
- Historial e impresión distinguen devoluciones activas y anuladas, conservando fecha y motivo.
- La anulación bloquea la factura y los renglones afectados, impide repetir la reversión y
  devuelve las cantidades, el costo y el total disponible. No elimina documentos.
- Se conservan las validaciones legacy de período contable, usuario, permisos para fechas
  anteriores y vouchers utilizados. El motivo admite 70 caracteres, límite real de `notcan`.
- Las búsquedas de facturas e historial están paginadas y pueden repetirse para actualizar datos.

## Contratos

- `GET /api/sales-returns/invoices`
- `GET /api/sales-returns/invoices/{number}`
- `POST /api/sales-returns`
- `GET /api/sales-returns`
- `GET /api/sales-returns/{number}/print`
- `POST /api/sales-returns/{number}/cancel`: `{ "date": "2026-10-02", "reason": "Motivo" }`

## Descubrimiento SQL

Se consultó primero `MCPConnectionSql`: destino `Duke`, servidor `L`, base `duke`.
Las columnas de `invdbfventas`, `invdbfdetventas`, `invdbfdevventas`, `invdbfdetdevventas`
y `invdbfvoucher` fueron verificadas. El login MCP no expone los procedimientos ni tiene
`VIEW DEFINITION` sobre las vistas. Se completó la inspección con consultas de catálogo
de solo lectura en esa misma instancia, usando autenticación de Windows.

Se verificaron definiciones y parámetros de `pa_Inv_devoluciones_ventas`,
`pa_Inv_devoluciones_ventas_cancelacion`, `pa_inv_registros`, la función de período,
las dependencias de CxC, contabilidad y auditoría, y los catálogos de triggers y relaciones.

La implementación reutiliza los procedimientos existentes. La anulación legacy contiene
dos defectos: no reduce `invdbfventas.totdev` y revierte detalle por producto, restando
costo unitario en vez de costo total. El servicio captura los balances con bloqueos y
reconcilia los renglones por `numord`, producto y unidad, además del total de factura,
dentro de la misma transacción que ejecuta el procedimiento. Ante errores o inconsistencias
se revierte toda la operación; se contempla que un `ROLLBACK` legacy finalice la transacción
externa y produzca SQL 266. Un detalle antiguo sin posición verificable requiere revisión.

La columna `sucursal` se lee de `invdbfventas`, porque `view_inv_ventas` no la expone.
La impresión conserva la descripción guardada en el detalle y recupera la unidad desde
la vista verificada sin duplicar renglones de productos repetidos.

No se crean ni modifican procedimientos o vistas durante la implementación.

## Verificación

- Pruebas de importes, centavos, XML del procedimiento, precisión y solicitudes inválidas.
- Pruebas de reversión de cantidades/costo, renglones repetidos y balances insuficientes.
- Pruebas de rutas API y de contratos HTTP web, incluidos conflictos de anulación.
- Prueba SQL de solo lectura que ejecuta consultas reales de facturas, historial e impresión.
- Comprobación real del rechazo de doble anulación con un documento previamente anulado;
  termina antes de invocar el procedimiento de escritura.
  Se habilita con `DUKEERP_SQL_READONLY_CONNECTION`; sin esa variable se omite explícitamente.
- `npm run test`, `npm run build`, `npm run lint:web`.

La comprobación SQL utiliza exclusivamente lecturas. No registra ni anula documentos reales.
La prueba operativa de los procedimientos con escrituras debe hacerse en una base de pruebas
autorizada, con factura de contado, voucher sin uso, factura a crédito, período cerrado,
doble anulación y productos repetidos en distintas posiciones.

Captura de la interfaz con datos simulados: [Diálogo de anulación](reports/sales-returns-cancel-qa.png).
