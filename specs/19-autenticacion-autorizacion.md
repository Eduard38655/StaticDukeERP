# Autenticación y autorización

Estado: Implementado.

## Alcance y datos existentes

Se verificaron con MCPConnectionSql las conexiones y los contratos existentes de
`nomdbfautenticacion`, `nomdbfautenticacion_auditoria`, `nomdbfempleados` y
`nomdbfpermisos`. Se mantiene la conexión Duke configurada por la aplicación.
No se ejecutaron migraciones ni cambios de esquema, usuarios, claves o permisos.
Las pruebas de autenticación utilizan un repositorio en memoria.

La aplicación reutiliza las tablas existentes: al usar login registra auditoría;
al cerrar sesión actualiza la versión de seguridad; al cambiar la clave actualiza
el hash, la marca de cambio obligatorio y la versión, con auditoría en una
transacción. No sincroniza el hash con `claemp` ni expone esa clave heredada.
No hay bloqueo permanente por intentos.

## Administración de usuarios (programa 16)

Desde el 5 de noviembre de 2026 la API administra las cuentas
(`api/system-users`, pantalla `/sistema/usuarios`; detalle en
[usuarios-seguridad-spec](migration/usuarios-seguridad-spec.md)): alta de la
cuenta de un empleado activo (usuario = `nomusu` heredado o `CW<código>`, en
mayúsculas), restablecimiento con clave temporal (mismo hasher, cambio
obligatorio y sesiones revocadas), bloqueo/desbloqueo, cierre de sesiones y
consulta de `nomdbfautenticacion_auditoria`. Consultar 16 lista y audita;
Crear 16 da de alta; Modificar 16 cambia cuentas. Nadie puede bloquearse ni
restablecerse a sí mismo desde la administración. Cada cambio se audita con el
actor en la misma transacción. La selección de empresa `duke2` por sesión no
se implementa: los padrones de empleados difieren y faltan objetos (ver la
especificación).

## Sesión y clave

- Cookie HttpOnly, SameSite=Lax, no persistente, con vencimiento absoluto de ocho
  horas y Secure cuando se exige HTTPS. Sin configuración explícita,
  se exige HTTPS fuera de desarrollo. La publicación IIS local por HTTP
  establece `Security:RequireHttps=false` y usa SameAsRequest para las cookies
  de sesión y antiforgery; las solicitudes HTTPS siguen emitiendo cookies Secure.
- Cada petición valida cuenta activa, bloqueo y versión de seguridad contra SQL.
  Cada operación comprueba los permisos vigentes del usuario autenticado.
- Solo son públicos `GET /api/users/csrf` y `POST /api/users/login`.
- La sesión, el cierre y el cambio de clave permiten acceso durante el cambio
  obligatorio; el resto de las operaciones queda bloqueado hasta completarlo.
- La clave nueva requiere 4 a 128 caracteres, confirmación y clave actual; conserva
  espacios. Se almacena con PBKDF2-SHA512 y sal aleatoria. El cambio usa `row_version`
  para rechazar escrituras concurrentes e invalida las otras sesiones.
- Todas las peticiones que modifican estado, incluido login, requieren antiforgery
  mediante `X-Duke-CSRF`. Usuario operativo y actor provienen de la cookie.
- Login limita cinco intentos por usuario y treinta por IP cada quince minutos.
  El limitador es local a una instancia; varias instancias necesitan un limitador
  compartido. Se rechazan intentos si no puede almacenarse el contador.

## Permisos

`perusu`, `percre`, `permod`, `percan` y `perimp` corresponden a consultar, crear,
modificar, anular e imprimir. Toda capacidad exige también consultar. Ante filas
duplicadas para el mismo usuario/código se exige unanimidad en cada capacidad.
Una ruta sin correspondencia verificada se deniega por defecto.

