# Catálogos simples, permisos desbloqueados y utilitarios

Fecha: 2026-11-05. Estado: **implementado (API + web) con pruebas de dobles; QA real pendiente del coordinador**. Investigación SQL solo lectura (SELECT y `OBJECT_DEFINITION` sobre `.`/duke, duke2, duke_comun); ninguna escritura ni DDL. Sin cambios de estructura.

Etiquetas: **[C]** confirmada (definición SQL, datos o estructura), **[I]** inferida (convención legacy o mayoría de datos), **[P]** pendiente.

## 1. Objetivo y alcance

Migrar los mantenimientos simples del menú legacy y desbloquear endpoints que estaban con `RequireAccess(-1)` (denegados a todos).

| Código | Programa legacy (`invdbfprogramas.nompro`) | Tabla real | Estado |
| --- | --- | --- | --- |
| 5 | TIPOS DE AJUSTES (`INVMANTIPOS`) | `duke.dbo.invdbftipos` (4 filas) | Completo |
| 6 | COMPONENTES POR PRODUCTO (`invmancomponentes`) | `dbo.invdbfcomponentes` (duke/duke2, vacía; **no existe en Duke_Comun**) [C] | Completo |
| 16 | PERMISOS A USUARIOS (`invproPERMISOS`) | `dbo.nomdbfpermisos` + `dbo.nomdbfpermisos2` vía `pa_gen_permisos_usuarios` | Completo |
| 17 | CONFIGURACION GENERAL (`INVPROCONFIGURACION`) | `dbo.invdbfconfiguracion` vía `pa_gen_configuracion` | Completo (edición por opción) |
| 18 | CONFIGURACION CTAS CONTABLES (`invprocuentas`) | `dbo.invdbfconfiguracioncuentas` | Completo |
| 40 | CONDICIONES | `Duke_Comun.dbo.cxcdbfcondiciones` (duke local vacía) [C] | Completo |
| 41 | CONCEPTOS (CxC) | `duke.dbo.cxcdbfconceptos` (3 filas; Duke_Comun vacía) [C] | Completo |
| 42 | TIPOS DE CLIENTES | `Duke_Comun.dbo.cxcdbftipos` [C] | Completo |
| 43 | CIUDADES | `Duke_Comun.dbo.cxcdbfciudades` [C] | Completo |
| 44 | RUTAS | `Duke_Comun.dbo.cxcdbfrutas` (`codven`, `diarut`) [C] | Completo |
| 65 | TIPOS DE SUPLIDORES | `duke.dbo.cxpdbftipos` [C] | Completo |
| 66 / 67 | TIPOS DE GASTOS / CONCEPTOS (CxP) | `dbo.cxpdbfgastos` / `dbo.cxpdbfconceptos` (código existente `CxpQueries`) | Desbloqueado (API); sin pantalla nueva |
| 121/122/123 | Aceites / Filtro aire / Filtro aceite por modelo y año | `dbo.vehdbfaceites` (por departamento) | Desbloqueado por pantalla |
| 700 | EMPRESA | `Duke_Comun.dbo.invdbfempresas` + `Duke_Comun.dbo.invdbfsucursal` | Completo |
| 704 | CAMBIO DE PRECIO | `Duke_Comun.dbo.InvdbfProductos` + `invdbfproductosunidad` | Completo; regla [I] |
| 705 | FECHA Y TASA | `invdbfconfiguracion` opciones 9 y 10 vía `pa_gen_configuracion`; historial `gendbftasa_dolar` | Completo; correspondencia [I] |
| 707 | REGISTRO DE TASA DE ITBIS (`invmanitbis`) | `duke.dbo.invdbfitbis` | Completo |
| 708 | ACERCA DE | — (`/api/utilitarios/acerca-de`) | Completo |
| — | Plataforma `audit` / `messages` | sin programa de auditoría en `invdbfprogramas` [C] → **17** | Desbloqueado |

