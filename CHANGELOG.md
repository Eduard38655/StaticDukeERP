# CHANGELOG

El pasado del proyecto. Lo nuevo arriba. **Nunca se borra ni se reescribe una entrada**: si algo estaba mal, se agrega una entrada nueva que lo corrige.

Formato de cada entrada:

```
## AAAA-MM-DD — título corto
**Hecho:** …
**Decidido (y por qué):** …
**Aprendido:** …
```

---

## 2026-12-01 — Diagnóstico del commit fallido
**Hecho:** el mensaje indica que no hay cambios preparados y que `DukeERP/` está sin seguimiento. Se encontró un repositorio anidado en esa carpeta; el panel Source Control de VS Code en esta sesión muestra que Git for Windows no está disponible. No se prepararon archivos ni se creó un commit.
**Decidido (y por qué):** no agregar `DukeERP/` a ciegas desde el repositorio padre, porque puede registrarse como un repositorio anidado en vez de incluir sus archivos; primero hay que abrir el repositorio correcto y revisar los cambios que se desean confirmar.
**Aprendido:** “Commit failed” aquí no señala un error del código: faltan cambios staged y hay que corregir la selección/detección del repositorio antes de confirmar.

## 2026-12-01 — Demostración estática sin conexiones de backend
**Hecho:** la Web conserva sus módulos y diseño, pero responde con datos ficticios locales y guarda cambios en `localStorage`. El acceso de demostración usa `example@gmail.com` como correo y contraseña; el estado técnico indica modo estático y los permisos de demo habilitan todos los módulos. Se retiraron las cadenas de conexión de ambos `appsettings`, la configuración de proxy/API de la Web y la guía de despliegue. El README y las instrucciones de Web ahora documentan el modo estático y ya no indican generar clientes inexistentes.
**Decidido (y por qué):** conservar el código backend, pero no conectar la demostración a API ni bases de datos. El login client-side es solo para demo, no seguridad real.
**Aprendido:** limpiar los archivos actuales no elimina credenciales que puedan permanecer en el historial Git; si una credencial retirada sigue activa, hay que rotarla. Build web, 60 archivos de prueba (534 casos) y lint terminaron sin errores; lint conserva advertencias en archivos no relacionados.

## 2026-11-10 — Prefactura en tablet: tabla completa, RD$ y comas de miles
**Hecho:** corrige la entrada anterior («Tabla de la prefactura también en tablets Android angostas»). El usuario no quería perder la columna Importe en la tablet: vuelve a mostrarse a cualquier ancho de tabla, y el importe ya no va bajo la descripción.
- Se quitó la unidad (UNDS.) de la columna Cantidad, que en tablet angosta se rotula «Cant.».
- El encabezado del descuento pasó de «Desc. %» a «Desc%», también en las tarjetas de teléfono.
- Entre 32rem y md se achicaron columnas y padding: sin scroll horizontal desde ~600 px; por debajo la tabla se desplaza en horizontal.
- `money` de `facturacionShared.tsx` ahora da «RD$1,234.50» fijo (antes `es-DO` + `DOP`, que en Chrome Android salía como «DOP 1000,00» sin coma de miles); `number` pasa a `en-US`. Afecta a todas las pantallas que importan esos formateadores (factura, pedido, cotización, devoluciones, CxC, etc.).
- Nuevo `AmountInput` (mismo formateo en vivo que `PaymentAmountInput`, sin efecto) para el precio de la línea, en tabla y tarjetas.
Verificado con una página temporal de Vite (borrada) a 600, 640 y 768 px: sin desborde a 600; a 533 px hay scroll horizontal. Al escribir «1500.5» el campo muestra «1,500.5» y el importe da RD$18,756.25. Build, tests (975 backend, 531 Vitest) y lint pasan; los avisos de `facturacionShared.tsx` son previos.
**Decidido (y por qué):** a pedido del usuario, la tabla de tablet debe verse igual que en el iPad (con Importe) aunque la tablet sea Android y angosta. El formato de moneda se fija a mano porque los datos de locale de Android no son confiables.
**Aprendido:** `Intl.NumberFormat("es-DO", { currency: "DOP" })` depende de los datos ICU del dispositivo. En Android cae a `es`, que pone el código «DOP» y no agrupa miles de 4 dígitos. Quedan unos 19 formateadores `DOP` locales en otras pantallas con el mismo riesgo (*pendiente*).

