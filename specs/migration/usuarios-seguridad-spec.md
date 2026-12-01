# Usuarios, seguridad y multiempresa (ola 2, 5 de noviembre de 2026)

Estado: implementado con dobles (usuarios, retenciones y monedas); multiempresa **no implementada por insegura**, con diseño y auditoría de compatibilidad. QA real de escrituras pendiente (arnés preparado). Depende de [SPEC 19](../19-autenticacion-autorizacion.md) y [catálogos/permisos](catalogos-utilitarios-spec.md).

Etiquetas: **[C]** confirmado (SQL, datos o código), **[I]** inferido, **[P]** pendiente.

## 1. Administración de usuarios del sistema (programa 16)

### Objetivo y alcance

Dar de alta la cuenta web de un empleado, restablecer su clave, bloquearla/desbloquearla, cerrar sus sesiones y consultar la auditoría de acceso, sobre las tablas existentes `dbo.nomdbfautenticacion` y `dbo.nomdbfautenticacion_auditoria` (solo en `duke`). Fuera de alcance: borrar cuentas, cambiar `nomdbfempleados` (incluido `nomusu`/`claemp`) y bloqueo automático por intentos (sigue como en SPEC 19).

### Evidencia SQL (solo lectura)

- `nomdbfautenticacion`: `codemp` PK, `nomusu_normalizado nvarchar(15)` con índice único `UX_nomdbfautenticacion_nomusu` (intercalación `Modern_Spanish_CI_AS`), `password_hash varchar(512)`, `intentos_fallidos tinyint` (CHECK 0–3), `esta_bloqueado`, `debe_cambiar_clave` (por defecto 1), `version_seguridad` (por defecto NEWID), `clave_cambiada_utc`, `bloqueado_utc`, `actualizado_por`, `actualizado_utc`, `row_version` [C].
- `nomdbfautenticacion_auditoria`: `id`, `codemp`, `actor_codemp`, `evento varchar(50)`, `direccion_ip varchar(45)`, `fecha_utc` (índice por `codemp, fecha_utc`) [C].
- No existe procedimiento para estas tablas: `sys.objects` solo tiene `pa_gen_permisos_usuarios` con "usuario" en el nombre; no hay `pa_gen_usuarios*` ni `pa_nom_*autentic*` [C]. Por la regla 3 del brief se escribe con Dapper en transacción con `sp_getapplock`.
- Datos (agregados, sin nombres): 55 empleados, 29 activos; 29 cuentas, todas de empleados activos y con `nomusu_normalizado` en MAYÚSCULAS; 25 con cambio pendiente; 0 bloqueadas; todos los `nomusu` legacy cumplen `[A-Za-z0-9._-]`, longitud 3–7 y coinciden con la cuenta; 28 cuentas `CW<código>` (convención de `sql/usuarios/reset-claves.ps1`); 0 activos sin cuenta hoy; 2 administradores (16 con consultar+modificar) [C].
- La auditoría ya contiene eventos históricos de la carga inicial (`LEGACY_PASSWORD_ACCEPTED`, `LOGIN_FAILED`, `LOGIN_INVALID_USER`, `PASSWORD_CHANGED`) además de los de la API [C]; la pantalla los traduce como "histórico".

### Reglas

| Regla | Etiqueta |
| --- | --- |
| Permiso: 16 PERMISOS A USUARIOS. Consultar → lista y auditoría; Crear → alta; Modificar → restablecer, bloquear, desbloquear, cerrar sesiones. | [C] código; [I] reparto de capacidades |
| Alta solo para empleado existente, activo (`nulo = 0`) y sin cuenta. | [C] |
| Nombre: el `nomusu` heredado si existe (obligatorio, debe coincidir); si no, el indicado o `CW<código>`. Se guarda en mayúsculas, 2–15 caracteres `[A-Z0-9._-]`; no puede ser la cuenta ni el `nomusu` de otro empleado. | [C] convención de datos y del script; [I] patrón |
| Clave temporal: misma política que el cambio de clave (4–128, no solo espacios, confirmación). Hash con el `ICredentialHasher` existente (PBKDF2-SHA512, 210 000 iteraciones). Nunca se devuelve ni se audita. | [C] |
| Alta y restablecimiento dejan `debe_cambiar_clave = 1`, `intentos_fallidos = 0`, nueva `version_seguridad` (cierra sesiones) y `clave_cambiada_utc` actual. | [C] mismo esquema que el script de reset |
| Bloquear: `esta_bloqueado = 1`, `bloqueado_utc` (se conserva si ya estaba), nueva `version_seguridad`. Desbloquear: `0`, `bloqueado_utc = NULL`, intentos a 0, sin cambiar la versión. | [C] el login y la cookie ya rechazan cuentas bloqueadas |
| El actor no puede bloquearse ni restablecerse su propia clave (debe usar Cambiar clave); sí puede cerrar sus sesiones. Quitarse el 16 ya lo impide el editor de permisos (`Permisos.AutoBloqueo`). Como el actor necesita 16 modificar y no puede bloquearse, siempre queda al menos un administrador activo. | [I] mejora de seguridad |
| Cada escritura audita en la misma transacción con `actor_codemp` = actor y `direccion_ip` = IP remota: `AccountCreatedByAdmin`, `PasswordResetByAdmin`, `AccountLockedByAdmin`, `AccountUnlockedByAdmin`, `SessionsRevokedByAdmin`. | [C] |
| Concurrencia: `sp_getapplock` por cuenta (`DukeERP:nomdbfautenticacion:<codemp>`) y uno global para altas, más `UPDLOCK/HOLDLOCK` y el índice único como última defensa. | [C] |