Fuera de alcance (decisión del usuario): 701 Configurar impresoras, 702 Agenda telefónica, 703 Backup.

## 2. Reglas

### Catálogos simples (5, 18, 40–44, 65, sucursales de 700)
- Código = `MAX(codigo)+1` dentro de transacción con `sp_getapplock` (`DukeERP:<tabla>:write`) y `UPDLOCK, HOLDLOCK` [I: patrón `TipoAnulacionQueries`; no existe `pa_*` para estas tablas, verificado en `sys.sql_modules`].
- Anular = `nulo = 1` solo si `nulo = 0`; la edición permite reactivar (0/1) [C convención legacy].
- Descripción obligatoria, recortada, longitud de la columna (50; 150 en cuentas y sucursales). Para `cxcdbfconceptos` (varchar 400 local, char 50 en Duke_Comun) se limita a 50 [I].
- Descripción duplicada (sin distinguir mayúsculas, incluidos anulados) → 409 [I, mejora de integridad].
- `invdbftipos.funtip`: 1 entrada, 2 salida [C datos + `AdjustmentService`]. No cambia si el tipo tiene filas en `invdbfajustes.codaju` [mejora]. El tipo 1 (INVENTARIO INICIAL) está protegido [I].
- `cxcdbfconceptos.ItbCon` = código de `Duke_Comun.dbo.cxcdbftasa_itbis` (0 = sin ITBIS) [I: SERVICIOS VARIOS = 3 = 18%].
- `cxcdbfrutas.codven` = empleado con `venemp = 1 AND nulo = 0` [C: única ruta usa un vendedor así]; `diarut` 0–7 [I].
- `invdbfconfiguracioncuentas.cueinv/cuecos`: vacío permitido; si se indica debe existir en `dbo.condbfcatalogo` con `nulo = 0` [I]; exigir cuenta de detalle (`tipcue`) queda [P].
- Sucursales en `Duke_Comun.dbo.invdbfsucursal` (misma fuente que `view_invdbfsucursal`); existe una copia local en duke usada sin calificar por vistas CxP [P sincronización; no se escribe la copia local].
- AdjustmentService sigue limitando los ajustes a tipos 2, 3 y 4: tipos nuevos no aparecen en ajustes hasta revisar ese módulo [P, fuera del grupo].

### 6 Componentes
- Clave `(codpro, codcom)`, `cancom numeric(18,2)` > 0 y < 1 000 000, redondeo 2 [C estructura].
- Ambos productos activos en `Duke_Comun.dbo.InvdbfProductos`; sin autorreferencia ni ciclo directo; duplicado → 409 [mejora].
- La tabla no tiene `nulo`: quitar un componente borra la fila [C estructura]. Sin SP.

### 16 Permisos a usuarios
- Escritura con `dbo.pa_gen_permisos_usuarios(@cDetalle_xml)` [C]: borra e inserta todos los permisos del usuario. XML `Encabezado/Codusu` + `Encabezado/Detalle` (`Numreg, Desreg, Tipreg, Perusu, Percre, Permod, Percan, Perimp, Percod`); `Tipreg = 5` va a `nomdbfpermisos2` con `Valor = Perusu`.
- Como el SP reemplaza todo, la API reenvía las filas actuales del usuario tal cual (descripción, `Percod` y duplicados legacy como el 429) cambiando solo las banderas editadas, y agrega filas únicamente para programas/permisos adicionales editados que no existían (corrección QA 2026-11-05: así se puede restaurar el estado exacto). El catálogo de "otros permisos" (números distintos de `nomdbfpermisos2`) solo se usa para ofrecer los que el usuario no tiene.
- Lectura con el mismo criterio que `AuthenticationRepository.GetPermissionsAsync`: valor 1 = concedido; con filas duplicadas una bandera solo se concede si todas la conceden. Al guardar se eliminan los duplicados.
- `AccessMiddleware` relee permisos en cada solicitud: el cambio aplica de inmediato.
- Columnas opcionales de empresa: se conserva NULL o vacío tal como llega (los datos reales tienen cadenas vacías).
- Un usuario no puede quitarse a sí mismo consultar/modificar del programa 16 (409) [mejora].
- UI: activar una capacidad activa "consultar"; quitar consultar quita todo (el API exige consultar para cualquier capacidad).
- Usuarios listados: empleados con `nomusu`, cuenta en `nomdbfautenticacion` o permisos existentes.
- **Defectos heredados del SP (se llama tal cual):** (a) si no hay ningún detalle `Tipreg = 5`, el segundo `INSERT` deja `@@ROWCOUNT = 0` y revierte todo → la API exige catálogo de otros permisos (409 `Permisos.SinOtrosPermisos`); (b) lee `Desreg` como `nvarchar(70)` y la columna es `nvarchar(50)` → la API recorta a 50; (c) sin validación de programas ni de usuario más allá de `> 0`.
- `pa_gen_permisos` (MERGE) existe pero no se usa: el SP fechado 2023 es el de reemplazo completo [I].