## 2026-11-10 — Tabla de la prefactura también en tablets Android angostas
**Hecho:** `PreFacturaLineTable.tsx` cambia de tarjetas a tabla en 32rem (512 px) en vez de md (768 px). Entre 32rem y md la tabla se compacta: Cantidad pasa a `w-20` con la unidad debajo, la columna Importe se oculta y el importe (con el descuento) va bajo la descripción, el padding de celdas baja a `px-1.5` y la columna Producto pierde el `min-w-40`. Desde md no cambia nada. Se verificó con una página temporal de Vite (ya borrada) emulando táctil: sin scroll horizontal a 533, 600, 712 y 768 px; a 520 px desborda 4 px; a 430 px salen las tarjetas. Build, tests (975 backend, 531 Vitest) y lint pasan.
**Decidido (y por qué):** el usuario quiere ver la lista en tabla en tablets «sin importar que sea Android». Las tablets Android en vertical suelen medir entre ~533 y 767 px CSS, por debajo de md, y por eso veían tarjetas. Los teléfonos miden ≤ 480 px, así que 32rem los deja en tarjetas.
**Aprendido:** no hay detección por sistema operativo; todo es por ancho de pantalla. Para revisar un componente sin iniciar sesión sirve una página HTML temporal servida por el Vite en marcha, que después se borra.

## 2026-11-10 — Código del producto como chip en la prefactura
**Hecho:** en `PreFacturaLineTable.tsx` (tarjetas de teléfono y tabla de tablet) el código del producto pasa a un chip azul; ITBIS/Exento y la existencia también son chips (verde suave/ámbar y verde lleno/rojo suave). La descripción va debajo de los chips y se corta a 3 líneas en vez de 2; la columna Producto de la tabla sube de `min-w-36` a `min-w-40` (sigue cabiendo en tablet vertical). `npm run build`, `npm run test` (975 backend, 531 Vitest) y `npm run lint:web` pasan; los avisos de lint son previos y de otros archivos.
**Decidido (y por qué):** el usuario pidió el código «así», con una captura de chips redondeados (azul lleno, verde suave, verde lleno); se aplicó ese estilo a los tres datos de la línea para que se lean de un vistazo.
**Aprendido:** no se verificó en pantalla: no había API ni Vite corriendo y hace falta iniciar sesión.

## 2026-11-06 — Cierre de la QA de interfaz móvil/tablet
**Hecho:** QA revalidó la ronda 5 y cerró el ciclo QA → desarrollo → QA (5 rondas, QA-UI-001 a 042): 38 verificados, 034 con salvedad (lento en frío), 5 parciales (001, 004, 013, 026, 038) y ninguna falla. Barrido final a 390×844 de 73 rutas sin inputs < 16 px, sin controles < 44 px, sin desbordes ni errores. Se corrigió el `.env` local de la app móvil (git-ignored), que apuntaba a `10.0.1.19`, IP que esta PC ya no tiene; ahora apunta a la IP LAN actual.
**Decidido (y por qué):** los parciales restantes quedan como decisiones del propietario (ver `STATUS.md`); no se crean índices por la regla de estructura.
**Aprendido:** la herramienta del navegador bloquea pulsar botones de alta aunque la validación del cliente frene el envío, así que esa validación queda sin verificar en vivo. Si la app móvil «no va», revisar primero `EXPO_PUBLIC_API_URL` contra la IP actual de la PC.

## 2026-11-06 — Ronda 5 de la interfaz: paginador de Clientes y alta de vehículo

**Hecho:**
- **QA-UI-042:** el paginador de Clientes muestra la página que cargó bien (`clientes.page`), no la pedida. El aviso de recarga fallida pasa al pie, junto al paginador, y se desplaza a la vista. Reintentar vuelve a pedir la página que falló.
- **Vehículos:**
  - «Nuevo vehículo» abre vacío y exige marca, modelo, color y cliente antes de enviar; el contrato de la API no cambió;
  - la carga de catálogos se deduplica: una sola petición en curso.
