# Reporte SPEC 02 — Diagnóstico de dependencias SQL legacy

> **Instancia:** `Server=.;Database=duke;Integrated Security=True` (local) · **Fecha del snapshot:** 2026-08-22
> **Método:** consultas de catálogo de solo lectura (`sys.objects`, `sys.columns`, `sys.parameters`,
> `sys.sql_modules`, `sys.sql_expression_dependencies`) y compilación de cada vista con
> `SELECT TOP (0) * FROM <vista>`. Ningún script ejecuta DDL, DML ni procedimientos de negocio.
> Scripts reproducibles en `sql/diagnostico/01-inventario-objetos.sql` … `04-dependencias-externas.sql`.

## Resumen ejecutivo

- El inventario de objetos de usuario coincide exactamente con lo declarado en el SPEC: **445 objetos**
  (168 tablas, 124 vistas, 148 procedimientos, 5 funciones).
- **74 de 124 vistas (60 %) no compilan.** El 100 % de las fallas se debe a referencias no resueltas
  a tres bases externas ausentes en esta instancia: **`Duke_Comun`** (72 vistas), **`duke2`** (1 vista),
  **`Utilitarios`** (1 vista).
- Los subsistemas **`act`, `pre`, `equ`, `sin`** (10 objetos) no tienen SPEC dueña en el catálogo
  actual de `specs/` y permanecen bloqueados por decisión del propietario.
- Los módulos **`cxc` (Clientes/CxC)**, **`cxp` (Proveedores/CxP)**, **`inv` (Inventario/Ventas/Compras)**
  y **`veh` (Vehículos/Taller)** tienen vistas rotas y bloquean el arranque de sus SPEC (08, 09, 05/10/11/12, 15).
- Los módulos **`con` (Contabilidad)**, **`ban` (Bancos)**, **`caj` (Caja chica)**, **`nom` (Nómina)** y
  **`gen` (Plataforma)** no tienen vistas rotas; sus SPEC pueden iniciar sujeto a sus propias dependencias
  declaradas (SPEC 03, 04, 06, 07, 14), sin que este diagnóstico revele un bloqueo de vistas.

## 1. Inventario de objetos (`SqlObjectInventory`)

| Tipo | Cantidad detectada | Cantidad esperada por SPEC 02 |
|---|---|---|
| Tablas de usuario | 168 | 168 |
| Vistas | 124 | 124 |
| Procedimientos | 148 | 148 |
| Funciones escalares | 5 | 5 |
| **Total** | **445** | **445** |

Convención de nombres identificada:

- Tablas: `<módulo>dbf<nombre>` (`ban`, `caj`, `con`, `cxc`, `cxp`, `gen`, `inv`, `ncf`, `nom`, `veh`).
- Vistas: `view_<módulo>_...` / `View<módulo>dbf...` (cualquier combinación de mayúsculas).
- Procedimientos: mayoritariamente `pa_<módulo>_...`.
- Funciones: mayoritariamente `fun_<módulo>_...`.

### 1.1 Casos especiales (no siguen la convención — asignados manualmente)

14 objetos no siguen la convención anterior. Se revisó su definición T-SQL para asignarles un único
módulo propietario:

| Objeto | Tipo | Módulo asignado | Motivo |
|---|---|---|---|
| `correo_mensajeria` | Tabla | `gen` | Mensajería (SPEC 04). |
| `VIEW_NotaDebCre` | Vista | `cxc` | Consulta `cxcdbfdebcre` / `cxcdbfclientes`. |
| `PA_Fac` | Procedimiento | `inv` | Consulta `invdbfventas`. |
| `PA_Comprime_Backup` | Procedimiento | `gen` | Mantenimiento/backup de la instancia. |
| `Actualiza_Configuracion` | Procedimiento | `gen` | Configuración operativa (SPEC 04). |
| `Backup_Manual` | Procedimiento | `gen` | Backup de bases de datos. |
| `Balance` | Procedimiento | `cxc` | Consulta `cxcdbfregistros`. |
| `getclientes` | Procedimiento | `cxc` | Consulta clientes; usa SQL dinámico (`@SQLStatement`). |
| `inv_ventas_utilidad_producto` | Procedimiento | `inv` | Utilidad de ventas de producto. |
| `pro_Agrega_registro_Configuracion` | Procedimiento | `gen` | Configuración operativa. |
| `pro_cxc_balance_Fecha` | Procedimiento | `cxc` | Balance de clientes por fecha. |
| `pro_cxp_balance_Fecha` | Procedimiento | `cxp` | Balance de proveedores por fecha. |
| `SP_Cxc_Clientes` | Procedimiento | `cxc` | Consulta clientes. |
| `SPR_Agrega_registro_Configuracion` | Procedimiento | `gen` | Configuración operativa. |