### 17 Configuración general y 705 Fecha y tasa
- Escritura con `dbo.pa_gen_configuracion(@cDetalle_xml)` [C]: `Encabezado/Detallelist/Detalle(Numero, Valor1, Valor2, Valor3)`. **Defecto heredado:** sobrescribe las tres columnas (Valor3 vacío se convertiría en 1900-01-01) → la API siempre envía los tres valores actuales y cambia solo el que corresponde. Se ejecuta con bloqueo de sesión, sin transacción .NET (el SP maneja la suya).
- No se usa `Actualiza_Configuracion`: borra y reinserta la configuración de duke en todas las demás bases [C, riesgo].
- Tipo por `tipo_dato`: BOLEAN → valor1 0/1; INTEGER/INT → entero, con `texto_combo` se guarda la posición 1..n (0 = sin selección) [I: listas FoxPro]; NUMERIC → valor1 2 decimales; CHARACTER/TEXTO → valor2 ≤ 200; DATE → valor3. Sin tipo → no editable.
- `ver = 0` (7 de 669 filas) se oculta [I].
- Secretos: CHARACTER/TEXTO cuya descripción contiene CLAVE/CONTRASE/PASSWORD/TOKEN (p. ej. 5, 95036, 95042) no se devuelven; vacío al guardar conserva el valor [mejora de seguridad].
- 705: opciones 9 (FECHA DE PROCESOS, DATE) y 10 (TASA DOLLAR, NUMERIC) [I: nombre del programa]. En los datos estas opciones están desactualizadas (2010 / 0) y `gendbftasa_dolar` recibe tasas diarias con fuente DGII desde 2026-03 (proceso externo) → el historial se muestra solo de consulta [P confirmar con el usuario si 705 debe registrar tasas manuales].

### 700 Empresa
- Única fila de `Duke_Comun.dbo.invdbfempresas` (compartida por duke y duke2) [C]. Edita nombre, dirección, teléfono, correo, RNC (9 u 11 dígitos, guiones permitidos), razón social, nombre comercial, actividad económica, teléfonos del emisor y sitio web. Códigos geográficos y `codalm` no se editan [P].

### 704 Cambio de precio
- No existe SP ni tabla de historial de cambios de precio; `invdbflistaprecios`/`invdbfdetlistaprecios` están vacías [C].
- Cada producto tiene exactamente una fila de unidad (su unidad base) y sus precios coinciden con el producto (3678/3678) [C datos] → se actualizan `InvdbfProductos.precon/precre/preesp` y la fila base de `invdbfproductosunidad` en la misma transacción; `preesp2..4` no se tocan.
- Masivo: filtro obligatorio (departamento, marca, búsqueda o hasta 500 productos), máximo 2000 productos; porcentaje `precio × (1 + v/100)` (−100 < v ≤ 1000) o monto `precio + v`; redondeo 2 decimales AwayFromZero; ningún precio negativo [I].
- Vista previa (`POST .../vista-previa`, solo lectura) con muestra de 100 y conteo bajo costo; aplicar con concurrencia optimista (`WHERE precios = anteriores`); si algo cambió → 409 y no se aplica nada.
- Márgenes `bencon/bencre/benesp` **no se recalculan** [P: la fórmula (precio−costo)/precio coincide solo en 63% de los productos].