- **«Cámbios» → «Cambios»** en todo `src/` y en un comentario de prueba: etiqueta, mensajes de error de la API, comentarios y app móvil.
- **STATUS** consolida el estado de QA-UI-001 a 042 y las seis decisiones pendientes del propietario.
- **Validación:** build, test y lint en verde. API reiniciada por los mensajes del backend.

**Decidido (y por qué):**
- La página pedida y la mostrada se separan para no tocar el store ni el `Pagination` compartido.
- La tilde se corrigió también en los mensajes de la API y en la app móvil. Son textos visibles y ninguna prueba dependía de ellos.

**Aprendido:** un aviso que aparece justo encima del paginador lo empuja fuera de la pantalla. Hay que llevarlo a la vista con `scrollIntoView({ block: "nearest" })` al montarlo.

## 2026-11-06 — Ronda 4 de la interfaz: aviso de sesión fijo, catálogos de Vehículos y recarga de Clientes

**Hecho:**
- **QA-UI-040:** `SessionNotice` pasa a estar superpuesto bajo la cabecera, sin ocupar lugar en el flujo ni irse con el scroll. Dice «Sin conexión» cuando `navigator.onLine` es falso.
- **QA-UI-041:** los catálogos de Vehículos se pueden reintentar: con el botón, al volver la red o cuando la tabla se recupera. Si falla también la tabla, se muestra un solo aviso.
- **QA-UI-003 en Clientes:** una recarga fallida conserva las filas y muestra un `ErrorNotice` no destructivo encima. `ErrorNotice` acepta `title`.
- **Validación:** build, test y lint en verde, verificado en el navegador. Sin cambios de backend.

**Decidido (y por qué):** el aviso de sesión va `absolute` dentro de `.app-content`, que no se desplaza, en lugar de `fixed`. Así no tapa la barra lateral en tablet ni en escritorio.

**Aprendido:** con la emulación Offline, Vite no puede servir por HMR el módulo editado. Para probar sin red un cambio recién hecho hay que recargar con red, cargar la pantalla y recién después cortar.

## 2026-11-06 — Ronda 3 de la interfaz: sesión resiliente, 44 px y traceId en listados

**Hecho:**
- **QA-UI-039:** un fallo transitorio al revalidar la sesión (red caída, 5xx o tiempo de espera) ya no desmonta la app. El store conserva la sesión, registra `avisoSesion` y reintenta con espera creciente (5 s → 60 s). `SessionNotice` muestra un aviso no bloqueante en el shell. Un 401 real sigue limpiando la sesión, y el login muestra por qué (`motivoCierre: 'expirada'`). Hay pruebas Vitest nuevas en `session.test.ts`. Se verificó con red cortada: la prefactura con líneas quedó intacta.
- **QA-UI-011:** los últimos 25 controles quedan a 44 px en táctil (0 de 44 en 12 rutas a 390 px).
- **QA-UI-003:** los 14 stores de listados guardan la causa del error en `errorDetalle` (`store/errorCarga.ts`), sin cambiar el tipo de `error`. `ErrorNotice` muestra traceId y Reintentar.
- **Regresión del propio trabajo:** el `import.meta.glob` de `resetStores.ts` cargaba `store/errorCarga.test.ts` en el navegador y la app quedaba en blanco. Ahora excluye `**/*.test.ts`.
- **Validación:** build, test (Vitest 531) y lint en verde. Sin cambios de backend: la API no se reinició.

**Decidido (y por qué):**
- Conservar la sesión ante fallos que no son 401 no debilita la seguridad: el servidor exige la cookie en cada petición.
- El arranque sin sesión verificada sigue cerrándose de forma segura, porque no hay nada que conservar.
- Ante un 401 no se mantiene montado el formulario: conservaría datos de negocio de una sesión inválida, y la limpieza ante un 401 tiene su propia prueba de seguridad. Solo se avisa en el login. Queda a decisión del propietario.

**Aprendido:**
- Un `import.meta.glob` con comodín sobre una carpeta de código también importa las pruebas que alguien deje ahí: hay que excluirlas en el patrón.
- En la emulación Offline de CDP, `navigator.onLine` puede seguir en `true`. Por eso el aviso dice «El servidor no responde» y no «Sin conexión».

## 2026-11-06 — Prefactura sin kilometraje