### Contratos API (`SystemUsersController`, `api/system-users`)

| Método y ruta | Permiso | Resultado |
| --- | --- | --- |
| `GET /api/system-users?search&estado=todos\|con-cuenta\|sin-cuenta\|bloqueados\|cambio-pendiente` | 16 Consultar | `UsuarioSistema[]` (sin hash, versión ni `claemp`) |
| `GET /api/system-users/{codigo}` | 16 Consultar | `UsuarioSistema` · 404 `Usuarios.NoEncontrado` |
| `GET /api/system-users/audit?codigo&evento&desde&hasta&page&pageSize` | 16 Consultar | página de `EventoAutenticacion` (`codigo` filtra afectado o actor; `hasta` exclusivo; máximo 200) |
| `POST /api/system-users` `{codigo, usuario?, claveTemporal, confirmacion}` | 16 Crear | 201 `UsuarioSistema` |
| `POST /api/system-users/{codigo}/reset-password` `{claveTemporal, confirmacion}` | 16 Modificar | 200 |
| `POST /api/system-users/{codigo}/lock` · `/unlock` · `/revoke-sessions` | 16 Modificar | 200 |

Errores `ProblemDetails` (`title` = código): `Usuarios.NoEncontrado`/`SinCuenta` (404), `YaTieneCuenta`/`EmpleadoInactivo`/`UsuarioDuplicado`/`AccionSobreSiMismo`/`EstadoCambio` (409), `UsuarioInvalido`/`UsuarioLegacyDistinto`/`ClaveInvalida`/`FiltroInvalido`/`EstadoInvalido` (400). Antiforgery y cambio obligatorio de clave como en SPEC 19. DI: `UsuariosModuleRegistration.AddUsuariosModule()`.

### Pantalla web

`/sistema/usuarios` ("Usuarios del sistema", menú Sistema, código 16): pestaña **Usuarios** con búsqueda, filtros por estado, tarjetas (estado, último acceso, clave asignada, administrador) y acciones según capacidad; diálogos de alta y restablecimiento (generador de clave sin caracteres ambiguos, mostrar/ocultar, conserva datos tras error, doble envío bloqueado) y confirmación para bloquear/desbloquear/cerrar sesiones; pestaña **Auditoría** con usuario y evento (`SearchableSelect`), rango de fechas local convertido a UTC y paginación. Enlace "Permisos" a `/sistema/permisos?usuario=<código>` (la pantalla de permisos ahora preselecciona ese parámetro). Módulo `src/modules/usuariosSistema`, rutas `security/routes/usuarios.ts`.

## 2. Retenciones de CxP y monedas de bancos

Antes estaban bloqueadas con `-1`. Ninguna de las dos tablas tiene programa propio en `invdbfprogramas` (se revisaron los 166 programas) [C], por lo que se usa el proceso padre:

| Recurso | Tabla | Código | Fundamento |
| --- | --- | --- | --- |
| `api/cxp/retenciones` | `ncfdbftiposretencion` (codtip, destip nvarchar(150), nulo; 8 tipos DGII) | Consultar 64 (alternativos 68, 79); Crear/Modificar/Anular 64 | El tipo se asigna en `cxpdbfsuplidor.codtipret` (SUPLIDORES, 64) y `cxpdbfregistros.codtipret` (68); ningún procedimiento ni vista la usa [C]. Elección de 64 [I]. |
| `api/banks/currencies` | `invdbfmonedas` (codmon, desmon(50), abrmon nchar(10), tasmon numeric(18,6), codigo_iso char(4), nulo; 1 fila PESOS) | Consultar 705 (alternativos 400, 425, 475); Crear/Modificar/Anular 705 | 705 FECHA Y TASA mantiene la tasa del dólar; la columna `moneda` de 22 tablas de documentos referencia `codmon` [C]. Elección de 705 [I]. |

