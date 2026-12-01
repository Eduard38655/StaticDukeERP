# `duke2` — Segunda compañía operativa

> Ver [`README.md`](./README.md) para el panorama de las 3 bases. `duke2` comparte el **mismo esquema** que [`duke.md`](./duke.md) (mismos nombres de tabla/columna, misma convención de prefijos por módulo) — este documento cubre solo las **diferencias**. Para cualquier tabla no mencionada aquí, la estructura de columnas es idéntica a `duke`.
> Extraído con `sqlcmd -S . -d duke2 -E` (solo lectura) el 2026-09-08. 162 tablas, 88 vistas, 149 procedimientos (incluye `dt_*` y `sp_*diagram`, tooling sin lógica de negocio).

`duke2` es una segunda compañía/entidad operada con el mismo sistema legacy, pero con uso mucho más ligero: la tabla más grande (`invdbftipopagos`) tiene 162 mil filas frente a los 2 millones de `invdbfdetventas` en `duke` (ver la tabla de volúmenes en el [README](./README.md)). También referencia `duke_comun` para clientes/productos/almacenes/geografía compartidos, igual que `duke`.

## Diferencias de esquema respecto a `duke`

### Tablas que **no existen** en `duke2` (sí en `duke`)
- **Todo el módulo Vehículos/Taller** (`vehdbfvehiculos`, `vehdbfmarcas`, `vehdbfmodelos`, `vehdbfcolor`, `vehdbfcambios`, `vehdbfaceites`) — esta compañía no presta servicio de taller.
- **Autenticación de usuarios** (`nomdbfautenticacion`, `nomdbfautenticacion_auditoria`) — el login de sistema probablemente se resuelve solo desde `duke`.
- `invdbfconduces`, `invdbfdetconduces` — no maneja conduces.
- `invdbfventas_copia_2025_07_31` — el snapshot histórico es específico de `duke`.
- `ncfdbfbot_Envio`, `ncfdbflog_alerta` — automatización de envío/alertas NCF no configurada aquí.

### Tablas que **solo existen** en `duke2`
- `invdbfdetterminales` (0 filas) — variante de terminales POS; en `duke` el detalle de terminal vive en `duke_comun.invdbfdetterminales`.
- `nomdbfregostros` (0 filas) — **typo legacy** de `nomdbfregistros` (registro de asistencia); probablemente una tabla creada por error, sin uso.
- `sysdiagrams` — diagrama de base de datos (tooling de SSMS, no de negocio).
- `view_cxc_registros_facturas2` (0 filas) — pese al nombre de vista, es una **tabla** en `duke2`; no tiene equivalente en `duke`. Verificar con `sp_help` antes de asumir su propósito si algún módulo llega a necesitarla.

### Volumen notablemente distinto (mismo esquema, muy poco uso)
`cxcdbfclientes`, `cxcdbfciudades`, `cxcdbfcondiciones`, `cxcdbfrutas`, `cxcdbftipos`, `invdbfmarcas`, `invdbfdepartamentos`, `InvdbfProductos` están en 0 filas localmente en `duke2` — al igual que en `duke`, el maestro real se consulta cross-database desde `duke_comun`.

## Diferencias de código (vistas/procedimientos)

`duke2` **no tiene** varios de los procedimientos de negocio más importantes de `duke`, lo que sugiere que ciertos flujos no se operan (o se operan por fuera del sistema) para esta compañía:
- **Ventas/facturación**: falta `PA_Inv_Ventas`, `pa_inv_factura`, `pa_inv_factura_salon`, `pa_Inv_compras`, `pa_inv_actualiza_existencia`, `pa_inv_existencia_almacen`, `pa_inv_movimientos_inventario`, `pa_inv_inventario_fecha`, `PA_Inv_Productos`, `pa_inv_ordenes_compras`, variantes `pa_inv_ventas_linares`/`villa_lubri`.
- **CxC**: falta `pa_cxc_cobros`, `pa_cxc_registros`, `pa_cxc_registros_detalles`, `pa_cxc_chequesfuturos`, `pa_cxc_cheques_devueltos(_cancelacion)`, `PA_CXC_Clientes`/`SP_Cxc_Clientes`, `pa_cxc_factura_recurrente(_iguala)`, `pa_cxc_recibos_ingresos`.
- **Nómina/NCF/varios**: falta `pa_nom_nomina`, `pa_con_cambiocuentas`, `PA_gen_Actualiza_Rnc_DGII`, `pa_ncf_Consulta_Estatus`, las alertas por email de NCF (`Pa_ncf_Email_*`), `usp_ConsultarEmpleados`, `Balance`, `getclientes`, `PA_Fac`, `pro_cxc_balance_Fecha`.

Antes de dar por sentado que un módulo "no aplica" a `duke2`, confirmar con el negocio si estos procesos se ejecutan manualmente, desde `duke` mismo, o si simplemente no están habilitados para esta compañía.

`duke2` no tiene **ningún** procedimiento propio fuera de este subconjunto — 0 procedimientos existen solo en `duke2` (aparte de tooling `dt_*`/`sp_*diagram`, que sí trae diagramas guardados vía `sysdiagrams`).

Las 36 vistas ausentes en `duke2` (ver README para el patrón) corresponden 1:1 a los módulos/procesos ausentes arriba: cheques devueltos, chequesFuturos-detalle, conduces, productos por almacén, nómina-mes, regalía, y — como es de esperar — las 3 vistas de vehículos (`view_vehdbfvehiculos`, `view_vehdbfaceites`, `view_veh_historial_Uso`).

## Regenerar / profundizar

Para confirmar cualquier detalle puntual (columnas, definición de una vista/proc, o si una diferencia listada aquí sigue vigente), ejecutar el script reutilizable con `-d duke2`:
```
sqlcmd -S . -d duke2 -E -C -N -i sql\diagnostico\05-inventario-todas-bases.sql
```