**Hecho:** a pedido del usuario, la prefactura se puede guardar sin «KMS / MILLAS». El bloqueo estaba solo en la web: el `required` del campo en `ChangeScheduleFields` (`Views/facturas/components/facturacionShared.tsx`). Ahora es una prop `mileageRequired` (por defecto `true`) y `PreFacturaView` pasa `false`. La Factura de taller lo sigue exigiendo.

**Decidido (y por qué):** la API ya aceptaba 0 (`PreInvoiceService.Validate` solo rechaza negativos) y con 0 no inventa «Próx. cambio»: `OilChangeSchedule.NextChangeMileage` devuelve 0, que se guarda en `kmscam`. Por eso no se tocó el backend. El cambio se limitó a Prefactura porque el pedido fue solo para prefacturas.

**Aprendido:** no se probó un guardado real, porque en esta sesión no hay autorización de escritura. Quedó verificado en el navegador que el campo vacío ya no invalida el formulario de Prefactura y que en Factura de taller sigue siendo obligatorio. El alta de vehículo desde la prefactura todavía pide «KMS / MILLAS» inicial; no se cambió porque no es el guardado de la prefactura.

## 2026-11-06 — Ronda 2 de correcciones de la interfaz móvil y tablet

**Hecho:** se corrigieron QA-UI-031 a 038 y lo que quedaba del 011 de la revalidación de QA ([informe, sección «Correcciones ronda 2»](specs/migration/qa/qa-ui-movil-tablet-20261106.md)).
- **031:** `lazyWithRetry` con un reintento y, si sigue fallando, una recarga por versión nueva, más `vite:preloadError`. Además, `RouteErrorBoundary` dentro de `<main>` y fuera del shell. Se verificó Offline → aviso dentro del shell → recuperación al volver la red.
- **032, 033, 035 y 036:** Ajustes sin desborde; Resumen de reportes con filtros, KPI y `SearchableSelect`; Transacciones sin truncar y con fechas «--»; Bancos con la pestaña activa visible. En pantallas hijas, la cabecera toma el título del `h1`.
- **034:** la plantilla de clientes CxC (`customer-cards`) agrega una sola vez y une por hash en lugar de un `OUTER APPLY` por cliente: 11,1 s → 0,53 s en SQL, 0,3–0,6 s por HTTP, 0 diferencias en 889 filas.
- **037:** `ErrorNotice` reintentable en Pedido y Cotización.
- **038:** el catálogo de la prefactura se carga en diferido, cuando el navegador está libre.
- **011:** 44 px en táctil en todo lo que quedaba (Configuración general: de 674 controles a 0).
- **Validación:** build, test y lint en verde. API reiniciada (PID 30200, Scalar 200). Vite se relanzó porque había dejado de escuchar.

**Decidido (y por qué):**
- Los hints `HASH JOIN, HASH GROUP` se dejan en la consulta de perfiles de clientes: sin ellos el optimizador elige bucles anidados sobre un heap y tarda 4 s.
- En la prefactura no se pasó a búsqueda pura bajo demanda, porque el desplegable abierto sin escribir dejaría de listar el catálogo completo en orden alfabético. Solo se difirió la carga.
- Recargar por chunk se limita a una vez por minuto, para no entrar en un bucle si el despliegue está roto.

**Aprendido:**
- Cualquier `OUTER APPLY` por cliente contra `invdbfventas` es un recorrido completo por cliente, porque la tabla es un heap sin índice por `codcli`. Hay que agregarla una vez y unir.
- Los botones `grid size-10` dentro de una fila flex se encogen con textos largos: llevan `shrink-0`.
- El «select nativo» que reporta un barrido del DOM puede ser el `<select>` oculto de SlimSelect: hay que revisarlo antes de reemplazarlo.

## 2026-11-06 — Correcciones de la QA de interfaz móvil y tablet

**Hecho:** se corrigieron los 30 defectos `QA-UI-001…030` de [qa-ui-movil-tablet-20261106](specs/migration/qa/qa-ui-movil-tablet-20261106.md): 24 quedan corregidos y 6 parciales; la tabla está al final del informe.
- **Piezas transversales de la web:**
  - base táctil al final de `index.css` (16 px, 44 px, `:active`, `.kbd-hint`);
  - `ResponsiveTable` + `useCardsLayout` (tabla → tarjetas);
  - `ActionBar` + `KbdHint` (barra fija con total y acción primaria);
  - `StatusViews` (`ErrorNotice` con Reintentar y `traceId`, esqueletos, `RouteFallback`);
  - `menuItems.ts` (menú, recientes y búsqueda sin tildes).
