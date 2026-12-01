# `duke_comun` — Catálogo maestro compartido

> Ver [`README.md`](./README.md) para el panorama de las 3 bases y cómo regenerar este documento.
> Extraído con `sqlcmd -S . -d duke_comun -E` (solo lectura) el 2026-09-08.

`duke_comun` no tiene código de negocio propio (0 vistas, solo utilidades de backup/DGII entre sus procedimientos). Es el **catálogo maestro** que `duke` y `duke2` consultan por nombre de 3 partes (`duke_comun.dbo.<tabla>`) para no duplicar clientes, productos, almacenes, geografía y empresas entre las dos compañías operativas. 46 tablas, 0 vistas, 36 procedimientos (30 son `dt_*`/tooling de Enterprise Manager sin valor de negocio).

## Clientes y condiciones comerciales

### `cxcdbfclientes` (49 752 filas) — cliente maestro, compartido por ambas compañías
| Columna | Tipo | Notas |
|---|---|---|
| `codcli` | int | PK — código de cliente |
| `nomcli` | varchar(100) | Nombre |
| `dircli` | varchar(200) | Dirección |
| `telcli` | varchar(50) | Teléfono |
| `codven` | int | Vendedor asignado |
| `codciu` | int | FK → `cxcdbfciudades` |
| `codtip` | int | FK → `cxcdbftipos` |
| `codrut` | int | FK → `cxcdbfrutas` |
| `dianac`, `mesnac` | int | Día/mes de nacimiento (para relación de cumpleaños, ver `pa_cxc_cliente_relacion_cumpleano` en `duke`) |
| `noitbi` | int | Exento de ITBIS (bandera) |
| `nocheq` | int | No acepta cheques (bandera) |
| `cueinc` | int | Cuenta contable de ingreso asociada |
| `codcon` | int | FK → `cxcdbfcondiciones` (condición de pago) |
| `rnccli` | char(20) | RNC/Cédula |
| `celcli`, `faxcli` | char(20) | Celular / fax |
| `tipncf` | int | Tipo de NCF por defecto para este cliente |
| `nulo` | int | Bandera de baja lógica |
| `balcli` | numeric | Balance |
| `fecing` | datetime | Fecha de ingreso |
| `emacli` | nvarchar(300) | Email |
| `limcre` | numeric | Límite de crédito |
| `refcli` | char(20) | Referencia |
| `repcli` | nvarchar(140) | Representante |
| `alecli` | nvarchar(200) | Alerta/observación |
| `monpag`, `fecpag`, `numpag` | numeric/datetime/char | Último pago (monto/fecha/número) |
| `codsec` | smallint | FK → `CxcdbfSectores` |
| `moneda` | smallint | Moneda del cliente |
| `totigu` | numeric | Total factura recurrente iguala |
| `vencar` | datetime | Vencimiento de carnet/documento |
| `candia` | int | Días de crédito |
| `notcli` | nvarchar(1000) | Notas |
| `factura`, `notfac`, `notfac1` | numeric/varchar | Datos de facturación adicionales |
| `porint` | int | % de interés por mora |
| `tippre` | int | Tipo de precio aplicable |

### `cxcdbfcliente_descuento_departamento` (43 927 filas)
Descuento por cliente y departamento de producto: `codcli`, `coddep` (FK → `invdbfdepartamentos`), `pordes` (% descuento).

### `cxcdbfcondiciones` (8) — condiciones de pago: `CodCon`, `descon`, `candia` (días de crédito), `nulo`.
### `cxcdbftipos` (2) — tipo de cliente: `codtip`, `destip`, `nulo`.
### `cxcdbfrutas` (1) — rutas de venta/cobro: `CodRut`, `desrut`, `codven`, `nulo`, `diarut`.
### `CxcdbfSectores` (1) — `codsec`, `dessec`, `codmun` (FK → `cxcdbfmunicipios`), `nulo`.
### `cxpdbfretenciones` (6) — retenciones de CxP: `CodRet`, `porret` (%), `Tipo`, `desret`, `nulo`.

## Geografía (República Dominicana)

Jerarquía completa `país → región → provincia → municipio → ciudad`, todas con PK `cod*`, descripción `des*`/`descripcion` y bandera `nulo`:
- **`cxcdbfpais`** (4): `idpais`, `descripcion`, `codigo_iso`, `nulo`.
- **`cxcdbfregiones`** (4): `codreg`, `desreg`, `codigo_pais` (FK).
- **`cxcdbfprovincias`** (32): `codreg` (FK), `codpro`, `despro`, `referencia`.
- **`cxcdbfmunicipios`** (502): `codmun`, `desmun`, `codpro` (FK), `referencia`.
- **`cxcdbfciudades`** (31): `codciu`, `desciu` — usada directamente por `cxcdbfclientes.codciu` (no siempre vía municipio).
- **`cxcdbftasa_itbis`** / **`invdbftasa_itbis`** (3 cada una) — tasas de ITBIS vigentes: `codtas`/`codigo`, `destas`/`descripcion`, `valor`/`tasa`.

## Productos e inventario (maestro compartido)