### 707 Tasas de ITBIS
- `invmanitbis` → `dbo.invdbfitbis` (numero, desde, hasta, tasa1, tasa2) por convención `invman*`→`invdbf*` [I]; ningún SQL la referencia (la lee el cliente FoxPro) [C]. `invdbftasa_itbis`/`cxcdbftasa_itbis` (Duke_Comun) son catálogos de tasa por producto/concepto, no del programa 707 [I].
- tasa1 general, tasa2 reducida [I]; 0–100; `desde ≤ hasta`; sin solapes (validado bajo bloqueo). Sin anulación (la tabla no tiene `nulo`).

### Desbloqueos
- `MantenimientoVehiculoController`: rutas por pantalla con código estático: `/api/vehiculos/mantenimientos/aceites` (121), `/filtros-aire` (122), `/filtros-aceite` (123). Cada ruta solo acepta departamentos de su categoría (1; 3,4,5,21,22,26,27,29; 2 — mismo criterio que `MantenimientoVehiculoQueries`) en lectura por clave, alta, edición (clave original y nueva) y borrado → 400 si no corresponde. Las rutas con `?categoria=` se retiraron.
- CxP gastos → 66, conceptos → 67. **Defecto existente (no corregido aquí):** `DeleteCxpGastosAsync`/`DeleteCxpConceptosAsync` marcan `nulo = 3` en vez de 1 y el alta exige que el cliente envíe el código [P, módulo CxP].
- `PlatformController` audit/messages → 17 (no hay programa de auditoría).
- Se eligieron controladores con acciones explícitas que delegan en un servicio genérico; `AccessMiddleware`/`RequireAccessAttribute` no se modificaron.

## 3. Contratos API

| Método y ruta | Código / capacidad |
| --- | --- |
| `GET /api/catalogos/{tipos-ajuste,condiciones,conceptos-cxc,tipos-cliente,ciudades,rutas,tipos-suplidor,cuentas-inventario,sucursales}?search&incluirAnulados&page&pageSize` | 5/40/41/42/43/44/65/18/700 · Consultar |
| `POST` mismo recurso `{descripcion, campos:{...}}` → 201 `CatalogoItem` | Crear |
| `PUT .../{codigo}` `{descripcion, nulo, campos}` | Modificar |
| `DELETE .../{codigo}` → 204 (nulo = 1) | Cancelar |
| `GET /api/catalogos/referencias/{vendedores,cuentas-contables,tasas-itbis-cxc}` | 44 / 18 / 41 · Consultar |
| `GET /api/catalogos/componentes/{producto}`, `GET .../productos?search` | 6 · Consultar |
| `POST /api/catalogos/componentes` `{producto, componente, cantidad}` · `PUT .../{producto}/{componente}` `{cantidad}` · `DELETE .../{producto}/{componente}` | 6 · Crear / Modificar / Cancelar |
| `GET /api/permisos-usuarios?search`, `GET /api/permisos-usuarios/{codigo}` | 16 · Consultar |
| `PUT /api/permisos-usuarios/{codigo}` `{programas:[{codigo,consultar,crear,modificar,cancelar,imprimir}], otros:[{numero,valor}]}` | 16 · Modificar |
| `GET /api/configuracion/general?modulo&search` · `PUT` `{cambios:[{numero,valor1?,valor2?,valor3?}]}` → 204 | 17 · Consultar / Modificar |
| `GET/PUT /api/utilitarios/empresa` | 700 |
| `GET /api/utilitarios/cambio-precio/{productos,departamentos,marcas}`, `POST .../vista-previa` | 704 · Consultar |
| `POST /api/utilitarios/cambio-precio/aplicar` `{departamento,marca,search,productos,contado,credito,especial,tipo:"porcentaje"|"monto",valor}`, `PUT .../productos/{codigo}` | 704 · Modificar |
| `GET/PUT /api/utilitarios/fecha-tasa` `{fechaProcesos, tasaDolar}` | 705 |
| `GET/POST /api/utilitarios/tasas-itbis`, `PUT .../{numero}` | 707 |
| `GET /api/utilitarios/acerca-de` | 708 |