- **Shell (`MainLayout`):**
  - `Suspense` por pantalla;
  - cajón con foco, `inert`, buscador y recientes;
  - hamburguesa a la izquierda y botón atrás en pantallas hijas;
  - safe-area y riel plegable en tablet horizontal;
  - «Acceso denegado» dentro del shell.
- **Resto de la web:** dashboard con accesos rápidos; `index.html` con `viewport-fit=cover` y metas Apple, y sin Google Fonts.
- **API:** `OrdersController` deja que los errores lleguen a `UseExceptionHandler`. Se quitó el `COUNT` duplicado de `get-all-orders` y los `LTRIM/RTRIM/CAST` de los `LIKE` de facturas; los resultados no cambian.
- **Rutas:** se agregaron `/bancos/tarjetas` (403) y `/bancos/tipos-movimientos` (401) en `access.ts`.
- **Validación:** build, test y lint en verde (0 errores de lint). Verificación visual con CDP en 390, 820, 1180 y 1440 px. API reiniciada.

**Decidido (y por qué):**
- Las reglas táctiles van fuera de las capas CSS para ganar a las utilidades de Tailwind sin tocar cada pantalla.
- La tabla responsiva copia las etiquetas del `<th>` a `data-label` en el DOM, así cada listado migra cambiando solo `<table>` por `<ResponsiveTable>`.
- La sucursal y la terminal siguen fijas (decisión del propietario); solo se muestran en solo lectura.
- No se hizo navegación inferior: el dashboard cubre los accesos rápidos.

**Aprendido:**
- La lentitud de `/api/invoices` es de memoria y almacenamiento, no del SQL de la API: `invdbfventas` es un heap de ~1,1 GB y SQL Server usa ~760 MB en la máquina local. Responde en 8 s en frío y ~2 s en caliente. Sin un índice (prohibido) no baja mucho más.
- Un `visibility` con transición deja el cajón oculto en el primer frame y el foco no entra: al abrir, la visibilidad debe cambiar sin transición.
- `git stash` sin querer sobre un árbol con cambios sin commitear es peligroso. Pasó una vez en esta sesión y se restauró enseguida con `git stash pop`, sin pérdidas. No usar stash para comparar líneas base.

## 2026-11-06 — QA por HTTP pantalla por pantalla y contexto operativo

**Hecho:** la API se levantó localmente y se probó con la sesión real de CW36: barrido de los 261 GET del OpenAPI, rastreo de 130 pantallas con Edge sin interfaz y escrituras QA por HTTP. Las escrituras cubrieron ajustes, transferencias, órdenes de compra, compras, devoluciones de compra, conduces, inventario inicial, proformas, factura general, cotizaciones y pedidos; todo se limpió y se verificó contra una foto de las tres bases. Correcciones:
- `OperationalContextAccessor` nunca marcaba `Validado`, así que todos los procesos con `ResolveActor` rechazaban el contexto por HTTP. Se agregó el filtro `OperationalContextValidationFilter` y la prueba `OperationalContextTests`.
- El terminal se leía de `duke` en vez de `Duke_Comun.dbo.invdbfterminales`.
- `journal-entries` sin fechas daba 500; ahora responde 400.
- El filtro de empleados de `/reportes/overview` usaba el listado de Nómina (403 sin manejar); ahora usa `/api/reports/employees`.
- Claves duplicadas del menú lateral.
Informe: `specs/migration/qa/qa-http-pantallas-20261106.md`.

**Decidido (y por qué):** la validación de sucursal y terminal va en un filtro MVC asíncrono con caché, porque el accessor es síncrono y lo usan muchos servicios. Los defectos nuevos de SP (anular compra deja `balsup` con el monto anulado; anular devolución de compra choca con `CHK_invdbfdetcompras_candev`; anular proforma valida contra `cxcdbfregistros`) se documentan y no se corrigen, por la regla de paridad.

