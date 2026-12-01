# Panorama de las bases de datos legacy (`duke`, `duke2`, `duke_comun`)

Documentación de referencia del sistema legacy que DukeERP está reemplazando módulo a módulo (ver `CLAUDE.md` → "SQL discovery"). Generada por inspección read-only del catálogo de SQL Server (`sys.tables`, `sys.views`, `sys.procedures`, `sys.columns`, `sys.sql_modules`) el 2026-09-08.

## Qué es este sistema

Un ERP heredado migrado desde FoxPro/dBase a SQL Server — se reconoce por el prefijo `*dbf` en casi todas las tablas (`invdbfventas`, `cxcdbfclientes`, etc.) y por tener toda su lógica de negocio en procedimientos almacenados y vistas, no en una capa de aplicación. Vive en el SQL Server **local** (`Server=.`), **no** en el servidor del MCP `Grupovdt` (que aloja bases de otro proyecto y no tiene visibilidad de estas). Para inspeccionarlo en vivo:

```
sqlcmd -S . -d duke -E -C -N -Q "SELECT ..."
```

## Las 3 bases y su rol

| Base | Rol | Tablas | Vistas | Procs¹ | Volumen |
|---|---|---:|---:|---:|---|
| [`duke`](./duke.md) | Empresa operativa principal | 171 | 124 | ~149 | Alto — 2M+ líneas de venta, 531k facturas, 83k vehículos |
| [`duke2`](./duke2.md) | Segunda compañía (mismo esquema) | 162 | 88 | ~119 | Bajo — máx. ~162k filas en su tabla más grande; sin módulo Vehículos ni buena parte del flujo de ventas/CxC propio |
| [`duke_comun`](./duke_comun.md) | **Catálogo maestro compartido** | 46 | 0 | 6 | Referencia — 49 752 clientes, 3 678 productos, almacenes/departamentos/geografía |

¹ Excluye ruido de tooling: `dt_*` (~30 por base, stubs de source-control de Enterprise Manager) y `sp_*diagram`/`sysdiagrams`.

## Arquitectura cross-database

`duke_comun` no tiene lógica propia (0 vistas) — es el maestro que `duke` y `duke2` consultan por nombre de 3 partes (`duke_comun.dbo.<tabla>`) para no duplicar clientes, productos, almacenes, departamentos y geografía entre las dos compañías. Confirmado: **69 objetos de `duke`** (vistas + procedimientos) referencian `duke_comun` — entre ellos los procesos más críticos: `PA_Inv_Ventas`, `pa_inv_factura`, `pa_Inv_compras`, `PA_CXC_Clientes`, `pa_inv_actualiza_existencia`.

Al leer o migrar un módulo, si una tabla local de `duke`/`duke2` (p. ej. `cxcdbfclientes`, `invdbfmarcas`) aparece **vacía**, es casi seguro que el dato real vive en `duke_comun` y la tabla local es un remanente del esquema previo a la centralización — verificar antes de asumir que el módulo no tiene datos.

## Convención de prefijos de módulo

Consistente en las 3 bases; tablas `<prefijo>dbf<nombre>`, procedimientos `pa_<prefijo>_<accion>`, vistas `view_<prefijo>_<nombre>` (con variaciones de mayúsculas):

| Prefijo | Módulo |
|---|---|
| `ban` | Bancos (cuentas, conciliación, solicitudes de cheque) |
| `caj` | Caja chica |
| `con` | Contabilidad (catálogo de cuentas, asientos, períodos fiscales) |
| `cxc` | Cuentas por Cobrar (facturación a crédito, cobros, notas débito/crédito) |
| `cxp` | Cuentas por Pagar (facturas de suplidor, pagos) |
| `gen` | General: auditoría, bitácora, e-CF/NCF, tasa de cambio |
| `inv` | Inventario / Ventas / Compras — el módulo más grande |
| `ncf` | Reportes fiscales 606/607/608 y retenciones (complementa `gen`) |
| `nom` | Nómina, empleados, autenticación de usuarios |
| `veh` | Vehículos / Taller (solo en `duke`) |
| `pre`, `act`, `equ`, `sin` | Subsistemas menores sin SPEC dueña aún: préstamos/cobranza a casinos, depreciación de activos, cuadre de combustibles, tickets — ver `sql/diagnostico/04-dependencias-externas.sql` sección 4 |

## Cómo profundizar / regenerar esta documentación

Los detalles completos de columnas, vistas y procedimientos por base están en `duke.md`, `duke2.md` y `duke_comun.md`. Para volver a extraer el inventario en vivo (por ejemplo tras un cambio de esquema), usar el script reutilizable de solo lectura:

```
sqlcmd -S . -d duke        -E -C -N -i sql\diagnostico\05-inventario-todas-bases.sql
sqlcmd -S . -d duke2       -E -C -N -i sql\diagnostico\05-inventario-todas-bases.sql
sqlcmd -S . -d duke_comun  -E -C -N -i sql\diagnostico\05-inventario-todas-bases.sql
```

Para la definición SQL completa de una vista o procedimiento puntual (no incluida en estos documentos por volumen — más de 200 vistas y 300 procedimientos en total), descomentar y ajustar la consulta 5 de ese mismo script, o consultar directamente:

```sql
SELECT definition FROM sys.sql_modules WHERE object_id = OBJECT_ID('dbo.pa_inv_factura');
```

Los scripts `01`–`04` en `sql/diagnostico/` (de SPEC 02) cubren el mismo tipo de diagnóstico específicamente para `duke`, incluyendo validación de compilación de vistas y detección de SQL dinámico.

**Todo lo anterior es de solo lectura.** Nunca crear/alterar/eliminar/insertar/actualizar contra estas bases sin autorización explícita del usuario (ver `CLAUDE.md` → "SQL discovery").