| Área | Código verificado |
| --- | --- |
| Productos / departamentos / marcas / unidades | 1 / 2 / 3 / 4 |
| Facturar / consultar facturas | 7 / 100 |
| Procesar / consultar devoluciones | 8 / 115 |
| Procesar / consultar ajustes | 9 / 34 |
| Procesar / consultar cotizaciones | 10 / 35 |
| Procesar / consultar pedidos | 11 / 116 |
| Permisos / configuración / reportes | 16 / 17 / 21 |
| Clientes / proveedores | 39 / 64 |
| Registrar / consultar cuentas por pagar | 68 / 79 |
| Registrar / consultar egresos | 71 / 82 |
| Vehículos / ciclos / marcas / modelos / colores / tipos de anulación | 120 / 125 / 126 / 127 / 128 / 129 |
| Cuentas bancarias / tipos / bancos / tarjetas | 400 / 401 / 402 / 403 |
| Registrar / consultar movimientos bancarios | 425 / 475 |
| Empleados | 500 |
| Cuentas contables / tipos / períodos | 600 / 601 / 602 |
| Registrar asientos / cierre fiscal / consultar asientos | 626 / 631 / 676 |

Impresión exige el permiso de imprimir del código de consulta correspondiente.
Almacenes, órdenes heredadas, mantenimiento vehicular y las
operaciones de plataforma sin correspondencia verificada quedan bloqueados.
Monedas usan 705 (consulta también 400/425/475) y tipos de retención 64
(consulta también 68/79), por ser los procesos padre sin programa propio.
Por solicitud explícita, todos los usuarios con sesión válida pueden consultar,
crear y modificar prefacturas (código 0), sin un permiso específico en la base.
Se mantienen el cambio obligatorio de clave y antiforgery. El selector de empleados
usa `GET /api/pre-invoices/employees` (código 0), con únicamente código y nombre
de empleados activos, y carga todas las páginas. La administración de empleados,
los demás catálogos y la conversión a factura conservan sus permisos correspondientes.
Contexto operativo, permisos propios y salud básica requieren sesión.
En desarrollo, OpenAPI y Scalar (`/scalar` y `/scalar/v1`) permiten consultar la
documentación sin sesión. `OpenApi:AllowAnonymous`, habilitado en la configuración
local de publicación, permite también abrirlos sin sesión en Production y Staging.
Las operaciones del API conservan sus controles de sesión, permisos y antiforgery.
Si esa opción está deshabilitada fuera de desarrollo, la documentación requiere
sesión y el código 17.
La información del sistema requiere el código 17 en todos los entornos.

## Frontend y despliegue

La sesión se verifica en el servidor al iniciar, al recuperar el foco, cada minuto
y al vencer. No se conserva autenticación en localStorage. Las rutas, menús y
acciones aplican la misma correspondencia de permisos que la API. Un 401 elimina
sesión y datos de módulos y cancela peticiones pendientes; un 403 de permisos
conserva la sesión. El cambio obligatorio conduce a `/cambiar-clave`.

Por solicitud explícita, el usuario `CW7` ve únicamente Prefactura en el menú de negocio web, conservando las opciones de cuenta. La comparación usa el nombre de usuario de la sesión sin distinguir mayúsculas/minúsculas ni espacios externos. Esta regla de visibilidad conserva la autorización existente de rutas y API; contrato en [SPEC 12g](12g-menu-cw7.md).

Producción requiere HTTPS y frontend/API en el mismo sitio para SameSite=Lax.
En desarrollo, la web usa su propio origen y el proxy de Vite reenvía `/api`,
`/employees` y `/health` a `http://127.0.0.1:5030`. Permite acceso por LAN o VPN
mediante el puerto de Vite sin abrir el puerto de la API al navegador remoto.
La URL predeterminada de producción usa el origen del frontend; puede configurarse
mediante `VITE_API_BASE_URL`. Los orígenes adicionales se declaran explícitamente
en `Cors:AllowedOrigins` y los de desarrollo en `Cors:DevelopmentOrigins`.
No usar comodines para CORS con credenciales. Conservar las claves de Data
Protection fuera de despliegues efímeros y compartirlas si hay varias instancias.

## Verificación

`npm run test`, `npm run build` y `npm run lint:web` son los controles requeridos.
Las pruebas cubren decisiones explícitas por endpoint, acceso anónimo, antiforgery,
clave obligatoria, permisos vigentes, revocación, cookies alteradas/vencidas,
conflictos de cambio de clave y fallos de conexión que deben denegar acceso.
No se habilitaron pruebas que escriben en las bases reales.
