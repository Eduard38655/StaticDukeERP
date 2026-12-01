# Pedidos de venta

> **Estado:** Implementada · **Fecha:** 2026-10-02 · **Relacionado:** SPEC 12

El módulo reemplaza la pantalla legacy "Registro de Pedidos XML". Permite:

- registrar un pedido para un cliente;
- consultar el historial de pedidos y modificar los que siguen activos;
- anularlo con un motivo;
- imprimirlo con el formato elegido.

Convertir un pedido en factura queda **fuera de alcance**. Lo hará la facturación, enviando `Numped` a `pa_inv_factura`.

## Comportamiento

**Cliente**
- Se elige escribiendo el código y pulsando Enter, o con la "Consulta de clientes" (lupa).
- La consulta busca por nombre, código, RNC/cédula o teléfono, y se maneja con el teclado (↑ ↓, Enter elige, Esc retorna).
- Muestra dirección, email, ciudad, teléfonos, vendedor, ruta y RNC del cliente resaltado.
- La condición del cliente se propone como condición del pedido.
- El nombre del pedido se puede editar; es útil para el cliente de contado.

**Vendedor y ruta**
- Se toman del cliente. El vendedor es obligatorio porque `pa_inv_pedidos` rechaza `Codven <= 0`.

**Cálculo**
- Es el de la pantalla legacy, y el servidor lo recalcula:
  - el precio incluye ITBIS;
  - `monimp` es la base sin ITBIS: `bruto / 1.18`;
  - `mondes = base × %desc`;
  - `monitb = bruto × (1 − %desc) − (monimp − mondes)`;
  - `totped = subtot − totdes + totitb`.
- Así el total de la línea es exactamente el precio con ITBIS: 395.00 da base 334.75 + ITBIS 60.25.
- Productos exentos y clientes "No ITBIS" no llevan ITBIS.
- Reglas verificadas:
  - coinciden con los pedidos de `duke`;
  - coinciden con el 99,4 % de las últimas 5 000 líneas de `invdbfdetcotizaciones`;
  - calcular `base × 18 %` solo acierta en el 88 % y suma un centavo de más (395.01).

**Condición y vencimiento**
- `venped = fecped + candia`.
- `tipped` es 1 a crédito y 0 de contado.

**Salida**
- *Pantalla* abre la vista de impresión sin imprimir.
- *Impresora* abre la vista de impresión y lanza la impresión.
- Formatos: `invdbfreportes` con `NomPro = 'INVPROPEDIDOS'`.

**Estado del pedido**

| Estado | Condición |
|---|---|
| Anulado | `nulo = 1` |
| Procesado | `estped` lleno con el número de factura que lo despachó |
| Activo | cualquier otro caso |

Solo los activos se modifican o anulan.

**Historial**
- Por defecto muestra los pedidos del cliente seleccionado, con opción a ver todos.
- Busca por número, cliente, código o referencia.

**Atajos legacy**
- F10 procesa.
- F5 lleva al buscador de productos.
- F9 abre el historial.

## Contratos

- `GET /api/sales-orders?search&customerId&page&pageSize`
- `GET /api/sales-orders/next-number`: vista previa de solo lectura de la secuencia 9 de la sucursal.
- `GET /api/sales-orders/formats`
- `GET /api/sales-orders/customers?search&searchBy=nombre|codigo|rnc|telefono&page&pageSize`
- `GET /api/sales-orders/{number}`
- `POST /api/sales-orders`: `{ date, reference, customerId, customerName, conditionId, comment, lines: [{ productId, quantity, unitPrice, discountPercent }] }`
- `PUT /api/sales-orders/{number}`: mismo cuerpo.
- `POST /api/sales-orders/{number}/cancel`: `{ "reason": "Motivo" }`

## Descubrimiento SQL

Inspección de solo lectura con `sqlcmd -S "."` sobre `duke`. `duke2` tiene los mismos objetos, sin filas.

**Tablas**
- `dbo.invdbfpedidos` y `dbo.invdbfdetpedidos`.
  - No tienen PK, índices ni triggers.
  - El paralelo es casi exacto con `invdbfcotizaciones`.
  - Un pedido no guarda almacén.

**`dbo.pa_inv_pedidos @cDetalle_xml`**
- Opera en modo `INSERTAR` o `MODIFICAR`.
- Recibe `Encabezado` con nodos del mismo nombre que las columnas, más un `Encabezado/Detalle` por línea.
- Valida fecha, cliente, vendedor, nombre, usuario y sucursal.
- Maneja su propia transacción y devuelve `Retorno` con el número.
- En `INSERTAR` numera con `pa_gen_genera_secuencia` (secuencia 9, letra `G`, por sucursal).
- En `MODIFICAR` borra y reinserta el detalle.
- Su INSERT cubre todas las columnas NOT NULL, así que DukeERP lo usa tanto para crear como para modificar.

**`dbo.pa_inv_pedidos_cancelacion @Numped, @Notcan, @Feccan, @Usucan, @Sucursal`**
- Valida que el pedido exista y no esté anulado ni procesado.
- Valida que el empleado exista y que el período contable esté abierto.
- Valida el permiso para cancelar fechas anteriores (`nomdbfpermisos2`, número 9).
- Marca `nulo = 1` y registra la auditoría (`PEDIDO / CANCELACION`).

**Catálogos**
- Se leen calificados en `Duke_Comun.dbo`: `cxcdbfclientes`, `cxcdbfcondiciones`, `cxcdbfciudades`, `cxcdbfrutas`, `InvdbfProductos` e `invdbfunidades`.
- El vendedor sale de `dbo.nomdbfempleados`.

**Datos legacy**
- Los teléfonos con máscara vacía (`-  --  -`) se devuelven vacíos.
- El frontend limpia los caracteres de control que traen algunos nombres.

DukeERP serializa sus altas, cambios y anulaciones de pedidos con un lock de aplicación de sesión (`DukeERP:invdbfpedidos:write`).

## Criterios de aceptación

- [x] Totales recalculados en el servidor e idénticos a los de la pantalla.
- [x] El XML incluye todos los nodos que lee `pa_inv_pedidos` (prueba `SalesOrderCalculationTests`).
- [x] Validaciones de cabecera y líneas: cliente, condición, al menos una línea, referencia ≤ 15, nombre ≤ 100, comentario ≤ 200, producto único, cantidad > 0, precio ≥ 0 y descuento entre 0 y 100.
- [x] Un pedido procesado o anulado no se modifica ni se anula (409 `SalesOrder.NotEditable`).
- [x] Errores como `ProblemDetails`. Los mensajes de los procedimientos legacy se conservan.
- [x] Rutas expuestas (prueba `ControllersContractTests`).
- [ ] Conversión de pedido a factura (pendiente, fuera de alcance).