Errores: `ProblemDetails` con `title` = código de error (`Catalogo.*`, `Configuracion.*`, `Permisos.*`, `CambioPrecio.*`, `TasaItbis.*`, `Componente.*`, `Empresa.*`, `Vehiculos.CategoriaIncorrecta`). DI: `CatalogosModuleRegistration.AddCatalogosModule()`.

## 4. Pantallas web (`src/modules/catalogos`)

`/catalogos/{tipos-ajuste,condiciones,conceptos-cxc,tipos-cliente,ciudades,rutas,tipos-suplidor}` (pantalla genérica), `/catalogos/componentes`, `/sistema/permisos`, `/sistema/configuracion`, `/sistema/cuentas-contables`, `/utilitarios/{empresa,cambio-precio,fecha-tasa,tasas-itbis,acerca-de}`. Permisos de ruta en `modules/security/routes/catalogos.ts`; `/vehiculos` admite 120–125 y cada pestaña se muestra solo con su código (acciones con `Access code` explícito). Menú: grupos "Catálogos", "Utilitarios" y entradas en "Sistema". La ficha de empleado (`EmpPermisos`) usa el editor real de permisos (antes `onSubmit` no hacía nada).

Patrones: lista en tarjetas apta para móvil, diálogos `AppDialog`, `SearchableSelect` para referencias y listas, estados de carga/vacío/error con reintento, confirmación al anular/aplicar, bloqueo de doble envío (`ref` + `disabled`) y conservación del formulario tras error.

## 5. QA

Automatizado (dobles, sin BD): `CatalogosTests` (28 casos: mapeo SQL y calificación Duke_Comun, códigos por acción y por pantalla de vehículos, ausencia de −1, validación/normalización, protegidos, XML de `pa_gen_configuracion` y `pa_gen_permisos_usuarios`, secretos, consolidación de duplicados, autobloqueo, cálculo y límites de precio, solapes de ITBIS, componentes, empresa, HTTP 403/201/400 con antifalsificación) y `modules/catalogos/logic.test.ts`. Las consultas SELECT de los stores se ejecutaron contra L/duke en solo lectura y devuelven las columnas esperadas.

Pendiente de QA real (coordinador): alta/edición/anulación por catálogo con usuario con y sin permiso; guardar permisos y verificar `nomdbfpermisos`/`nomdbfpermisos2` y el acceso inmediato; guardar una opción de configuración y la 9/10; cambio de precio masivo e individual y coherencia producto/unidad; períodos de ITBIS; componentes; pestañas de `/vehiculos` con 121/122/123; tamaños móvil/tableta/escritorio.

## 6. Pendientes
1. 705: confirmar si debe registrar tasas manuales en `gendbftasa_dolar`.
2. 704: regla de recálculo de márgenes y posible historial de cambios.
3. 18: exigir cuentas de detalle (`tipcue`).
4. CxP 66/67: pantallas propias y corrección de `nulo = 3` / código manual en `CxpQueries`.
5. Sucursales: copia local `duke.dbo.invdbfsucursal`.
6. Ajustes de inventario limitados a tipos 2–4.