Con esta asignación manual, **los 445 objetos tienen exactamente un módulo propietario**.

## 2. Compilación de vistas (`SqlDependency`)

Resultado de ejecutar `SELECT TOP (0) * FROM <vista>` sobre las 124 vistas (script 3):

| Estado | Cantidad |
|---|---|
| Compilan (`OK`) | 50 |
| No compilan (`ROTA`) | 74 |

### 2.1 Causa raíz de las 74 vistas rotas

100 % de las fallas son `Invalid object name '<base_externa>...'` sobre una de tres bases ausentes:

| Base externa ausente | Vistas rotas por esta causa |
|---|---|
| `Duke_Comun` | 72 |
| `duke2` | 1 (`View_inv_movimientos2`) |
| `Utilitarios` | 1 (`view_invdbfrncdgii`) |

### 2.2 Dependencias directas vs. transitivas (separación de artefactos del analizador)

De las 72 vistas rotas por `Duke_Comun`:

- **54** referencian `Duke_Comun` directamente en su propia definición.
- **18** no mencionan `Duke_Comun` en su propio texto: fallan porque su `FROM`/`JOIN` apunta a otra
  vista legacy (p. ej. `view_cxcdbfclientes`) que a su vez depende de `Duke_Comun`. Solo la
  compilación real (`SELECT TOP (0)`) detecta esta dependencia transitiva; una búsqueda de texto
  sobre la definición de la vista rota no la revela.