### `InvdbfProductos` (3 678 filas) — producto maestro
| Columna | Tipo | Notas |
|---|---|---|
| `codpro` | int | PK — código de producto |
| `despro` | nvarchar(400) | Descripción |
| `exipro` | numeric | Exento de ITBIS |
| `cospro` | numeric | Costo |
| `refpro` | char(20) | Referencia del fabricante |
| `barpro` | char(20) | Código de barras |
| `coduni` | int | FK → `invdbfunidades` (unidad base) |
| `codmar` | int | FK → `invdbfmarcas` |
| `coddep` | int | FK → `invdbfdepartamentos` |
| `maxpro`, `minpro` | int | Existencia máxima/mínima |
| `tippro` | int | Tipo de producto |
| `codsup` | int | Suplidor por defecto |
| `locpro` | char(20) | Localización física |
| `itbpro` | int | FK → tasa de ITBIS |
| `bencon`, `bencre`, `benesp` | numeric | % beneficio (contado/crédito/especial) |
| `precon`, `precre`, `preesp` | numeric | Precio (contado/crédito/especial) |
| `desmax` | numeric | Descuento máximo permitido |
| `precom`, `moncom`, `tipcom` | numeric/int | Precio/moneda/tipo de compra |
| `nulo` | int | Baja lógica |
| `Prepro` | numeric | Precio adicional |
| `CueCon` | int | Cuenta contable |
| `descor` | varchar(20) | Descripción corta |
| `usopro` | nvarchar(800) | Uso/observaciones |
| `codref`, `codcla`, `codloc`, `codalm` | char/int | Referencia cruzada, clase, localización, almacén |

`invdbfproductos_20121104` (1 426 filas, mismo esquema sin las columnas nuevas) es un **snapshot histórico** — no usar para lógica nueva.

### `invdbfproductosunidad` (3 678 filas) — precios/costo por unidad de venta alterna (múltiples unidades por producto)
`codpro` (FK), `coduni` (FK), `conuni` (factor de conversión), `cospro`, `precom`, `pordes`, `precon`, `precre`, `preesp`, `nulo`, `cosprom`, `preesp2-4`.

### Otros maestros de inventario
- **`invdbfalmacenes`** (3): `codalm`, `desalm`, `nulo` — almacenes físicos compartidos.
- **`invdbfdepartamentos`** (37): `coddep`, `desdep`, `nulo`, `Pordes` — departamentos/categorías de producto.
- **`invdbfmarcas`** (176): `codmar`, `desmar`, `nulo`.
- **`invdbfunidades`** (8): `coduni`, `desuni`, `abruni`, `nulo` — unidades de medida.
- **`InvdbfMotivos`** (9, *nombre de tabla con espacio final*): `Codmot`, `desmot`, `nulo` — motivos de ajuste/anulación.
- **`invdbfanulacion`** (11): `CodTip`, `Destip`, `Nulo` — tipos de anulación de documentos (ver también el módulo Vehículos de DukeERP: `TipoAnulacion`).
- **`invdbfterminales`** (36): `numter`, `dester`, `forrep`, `iferror`, `PueImp`, `Numcaj`, `sucursal` — terminales/cajas de venta.
- **`invdbfsucursal`** (1): `codsuc`, `dessuc`, `nomemp`, `diremp`, `telemp` — datos de la sucursal.

### `invdbfempresas` (1 fila) — datos fiscales de la empresa emisora (para NCF/e-CF)
`codemp`, `nomemp`, `diremp`, `telemp`, `emaemp`, `rncemp`, `codalm`, `razon_social`, `Nombre_comercial`, `actividad_economica`, `telefono_emisor(2)`, `website`, y geografía del emisor (`codigo_pais/region/provincia/municipio/sector`).

### `invdbfregistros` (50 210 filas) — kárdex/movimiento de inventario consolidado
`registro`, `documento`, `fecha`, `codigo_producto` (FK), `tipo`, `nombre`, `cantidad`, `monto`, `costo_total`, `acumulado`, `costo_producto`, `sistema`, `fecha_registro`, `almacen`, `sucursal`, `tasa`, `precio`, `cantidad_unidad`, `codigo_unidad`, `recalcular`, `Monto_Bruto`. Usado por `SP_InventarioUnaFecha` para reconstruir existencia a una fecha dada.

## Tablas sin datos / no usadas actualmente

`cxcdbfclientes_correos`, `cxcdbfconceptos`, `cxcdbfnotas`, `cxcdbfrncclientes`, `dtproperties` (tooling), `gendbfFormulariosPorUsuario`, `Invdbfclases`, `Invdbfdetinventariofinal`, `Invdbfdetinventarioinicial`, `invdbfdetlistaprecios`, `invdbfdetlistasproductos`, `invdbfdetterminales`, `invdbffichas`, `Invdbfinventariofinal`, `Invdbfinventarioinicial`, `invdbflistaprecios`, `invdbflistasproductos`, `invdbfsql`, `localizaciones`. No se documentan columna-por-columna; consultar con el script del paso 1 si un módulo futuro las necesita.

## Procedimientos de negocio

(De 36 procedimientos totales, 30 son `dt_*` — stubs de source-control de Enterprise Manager sin lógica de negocio, excluidos aquí.)

| Procedimiento | Propósito |
|---|---|
| `Llena_DGII` | Carga/actualiza el catálogo de contribuyentes RNC de la DGII. |
| `SP_InventarioUnaFecha` | Reconstruye la existencia de inventario a una fecha específica a partir de `invdbfregistros`. |
| `PA_Backup_Manual`, `PA_Backup_Manual_C`, `PA_Backup_Manual_F`, `PA_Backup_Manual_G` | Rutinas de respaldo manual de bases (variantes por base/carpeta destino). |

## Vistas

Ninguna (`duke_comun` no expone vistas; el acceso es directo a tabla o vía procedimientos).
