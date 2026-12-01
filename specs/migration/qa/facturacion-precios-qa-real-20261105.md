# QA real de Facturación pendiente, listas de precios y ProFormas — 2026-11-05

Autorización directa del usuario (BD local `Server=.`; CLAUDE.md actualizado). Arnés `scratchpad/qa2-facturacion`; usuario 15; marca `QA-DUKEERP-20261105`; facturas de contado sin NCF.

| Fase | Resultado |
| --- | --- |
| `lista-precios` (producto 2686) | OK: crear, modificar, aplicar en consulta de precio (120.00 «Lista de precios»), anular |
| `precios-especiales` | OK: cambiar especial 4, control optimista rechaza valores viejos, restaurar |
| `proforma` (cliente 35) | Con el vendedor del cliente se rechaza («Seleccione un vendedor activo»): **49,708 clientes tienen `codven = 1`, empleado inactivo**, así que en la práctica el usuario debe elegir vendedor (la pantalla lo permite; se añadió `--vendedor` al arnés). Con vendedor 7: crear OK, totales 262.40 = cálculo, modificar OK; anular rechazado por el SP heredado («El número de registro no existe», valida contra `cxcdbfregistros`) |
| `convertir-cotizacion` E000003160 | Rechazado correctamente por existencia insuficiente |
| `convertir-cotizacion` E000003156 | OK: factura A000495876 (2,778.75), cotización marcada. El SP resincronizó `exipro` con el kárdex (producto 2282: maestro 10 → −1; el maestro estaba desfasado) |
| `modificar-factura` A000495876 | Rechazado por existencia insuficiente: correcto, el producto 2282 no tiene existencia real |
| `convertir-cotizacion` E000003154 + `modificar-factura` | OK: factura A000495877 (3,395.00) y modificación con `pa_inv_factura` MODIFICAR (5 movimientos `MODIF. VENTA`, existencias coherentes, comentario actualizado) |

Observación: `pa_inv_ventas_villa_lubri` sobrescribe `refcot` de la cotización con el número de factura además de `numfac`.

Limpieza (transacción con verificación): facturas A000495876/77 y su detalle, 18 movimientos de kárdex, ProForma 1, lista de precios 1; cotizaciones E000003154/56 restauradas (`numfac = NULL`, `refcot = ''`, valor deducido del patrón de la tabla: 0 NULL, 2,683 vacíos); `exipro` de los 8 productos y secuencia de contado (495875) restaurados. El conteo de la fase `inventario-restos` coincide con la línea base en todos los indicadores. **Estado final: sin restos de QA.**