Correcciones antes de desbloquear: validación en la API (`RetencionRules`, `CurrencyRules`: textos obligatorios con longitud de columna, `nulo` 0/1, tasa > 0 con 6 decimales, ISO 1–999, la moneda 1 siempre activa y con tasa 1); el código de retención se asigna en el servidor (`MAX+1` con `UPDLOCK/HOLDLOCK`) en vez de calcularlo el cliente; ya no se devuelve `ERROR_MESSAGE()` al usuario; anular retención se rechaza si un suplidor activo la usa; anular moneda se rechaza para la moneda local o si la usan `cxpdbfregistros`, `cxcdbfregistros`, `invdbfventas` o `invdbfcompras` (sondeo sin índice sobre ~530 000 ventas, aceptable para una operación administrativa rara). Web: `/bancos/monedas` y la pestaña Monedas usan 705. El diálogo `Views/CuentasXpagar/DialogRetenciones.tsx` sigue sin montarse en ninguna pantalla [P].

## 3. Multiempresa duke/duke2

### Hallazgos

- API: una sola cadena `"Duke"` (`SqlConnectionOptions.DefaultConnectionStringName`), `SqlConnectionFactory` singleton; `appsettings` ya declara `"Duke2"` pero nada la usa [C]. Varias consultas tienen nombres de tres partes fijos: `duke2.dbo.nomdbfempleados` (Orders), `duke2.dbo.view_nom_empleados`/`view_cxc_clientes` (Reports), `duke.dbo.*`/`duke2.dbo.*` en cuadre y anulación de caja, `Duke2.dbo.cxcdbfclientes` (Customers) [C].
- Legacy: `main.PRG` llama `sql_Crea_conexion()` y luego `fun_gen_llena_variables_empresa()`; `configuracion.DBF` contiene dos filas: servidor `.`, `NOMDAT = duke` (CODEMP 1, SUCURSAL 1, SEC_ALM 1) y `NOMDAT = duke2` (CODEMP 2, SUCURSAL 2, SEC_ALM 2) [C]. La empresa se elige **al iniciar** el ejecutable y la conexión queda fija toda la sesión [I: el formulario de entrada está cifrado en `duke4.exe`].
- `Duke_Comun.dbo.invdbfempresas` tiene **una** fila y `invdbfsucursal` **una** (1 PRINCIPAL) pese a que la configuración legacy declara sucursal 2 para duke2; 36 terminales [C].
- Identidad: `nomdbfautenticacion`/`_auditoria` existen solo en `duke`. `duke2.dbo.nomdbfempleados` tiene 43 filas, ninguna con `nomusu`, y **los 43 códigos compartidos corresponden a personas distintas** que en `duke`; `duke2.dbo.nomdbfpermisos` tiene permisos de 11 usuarios de ese otro padrón [C].
- Actividad: última venta en `duke2` del 2009-05-25 (181 ventas) frente a 531 713 en `duke` hasta 2026 [C].

### Decisión: no se implementa selección de empresa por sesión

No es seguro sin cambiar la estructura de la base:

1. Un empleado autenticado en `duke` (`codemp` del claim) es **otra persona** en `duke2`; aplicar sus permisos de `duke2.nomdbfpermisos` o los de `duke` sobre datos de `duke2` concedería accesos a quien no corresponde. No hay tabla de correspondencia entre padrones y crearla está prohibido.
2. `duke2` carece de 37 procedimientos, 15 tablas y 36 vistas que la API usa o que el legacy usa (auditoría completa abajo): facturación, cobros, compras, nómina, existencias y reportes fallarían o, peor, escribirían parcialmente.
3. Las consultas con nombres de tres partes fijos mezclarían bases según la empresa activa.
4. NCF/e-CF: `duke_comun` solo tiene una empresa emisora (un RNC); emitir comprobantes desde `duke2` con ese RNC es un riesgo fiscal que debe decidir el negocio.

### Diseño propuesto si el negocio lo pide [P]

1. Configuración `Empresas:[{Codigo, Nombre, ConnectionStringName, Sucursal}]` desactivada por defecto; `ISqlConnectionFactory` con alcance por petición que resuelve la cadena por un claim `empresa` **firmado en la cookie** y validado contra la lista en cada petición (nunca por cabecera del cliente).
2. Autenticación, auditoría y permisos siempre contra `duke` (base de identidad); para `duke2` un permiso explícito por empresa (un programa nuevo en `invdbfprogramas` exigiría escribir datos de catálogo, decisión del usuario) y una tabla de equivalencia de empleados (cambio estructural, hoy prohibido).
3. Cambiar de empresa = nuevo inicio de sesión (nueva `version_seguridad`), igual que el legacy que fija la empresa al arrancar.
4. Habilitar módulo por módulo según la auditoría y eliminar los nombres de tres partes fijos.

### Auditoría de compatibilidad duke2 por módulo (sys.objects, 5 nov.)