**Aprendido:** la QA del 05-11 con arneses sobre Application no podía ver errores del contexto HTTP; los tests usaban contextos falsos ya validados. `CHECKSUM_AGG(BINARY_CHECKSUM(*))` y su suma no detectan dos cambios simultáneos (dos secuencias +1); para verificar la limpieza hace falta MD5 por fila. Compras, cotizaciones y pedidos sí avanzan `Invdbfsecuencias`; la limpieza debe restaurarlas. Al cierre, el estado no es «todo funcional»: hay anulaciones bloqueadas por SP legacy y escrituras de varios módulos sin probar por HTTP (detalle en `STATUS.md`). Los 503 del primer barrido eran tiempos de espera por consultas pesadas en paralelo, no errores.

## 2026-11-06 — Estructura de contexto para trabajar con IA

**Hecho:** se creó `STATUS.md` (presente) y este `CHANGELOG.md` (pasado). `AGENTS.md` se reescribió en español e incorpora lo que antes estaba solo en `CLAUDE.md` (arquitectura, bases legacy, contrato HTTP, comandos). `CLAUDE.md` quedó con una sola línea, `@AGENTS.md`.

**Decidido (y por qué):** una única fuente de instrucciones (`AGENTS.md`) para que Claude Code y Codex lean lo mismo y no se desincronicen. Regla fija: al empezar se leen `STATUS.md` y las últimas entradas del `CHANGELOG.md`; al terminar se actualizan los dos. Lo que no se sabe queda como *pendiente*.

**Aprendido:** había dos fuentes de instrucciones que se contradecían en el permiso de escritura en la BD (`AGENTS.md`: "autorizado sin nuevo permiso"; `CLAUDE.md`: "solo local"; último pedido del usuario: "no tocar la base sin nueva autorización"). Se unificó en "solo local y con autorización explícita de la sesión". El historial anterior a esta fecha está en `specs/migration/README.md` y en `git log`.

## 2026-11-05 — Olas 1 a 3 de la migración del legacy

**Hecho** (commits `4a006eb`, `3524340`, `38b7666`, `bfacdd8`, `08d36f9`; detalle en `specs/migration/README.md`):
- Ola 1: procesos restantes del legacy SPS en API y web (inventario/ventas/compras, CxC, CxP y Bancos, Contabilidad y Fiscal, Nómina, catálogos y utilitarios); menú de prefactura renombrado a CW7.
- Ola 2: administración de usuarios y seguridad, RRHH, facturación pendiente, listas de precios, ProFormas y comisiones, e-CF (XML y firma local, envío deshabilitado), pase contable 633 y extras de vehículos.
- Ola 3: cobertura de los FRX del legacy (CxC, CxP/Bancos/Caja chica, Nómina/Contabilidad/Inventario), transferencias entre almacenes y auditoría de procedimientos (`specs/migration/procedimientos-auditoria.md`).
- QA real con escrituras en la base local en parte de la ola 1 y la ola 2, con la base limpia al terminar; quedó pendiente la QA real de varios módulos (ver `STATUS.md`).

**Decidido (y por qué):** migrar todo lo que faltaba sin cambiar estructura de BD; llamar tal cual a los procedimientos con defectos (paridad con el legacy antes que bloquear); ISR de nómina digitable como en el legacy; excluir Backup, Impresoras y Agenda; no implementar la multiempresa `duke2` por insegura. Al cierre del día el usuario pidió no tocar más la base sin una nueva autorización explícita.

**Aprendido:** `duke4.exe` está cifrado (sin cadenas SQL), así que las reglas se reconstruyen desde los procedimientos y vistas, los datos históricos y los FRX de `C:\Sistema_SPS\Reports`. El MCP no muestra los procedimientos de `duke`; para eso se usa `sqlcmd` con `OBJECT_DEFINITION`. Los subagentes no pueden escribir en la base: preparan arneses con `--confirmar` y el agente principal los revisa y los ejecuta.

## Antes del 2026-11-05

Historial anterior (inventario inicial del 2026-10-16, contabilidad, prefacturas web, reportes CxC, menú CW7, etc.) en [specs/migration/README.md](specs/migration/README.md) y en `git log`. No se trascribe acá para no duplicarlo.