- **1 falso positivo detectado:** `view_inv_compras` contiene el texto `Duke_Comun` pero **compila
  correctamente**, porque la referencia está dentro de un comentario SQL (`--`) y no en código
  ejecutable. Confirma el riesgo señalado en el SPEC ("dependencias de SQL dinámico o texto no
  representan siempre una dependencia real") y justifica compilar cada vista en vez de solo
  inspeccionar su texto.

Lista completa de las 74 vistas rotas (vista → base externa ausente) queda disponible reproduciendo
`sql/diagnostico/03-compilar-vistas.sql`; los ejemplos más representativos por módulo:

| Módulo | Vistas rotas / total | Base(s) externa(s) |
|---|---|---|
| `inv` | 35 / 45 | `Duke_Comun`, `duke2` |
| `cxc` | 25 / 29 | `Duke_Comun` |
| `cxp` | 9 / 12 | `Duke_Comun` |
| `veh` | 3 / 3 (100 %) | `Duke_Comun` |
| `ncf` | 2 / 7 | `Duke_Comun`, `Utilitarios` |
| `nom`, `con`, `caj`, `ban`, `not` (`VIEW_NotaDebCre`→`cxc`) | 0 / lo que corresponde | — |

## 3. Bases externas y SQL dinámico (script 4)

| Base externa | Módulos (procs + vistas) que la referencian textualmente |
|---|---|
| `Duke_Comun` | 69 |
| `duke2` | 10 |
| `Utilitarios` | 6 |

SQL dinámico detectado: `sp_executesql` en 2 módulos, `EXEC(...)`/`EXECUTE(...)` en 3 módulos
(incluye `getclientes`, reclasificado en la sección 1.1). Estos casos requieren revisión manual
adicional antes de asumir que sus dependencias declaradas están completas, ya que el analizador
estático no siempre resuelve el contenido de una cadena SQL construida en tiempo de ejecución.

## 4. Inventario SQL propietario del SPEC (subsistemas bloqueados)

Los 11 objetos listados en el SPEC bajo "Inventario SQL propietario" corresponden a los subsistemas
incompletos `act`, `equ`, `pre` y `sin`, más `View_ncf608` (que sí compila, módulo `ncf`):

| Objeto | Tipo | Subsistema |
|---|---|---|
| `dbo.pa_act_depreciacion` | Procedimiento | `act` |
| `dbo.pa_equ_cuadre_combustibles_cancelacion` | Procedimiento | `equ` |
| `dbo.pa_pre_cargar_mora` | Procedimiento | `pre` |
| `dbo.pa_pre_cargar_mora_cacino` | Procedimiento | `pre` |
| `dbo.pa_pre_cliente_balance` | Procedimiento | `pre` |
| `dbo.pa_pre_cobros` | Procedimiento | `pre` |
| `dbo.pa_pre_nota_credito` | Procedimiento | `pre` |
| `dbo.pa_pre_prestamos_casinos` | Procedimiento | `pre` |
| `dbo.fun_pre_calculo_mora` | Función | `pre` |
| `dbo.pa_sin_registros_tickets` | Procedimiento | `sin` |
| `dbo.View_ncf608` | Vista | `ncf` (compila `OK`) |

`act`, `equ`, `pre` y `sin` (10 objetos) **no tienen SPEC dueña** en el catálogo actual de `specs/`
y permanecen bloqueados hasta que exista una SPEC explícita que los reclame — por decisión del
propietario, ninguna SPEC de negocio existente los asume por defecto.

## 5. Matriz de preparación por módulo (`ModuleReadiness`)

| Módulo | Objetos totales | Vistas rotas / total | SPEC dueña(s) | Bloqueos | Condición de inicio |
|---|---|---|---|---|---|
| `con` | 17 | 0 / 4 | SPEC 03 | Ninguno detectado en vistas; procedimientos no probados en este diagnóstico | Listo (revisar procs al implementar) |
| `gen` | 33 | 0 / 0 | SPEC 04 | Ninguno detectado; sin vistas propias | Listo (revisar procs al implementar) |
| `ban` | 26 | 0 / 8 | SPEC 06 | Ninguno detectado en vistas | Listo, pendiente de SPEC 03/04 |
| `nom` | 50 | 0 / 11 | SPEC 14 | Ninguno detectado en vistas | Listo, pendiente de SPEC 03/04 |
| `caj` | 16 | 0 / 4 | SPEC 07 | Depende de SPEC 09 (`cxp`), bloqueada | Bloqueado transitivamente |
| `cxc` | 84 | 25 / 29 | SPEC 08 | `Duke_Comun` ausente | Bloqueado |
| `cxp` | 38 | 9 / 12 | SPEC 09 | `Duke_Comun`, `duke2` ausentes | Bloqueado |
| `inv` | 133 | 35 / 45 | SPEC 05, 10, 11, 12 | `Duke_Comun`, `duke2` ausentes | Bloqueado (parcial: 10/45 vistas sí compilan) |
| `ncf` | 29 | 2 / 7 | SPEC 13 | Vistas propias casi listas; depende de SPEC 07/08/09/11/12 (bloqueadas) | Bloqueado transitivamente |
| `veh` | 9 | 3 / 3 (100 %) | SPEC 15 | `Duke_Comun` ausente; depende de SPEC 05/08/12 (bloqueadas) | Bloqueado |
| `act`, `equ`, `pre`, `sin` | 10 | — | Ninguna | Sin SPEC dueña | Bloqueado permanentemente |

## 6. Verificación de criterios de aceptación

- [x] El inventario contiene exactamente 168 tablas, 124 vistas, 148 procedimientos y 5 funciones (§1).
- [x] Los 445 objetos tienen un único módulo propietario, incluyendo los 14 casos especiales
      reasignados manualmente (§1.1).
- [x] Las 74 vistas rotas quedan identificadas por nombre y dependencia (§2, script 3 reproducible).
- [x] No se ejecutó DDL, DML ni procedimientos de negocio — todos los scripts son `SELECT` de
      catálogo o `SELECT TOP (0)` de solo lectura (§ encabezado de cada script en `sql/diagnostico/`).
- [x] Los procesos `act`, `pre`, `equ` y `sin` permanecen bloqueados (§4).

## 7. Cómo repetir este diagnóstico

```bash
sqlcmd -S . -d duke -E -C -N -i sql/diagnostico/01-inventario-objetos.sql
sqlcmd -S . -d duke -E -C -N -i sql/diagnostico/02-definiciones-dependencias.sql
sqlcmd -S . -d duke -E -C -N -i sql/diagnostico/03-compilar-vistas.sql
sqlcmd -S . -d duke -E -C -N -i sql/diagnostico/04-dependencias-externas.sql
```

Repetir esta matriz cuando se restauren o conecten `Duke_Comun`, `duke2` o `Utilitarios`, o cuando
cambie el catálogo de objetos de `duke`.
