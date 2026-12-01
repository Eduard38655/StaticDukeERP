# Cliente provisional para prefactura

## Comportamiento

- El alta de vehiculos desde Prefactura permite usar el cliente activo de codigo 1, `CLIENTE DE CONTADO .`, cuando aun no se conocen los datos del propietario.
- La conversion desde Prefactura y la facturacion de una prefactura cerrada permiten elegir o crear el cliente que recibira la factura.
- El cliente 1 solo puede recibir facturas de contado. Al seleccionar otro cliente, la factura usa sus datos y el sistema intenta asignarlo como propietario del vehiculo si este todavia pertenece al cliente 1.
- La actualizacion del propietario ocurre despues de confirmar la factura porque `dbo.pa_inv_ventas_villa_lubri` controla y confirma su propia transaccion. Si falla, la respuesta incluye el numero de factura y `ownerAssignmentPending`; el usuario puede corregir el propietario desde Vehiculos.

## Persistencia y limites

Se reutilizan las tablas y el procedimiento existentes. No se crea un cliente temporal nuevo ni se modifican objetos SQL. La asignacion compara el propietario actual con el codigo 1 para no pisar cambios hechos por otro usuario.

La inspeccion local MCPConnectionSql confirmo que Duke y Duke_comun apuntan a las bases locales `duke` y `duke_comun`, y que `CLIENTE DE CONTADO .` tiene codigo 1 con vehiculos asociados. En `C:\Sistema_SPS` no estan los formularios fuente que referencia `main.PRG`, por lo que no se pudo confirmar el flujo de pantallas original.