Objetos de `duke` ausentes en `duke2`: 37 procedimientos, 15 tablas, 36 vistas (lista completa con `qa2-usuarios-seguridad compat-duke2`). Cruce con el código de Infrastructure:

| Módulo API | Objetos ausentes que usa | Impacto en duke2 |
| --- | --- | --- |
| Users / Catalogos (permisos) | `nomdbfautenticacion`, `nomdbfautenticacion_auditoria` | Sin inicio de sesión ni administración de usuarios |
| Invoices / SalesOrders / NCF | `view_inv_ventas`, `pa_inv_ventas_villa_lubri`, `pa_inv_factura`, `pa_Inv_compras`, `View_ncf_Creditos`, `vehdbfvehiculos` | Facturación, conversión de pedidos y 606/607 no funcionan |
| SalesReturns | `view_inv_ventas` | Devoluciones sin origen |
| Cxc (procesos y reportes) | `pa_cxc_cobros`, `pa_cxc_registros_detalles`, `pa_cxc_chequesfuturos`, `pa_cxc_cheques_devueltos(_cancelacion)`, `pro_cxc_balance_Fecha`, `view_cxc_cheques_Devueltos` | Cobros, registros, cheques y balance no funcionan |
| Nomina | `pa_nom_nomina` | Crear nómina no funciona |
| InventoryReports | `pa_inv_inventario_fecha`, `pa_inv_movimientos_inventario` | Inventario a la fecha y movimientos no funcionan |
| InventoryAdjustments / WhereHouse / InventoryProcesses | `View_inv_productos_almacen`, `View_invdbfalmacenes`, `view_inv_productos_Unidades`, `invdbfconduces`, `invdbfdetconduces` | Ajustes, almacenes y conduces fallan |
| Accounting | `View_Con_Diario` | Diario general falla |
| CajaChica | `View_caj_reposicion`, `View_cajdbfgastos` | Reposición/gastos fallan |
| PreInvoices / Vehiculos / Color / Marca / Modelo / Departamentos | `PrefacturasWeb`, `vehdbf*` | Sin vehículos ni procedencia web |
| Bancos, CxP, Clientes, Productos (Duke_Comun), Contabilidad básica | — | Compatibles a nivel de objetos; reglas y datos de duke2 no validados [P] |

`duke2` solo añade `invdbfdetterminales`, `nomdbfregostros`, `view_cxc_registros_facturas2` y objetos de diagramas [C].

## 4. QA

Automatizado sin base: `UsuariosSeguridadTests` (28 casos: normalización de usuario, política de clave, hash verificable, empleados no elegibles, nombre duplicado, autoacciones, auditoría, códigos 16/64/705 por acción y ausencia de `-1`, reglas de moneda y retención, HTTP 403/201/409/400 con antiforgery y actor de sesión, validación previa a la escritura) y `modules/usuariosSistema/logic.test.ts` (10 casos).

Arnés real `scratchpad/qa2-usuarios-seguridad` (consola .NET 10 sobre Application/Infrastructure del worktree; cadena en memoria; escrituras exigen `--confirmar QA-DUKEERP-20261105`; clave temporal en `QA_CLAVE_TEMPORAL`, nunca impresa):

- Lectura (ejecutadas, sin fallos): `baseline` (auditoría máx. 85, 29 cuentas, 0 bloqueadas, 25 con cambio pendiente, 8 retenciones, 1 moneda, administradores 7 y 36, sin restos QA), `lectura` (lista y filtros coherentes, detección de nombre duplicado, auditoría paginada/filtrada, rechazos de alta sin escribir, retenciones, monedas, moneda local protegida), `compat-duke2`, `inventario-restos`.
- Escritura (pendiente del agente raíz): `crear`, `login`, `restablecer`, `bloquear`, `login-bloqueado`, `desbloquear`, `revocar`, `restaurar` (devuelve hash/estado de la cuenta respaldada por `baseline --codigo N`), `retencion-crear`/`-eliminar`, `moneda-crear`/`-eliminar`, `limpieza` (borra solo la cuenta creada por el arnés y las filas con la etiqueta; conserva la auditoría).
- Limitación: hoy **no hay empleados activos sin cuenta**, así que `crear` no tiene candidato real [P]; las fases de cuenta deben ejecutarse sobre una cuenta de prueba acordada, respaldada y restaurada.

## 5. Pendientes

1. QA real de escrituras y revisión visual en 390/768/1440 px [P].
2. Bloqueo automático por intentos (`intentos_fallidos` 0–3 existe pero el login no lo incrementa) [P, fuera de alcance].
3. Montar o retirar `DialogRetenciones.tsx`; selector de tipo de retención en Suplidores sigue siendo `<select>` nativo [P].
4. Multiempresa: decisión de negocio y cambios estructurales listados en §3 [P].
