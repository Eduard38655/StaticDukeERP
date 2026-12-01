# QA de interfaz: escritorio, móvil y tablet (2026-11-06)

QA solo de observación. No se escribió nada en la base de datos ni se envió ningún formulario de negocio. Tampoco se ejecutó SQL ni se tocó el código. Se usó la sesión real de CW36 con la web en Vite (`http://localhost:5173`) y la API local (`:5030`). El navegador fue Chrome con CDP (MCP `chrome-devtools`).

Este informe complementa [qa-http-pantallas-20261106.md](qa-http-pantallas-20261106.md). Los defectos de los procedimientos legacy que ya están documentados allí, en `STATUS.md` y en las specs no se repiten aquí.

Evidencia: [`evidence-ui-20261106/`](evidence-ui-20261106/). Ninguna captura muestra datos de clientes legibles, salvo el nombre del propio usuario CW36 en la cabecera (m01, t02). En m02 y m03 aparece el producto de prueba 27.

## Resumen y cobertura real

| Viewport | Qué se abrió | Cómo |
|---|---|---|
| Escritorio 1440×900, ratón | **85 rutas**: las 63 entradas del menú, las subrutas de CxC (5 listados, «nuevo» y «aplicar»), 6 subpáginas de Bancos, 5 editores (compras, OC, devolución de compra, inventario inicial y cuadre de caja), `/cambiar-clave`, `/cliente` y 4 rutas sin permiso | Barrido SPA (`pushState`) que captura los XHR ≥400, `console.error`/`warn`, las excepciones, las alertas visibles, el `h1` y el desbordamiento horizontal |
| Móvil 390×844, DPR 3, táctil, UA de iPhone | **73 rutas** con métricas por pantalla: scroll horizontal, controles <44 px, inputs <16 px, ancho de tabla, `select` nativos e `inputmode`. Además, recorrido manual de login, cajón, menú de cuenta, prefactura (con una línea), pedido (con una línea), clientes, modal «Nuevo cliente», reporte CxC con filtros, facturas emitidas, transacciones, bancos/cheques, bancos/tarjetas y factura de taller | Barrido, capturas e inspección del DOM |
| Tablet vertical 820×1180, táctil | Prefactura con una línea y 14 rutas representativas con métricas | Igual que en móvil |
| Tablet horizontal 1180×820, táctil | Cabecera y navegación, y pedido | Inspección y captura |

**Resultado en escritorio:** al principio de la sesión, las 85 rutas cargaron **sin errores de consola, sin 4xx/5xx (salvo el 403 esperado en rutas sin permiso), sin excepciones ni `ErrorContratoApi`**. Una sola petición lenta: `/api/invoices` tardó 7,9 s. Desde las 18:25 UTC aproximadamente, las consultas pesadas empezaron a fallar con 503/500 (ver QA-UI-001 y QA-UI-002).

**Resultado táctil:** el patrón más logrado son las hojas de selección a pantalla completa (`PickerSheet`), las tarjetas de líneas de pedido y cotización y la barra fija de la prefactura. Lo que más falta para que se sienta como app nativa:
- inputs de 13–14 px, que hacen zoom en iOS;
- listados en tablas anchas con las acciones al final;
- acción primaria no fija, salvo en la prefactura;
- objetivos táctiles de 28–40 px;
- `viewport-fit=cover` ausente, así que el safe-area no surte efecto;
- un cajón de unas 60 entradas sin buscador, sin navegación inferior y sin botón atrás.

## Defectos

Severidades: Bloqueante / Alta / Media / Baja. Las rutas de archivo son relativas a `src/Presentation/Web/src` salvo que se indique otra cosa.

### QA-UI-001 · Alta · Error de consola/red · `/inventario/facturas`, reportes CxC, `/transacciones` · todos
- **Pasos:** abrir Facturas emitidas, o en Reportes CxC › Clientes poner Nombre = «GARCIA» y pulsar Generar reporte.
- **Esperado:** el listado o el reporte en pocos segundos.
- **Obtenido:**
  - `GET /api/invoices?search=&page=1&pageSize=20` responde **503 a los 30 s**, 3 de 3 intentos entre las 18:27 y las 18:39 UTC. También con `search=A000495876`. traceId `0HNPS5BSHQDQE:00000001`.
  - `GET /api/cxc/reports/customer-directory?...name=GARCIA...` responde 503 tras más de 60 s.
  - `GET /api/orders/get-all-orders` tarda 22,5 s en solitario.
  - A las 18:1x, `/api/invoices` respondía 200 en 7,9 s.
  - El informe previo atribuía los 503 a consultas pesadas en paralelo; aquí fallan **en solitario**.
- **Archivo probable (backend):**
  - `src/Infrastructure/DukeERP.Infrastructure/Modules/Invoices/InvoiceService.cs:573`. `GetPagedAsync` hace `COUNT(*)` más `LIKE '%'+@Search+'%'` sobre `LTRIM(RTRIM(...))` y `CAST(numfac AS VARCHAR)`, sin posibilidad de usar índices.
  - `Modules/Orders/OrdersQueries.cs:19` tiene el mismo patrón.
- **Causa:** *inferida*. Puede haber además carga o bloqueos en la BD local durante la sesión (*pendiente*: revisar sin escribir).
- **Front:** `Views/facturas/FacturasListView.tsx`.

### QA-UI-002 · Media · Error de consola/red · `/transacciones` · todos
- **Obtenido:** `GET /api/orders/get-all-orders?search=&page=1&pageSize=10` devolvió **500** (dos veces, a los 30 s y a los 50 s) y la consola mostró «Failed to load resource: 500».
- **Causa:** el controlador captura toda excepción, hace `Console.WriteLine(ex)` y devuelve `{ message: "Ocurrió un error interno…" }`. Ese cuerpo **no es `ProblemDetails`, no lleva `traceId`** y convierte en 500 el tiempo de espera, que en el resto de la API es 503.
- **Archivo:** `src/Presentation/Api/DukeERP.Api/Controllers/OrdersController.cs:17-40`.

### QA-UI-003 · Media · Error funcional · transversal (Facturas emitidas y Reportes CxC confirmados) · todos
- **Obtenido:** ante un 503 o 500, la UI muestra el `title` en inglés, «Service Unavailable», sin botón Reintentar y sin `traceId` visible. El usuario no sabe qué hacer.
- **Esperado:** un mensaje en español como «El servidor tardó demasiado. Reintentar», con el `traceId` copiable.
- **Archivos:**
  - `lib/http.ts:171-177`: el fallback `detail ?? message ?? title` acaba en `title`.
  - `Views/facturas/FacturasListView.tsx:41,70`.
  - `modules/cxcReports/CxcReportsPage.tsx`.

### QA-UI-004 · Alta · Error funcional · cabecera y menú de cuenta · todos
- **Obtenido:**
  - No hay forma de **ver ni cambiar la sucursal o la terminal**. El menú de cuenta solo tiene «Cambiar clave» y «Cerrar sesión».
  - El interceptor fuerza `X-Duke-Sucursal: 1` y `X-Duke-Terminal: 1` en toda petición.
  - `lib/contextoOperativo.ts` lee `VITE_DUKE_*` y envía `X-Duke-Usuario`, pero no se usa en ningún sitio (código muerto).
- **Esperado:** el contexto activo visible en la cabecera y seleccionable, validado por `OperationalContextValidationFilter`.
- **Archivos:** `lib/http.ts:124-126`, `components/Navigation/UserMenu.tsx`, `lib/contextoOperativo.ts`.
- *Pendiente:* confirmar si el contexto fijo es una decisión temporal.

### QA-UI-005 · Media · Diseño móvil/tablet/escritorio · rutas sin permiso (`/empleados`, `/nomina`, `/almacen`, `/utilitarios/*`) · todos
- **Obtenido:** «Acceso denegado / No tienes permiso… / Volver al inicio» sale como texto plano, **fuera del `MainLayout`**: sin menú, sin cabecera y sin estilos.
  - «Verificando sesión…» y el error de sesión con «Reintentar» tampoco tienen estilo.
- **Evidencia:** `d01-acceso-denegado-sin-shell.png`.
- **Archivo:** `modules/security/SessionGuard.tsx:32,34,39`.

### QA-UI-006 · Media · Diseño móvil · carga en frío y cambio de ruta · todos
- **Obtenido:**
  - En cada carga en frío aparece «Cargando...» como texto plano arriba a la izquierda, a pantalla completa y sin el shell (`m06-suspense-cargando-sin-shell.jpeg`).
  - Al navegar a una ruta *lazy* desde el cajón, la URL cambia pero sigue visible la pantalla anterior, sin ningún indicador, hasta que llega el chunk (visto en Dashboard → Prefactura).
- **Esperado:** el shell persistente con un esqueleto o una barra de progreso dentro de `<main>`.
- **Archivos:** `App.tsx:116` (`<Suspense fallback={<p>Cargando...</p>}>` envuelve todo `Routes`) y `Layouts/MainLayout.tsx`: falta un `Suspense` local alrededor de `<Outlet />`.

### QA-UI-007 · Alta · Diseño móvil · transversal · móvil y tablet
- **Obtenido:** inputs con fuente **menor de 16 px en 61 de 73 pantallas**. iOS hace zoom al enfocarlos. Ejemplos:
  - login 14 px;
  - pedido y cotización 13 px (12 y 10 inputs);
  - factura general 16 inputs a 14 px;
  - factura de taller 20;
  - cuadre de caja nuevo 20;
  - compras editor 11;
  - reportes CxC 14 px;
  - todos los buscadores de listados.
- **Excepciones correctas:** prefactura, `PickerSheet` y el modal «Nuevo cliente», todos a 16 px.
- **Archivos:**
  - `index.css:275-277` (`.field input { font-size: .875rem }`);
  - `Views/pedidos/PedidoView.tsx:413` y `Views/cotizaciones/CotizacionView.tsx` (`text-[13px]` en la sección);
  - `Views/usuarios/pages/LoginPage.tsx`;
  - `modules/cxcReports/*`.
- **Solución sugerida:** `@media (pointer: coarse) { input, select, textarea { font-size: 16px } }`.

### QA-UI-008 · Alta · Diseño móvil · listados · móvil (y tablet vertical)
- **Obtenido:** los listados son tablas anchas con scroll horizontal interno y las **acciones en la última columna**. En Clientes, la tabla mide 1249 px en un viewport de 390, y Editar/Eliminar quedan a unos 860 px de desplazamiento lateral. Las filas no se pueden tocar para abrir el registro.
- **Anchos medidos:**

  | Pantalla | Ancho de tabla |
  |---|---|
  | Clientes | 1249 px |
  | Egresos | 1228 px |
  | Transacciones | 1080–1151 px |
  | Suplidores | 1028 px |
  | Conciliación bancaria | 1016 px |
  | Caja chica | 900 px |
  | Cheques | 900 px |
  | Productos | 847 px |
  | Facturas | 767 px |
  | Vehículos | 554 px |
  | Modelos, Unidades, Departamentos, Marcas, Colores | 380–493 px |

- **Esperado:** tarjetas en móvil, como ya hacen las líneas de pedido y cotización, o al menos la acción principal en la primera columna o la fila táctil.
- **Archivos:**
  - `Views/clientes/ViewClientTable.tsx:17` (`min-w-[1080px]`);
  - `Views/SuplidoresView.tsx`;
  - `Views/inventario/InventoryContent.tsx`;
  - `Views/CuentasXEgresosView.tsx`;
  - `Views/CajaChicaView.tsx`;
  - `Views/OrdenesView.tsx`;
  - `Views/Bancos/*`;
  - `Views/facturas/FacturasListView.tsx`;
  - `Views/{Departments,Marcas,Unit,Modelos,MarcasVehiculos,Vehiculos}View.tsx`;
  - `Views/colores/Index.tsx`.

### QA-UI-009 · Alta · Diseño móvil · `/inventario/prefactura`, líneas · móvil
- **Pasos:** Código = 27, Enter, pulsar ✓.
- **Obtenido:**
  - La tabla de líneas mide 646 px en 390 (`min-w-[600px]`). Precio, Desc. %, Importe y Quitar quedan **fuera de la vista** y hay que desplazarse lateralmente dentro de la tarjeta.
  - Queda un gran hueco vacío debajo de la fila.
  - Es inconsistente con Pedido y Cotización, que usan tarjetas.
- **Evidencia:** `m02-prefactura-lineas-tabla.jpeg`. En tablet vertical se ve bien (`t01`).
- **Archivo:** `Views/prefactura/PreFacturaLineTable.tsx:223-226`. Conviene reutilizar el patrón de tarjetas de `PedidoView.tsx:~650`.

### QA-UI-010 · Alta · Diseño móvil · pantallas de captura · móvil y tablet
- **Obtenido:** la acción primaria **no es fija** y queda al final de páginas de 1400–2500 px. Solo la prefactura tiene barra inferior fija con total y Guardar.

  | Pantalla | Botón | Posición (de alto total) |
  |---|---|---|
  | Cotización y Pedido | «F10 · Procesar» | top ≈ 1690 de 1767 px |
  | Factura general | «F10 · Emitir factura» | 1846 de 1862 |
  | Factura de taller | «Procesar» | 2424 de 2511 |
  | Ajustes | «F10 · Procesar» | 1692 |
  | Compras editor | Guardar | 1862 |
  | OC editor | Guardar | 1415 |
  | Cuadre de caja nuevo | «Registrar cuadre» | 1712 |
  | CxP | «Registrar pago» | 1775 |

- En Pedido, además, la tarjeta de Totales va **antes** de los productos en móvil.
- **Archivos:**
  - `Views/pedidos/PedidoView.tsx`, `Views/cotizaciones/CotizacionView.tsx`;
  - `modules/invoices/GeneralInvoicePage.tsx`;
  - `Views/facturas/FacturaView.tsx` y `Views/facturas/components/facturacionShared.tsx`;
  - `modules/inventoryAdjustments/InventoryAdjustmentsPage.tsx`;
  - editores en `modules/inventoryProcesses/`.
- **Patrón a copiar:** `Views/PreFacturaView.tsx:545`.

### QA-UI-011 · Media · Diseño móvil · transversal · móvil y tablet
- **Obtenido:** objetivos táctiles por debajo de 44 px.
  - Estilos base de botón (`index.css:207,221,228-231`): `.btn` 40 px, `.btn-sm` 34 px, `.btn-icon` 34×34.
  - **Quitar línea: 28×28** (`size-7`), justo al lado de los campos y sin confirmación: `PedidoView.tsx:657`, `CotizacionView.tsx:615`, `facturacionShared.tsx:448`.
  - Prefactura: Quitar 32×32 (`PreFacturaLineTable.tsx:300`).
  - Paginación 32×32.
  - Cerrar cajón 36×36 y Cuenta 40×40 (`Layouts/MainLayout.tsx`, `UserMenu.tsx`); ítems del menú de cuenta 258×40.
  - Radios de 15×15 en Reportes CxC.
  - Inputs de 36–38 px en pedido y prefactura.
- **Conteo de controles bajo el mínimo:**

  | Pantalla | Bajo el mínimo / total |
  |---|---|
  | Facturas | 44/44 |
  | Ciudades | 43/46 |
  | Vehículos | 31/32 |
  | Suplidores | 29/30 |
  | Clientes | 23/24 |

### QA-UI-012 · Media · Diseño móvil · shell · iOS
- **Obtenido:** la etiqueta viewport es `width=device-width, initial-scale=1.0`, sin `viewport-fit=cover`.
  - Por eso `env(safe-area-inset-*)` vale 0 en iOS y no hacen efecto los rellenos ya escritos en `components/ui/PickerSheet.tsx:200,257,262`, `Views/PreFacturaView.tsx:545`, `Views/clientes/CustomerCreationDialog.tsx:94,155` y `Views/prefactura/PreFacturaHistoryModal.tsx`.
  - La cabecera `h-14` no reserva `safe-area-inset-top`.
  - Faltan `apple-mobile-web-app-capable` y `apple-mobile-web-app-status-bar-style` para el modo standalone.
- **Archivos:** `src/Presentation/Web/index.html` y `Layouts/MainLayout.tsx`.

### QA-UI-013 · Media · Accesibilidad / Diseño móvil · cajón de navegación · móvil y tablet vertical
- **Obtenido:**
  - Al abrir el cajón, el foco se queda en «Abrir menú». No se mueve al cajón ni queda atrapado, y el contenido de fondo no es `inert`.
  - La lista mide unos 3550 px: 61 enlaces en 10 grupos, sin buscador, recientes ni favoritos.
  - La hamburguesa está a la **derecha** pero el cajón sale por la **izquierda**.
  - No hay navegación inferior ni botón atrás en la cabecera.
- **Archivos:** `Layouts/MainLayout.tsx:30-78` y `components/Navigation/MenuBar.tsx`.

### QA-UI-014 · Media · Diseño tablet · shell y pedido · tablet horizontal 1180×820
- **Obtenido:**
  - La barra lateral queda **expandida y fija en 252 px** (21 % del ancho, `main` = 927 px) y no se puede colapsar. El riel de iconos solo se activa con `(hover: hover) and (pointer: fine)`.
  - En Pedido, la tarjeta Totales deja un gran hueco vacío.
  - La fila de captura de producto no tiene etiquetas visibles y el placeholder «Medida» sale cortado («Medid…»).
- **Evidencia:** `t02-pedido-tablet-horizontal.jpeg`.
- **Archivos:** `index.css:376-457`, `Layouts/MainLayout.tsx:21` y `Views/pedidos/PedidoView.tsx`.

### QA-UI-015 · Media · Diseño móvil / Error funcional · Bancos · móvil (navegación en todos)
- **Obtenido:**
  - La subnavegación de 13 opciones envuelta ocupa **toda la primera pantalla**.
  - «Tarjetas» y «Tipos de movimientos» tienen `path: ""`, así que la URL se queda en `/bancos`: sin enlace profundo y con el botón atrás del navegador roto.
  - En Tarjetas, los botones Editar/Eliminar salen cortados («Elimin…»).
  - Ninguna subpágina de Bancos tiene `h1`.
- **Evidencia:** `m07-bancos-cheques.jpeg` y `m08-bancos-tarjetas-acciones-cortadas.jpeg`.
- **Archivos:** `Views/BanksView.tsx:22-37` y `Views/Bancos/Targetas.tsx:215-235`.

### QA-UI-016 · Media · Diseño móvil · `/clientes` › Nuevo cliente · móvil
- **Obtenido:**
  - Es un `<dialog>` centrado de 352×629, no una hoja inferior ni una pantalla completa. Es inconsistente con `CustomerCreationDialog` y `PickerSheet`, que sí lo son.
  - Teléfono es `type=text` sin `inputmode="tel"`, y RNC/Cédula no tiene `inputmode="numeric"`.
  - No se probó Guardar (escritura).
- **Evidencia:** `m05-nuevo-cliente-modal.jpeg`.
- **Archivo:** `Views/clientes/CustomerDialog.tsx`.

### QA-UI-017 · Media · Error funcional (visual) · `/clientes` · todos
- **Obtenido:**
  - La columna «Balance» muestra `monpag` sin formato de moneda: «5271.19», «17650».
  - Las fechas nulas del legacy salen como «01/01/1900» en vez de «--».
  - El botón Eliminar va antes que Editar.
- **Archivo:** `Views/clientes/ViewClientTable.tsx:47,51-60,63-80`.

### QA-UI-018 · Media · Error funcional · `/clientes` · todos
- **Obtenido:** mientras carga, la tabla muestra «No hay clientes para mostrar» y el contador «0 registrados». Es un estado vacío falso, sin indicador de carga.
- **Archivos:** `Views/clientes/ViewClientTable.tsx:90` y `Views/CustomerView.tsx`.

### QA-UI-019 · Baja · Diseño móvil · captura de documentos · táctil
- **Obtenido:** en pantallas táctiles, sin teclado físico, se muestran atajos de teclado en etiquetas y textos de ayuda: «F5 · Historial», «F9 · Historial», «F10 · Procesar», «F9 · Pre-Factura», «F5 · Productos», «F5 vuelve al buscador…».
- **Archivos:** `PedidoView.tsx`, `CotizacionView.tsx`, `PreFacturaView.tsx:485`, `FacturaView.tsx`, `InventoryAdjustmentsPage.tsx`.
- **Solución sugerida:** ocultar el prefijo con `@media (pointer: coarse)`.

### QA-UI-020 · Baja · Diseño móvil · `/transacciones` · móvil
- **Obtenido:** las 4 KPI van apiladas, una por fila, de unos 120 px cada una. Ocupan la primera pantalla entera antes del historial.
- **Esperado:** cuadrícula de 2×2.
- **Archivo:** `Views/OrdenesView.tsx` (no usa `.kpi-grid`).

### QA-UI-021 · Baja · Diseño móvil · login `/` · móvil
- **Obtenido:**
  - El usuario no tiene `autocapitalize="none"` ni `autocorrect="off"`, y tiene `spellcheck=true`.
  - No hay botón para mostrar la contraseña.
  - «Crear una cuenta» y «¿Olvidaste tu contraseña?» apuntan a `#` (enlaces muertos).
  - La fuente de 14 px ya está incluida en QA-UI-007.
- **Evidencia:** `m00-login-movil.jpeg`.
- **Archivo:** `Views/usuarios/pages/LoginPage.tsx:39`.

### QA-UI-022 · Baja · Diseño móvil · transversal · táctil
- **Obtenido:**
  - No hay respuesta visual al pulsar: 0 usos de `active:` en los `.tsx`, y todo el feedback es `hover:`, que en táctil no existe.
  - No hay `-webkit-tap-highlight-color` ni `touch-action: manipulation`.
  - No hay `overscroll-behavior` en `<main>`.
- **Archivo:** `index.css` (capa base y componentes `.btn*`).

### QA-UI-023 · Baja · Diseño móvil · campos numéricos · móvil
- **Obtenido:** Cantidad, Precio, Descuento y KMS son `type=number` sin `inputmode="decimal"` en prefactura, pedido y cotización. Los campos «Código» sí tienen `inputmode="numeric"`.
- **Archivos:** `Views/prefactura/PreFacturaLineTable.tsx`, `Views/PreFacturaView.tsx`, `Views/pedidos/PedidoView.tsx`, `Views/cotizaciones/CotizacionView.tsx`.

### QA-UI-024 · Baja · Diseño móvil · editores · móvil
- **Obtenido:** el «Volver» es inconsistente. Existe en `/cuentas-x-cobrar/recibos-ingresos/nuevo` y en catálogos, pero no en `/inventario/compras/editor`, `/inventario/ordenes-compra/editor` ni `/inventario/cuadre-caja/nuevo`. La cabecera móvil tampoco tiene botón atrás.
- **Archivos:** `modules/inventoryProcesses/*` (editores), `modules/documentHistory/DocumentHistoryPage.tsx` y `Layouts/MainLayout.tsx`.

### QA-UI-025 · Baja · Accesibilidad · `/reportes/overview`, `/bancos/*` · todos
- **Obtenido:** no hay `h1`. En las 6 subpáginas de Bancos y en el resumen de reportes el título más alto es un `h2`.
- **Archivos:** `Views/ReportesOverView.tsx` y `Views/Bancos/*.tsx`.

### QA-UI-026 · Baja · Error de consola/red · `/` (login) · todos
- **Obtenido:** antes de entrar, la consola muestra «Failed to load resource: 401» dos veces por `GET /api/users/session`. Funcionalmente es esperado, pero ensucia la consola.
  - En cada carga se piden 2 o 3 `GET /api/users/session`; es *inferido* que sea por StrictMode en desarrollo.
- **Archivos:** `modules/security/*` (`SessionBootstrap`) y `store/useAppStore.ts`.

### QA-UI-027 · Baja · Rendimiento · shell · todos
- **Obtenido:** `index.html` carga Google Fonts (Google Sans y Noto Sans) con una hoja que bloquea el renderizado, pero la app usa Geist local (`--font-sans`). Es una petición externa innecesaria en cada arranque.
- **Archivo:** `src/Presentation/Web/index.html:10-12`.

### QA-UI-028 · Baja · Textos · prefactura, factura de taller, reportes CxC · todos
- **Obtenido:**
  - «Cámbios cada» lleva una tilde errónea.
  - «…al proceso de facturacion» va sin tilde.
  - Se muestra al usuario «Formato legacy: CXCREPCLIENTES001/002/003/007».
- **Archivos:** `Views/PreFacturaView.tsx`, `Views/facturas/FacturaView.tsx` (o `components/facturacionShared.tsx`) y `modules/cxcReports/*`.

### QA-UI-029 · Baja · Diseño móvil · `/dashboard` · todos
- **Obtenido:** el dashboard es solo un saludo. En móvil no hay accesos rápidos, recientes ni tareas, y todo pasa por un cajón de unas 60 entradas.
- **Archivo:** `Views/DashboardView.tsx`.

### QA-UI-030 · Baja · Accesibilidad · riel lateral · escritorio
- **Obtenido:** el riel colapsado muestra 63 iconos y varios se repiten; el mismo icono de documento sirve para Cotización, Prefactura, Facturación general, Devoluciones… El nombre solo aparece con `title` al pasar el ratón.
- **Archivo:** `components/Navigation/MenuBar.tsx:578-625`.

## Recomendaciones de diseño «tipo app nativa», en orden de prioridad

1. **Base táctil global** (un solo cambio en `index.css`). Con `@media (pointer: coarse)`:
   - inputs, selects y textareas a 16 px;
   - `min-height: 44px` en `.btn`, `.btn-sm`, `.btn-icon` y los controles de fila;
   - `touch-action: manipulation`, `-webkit-tap-highlight-color: transparent` y estados `:active`.

   Cierra QA-UI-007, 011, 022 y buena parte de 023.
2. **Barra de acción inferior fija** (total + acción primaria + menú «⋯» con las secundarias) como componente compartido, extraído de la prefactura. Aplicarla a cotización, pedido, facturas, ajustes, compras, OC, cuadre y CxP (QA-UI-010).
3. **Listados como tarjetas por debajo de `md`**, con la fila táctil que abre el detalle y las acciones en un menú o deslizando. Hacer un componente genérico `ResponsiveTable`/`EntityList` y empezar por Clientes, Suplidores, Productos, Facturas y Transacciones (QA-UI-008). Pasar las líneas de la prefactura a tarjetas, como en pedido (QA-UI-009).
4. **Shell de app:**
   - `viewport-fit=cover` y safe-area en la cabecera y las barras (QA-UI-012);
   - cabecera con título de la pantalla y botón atrás en rutas hijas (QA-UI-024);
   - barra inferior de 4–5 destinos configurables (p. ej. Inicio, Prefactura, Pedido, Facturas, Más);
   - cajón con buscador, recientes, foco gestionado e `inert` (QA-UI-013);
   - `Suspense` local en `<main>` con esqueletos (QA-UI-006);
   - «Acceso denegado» dentro del layout (QA-UI-005).
5. **Errores y carga coherentes:** mensajes en español con Reintentar y `traceId` copiable (QA-UI-003); esqueletos en vez de un estado vacío falso (QA-UI-018); y que el back responda siempre con `ProblemDetails` (QA-UI-002).
6. **Rendimiento:** revisar las consultas paginadas de facturas y prefacturas (`COUNT` + `LIKE '%…%'` sobre expresiones) y comprobar que la cancelación del cliente llega a SQL (QA-UI-001). Quitar Google Fonts (QA-UI-027).
7. **Tablet:** en horizontal táctil, barra lateral colapsable o con riel. Usar el ancho en las capturas con dos columnas, formulario más resumen fijo a la derecha (QA-UI-014).
8. **Contexto operativo visible y seleccionable** en la cabecera, si no es una decisión deliberada (QA-UI-004).
9. **Pulido:** modales como hoja inferior en móvil (QA-UI-016), ocultar los atajos F en táctil (QA-UI-019), KPI en 2×2 (QA-UI-020), dashboard con accesos rápidos (QA-UI-029) y textos (QA-UI-028).

## No probado y por qué

- **Todo lo que escribe:** Guardar, Procesar, Emitir, Anular, Eliminar, crear vehículo o cliente, conciliar, etc. No hay autorización de escritura en esta sesión. Por eso tampoco se verificó la **prevención de doble envío** en ejecución. Por código, la prefactura deshabilita sus botones con `saving`, `closing` y `loadingDraft`; las demás pantallas quedan *pendientes*.
- **Validaciones de cliente al enviar:** pulsar Guardar con campos vacíos podría disparar un POST si no hay validación previa, así que no se hizo.
- **Impresión y vista previa** de documentos: no se abrieron rutas `/imprimir` en móvil.
- **iOS real:** la emulación de Chromium no reproduce el zoom real al enfocar, el teclado virtual, el safe-area ni el rebote. Las conclusiones de zoom y safe-area se infieren de las reglas CSS y de la etiqueta viewport.
- **PWA instalable:** en `vite dev` no hay manifest (VitePWA sin `devOptions`). En `dist/` sí existen `manifest.webmanifest` y `registerSW.js` con `<link rel="manifest">`. La instalación real y el comportamiento sin conexión no se probaron.
- **Pantallas sin permiso para CW36:** Nómina, Empleados, Almacén, Utilitarios, Bancos › Monedas/Procesos, Catálogos › Cuentas de inventario/Sucursales. Se ven, por QA-UI-005, sin el shell.
- **Tablet:** solo una muestra. En vertical, 14 rutas más la prefactura; en horizontal, el shell y el pedido.
- **Fuera del alcance de esta pasada:** modo oscuro, `prefers-reduced-motion`, red lenta o sin conexión, gestos de deslizar, y la variante SlimSelect de escritorio en tablet horizontal táctil (`useCompactViewport({ includeTouch })`).
- **Carga o bloqueos de la BD** desde las 18:25 UTC: no se investigó para no tocar la base (QA-UI-001). Conviene repetir Facturas emitidas, Transacciones y Reportes CxC con la base en reposo.

## Correcciones (desarrollo, 2026-11-06)

Sin cambios de estructura de BD ni escrituras de datos. El diagnóstico de QA-UI-001 fue de solo lectura (`sqlcmd -S "." -E`). Las rutas de archivo son relativas a `src/Presentation/Web/src` salvo que se indique otra cosa.

**Piezas transversales nuevas:**
- **Base táctil** al final de `index.css`, fuera de capas para ganar a las utilidades de Tailwind. Con `pointer: coarse`: inputs/select/textarea/SlimSelect a 16 px, controles `.btn*`/`.btn-icon`/`.tap-target` a 44 px, `:active`, `touch-action: manipulation`, sin resaltado de toque, `.kbd-hint` oculto y `overscroll-behavior` en `<main>`.
- **`components/ui/ResponsiveTable.tsx`** (con `useCardsLayout.ts`): reemplaza a `<table>`. Por debajo de 768 px (o de 1024 px con `cardsBelow="lg"`) cada fila es una tarjeta: la primera columna es el título, el resto va como «etiqueta: valor» tomado del `<th>` y las acciones al pie.
- **`components/ui/ActionBar.tsx`**: barra inferior fija con el total y la acción primaria, que en escritorio alto con ratón pasa a pie normal; incluye `KbdHint`. La prefactura también la usa.
- **`components/ui/StatusViews.tsx`**:
  - `ErrorNotice`: mensaje, Reintentar y código de seguimiento copiable;
  - `ListSkeleton` y `RouteFallback`;
  - `FullScreenStatus`.
- **`components/Navigation/menuItems.ts`**: entradas del menú, `findMenuItem`, recientes y búsqueda sin tildes. Lo usan el cajón, la cabecera y el dashboard.

| ID | Estado | Qué se cambió | Archivos |
|---|---|---|---|
| QA-UI-001 | **Parcial** | **Causa (*confirmada* en local):** la BD está bien. SQL Server usa ~760 MB (meta 1,6 GB) con 1,3 GB libres de 16 GB en la máquina, y `invdbfventas` es un heap de ~1,1 GB (530 000 filas) sin índice que sirva a `nulo`/`fecfac`. En frío hay lecturas físicas: `/api/invoices` tardó 8,1 s en la primera llamada y 1,8–1,9 s después (con y sin «GARCIA»). En reposo, SQL directo: conteo de la vista 0,75 s, directorio CxC con GARCIA 0,13 s, prefacturas 0,04–0,07 s. Los 30 s de la QA coinciden con carga concurrente y caché fría (*inferido*). **Cambios sin alterar resultados:** los `LIKE '%…%'` de facturas van sin `LTRIM/RTRIM/CAST` (1,1 s → 0,76 s con búsqueda; equivalente porque `@Search` llega recortado); `get-all-orders` deja de repetir el `COUNT` (el total sale del mismo agregado: 69 612 = 69 612) y respondió en 0,4–0,7 s; la búsqueda de `/transacciones` espera 400 ms y no lanza una petición por tecla. **Pendiente:** un índice o clave agrupada en `invdbfventas` (prohibido: cambio de estructura) o más memoria para SQL Server en la máquina. | `src/Infrastructure/DukeERP.Infrastructure/Modules/Invoices/InvoiceService.cs`, `.../Orders/OrdersQueries.cs`, `Views/OrdenesView.tsx` |
| QA-UI-002 | Corregido | Se quitaron los `try/catch` con `Console.WriteLine` de `OrdersController`. Los errores llegan a `UseExceptionHandler`: `ProblemDetails` con `traceId`, 503 ante `SqlException`/tiempo de espera y 500 en el resto. Ya no se expone `ex.Message`. | `src/Presentation/Api/DukeERP.Api/Controllers/OrdersController.cs` |
| QA-UI-003 | Parcial | `ErrorApi` ya no muestra el `title` en inglés: los 5xx, 408, 429 y la falta de conexión tienen mensajes en español que dicen qué hacer, y la clase expone `traceId` y `reintentable`. `ErrorNotice` (Reintentar + código copiable) está en Facturas emitidas, Reportes CxC, Transacciones, Bancos y sus subpáginas, Egresos, Caja chica, Resumen de reportes y los listados de catálogos. **Límite:** los stores de clientes, inventario, órdenes, suplidores y catálogos guardan el error como texto, así que allí sale el mensaje y Reintentar, pero no el `traceId`. | `lib/http.ts`, `components/ui/StatusViews.tsx`, `Views/facturas/FacturasListView.tsx`, `modules/cxcReports/CxcReportsPage.tsx` y listados |
| QA-UI-004 | Parcial (por decisión) | No se tocó el mecanismo: se siguen enviando sucursal 1 y terminal 1, ahora desde la constante `CONTEXTO_OPERATIVO_FIJO`. El menú de cuenta las muestra en solo lectura. `lib/contextoOperativo.ts` sigue sin usarse. *Pendiente del propietario:* si el contexto fijo es temporal y si se debe poder elegir. | `lib/http.ts`, `components/Navigation/UserMenu.tsx` |
| QA-UI-005 | Corregido | «Acceso denegado» se ve dentro de `MainLayout`, con menú, cabecera, `h1` y «Volver al inicio». «Verificando sesión…» y el error de sesión con Reintentar tienen pantalla con estilo. | `modules/security/SessionGuard.tsx`, `Layouts/MainLayout.tsx` |
| QA-UI-006 | Corregido | `Suspense` propio en `<main>` con clave por pantalla: al navegar se ve el esqueleto (`RouteFallback`) dentro del shell. La carga en frío muestra una pantalla con logo en vez de «Cargando...». | `Layouts/MainLayout.tsx`, `App.tsx` |
| QA-UI-007 | Corregido | Regla global en táctil. Barrido de 42 rutas a 390×844: **0 inputs < 16 px**. `cxcReports.css` tenía 13 px con más prioridad y se ajustó. | `index.css`, `modules/cxcReports/cxcReports.css` |
| QA-UI-008 | Corregido | `ResponsiveTable` en Clientes, Suplidores, Productos, Transacciones, Facturas, Egresos, Caja chica, Cheques, Conciliación, Bancos y sus subpáginas, Vehículos, Modelos, Unidades, Departamentos, Marcas, Colores, Tipos de anulación, Tarjetas, Monedas, líneas de Ajustes y Resumen de reportes. Barrido: **0 páginas con scroll lateral** a 390 y a 820, salvo las tiras de pestañas de Bancos y Vehículos, que se desplazan a propósito. | `components/ui/ResponsiveTable.tsx`, `Views/**`, `modules/inventoryAdjustments/InventoryAdjustmentsPage.tsx` |
| QA-UI-009 | Corregido | Las líneas de la prefactura son tarjetas por debajo de 768 px, con el patrón de Pedido: cantidad, precio, desc. %, importe, Quitar de 44 px y subir/bajar. Se quitó el hueco vacío. Verificado con el producto 27 en 390×844, sin guardar. | `Views/prefactura/PreFacturaLineTable.tsx`, `Views/PreFacturaView.tsx` |
| QA-UI-010 | Corregido | `ActionBar` fija con total y acción primaria en Cotización, Pedido, Factura general, Factura de taller, Ajustes, editores de Compras/OC/Devolución de compra/Inventario inicial, Cuadre de caja nuevo y CxP (Registrar pago). El botón se movió (no se duplicó) y conserva su `disabled`. En Pedido y Cotización, Totales va después de los productos por debajo de 1024 px. Verificado: la barra queda pegada al borde (bottom = alto del viewport) en 390, 820 y 1180. | `Views/pedidos/PedidoView.tsx`, `Views/cotizaciones/CotizacionView.tsx`, `modules/invoices/GeneralInvoicePage.tsx`, `Views/facturas/FacturaView.tsx`, `modules/inventoryAdjustments/InventoryAdjustmentsPage.tsx`, `modules/inventoryProcesses/{PurchaseDocumentEditor,PurchaseReturnEditor,OpeningInventoryEditor,CashClosingPage}.tsx`, `modules/cxpBancos/components/CxpProcesos.tsx` |
| QA-UI-011 | Parcial | 44 px en táctil para botones base, botones de icono, paginación, Quitar línea, cerrar cajón, hamburguesa, cuenta y sus ítems, pestañas de NCF y Bancos, y filtros del resumen de reportes; radios de 20 px dentro de etiquetas tocables. Barrido de controles < 40 px: Facturas 0/44, Clientes 0/4, Vehículos 0/32 y Suplidores 1/30. **Quedan** pocos controles < 40 px sin identificar uno a uno: prefactura 5, factura de taller 4, cotización 2, cheques/conciliación 2. | `index.css` y pantallas |
| QA-UI-012 | Corregido | `viewport-fit=cover`, metas `apple-mobile-web-app-*` y `mobile-web-app-capable`, `theme-color` con el tono de la cabecera, y safe-area superior en la cabecera, el cajón y el login. | `src/Presentation/Web/index.html`, `Layouts/MainLayout.tsx`, `index.css` |
| QA-UI-013 | Parcial | Hamburguesa a la izquierda, como el cajón. Al abrir, el foco va a «Cerrar menú», el fondo queda `inert` y Escape cierra devolviendo el foco. Buscador sin tildes y recientes en el cajón, y botón atrás en la cabecera en pantallas hijas (editores, impresión). **No se hizo** la navegación inferior de 4–5 destinos: en su lugar, el dashboard tiene accesos rápidos y recientes. | `Layouts/MainLayout.tsx`, `components/Navigation/{MenuBar,menuItems}.tsx` |
| QA-UI-014 | Corregido | En tablet horizontal táctil la barra lateral se pliega a un riel de 76 px con un botón y recuerda la elección (por defecto plegada por debajo de 1280 px). Totales de Pedido y Cotización sin hueco, fila de captura con etiquetas visibles y «Medida» sin cortarse. | `index.css`, `Layouts/MainLayout.tsx`, `components/Navigation/MenuBar.tsx`, `Views/facturas/components/facturacionShared.tsx`, `PedidoView.tsx`, `CotizacionView.tsx` |
| QA-UI-015 | Corregido | Subnavegación de Bancos en una tira horizontal de una fila con la pestaña activa a la vista. Tarjetas y Tipos de movimientos tienen rutas propias (`/bancos/tarjetas` con código 403 y `/bancos/tipos-movimientos` con 401 en `access.ts`), así que hay enlace directo y el atrás funciona. Editar/Eliminar ya no se cortan y cada subpágina tiene `h1`. | `Views/BanksView.tsx`, `Views/Bancos/*`, `modules/security/access.ts` |
| QA-UI-016 | Corregido | «Nuevo cliente» es una hoja inferior en móvil (diálogo centrado desde `sm`), con safe-area. Teléfono `type="tel"`, RNC `inputMode="numeric"` y límite `decimal`. El formulario no tiene campo de correo. No se probó Guardar. | `Views/clientes/CustomerDialog.tsx` |
| QA-UI-017 | Corregido | Balance en moneda `es-DO`, fechas nulas o de 1900 como «--», y Editar antes que Eliminar. | `Views/clientes/ViewClientTable.tsx` |
| QA-UI-018 | Corregido | Esqueleto mientras carga en Clientes, Productos, Suplidores, Transacciones, Facturas, Bancos y catálogos. `EntityPage` acepta `count: null` y muestra «Cargando…» en vez de «0 registrados». | `components/ui/EntityPage.tsx`, `Views/CustomerView.tsx`, `Views/InventoryView.tsx`, `Views/clientes/*` y listados |
| QA-UI-019 | Corregido | Los prefijos «F5/F9/F10 · » y las ayudas de teclas van en `KbdHint`, que se oculta en táctil sin hover. Verificado en Pedido: 4 de 4 ocultos. | `PedidoView`, `CotizacionView`, `PreFacturaView`, `FacturaView`, `GeneralInvoicePage`, `InventoryAdjustmentsPage` |
| QA-UI-020 | Corregido | KPI de Transacciones en 2×2 en móvil. | `Views/OrdenesView.tsx` |
| QA-UI-021 | Corregido | Usuario y clave con `autocapitalize="none"`, `autocorrect="off"`, sin corrector y con `enterkeyhint`; botón para mostrar la contraseña. Los dos enlaces muertos `#` se cambiaron por un texto que indica pedir la cuenta o la clave a un administrador. | `Views/usuarios/pages/LoginPage.tsx` |
| QA-UI-022 | Corregido | `:active` y escala en botones táctiles, `active:` en el menú y el dashboard, sin `-webkit-tap-highlight`, `touch-action: manipulation` y `overscroll-behavior` en `<main>` y el cajón. | `index.css`, `components/Navigation/*` |
| QA-UI-023 | Corregido | `inputMode="decimal"` en Cantidad, Precio, Desc. % y Tasa, y `numeric` en KMS, Año y número de prefactura, en prefactura, pedido, cotización, facturación, ajustes y CxP. | Pantallas de captura |
| QA-UI-024 | Corregido | «Volver» coherente en los editores de compras, OC, devolución de compra, inventario inicial y cuadre de caja nuevo. La cabecera móvil tiene botón atrás en pantallas hijas: usa el historial y, si se entró directo, va a la pantalla padre. | `modules/inventoryProcesses/*`, `Layouts/MainLayout.tsx` |
| QA-UI-025 | Corregido | `h1` en el resumen de reportes, en las subpáginas de Bancos y en los procesos de Bancos. Barrido: las 42 rutas tienen exactamente un `h1`. | `Views/ReportesOverView.tsx`, `Views/Bancos/*`, `modules/cxpBancos/components/BancosProcesos.tsx` |
| QA-UI-026 | Parcial | La revalidación de sesión por `focus`/`visibilitychange` tiene un mínimo de 15 s, así que al cargar sale una sola llamada a `/api/users/session` (verificado en Prefactura). El 401 previo al login sigue en la consola: quitarlo exige cambiar el contrato de `/api/users/session` (lo usa también la app móvil). | `modules/security/SessionGuard.tsx` |
| QA-UI-027 | Corregido | Se quitó Google Fonts de `index.html`; la app usa Geist local. | `src/Presentation/Web/index.html` |
| QA-UI-028 | Corregido | «Cambios cada», «facturación», «a crédito», «generó», «vehículo» y demás tildes. No se muestran los códigos «Formato legacy: CXCREP…» (el formato solo sale al imprimir, como «Formato: …»). | `PreFacturaView`, `FacturaView`, `facturacionShared`, `modules/cxcReports/*` |
| QA-UI-029 | Corregido | Dashboard con «Recientes» y «Accesos rápidos» en tarjetas táctiles, filtrados por permisos (CW7 solo ve Prefactura). | `Views/DashboardView.tsx`, `components/Navigation/menuItems.ts` |
| QA-UI-030 | Corregido | Iconos distintos para Cotización, Prefactura, Reportes de inventario, CxC, CxP, bancos y caja chica, NCF, Estadísticas y CxP. El riel ya no repite destinos (Facturación y Facturas emitidas salían dos veces) y su `title` incluye el grupo. | `components/Navigation/{MenuBar,menuItems}.tsx` |

**Otros cambios:**
- Los botones «Agregar» de Departamentos y Unidades tienen estilo.
- Registros bancarios dice «Total débito/crédito».
- El resumen de reportes muestra moneda y fechas `es-DO`.

**Conocido y sin cambiar:** quedan `<select>` nativos que ya existían en Pedido («Salida») y Prefactura («Cambios cada», «Tiempo»). En Tarjetas, Eliminar sigue sin `Access`, igual que antes.

**Validación:**
- `npm run build`: OK; `dotnet build` con 0 warnings y 0 errores.
- `npm run test`: .NET 965 pasan y 10 omitidas; Vitest 58 archivos y 521 pruebas, todas pasan.
- `npm run lint:web`: 0 errores y 95 avisos `only-export-components`/`set-state-in-effect`, todos en archivos existentes y ninguno en las piezas nuevas.
- Verificación visual con CDP:
  - 390×844 táctil: barrido SPA de 42 rutas y recorrido de dashboard, cajón con búsqueda, acceso denegado, facturas, pedido y prefactura con una línea;
  - 820×1180: 12 rutas;
  - 1180×820 táctil: pedido y riel plegable;
  - 1440×900 ratón: clientes, igual que antes.
- La API se reinició con el mismo comando y Scalar responde 200.

**Para revalidar:**
- Escrituras (Guardar, Procesar, Emitir): prevención de doble envío con la barra fija.
- iOS real: safe-area, zoom y teclado.

## Revalidación QA (2026-11-06)

Revalidación por observación tras las correcciones de desarrollo. No se escribió nada en la BD, no se pulsaron Guardar, Procesar ni Generar con efectos, no se ejecutó SQL y no se tocó el código. La única acción con datos fue agregar el producto 27 a líneas en memoria, en prefactura, pedido y cotización, sin guardar.

Se usó la sesión CW36 en Chrome con CDP. Rutas probadas por viewport:

| Viewport | Qué se probó |
|---|---|
| 390×844 (DPR 3, táctil, UA de iPhone) | 9 pantallas de captura, 8 listados, el shell, Bancos (5 rutas), login y **barrido de métricas en las 73 rutas** |
| 820×1180 táctil | Bancos (5 rutas) |
| 1180×820 táctil | Riel lateral, Pedido y Cotización |
| Escritorio con ratón | No se pudo fijar 1440×900 porque la ventana estaba maximizada. Se probó a **1920×889**: Clientes, taller, compras, cuadre, pedido y prefactura |

Evidencia nueva: `evidence-ui-20261106/r01…r09`. Se borró una captura con nombres de clientes; sus datos se conservan en este texto.

### Resultado del barrido de 73 rutas (390×844)

| Métrica | Antes | Ahora |
|---|---|---|
| Inputs con fuente < 16 px | 61 de 73 pantallas | **0** |
| Documento más ancho que el viewport | — | **0** |
| `<main>` con scroll lateral | — | **2 rutas**: `/inventario/ajustes` (406 px) y `/reportes/overview` (410 px). Ver QA-UI-032 y QA-UI-033 |
| Errores de consola | — | **0** |
| Respuestas 4xx/5xx | — | **0** |
| `h1` | — | Las 73 rutas tienen `h1` |
| Respuestas lentas | — | `/api/invoices` 7,2 s y `obtener-items?page=8&pageSize=500` 5,0 s (prefactura) |

Controles < 44 px: 853 de 2033, pero la cifra exagera el problema.
- 674 de ellos son los botones de 40 px de `/sistema/configuracion`.
- Los radios de 20×20 cuentan en el total, aunque van dentro de etiquetas de 44 px y cumplen.
- El detalle está en QA-UI-011.

### Veredictos

| ID | Veredicto | Evidencia |
|---|---|---|
| QA-UI-001 | **Parcial** | `/api/invoices`: 23,2 s en la primera llamada tras otra consulta pesada; luego 1,6 s, y 3,4 s con «GARCIA». En el barrido, 7,2 s y 7,9 s. `get-all-orders`: 0,4–0,55 s. Primera apertura de Pedido: `GET /api/sales-orders/customers?search=` dio **503** (traceId `0HNPS7HELR1MH:00000001`), luego 0,3–0,5 s. Reportes CxC › Clientes con «GARCIA», formato Listado: 8,3 s y 889 registros; con «Plantilla de clientes», 503 a unos 52 s (QA-UI-034). |
| QA-UI-002 | Verificado (código) | `OrdersController.cs` sin `catch` ni `Console.WriteLine`. En esta sesión no hubo 500 que observar. |
| QA-UI-003 | **Parcial** | Reportes CxC: «El servidor o la base de datos tardaron demasiado… Código de seguimiento: 0HNPS7HELR1KF:00000001», con Copiar y Reintentar. Facturas sin conexión: «No se pudo conectar con el servidor…» con Reintentar de 44 px. **Falta:** en Pedido, el error del selector de cliente sale como texto rojo bajo el campo, sin Reintentar ni código (r06). Los stores de listados siguen sin `traceId`, como se declaró. |
| QA-UI-004 | Parcial (por decisión) | El menú de cuenta muestra «CW36 · Sucursal 1 · Terminal 1» en solo lectura. |
| QA-UI-005 | Verificado | `/nomina`: dentro del shell, con cabecera «Nómina», `h1` «Acceso denegado» y «Volver al inicio» de 44 px (r03). |
| QA-UI-006 | Verificado | En carga en frío: «Verificando sesión…» → cabecera + «Cargando pantalla...» → contenido. Ya no aparece el «Cargando...» en texto plano. |
| QA-UI-007 | Verificado | 0 inputs < 16 px en 73 rutas. Login 16 px. Modal de cliente 16 px. |
| QA-UI-008 | Verificado | Tarjetas (`data-cards-active`, `tr` en bloque, sin scroll lateral, acciones de 44 px) en Clientes, Suplidores, Productos, Transacciones, Facturas, Egresos, Caja chica (estado vacío correcto) y Vehículos. El resto de pantallas sin scroll lateral, salvo QA-UI-032 y QA-UI-033. |
| QA-UI-009 | Verificado | Prefactura con una línea: tarjeta con Cantidad/Precio/Desc. % (`decimal`, 16 px, 44 px), Importe y Quitar de 44×44. Sin tabla y sin hueco (r01). |
| QA-UI-010 | Verificado | Barra fija con `bottom` = 844 en prefactura, pedido, cotización, factura general, factura de taller, ajustes (top 779, con salvedad en QA-UI-032), compras, cuadre y CxP. En Pedido y Cotización, Totales queda debajo de Productos: top 1354 frente a 938, y 1310 frente a 894. |
| QA-UI-011 | **Parcial** | Siguen por debajo de 44 px en táctil:<br>• botones «Nuevo …» de `EntityPage` a 40 px (Clientes, Marcas, Modelos, Colores, Tipos de anulación, Bancos, Suplidores, Productos 42);<br>• Editar/Anular de catálogos a 40×40 (8 rutas; 41 controles en Ciudades);<br>• 674 botones de 40 px en Configuración general;<br>• en prefactura, «Vehículo o placa» y «Empleados» a 324×36, más «Ver todas» y «Historial» a 36;<br>• en factura de taller, «Pre-Factura» a 36 y Contado/Crédito/Blanquear a 38;<br>• en devoluciones, «Procesar devolución» y «Devoluciones registradas» a 32;<br>• en cheques y conciliación, «Aplicar filtros» a 36 y Limpiar a 38;<br>• en Ajustes, «+» de 40 de ancho;<br>• «Cerrar sesión» de `/cambiar-clave` a 97×24;<br>• ítems del menú de cuenta a 43. |
| QA-UI-012 | Verificado (código y metas) | Viewport con `viewport-fit=cover`; `theme-color` #18243a; `mobile-web-app-capable`, `apple-mobile-web-app-capable`, `status-bar-style` y `title`. Hay `.safe-top` en la cabecera, el cajón y el login. El efecto real del safe-area no se puede verificar en emulación (env = 0). |
| QA-UI-013 | **Parcial** | Verificado:<br>• hamburguesa a la izquierda (44×44);<br>• foco en «Cerrar menú» al abrir;<br>• fondo `inert`;<br>• Shift+Tab desde el primero va al último del cajón;<br>• Escape cierra y devuelve el foco a «Abrir menú»;<br>• búsqueda sin tildes («devolucion» encuentra 2) con mensaje «Ninguna pantalla coincide con «zzzz»»;<br>• Recientes en el cajón (r02).<br>Sin navegación inferior, como se declaró. |
| QA-UI-014 | Verificado | A 1180×820 táctil, el riel queda plegado a 76 px por defecto (`main` 1104 px) y el botón «Desplegar/Plegar menú lateral» (44×44, `aria-expanded`) alterna y se recuerda (`dukeerp-menu-plegado-v1`). En Pedido, Totales sin hueco (192 px de alto) y etiquetas Medida/Cantidad/Precio visibles. |
| QA-UI-015 | Verificado | `/bancos/tarjetas` y `/bancos/tipos-movimientos` tienen URL propia y el atrás funciona. Tira de pestañas de una fila (48 px, `role=tablist`, pestañas de 44). `h1` en las 5 subpáginas. Editar/Eliminar de Tarjetas sin cortes (61×44 y 75×44). A 820 no hay scroll lateral de página; Cheques y Conciliación se ven en tarjetas. Detalles menores en QA-UI-036. |
| QA-UI-016 | Verificado | Hoja inferior (`top` 213, ancho 390, radio 16/16/0/0). Teléfono `type=tel`, RNC `inputmode=numeric`, Límite `decimal`; todo a 16 px y 46 px de alto. Cerrar, Cancelar y Guardar a 44. |
| QA-UI-017 | Verificado | Balance «RD$0.00»/«RD$508.00»; fechas «Inicio: -- · Pago: --»; Editar antes que Eliminar. |
| QA-UI-018 | Verificado | Clientes pasa de «CARGANDO» a «DATA»; ya no muestra el estado vacío falso. |
| QA-UI-019 | Verificado | 0 prefijos F visibles en táctil (pedido, cotización, prefactura, factura, ajustes). En escritorio con ratón sí se ven: 3 en Pedido. |
| QA-UI-020 | Verificado con salvedad | KPI en 2×2. «Total facturado» sale truncado: ver QA-UI-035. |
| QA-UI-021 | Verificado | Usuario y clave con `autocapitalize=none`, `autocorrect=off`, `spellcheck=false` y `enterkeyhint` next/go, a 16 px. «Mostrar contraseña» de 44×44. Sin enlaces `#`; texto «administrador del sistema». |
| QA-UI-022 | Verificado (código) | `index.css`:<br>• `-webkit-tap-highlight-color: transparent` (l. 619);<br>• `touch-action: manipulation` (l. 623);<br>• `overscroll-behavior-y: contain` (l. 631);<br>• `:active` en `.btn`/`.btn-icon`/`.tap-target` y en controles (l. 680-686). |
| QA-UI-023 | Verificado | `inputmode=decimal` en Cantidad, Precio y Descuento de las líneas (prefactura, pedido y cotización); 0 `type=number` sin `inputmode` en las pantallas de captura. |
| QA-UI-024 | Verificado | En compras y cuadre: «Volver a …» de 44×44 en la cabecera y «Volver al historial» en la página. La cabecera muestra flecha atrás en Bancos › subpáginas. |
| QA-UI-025 | Verificado | 73 de 73 rutas con `h1`, incluidas `/reportes/overview` y las subpáginas de Bancos. |
| QA-UI-026 | Parcial | En el login siguen los dos 401 de `/api/users/session` en la consola (sesión aislada recién cargada). Dentro de la app sale 1 llamada de sesión por carga; más llamadas al volver el foco. |
| QA-UI-027 | Verificado | 0 `<link>` a `fonts.googleapis`. |
| QA-UI-028 | Verificado | «Cambios cada» y «…de facturación». Reportes CxC sin «Formato legacy: CXCREP…». |
| QA-UI-029 | Verificado | Dashboard con «Recientes» (4) y «Accesos rápidos» (6). |
| QA-UI-030 | Verificado | Riel sin destinos repetidos (61 por instancia) y `title` con el grupo («Pedido · Ventas»). Comparten icono, como mucho, 3 entradas: Prefactura, Facturación general y ProFormas. |

### Defectos nuevos o pendientes

Ninguno es una regresión de las correcciones. Los defectos 032, 033 y 038 existían en `HEAD` y no se vieron en la primera pasada. El 031 se descubrió al probar sin conexión.

#### QA-UI-031 · Alta · Error funcional · todas las rutas (*lazy*) · todos
- **Pasos:** con la app abierta, cortar la red (emulación Offline) y navegar a una pantalla no visitada, por ejemplo `/transacciones`. Restaurar la red.
- **Esperado:** el shell se mantiene y aparece un mensaje «No se pudo cargar la pantalla» con Reintentar o Recargar.
- **Obtenido:**
  - **Pantalla en blanco total**: `document.body.innerText` vacío y sin `<main>`.
  - Sigue en blanco después de volver la red, hasta recargar a mano.
  - Consola: `Uncaught TypeError: Failed to fetch dynamically imported module: …/src/Views/OrdenesView.tsx`.
- **Impacto:** también pasa en producción cuando se despliega una versión nueva y una pestaña o PWA abierta pide un chunk que ya no existe, o con la red intermitente del móvil.
- **Archivos:** `App.tsx` (todas las rutas con `lazy()` sin reintento) y `Layouts/MainLayout.tsx` (`Suspense` sin *error boundary*). No hay ningún `ErrorBoundary` ni `componentDidCatch` en `src/`.

#### QA-UI-032 · Media · Diseño móvil · `/inventario/ajustes` · 390×844
- **Pasos:** abrir Ajustes de inventario en móvil.
- **Obtenido:**
  - El bloque «Producto» (`<fieldset>`, `min-width: min-content` por defecto) mide 369 px y llega a x = 406, más allá de la tarjeta. Lo empuja el SlimSelect «Buscar código, descripción o referencia».
  - `<main>` tiene scroll lateral (406 > 390) y aparece una barra de scroll horizontal. La `ActionBar` queda encima de esa barra, con `bottom` = 827 en vez de 844.
  - El botón «+» de la barra mide 40 de ancho.
- **Evidencia:** `r07-ajustes-fieldset-desborda.jpeg`.
- **Archivos:** `modules/inventoryAdjustments/InventoryAdjustmentsPage.tsx`. Falta `min-w-0` en el `fieldset` (clase `grid items-end gap-3 rounded-xl bg-muted/30 p-3 sm:grid-cols-2 lg:grid-cols-12`) y en su hijo `sm:col-span-2 lg:col-span-5`. Ver también `.vehicle-search-select` en `index.css`.

#### QA-UI-033 · Media · Diseño móvil (la falta de estilos aplica también a escritorio) · `/reportes/overview` · 390×844
- **Obtenido:**
  - Los filtros y las KPI no tienen estilos.
  - Período: «DíaSemanaMesAñoPersonalizado» sale como texto pegado; los botones miden 24–31 px de ancho.
  - «Fecha» va en línea con el input.
  - Las KPI se leen como «Total vendidoRD$0» seguido de un icono suelto.
  - El contenido va pegado al borde izquierdo (x = 0) mientras el encabezado tiene margen.
  - El `<select>` nativo «Todos los empleados» (56 opciones, relacional) mide 394 px y desborda `<main>` (410 > 390). Debería ser `SearchableSelect` según `AGENTS.md`.
- **Evidencia:** `r08-reportes-overview-select-desborda.jpeg`.
- **Archivos:** `Views/Reportes/FilterReports.tsx` (solo usa `tap-target`/`activo`, sin layout), `Views/Reportes/OverView.tsx` y `Views/ReportesOverView.tsx`.

#### QA-UI-034 · Media · Error de consola/red · Reportes CxC › Clientes · todos
- **Pasos:** poner Nombre = «GARCIA», Formato = «Plantilla de clientes» y pulsar Generar reporte.
- **Obtenido:**
  - **503 a unos 52 s** (traceId `0HNPS7HELR1KF:00000001`). El mensaje es correcto (QA-UI-003).
  - Con Formato «Listado» y el mismo filtro: 8,3 s y 889 registros.
- **Archivo probable:** backend de `/api/cxc/reports/…` para el formato plantilla (`CXCREPCLIENTES002`/`003`). El endpoint exacto y la causa están *pendientes*. Está relacionado con QA-UI-001.

#### QA-UI-035 · Baja · Diseño móvil · `/transacciones` · 390×844
- **Obtenido:**
  - En la cuadrícula 2×2, «Total facturado» sale truncado con elipsis («RD$262,901,48…»): se pierde la cifra.
  - El buscador queda recortado a «Busca» junto a las fechas.
  - Las tarjetas muestran «Fecha 01/01/1900 - 01/01/2098» (fechas nulas o centinela del legacy). La regla de QA-UI-017 no se aplicó aquí.
- **Archivo:** `Views/OrdenesView.tsx`.

#### QA-UI-036 · Baja · Diseño móvil · Bancos · 390×844 (y 820)
- **Obtenido:**
  - Al entrar directo a `/bancos/tarjetas`, la pestaña activa queda a medias fuera de la vista (x 326–434 en 390). Solo se desplaza si se pulsa.
  - El título de la cabecera dice «Bancos» en todas las subpáginas.
  - «Nueva Tarjeta» va pegado al borde derecho de la tarjeta.
  - Los filtros «Todas las cuentas» de Cheques y Conciliación son `<select>` nativos para una entidad relacional, cuando corresponde `SearchableSelect`.
- **Evidencia:** `r05-bancos-tarjetas-390.jpeg`.
- **Archivos:** `Views/BanksView.tsx` (`scrollIntoView` de la pestaña activa al montar), `Views/Bancos/Targetas.tsx` y `Views/Bancos/*` (cheques y conciliación).

#### QA-UI-037 · Baja · Error funcional · `/inventario/pedido` · todos
- **Obtenido:** cuando falla `GET /api/sales-orders/customers` (503 en frío), el error sale solo como texto rojo bajo «Código del cliente», sin Reintentar ni código de seguimiento. El selector de cliente queda vacío hasta recargar.
- **Evidencia:** `r06-pedido-tablet-horizontal-riel.jpeg`.
- **Archivo:** `Views/pedidos/PedidoView.tsx`, en la carga de clientes. Probablemente pasa lo mismo en `CotizacionView.tsx`. Usar `ErrorNotice`.

#### QA-UI-038 · Baja · Rendimiento · `/inventario/prefactura` · todos
- **Obtenido:** al abrir, la prefactura descarga **todo el catálogo de productos** en páginas de 500 (`obtener-items?page=8&pageSize=500`; la última página tardó 5,0 s). La pantalla tarda unos 7,2 s en quedar estable en móvil. Existía antes de las correcciones.
- **Archivo:** `Views/PreFacturaView.tsx:117` (`loadAllPages(... PRODUCT_PAGE_SIZE = 500)`, l. 827). Conviene buscar en el servidor bajo demanda, como hace Pedido.

### Pendiente y no verificable en esta revalidación
- **Escrituras y doble envío con la `ActionBar`:** requiere autorización de escritura.
- **iOS real:** zoom al enfocar, teclado virtual y safe-area.
- **1440×900 exacto:** la ventana estaba maximizada; se usó 1920×889. Por eso no se pudo comprobar el pie normal de la barra en escritorio alto, que exige ≥ 896 px de alto; a 889 px la barra es fija, como corresponde.
- **QA-UI-002 en vivo:** no hubo errores 500 que provocar sin forzar la base.

## Correcciones ronda 2 (desarrollo, 2026-11-06)

Mismas reglas que la ronda 1: sin cambios de estructura de BD, sin escrituras y nada a la DGII. No se hizo commit ni se usó `git stash` ni ningún comando que mueva el árbol. El diagnóstico de QA-UI-034 fue de solo lectura: `SELECT` con tablas temporales `#` de sesión. Las rutas son relativas a `src/Presentation/Web/src` salvo que se indique otra cosa.

| ID | Estado | Qué se cambió | Archivos |
|---|---|---|---|
| QA-UI-031 | Corregido | **`lazyWithRetry`:** las 44 pantallas de `App.tsx` lo usan en lugar de `lazy`. Si el import falla por red, reintenta una vez a los 1,5 s. Si sigue fallando y hay conexión, recarga la página una sola vez por minuto (`sessionStorage`), que es el caso de una versión nueva desplegada. Además, `vite:preloadError` recarga una vez.<br>**`RouteErrorBoundary`:** está dentro de `<main>`, con clave por pantalla, y en `App.tsx` para las rutas fuera del shell. Muestra «No se pudo cargar la pantalla» con «Recargar»/«Reintentar» e «Ir al inicio», y explica si no hay conexión.<br>**Verificado a 390×844:** con Offline, el shell sigue con la cabecera «Caja chica» y el aviso, y Recargar queda deshabilitado. Al volver la red, Recargar se habilita y carga la pantalla («Gastos menores»). | `lib/chunkErrors.ts` (nuevo), `components/ui/RouteErrorBoundary.tsx` (nuevo), `App.tsx`, `main.tsx`, `Layouts/MainLayout.tsx` |
| QA-UI-032 | Corregido | `min-w-0` en los `fieldset` y en el contenedor del SlimSelect. «+» y botones de la barra a 44 px en táctil. **Verificado:** `<main>` sin scroll lateral y `ActionBar` con `bottom` = 844. | `modules/inventoryAdjustments/InventoryAdjustmentsPage.tsx` |
| QA-UI-033 | Corregido | Filtros en tarjeta, con etiquetas encima. El período es un `.segmented` de 44 px que en móvil va en cuadrícula 3+2. Empleados pasa a `SearchableSelect` con hoja en táctil. Las KPI son `kpi-grid`/`kpi-card` 2×2 en moneda `es-DO`. «Imprimir» ahora llama a `window.print()`. Se piden los mismos datos. **Verificado:** sin scroll lateral y 0 controles < 44 px. | `Views/Reportes/{FilterReports,OverView,Stadistics}.tsx`, `Views/ReportesOverView.tsx`, `index.css` (`.segmented` a 44 px) |
| QA-UI-034 | Corregido | **Endpoint:** `GET /api/cxc/reports/customer-cards` (`CxcFrxQueries.GetCustomerProfilesAsync`). Calculaba la última factura y el balance con un `OUTER APPLY` por cliente sobre `invdbfventas`, que es un heap sin índice por `codcli`: un recorrido por cliente.<br>**Cambio:** agregados únicos (`GROUP BY codcli` filtrados por los mismos `@Ids`) unidos con `OPTION (HASH JOIN, HASH GROUP)`. `ncfdbfencf_tipos` va con `LEFT JOIN` porque `tipo_NCF` es único (10 de 10), equivalente al `TOP (1)`.<br>**Medido en local con los 889 clientes «GARCIA»:** SQL 11,1 s → 0,53 s, con 0 diferencias en `EXCEPT` en ambos sentidos. Sin hints tarda 4,2 s. Por HTTP, la plantilla da 200 en 0,3–0,6 s, antes 503 a unos 52 s.<br>No hizo falta ningún índice. | `src/Infrastructure/DukeERP.Infrastructure/Modules/Cxc/CxcFrxQueries.cs` |
| QA-UI-035 | Corregido | KPI sin truncar: `text-base` en móvil, `tabular-nums` y salto de línea permitido. Se verificó «RD$262,901,485.93» completo. El buscador va a todo el ancho, con las fechas debajo. Las fechas nulas o centinela (≤ 1900 o ≥ 2098) salen como «--». | `Views/OrdenesView.tsx` |
| QA-UI-036 | Corregido | **Pestaña activa:** `scrollIntoView` al montar y al cambiar de ruta. Verificado entrando directo a `/bancos/tarjetas`: la pestaña queda dentro de la vista.<br>**Título:** en pantallas hijas, la cabecera móvil toma el `h1` de la página, en todo el shell: «Tarjetas», «Cheques emitidos», etc.<br>**«Nueva Tarjeta»:** con margen.<br>**Botones:** «Aplicar filtros» y «Limpiar» a 44 px.<br>**«Todas las cuentas»:** ya era `SearchableSelect`; QA midió el `<select>` oculto de SlimSelect. Se le agregó la hoja táctil y la opción para quitar el filtro. El orden Asc/Desc sigue nativo porque no es relacional. | `Views/BanksView.tsx`, `Views/Bancos/{BanksFeatureView,Targetas}.tsx`, `Layouts/MainLayout.tsx` |
| QA-UI-037 | Corregido | Pedido y Cotización cargan clientes, condiciones y productos iniciales en una carga reintentable. Si falla, se ve `ErrorNotice` con Reintentar y código de seguimiento bajo Cliente; antes, Cotización se tragaba el error. | `Views/pedidos/PedidoView.tsx`, `Views/cotizaciones/CotizacionView.tsx` |
| QA-UI-038 | Parcial (deliberado) | El catálogo completo (8 páginas de 500) ya no compite al abrir: se pide con `requestIdleCallback` (máximo 2 s, o 1,2 s sin esa API). Escribir en el buscador o código + Enter siguen consultando al servidor, así que se puede capturar sin esperar. **No se pasó a búsqueda pura bajo demanda:** el desplegable abierto sin escribir dejaría de listar el catálogo entero en orden alfabético, que es el comportamiento visible actual. La descarga total sigue ocurriendo, solo que más tarde. | `Views/PreFacturaView.tsx` |
| QA-UI-011 (resto) | Corregido | 44 px en táctil, sin cambios con ratón:<br>• «Nuevo …» de `EntityPage` y de las vistas de catálogo;<br>• `iconButton` de catálogos, también con `shrink-0`, porque en Configuración general se encogía hasta 30 px con descripciones largas;<br>• pestañas de Configuración;<br>• «Pre-Factura», Contado/Crédito y Blanquear del taller;<br>• pestañas y botones de fila de Devoluciones;<br>• `/cambiar-clave`: «Cerrar sesión» y «Guardar clave» como `.btn`, con margen y safe-area;<br>• prefactura: «Ver todas», «Historial» y los disparadores de hoja (`.searchable-select-trigger`/`.ss-main`, que la prefactura forzaba a 36);<br>• Pedido y Cotización: «Historial», «Abrir cotización» y «Anular»;<br>• ítems del menú de cuenta a 48.<br>**Verificado a 390×844:** 0 controles < 44 px en Configuración general (antes 674), Reportes, Pedido, Cotización, `/cambiar-clave`, Ajustes, Transacciones, Bancos, Prefactura, Taller, Devoluciones, Clientes, Marcas, Ciudades y Modelos. | `components/ui/EntityPage.tsx`, `modules/catalogos/{ui,ConfiguracionGeneralPage}.tsx`, `Views/facturas/FacturaView.tsx`, `Views/devoluciones/SalesReturnsView.tsx`, `modules/security/ChangePasswordPage.tsx`, `Views/{ModelosView,TiposAnulacionView,MarcasVehiculosView,SuplidoresView,VehiculosView}.tsx`, `Views/colores/Index.tsx`, `Views/PreFacturaView.tsx`, `Views/pedidos/PedidoView.tsx`, `Views/cotizaciones/CotizacionView.tsx`, `components/Navigation/UserMenu.tsx`, `index.css` |

**Validación:**
- `npm run build`: OK; `dotnet build` con 0 warnings y 0 errores.
- `npm run test`: .NET 965 pasan y 10 omitidas; Vitest 58 archivos y 521 pruebas, todas pasan.
- `npm run lint:web`: 0 errores y los mismos 95 avisos de antes, ninguno en archivos nuevos.
- La API se detuvo para el build y se relanzó con el mismo comando: dotnet PID 34396 y DukeERP.Api PID 30200. Scalar responde 200.
- El servidor Vite de `:5173` no respondía (*ERR_CONNECTION_REFUSED*) a mitad de la ronda, sin que se hubiera tocado. Se relanzó con `npm run web:run` y quedó escuchando en `0.0.0.0:5173`.

**Para revalidar:**
- 390×844 táctil: el escenario Offline de QA-UI-031 en `/transacciones` y `/caja-chica`, y las pantallas de la tabla.
- 1440×900 o 1920×889 con ratón: que los tamaños de escritorio no hayan cambiado.

## Revalidación QA ronda 2 (2026-11-06)

Solo se observó, igual que en las rondas anteriores: no se guardó, procesó ni anuló nada, no se ejecutó SQL y no se tocó el código. Las únicas líneas de producto (27) que se agregaron fueron en memoria. Vite respondió 200 en `:5173` y la API 200 en `:5030/scalar/v1`. Sesión CW36 en Chrome con CDP.

Cobertura:

| Viewport | Qué se probó |
|---|---|
| 390×844 táctil | Escenarios de Offline, pantallas de la tabla y **barrido final de las 73 rutas** |
| 820×1180 táctil | Barrido de 28 rutas |
| Escritorio con ratón a 1920×889 | 8 pantallas. La ventana sigue maximizada, así que no se puede fijar 1440×900 |

Evidencia nueva: `s01-offline-chunk-en-shell.jpeg` y `s03-overview-escritorio.jpeg`. La captura `s02` falló por tiempo de espera de la herramienta.

### Barridos finales

| Métrica | 390×844 (73 rutas) | 820×1180 (28 rutas) |
|---|---|---|
| Inputs < 16 px | **0** | **0** |
| Desborde del documento o de `<main>` | **0** | **0** |
| `h1` | 73 de 73 | 28 de 28 |
| Consola | 0 errores | 0 errores |
| Respuestas 4xx/5xx | 0 | 0 |
| Controles < 44 px | **25 de 2033** (antes 853), sin contar radios ni checks dentro de etiquetas de 44 px | 22 de 1463 |
| Respuestas lentas | `/api/invoices` 8,9 s; `/api/sales-returns/invoices` 7,4 s | 10,0 s y 9,8 s |

Detalle de los 25 controles < 44 px a 390, con su archivo:
- `Views/VehiculosView.tsx`: pestañas de Vehículos a 40 px (7).
- `modules/usuariosSistema`: filtros de Usuarios del sistema a 40 px (5).
- `Views/Bancos/BanksFeatureView.tsx`: Anterior/Siguiente de Cheques y Conciliación a 42 px (4).
- `Views/CajaChicaView.tsx`: pestañas «Gastos menores»/«Reposiciones» de Caja chica a 38 px (2).
- `Views/PreFacturaView.tsx`: «Limpiar» de la prefactura a 38 px.
- `modules/invoices/GeneralInvoicePage.tsx`: «Facturas emitidas» de Factura general a 40 px.
- `Views/Bancos/BankRegisters.tsx:199`: «Nuevo registro» de Movimientos bancarios a 40 px.
- `/plataforma`: «Actualizar» a 38 px.
- `/estado`: «Reintentar» a 38 px.
- Checkbox suelto de 20×20, sin etiqueta tocable de 44 px, en `Views/cotizaciones/CotizacionView.tsx:519` («imprimir al guardar») y `Views/SuplidoresView.tsx:132`.

### Veredictos de la ronda 2

| ID | Veredicto | Evidencia |
|---|---|---|
| QA-UI-031 | Verificado | Con Offline y navegando a `/transacciones` y `/caja-chica`, el shell se mantiene: cabecera «Transacciones»/«Caja chica» y aviso «No se pudo cargar la pantalla. No hay conexión…». «Recargar» queda deshabilitado e «Ir al inicio» mide 44 px (s01). Al volver la red, «Recargar» se habilita y recupera `/transacciones` con 10 filas. Ver la nueva QA-UI-039, que es otro caso. |
| QA-UI-032 | Verificado | `/inventario/ajustes`: `main.scrollWidth` 390, `ActionBar` con `bottom` 844 y 0 controles < 44 px. |
| QA-UI-033 | Verificado | Segmentado 3+2 de 103×44 («Personalizado» 209×44). Empleados es una hoja a pantalla completa (390×844) con buscador y 57 opciones. KPI 2×2 (173 px) en «RD$0.00». Sin `<select>` nativo, sin desborde y 0 controles < 44 px. En escritorio, la tarjeta de filtros y las KPI tienen estilo (s03). |
| QA-UI-034 | Verificado con salvedad | Con «GARCIA»: Plantilla, Clientes con balance y Listado responden 200 (889 registros), sin 503. Tiempos de red de `customer-cards`: **24,6 s la primera llamada en frío** y 1,6 s después. `customer-directory`: 1,3 s. La lentitud en frío sigue dentro de QA-UI-001. |
| QA-UI-035 | Verificado | KPI completas («RD$262,901,485.93»), sin truncar. Buscador de 324 px a todo el ancho. 0 apariciones de «01/01/1900» o «01/01/2098». |
| QA-UI-036 | Verificado | Entrando directo a `/bancos/tarjetas`, la pestaña activa queda en x 216–324, dentro de la vista. La cabecera toma el `h1` («Tarjetas», «Cheques emitidos», «Conciliación bancaria»). «Nueva Tarjeta» con margen (borde 357 frente a 374 de la tarjeta). «Todas las cuentas» es `SearchableSelect` de 44 px. Solo quedan nativos Fecha/Descendente/Todos, que no son relacionales. Anterior/Siguiente a 42 px (ver arriba). |
| QA-UI-037 | Verificado | Pedido y Cotización abiertos con Offline: `ErrorNotice` bajo Cliente, «No se pudo conectar con el servidor… Reintentar» (44 px). Sin red no hay código de seguimiento, como corresponde. Al volver la red, Reintentar recupera el selector de clientes. |
| QA-UI-038 | Parcial (deliberado) | El código de la pantalla es visible a los 460 ms. «27» + Enter completa la descripción a los 535 ms, antes de que empiece el catálogo. Las 8 páginas de 500 empiezan a los 1,5 s y terminan a los ~3,6 s. La descarga total sigue. |
| QA-UI-011 | Parcial | 25 controles < 44 px en 73 rutas (detalle arriba); antes 853. Configuración general, Ciudades, Factura de taller, Devoluciones y `/cambiar-clave`: **0**. |
| Escritorio | Sin regresiones | A 1920×889 con ratón:<br>• Clientes en tabla, con «Nuevo cliente» a 40 y acciones de fila a 36;<br>• sin cabecera móvil y con el menú de cuenta arriba a la derecha (211×44);<br>• Ciudades y Configuración con botones de 40;<br>• taller, devoluciones, pedido y cheques con los tamaños de antes;<br>• atajos F visibles con ratón (Pedido 3, Taller 1);<br>• sin scroll lateral. |

### Defectos nuevos

#### QA-UI-039 · Alta · Error funcional · todo el shell (probado en `/inventario/prefactura`) · todos (crítico en móvil)
- **Pasos:**
  1. Prefactura con una línea (producto 27, sin guardar).
  2. Cortar la red (Offline).
  3. Pasados más de 15 s, volver a la pestaña (`focus`/`visibilitychange`). También ocurre sin hacer nada: el intervalo de revalidación es de 60 s.
- **Esperado:** la sesión no se da por perdida por un fallo de red. Se mantiene el shell con lo escrito y se avisa «Sin conexión», con reintento.
- **Obtenido:**
  - Toda la app se reemplaza por la pantalla a pantalla completa «No se pudo verificar la sesión. No se pudo conectar con el servidor… Reintentar». Desaparece `<main>`, con la prefactura en curso.
  - Al volver la red y pulsar Reintentar, la prefactura vuelve **vacía**: 0 líneas, **se perdió lo capturado**.
  - En otro intento, Reintentar recargó la página entera.
- **Causa:** `store/useAppStore.ts:63`. Ante cualquier error que no sea 401, `validarSesion` hace `set({ sesion: null, errorSesion: … })`. Con eso, `SessionGuard` (`modules/security/SessionGuard.tsx:86-87`) deja de renderizar `<Outlet/>`.
- **Corrección sugerida:** en errores de red, 5xx y tiempos de espera, conservar la sesión previa y mostrar un aviso no bloqueante. Limpiar solo ante 401 o sesión inválida.

### Estado final consolidado (QA-UI-001 a 038)

| Estado | IDs |
|---|---|
| **Verificado** (29) | 002 (por código), 005, 006, 007, 008, 009, 010, 012 (metas y código), 014, 015, 016, 017, 018, 019, 020, 021, 022 (código), 023, 024, 025, 027, 028, 029, 030, 031, 032, 033, 035, 036, 037 |
| **Verificado con salvedad** (1) | 034: sin 503, pero 24,6 s en frío; se sigue dentro de 001 |
| **Parcial** (7) | 001: lentitud en frío de `/api/invoices` (8–23 s), `sales-returns/invoices` (7–10 s) y `customer-cards` (24,6 s); sin índices por la regla de estructura<br>003: los stores de listados no muestran `traceId`<br>004: contexto fijo, por decisión del propietario<br>011: 25 controles < 44 px<br>013: sin navegación inferior<br>026: dos 401 en la consola del login<br>038: el catálogo se sigue descargando completo, aunque diferido |
| **Falla** | Ninguno |
| **No verificable aquí** | Escrituras y doble envío con la `ActionBar` (sin autorización de escritura); safe-area, zoom y teclado en iOS real; 1440×900 exacto (ventana maximizada); 002 en vivo (no hubo 500) |

**Abierto tras la ronda 2:** QA-UI-039 (Alta, nuevo) y los parciales 001, 003, 004, 011, 013, 026 y 038.

## Correcciones ronda 3 (desarrollo, 2026-11-06)

Mismas reglas que en las rondas anteriores: sin cambios de BD, sin escrituras, nada a la DGII y sin commit. No se usó `git stash` ni ningún comando git que mueva el árbol. No se tocó el backend y la API sigue en el PID 30200. Las rutas son relativas a `src/Presentation/Web/src`.

| ID | Estado | Qué se cambió | Archivos |
|---|---|---|---|
| QA-UI-039 | Corregido (el 401 queda como aviso) | **Fallo transitorio con sesión activa** (red caída, 5xx o tiempo de espera al revalidar):<br>• la sesión y el árbol se conservan; no se llama a `clearData` ni a `resetBusinessStores`;<br>• `avisoSesion` registra el error, el intento y la hora del próximo reintento;<br>• el reintento es automático con espera creciente (5, 10, 20, 40 s y luego cada 60 s), y también al volver `online` o con «Reintentar ahora»;<br>• `SessionNotice` muestra un aviso no bloqueante en el shell: «El servidor no responde / Sin conexión. Lo que estás capturando se conserva…».<br>**Arranque sin sesión verificada:** sigue cerrándose de forma segura, con la pantalla «No se pudo verificar la sesión», porque no hay nada que conservar.<br>**401 real:** limpia la sesión y los datos de negocio, como antes; esa regla de seguridad tiene su propia prueba. Ahora el login lo explica: «Tu sesión terminó (expiró o se cerró en otro dispositivo)…». No se mantiene montado el formulario tras un 401, porque eso exige conservar datos de negocio de una sesión inválida. Queda como **pendiente del propietario** si se quiere.<br>**Pruebas nuevas en `session.test.ts`:**<br>• conserva la sesión y reintenta ante 503, 500, red caída y tiempo de espera, sin limpiar stores;<br>• el reintento recupera la sesión y quita el aviso;<br>• la espera crece y un 401 en el reintento cierra con `motivoCierre='expirada'`;<br>• el tope de la espera;<br>• la prueba «fails closed» ahora cubre solo el arranque.<br>**Verificado a 820×1180:** prefactura con una línea → Offline → foco a los 16 s → aviso, pantalla y líneas intactas → red restaurada → el aviso desaparece solo. | `store/useAppStore.ts`, `modules/security/SessionNotice.tsx` (nuevo), `modules/security/session.test.ts`, `Layouts/MainLayout.tsx`, `Views/usuarios/pages/LoginPage.tsx` |
| QA-UI-011 (resto) | Corregido | A 44 px en táctil, sin cambios con ratón:<br>• pestañas de Vehículos;<br>• filtros de Usuarios del sistema;<br>• Anterior/Siguiente de Cheques/Conciliación;<br>• pestañas de Caja chica;<br>• «Limpiar» de Prefactura;<br>• «Facturas emitidas» de Factura general;<br>• «Nuevo registro» de Movimientos bancarios;<br>• «Actualizar» de `/plataforma` y «Reintentar» de `/estado`;<br>• etiqueta del checkbox «Imprimir al procesar» de Cotización y «Incluir inactivos» de Suplidores (el `label` ya envolvía el checkbox; ahora mide 44).<br>**Verificado a 390×844:** 0 controles < 44 px en esas 12 rutas. | `Views/VehiculosView.tsx`, `modules/usuariosSistema/UsuariosSistemaPage.tsx`, `Views/Bancos/{BanksFeatureView,BankRegisters}.tsx`, `Views/CajaChicaView.tsx`, `Views/PreFacturaView.tsx`, `modules/invoices/GeneralInvoicePage.tsx`, `Views/plataforma/pages/PlataformaPage.tsx`, `Views/technical/TechnicalStatusPage.tsx`, `Views/cotizaciones/CotizacionView.tsx`, `Views/SuplidoresView.tsx` |
| QA-UI-003 (resto) | Corregido | Los 14 stores de listados guardan, además del texto `error` (sin cambiar su tipo), la causa del fallo de carga en `errorDetalle`, emparejada con ese texto (`store/errorCarga.ts`). El aviso del listado pasa `errorParaAviso(error, errorDetalle)` a `ErrorNotice`: muestra traceId y Reintentar mientras el texto sea el de la carga, y solo el texto nuevo si otra acción lo cambió.<br>**Cubre:** clientes, productos, transacciones, suplidores, departamentos, marcas, unidades, modelos, marcas de vehículos, colores, tipos de anulación y las 3 tarjetas de Vehículos (ahora con Reintentar).<br>**Prueba nueva:** `store/errorCarga.test.ts`.<br>**Verificado en Unidades:** sin conexión aparece «No se pudo conectar con el servidor…» con Reintentar.<br>**Límite:** si el listado ya tiene datos y falla una recarga, algunas vistas (Clientes) siguen mostrando los datos anteriores sin aviso, como antes de esta ronda. | `store/errorCarga.ts` (nuevo), `store/errorCarga.test.ts` (nuevo), 14 `store/use*Store.ts`, `Views/clientes/ViewClientTable.tsx`, `Views/{InventoryView,OrdenesView,SuplidoresView,DepartmentsView,MarcasView,UnitView,ModelosView,MarcasVehiculosView,TiposAnulacionView,VehiculosView}.tsx`, `Views/colores/Index.tsx` |
| Regresión encontrada y corregida | Corregido | Al agregar `store/errorCarga.test.ts`, la app quedaba **en blanco** en el navegador («Cannot read properties of undefined (reading 'config')»). `resetStores.ts` importa `store/*.ts` con `import.meta.glob` y arrastraba la prueba, y con ella vitest. El glob ahora excluye `**/*.test.ts`. Verificado: la app arranca y el bundle de `dist` no contiene código de pruebas. | `modules/security/resetStores.ts` |

**Validación:**
- `npm run build`: OK; `dotnet build` con 0 warnings y 0 errores.
- `npm run test`: .NET 965 pasan y 10 omitidas; Vitest 59 archivos y 531 pruebas, todas pasan (antes 58 y 521).
- `npm run lint:web`: 0 errores y los mismos 95 avisos existentes.
- API sin reiniciar (no hubo cambios de backend): Scalar responde 200. Vite sigue en `:5173` y responde 200.

**Para revalidar:**
- **039:** el escenario de QA, con el corte de red y la revalidación periódica de 60 s.
- **401 en vivo:** cerrar la sesión desde otro navegador y comprobar el mensaje del login.
- **003:** con un 5xx real, el traceId en los listados.

## Revalidación QA ronda 3 (2026-11-06)

Mismas reglas que en las rondas anteriores: solo observación, sin escrituras, sin SQL y sin tocar código. Lo único capturado fueron una línea (producto 27) y una cabecera de prefactura en memoria (KMS 12345, Fosa 3 y comentario `QA-DUKEERP-20261106 prueba sin guardar`); nunca se guardaron. Se inició y cerró sesión en un contexto aislado del navegador. Sesión CW36.

Cobertura:

| Viewport | Qué se probó |
|---|---|
| 390×844 táctil | Escenarios de sesión y de Offline, 12 rutas del 011 y **barrido de las 73 rutas** |
| 820×1180 táctil | Escenario 039 y **barrido de 28 rutas** |
| Escritorio con ratón a 1920×889 | 8 pantallas |

Evidencia: `t02-aviso-sesion-offline.jpeg`. Las demás capturas fallaron por tiempo de espera de la herramienta; los datos quedan en este texto.

### Barridos finales

| Métrica | 390×844 (73 rutas) | 820×1180 (28 rutas) |
|---|---|---|
| Inputs < 16 px | **0** | **0** |
| Controles < 44 px | **0 de 2034** (antes 25) | **0 de 1463** (antes 22) |
| Desborde del documento o de `<main>` | 0 | 0 |
| `h1` | 73 de 73 | 28 de 28 |
| Errores de consola | 0 | 0 |
| Respuestas 4xx/5xx | 0 | 0 |
| Respuestas lentas | `/api/invoices` 7,8 s | — |

**Escritorio (1920×889, ratón):** sin regresiones.
- Botones con los tamaños de escritorio de siempre (32/36/40), sin aplicar los 44 px táctiles.
- Clientes en tabla.
- Sin cabecera móvil.
- Menú de cuenta de 211×44.
- 0 errores de consola.

### Veredictos de la ronda 3

| ID | Veredicto | Evidencia |
|---|---|---|
| Arranque en frío | Verificado | Recarga sin caché en `/inventario/prefactura`: «Cargando…» → shell con «Cargando pantalla...» (1,06 s) → contenido (1,77 s). Sin pantalla en blanco y sin errores de consola. |
| QA-UI-039 (a) foco tras 16 s sin red | Verificado | A 390 y 820: aparece el aviso amarillo «El servidor no responde. Lo que estás capturando se conserva…». La línea y la cabecera se conservan (KMS, Fosa, comentario). Al volver la red, el aviso desaparece solo: en 0,46 s a 390 y de inmediato con el evento `online` a 820. |
| QA-UI-039 (b) revalidación periódica | Verificado | Sin red y sin tocar nada, el aviso apareció a los **30 s**. Datos intactos. |
| QA-UI-039 «Reintentar ahora» | Verificado | Sin red, el reintento falla y la espera crece («Reintento automático en 58 s»); la pantalla se mantiene. Botón de 154×44. Ver la nueva QA-UI-040. |
| 401 real | Verificado (por diseño) | Al cerrar sesión desde otro contexto, la sesión de esta pestaña también queda invalidada (`/api/users/session` responde 401): el cierre revoca las sesiones del usuario. En la siguiente revalidación, la app pasa al login con «Tu sesión terminó (expiró o se cerró en otro dispositivo)…». **Lo capturado se pierde**: la prefactura vuelve con 0 líneas tras entrar de nuevo. Queda como *pendiente del propietario*. |
| QA-UI-003 | **Parcial** | Con Offline, después de cargar las pantallas: Productos, Transacciones, Suplidores, Unidades y las pestañas de Vehículos muestran `ErrorNotice` «No se pudo conectar con el servidor…» con Reintentar de 44 px. Sin red no hay traceId, como corresponde; con un 5xx real no se pudo verificar porque no hubo ninguno. **Clientes** sigue mostrando las 10 filas anteriores **sin ningún aviso**, que es el límite declarado. Vehículos repite el aviso (QA-UI-041). |
| QA-UI-011 | Verificado | 0 controles < 44 px en las 12 rutas pedidas y en las 73 rutas a 390 y las 28 a 820. |

### Defectos nuevos

#### QA-UI-040 · Media · Diseño móvil y tablet · aviso de sesión (`SessionNotice`) · 390×844 y 820×1180
- **Pasos:** prefactura con una línea, desplazar `<main>` hasta las líneas (`scrollTop` ≈ 790), cortar la red y volver a la pestaña después de 15 s.
- **Esperado:** un aviso visible sin desplazarse (fijo bajo la cabecera o como *toast*), con el texto según la causa («Sin conexión» si `navigator.onLine === false`).
- **Obtenido:**
  - El aviso se inserta como bloque estático al **principio del contenido desplazable**, en top = −716 px, **fuera de la vista**. El usuario no lo ve y tampoco ve «Reintentar ahora» mientras captura más abajo.
  - Con `navigator.onLine === false` dice «El servidor no responde» en lugar de «Sin conexión».
  - Al aparecer o desaparecer empuja todo el contenido unos 138 px.
- **Archivos:** `modules/security/SessionNotice.tsx` y `Layouts/MainLayout.tsx` (ubicación dentro de `<main>`).

#### QA-UI-041 · Baja · Error funcional · `/vehiculos` · todos
- **Pasos:** abrir Vehículos sin red, con la pantalla ya cargada antes, y volver a la red. Pulsar Reintentar.
- **Obtenido:**
  - Se ven **dos avisos de error**: el `ErrorNotice` con Reintentar de la pestaña, y otro rojo **sin Reintentar** («No se pudo conectar…») para el catálogo del formulario (`catalogError`).
  - Tras Reintentar, la tabla carga sus 10 filas, pero el segundo aviso **sigue visible** porque nada lo vuelve a pedir.
- **Archivo:** `Views/VehiculosView.tsx:93` (`catalogError` como `<p role="alert">`). Pasarlo a `ErrorNotice` con reintento, o volver a pedirlo junto con el de la pestaña.

### Estado final consolidado (QA-UI-001 a 041)

| Estado | IDs |
|---|---|
| **Verificado** (34) | 002 (código), 005, 006, 007, 008, 009, 010, 011, 012 (metas y código), 014, 015, 016, 017, 018, 019, 020, 021, 022 (código), 023, 024, 025, 027, 028, 029, 030, 031, 032, 033, 035, 036, 037, 039 |
| **Verificado con salvedad** (1) | 034: sin 503, pero `customer-cards` tarda 24,6 s en frío; se sigue dentro de 001 |
| **Parcial** (6) | 001: lentitud en frío de `/api/invoices` (7–23 s), `sales-returns/invoices` y `customer-cards`; los índices quedan fuera por la regla de estructura<br>003: Clientes con datos viejos y sin aviso ante un fallo; traceId con 5xx sin verificar<br>004: contexto fijo por decisión<br>013: sin navegación inferior<br>026: dos 401 en la consola del login<br>038: el catálogo completo se sigue descargando, aunque diferido |
| **Abiertos nuevos** (2) | 040 (Media), 041 (Baja) |
| **Falla** | Ninguno |
| **No verificable aquí** | Escrituras y doble envío con la `ActionBar` (sin autorización de escritura); safe-area, zoom y teclado en iOS real; 1440×900 exacto (ventana maximizada); 002 en vivo y traceId de 003 (no hubo 5xx) |

**Decisión pendiente del propietario:** cerrar sesión en un dispositivo invalida las demás sesiones de CW36. Esa pestaña pierde lo que estaba capturando sin guardar al volver al login. ¿Se acepta, o se conserva el borrador local tras un 401?

## Correcciones ronda 4 (desarrollo, 2026-11-06)

Mismas reglas que en las rondas anteriores: sin BD, sin escrituras, nada a la DGII y sin commit. No se usó `git stash` ni ningún comando git que mueva el árbol. No se tocó el backend y la API sigue en el PID 30200. Las rutas son relativas a `src/Presentation/Web/src`.

| ID | Estado | Qué se cambió | Archivos |
|---|---|---|---|
| QA-UI-040 | Corregido | `SessionNotice` va superpuesto (`absolute`) en la columna de contenido, que no se desplaza; el que se desplaza es `<main>`. En móvil queda bajo la cabecera, con safe-area (`top: env(safe-area-inset-top) + 64 px`); en escritorio, a 12 px del borde. No ocupa lugar en el flujo, así que no mueve el layout al aparecer ni al desaparecer. «Reintentar ahora» es siempre visible y mide 44 px. El texto se elige con `navigator.onLine`, que se relee cada segundo, y el tipo de error: «Sin conexión» / «No se pudo conectar con el servidor» / «El servidor no responde». **Verificado a 390×844** al final de Pedido (`scrollTop` 1037): aviso en top 64–186, «Sin conexión.», desplazamiento del `h1` 0 px, scroll conservado, y el aviso desaparece al volver la red. | `modules/security/SessionNotice.tsx`, `Layouts/MainLayout.tsx` (`app-content relative`), `index.css` (`.session-notice`) |
| QA-UI-041 | Corregido | Los catálogos de Vehículos (marcas, modelos, colores, clientes) se cargan con `fetchVehicleCatalogs` y se pueden reintentar: `ErrorNotice` con Reintentar, reintento automático al volver `online` y cuando la tabla de vehículos se recupera. El aviso se limpia al tener éxito. Si la tabla también falla se ve **un solo aviso**, el de la tabla, y su Reintentar recupera también los catálogos. **Verificado:** sin red, 1 aviso; con red y Reintentar, 0 avisos y se vuelven a pedir marcas y colores. | `Views/VehiculosView.tsx` |
| QA-UI-003 (Clientes) | Corregido | Si falla una recarga con datos ya cargados, se conservan las filas y arriba aparece un `ErrorNotice` no destructivo: «No se pudo actualizar el listado; se muestran los últimos datos cargados.», con la causa (y traceId si lo hay) y Reintentar. Solo sale para el error de la carga; los de crear o eliminar los sigue mostrando su diálogo. `ErrorNotice` acepta un `title` opcional. **Verificado:** sin red, «Página siguiente» → aviso + 10 filas anteriores; Reintentar con red → aviso fuera. | `Views/clientes/ViewClientTable.tsx`, `components/ui/StatusViews.tsx` |

**Validación:**
- `npm run build`: OK; `dotnet build` con 0 warnings y 0 errores.
- `npm run test`: .NET 965 pasan y 10 omitidas; Vitest 59 archivos y 531 pruebas, todas pasan.
- `npm run lint:web`: 0 errores y los mismos 95 avisos, ninguno en archivos de esta ronda.
- Scalar responde 200 y Vite sigue en `:5173` con 200.

**Para revalidar:**
- **040:** en 390×844 y en escritorio, con la página desplazada hasta abajo.
- **041:** en `/vehiculos` sin red (entrando con el chunk ya cargado), y luego Reintentar con red.
- **003:** en `/clientes`, una recarga fallida con datos (cambiar de página sin red).

## Revalidación QA ronda 4 (2026-11-06)

Mismas reglas que en las rondas anteriores: solo observación, sin escrituras, sin SQL y sin tocar código. Se abrió el formulario «Nuevo vehículo» y se canceló sin crear nada. Cada pantalla se cargó con red antes de cortarla. Sesión CW36.

Cobertura:

| Viewport | Qué se probó |
|---|---|
| 390×844 táctil | 040, 041, 003 (Clientes) y **barrido de las 73 rutas** |
| Escritorio con ratón a 1920×889 | 040 |

Evidencia: `u01-aviso-sin-conexion-pedido-390.jpeg` y `u02-aviso-sin-conexion-escritorio.jpeg`.

### Barrido de las 73 rutas (390×844)

| Métrica | Resultado |
|---|---|
| Inputs < 16 px | **0** |
| Controles < 44 px | **0 de 2021** |
| Desborde del documento o de `<main>` | **0** |
| Respuestas 4xx/5xx | **0** |
| Errores de consola durante el barrido | **0**. Los que aparecen en la sesión son de las pruebas Offline intencionales: `ERR_INTERNET_DISCONNECTED` y el `console.error` «Error al cargar clientes». |
| `h1` | 73 de 73. En el barrido, `/reportes/overview` midió sin `h1` porque el chunk tardó 2,9 s; al repetir sí lo tiene. |
| Respuestas lentas | `/api/invoices` 14,2 s (dentro de 001) |
| Petición abortada | `obtener-items?page=1&pageSize=500` de la prefactura, cancelada al salir de la pantalla. Es el comportamiento esperado. |

### Veredictos de la ronda 4

| ID | Veredicto | Evidencia |
|---|---|---|
| QA-UI-040 (390×844) | Verificado | Al final de Pedido (`scrollTop` 1037), sin red, con foco a los 16,5 s:<br>• aviso `absolute` en top 64–186, bajo la cabecera (que termina en 56);<br>• texto «Sin conexión. Lo capturado se conserva…»;<br>• «Reintentar ahora» de 154×44, visible;<br>• desplazamiento del contenido **0 px** (`scrollTop` y la posición de «Productos» iguales antes y después).<br>Con la red de vuelta desaparece en 0,73 s y el scroll se conserva (u01). |
| QA-UI-040 (escritorio) | Verificado | En la prefactura desplazada (`scrollTop` 185): aviso flotante centrado a 12 px del borde («Sin conexión…», botón de 154×34) y desplazamiento 0 px. Con `<main>` arriba no tapa el menú de cuenta: en el centro del menú se encuentra el propio menú. Desaparece en 0,54 s al volver la red (u02). |
| QA-UI-041 | Verificado | Entrando a `/vehiculos` con el chunk cargado y sin red: **un solo aviso**, con Reintentar. Con red, Reintentar deja **0 avisos** y vuelve a pedir `vehiculos`, `marcas-vehiculos`, `modelos`, `colores` y `customers`. Los selectores del formulario «Nuevo» tienen datos: Marca 101 opciones, Modelo 17, Color 52, Cliente 101. Detalle menor: tras reconectar, el catálogo de modelos (15 páginas) se pide **dos veces**, por el evento `online` y por Reintentar. |
| QA-UI-003 (Clientes) | Verificado | Con la página 1 cargada, sin red y pulsando «Página siguiente»: arriba sale «No se pudo actualizar el listado; se muestran los últimos datos cargados. No se pudo conectar…», con Reintentar de 44 px, y se conservan las 10 filas. Con red, Reintentar carga la página 2 («J & J SEGURIDAD…») y deja 0 avisos. Ver la nueva QA-UI-042. |

### Defectos nuevos

#### QA-UI-042 · Media · Error funcional y diseño móvil · `/clientes` · 390×844 (aplica a todos)
- **Pasos:** cargar Clientes (página 1), bajar hasta el paginador, cortar la red y pulsar «Página siguiente».
- **Esperado:** el contador sigue en «Página 1» mientras no lleguen los datos nuevos, y el aviso se ve donde está el usuario.
- **Obtenido:**
  - El paginador dice **«Página 2 de 4976»** pero las filas son las de la página 1 («CLIENTE DE CONTADO .»). El estado es incoherente: puede hacer creer que esos son los clientes de la página 2.
  - El aviso se coloca arriba del listado, en top 361, y el usuario está en `scrollTop` 3027: queda **2666 px fuera de la vista**. Desde el paginador no se ve que algo falló.
- **Archivos:**
  - `Views/CustomerView.tsx:16-24`: `page` cambia antes de que la carga tenga éxito. Conviene revertirla si falla, o mostrar la página de los datos cargados.
  - `Views/clientes/ViewClientTable.tsx`: ubicación del aviso. Repetirlo junto al paginador o enviar el foco al aviso.

### Estado final consolidado (QA-UI-001 a 042)

| Estado | IDs |
|---|---|
| **Verificado** (37) | 002 (código), 003, 005, 006, 007, 008, 009, 010, 011, 012 (metas y código), 014, 015, 016, 017, 018, 019, 020, 021, 022 (código), 023, 024, 025, 027, 028, 029, 030, 031, 032, 033, 035, 036, 037, 039, 040, 041 |
| **Verificado con salvedad** (1) | 034: sin 503, pero `customer-cards` tarda unos 25 s en frío; se sigue dentro de 001 |
| **Parcial** (5) | 001: lentitud en frío de `/api/invoices` (7–23 s; 14,2 s en esta ronda), `sales-returns/invoices` y `customer-cards`; los índices quedan fuera por la regla de estructura<br>004: contexto fijo por decisión del propietario<br>013: sin navegación inferior<br>026: dos 401 en la consola del login<br>038: el catálogo completo de la prefactura se descarga en diferido |
| **Abierto nuevo** (1) | 042 (Media) |
| **Falla** | Ninguno |
| **No verificable aquí** | Escrituras y doble envío con la `ActionBar` (sin autorización de escritura); safe-area, zoom y teclado en iOS real; 1440×900 exacto (ventana maximizada); 002 en vivo y traceId con 5xx (no hubo ninguno) |

**Decisión pendiente del propietario (de la ronda 3):** cerrar sesión en un dispositivo invalida las demás sesiones de CW36, y esas pestañas pierden lo capturado sin guardar.

**Observación sin número:** el formulario «Nuevo vehículo» abre con la primera marca, el primer modelo, el primer color y el primer cliente ya seleccionados (ACURA / DRX / 360T / CLIENTE DE CONTADO), no con «Selecciona…». Es el comportamiento de `HEAD` (`openCreate` usa `marcas[0]`, etc.) y no es una regresión, pero facilita crear vehículos con datos equivocados. Además, la etiqueta «Cámbios cada» con tilde errónea sigue en ese formulario (`Views/VehiculosView.tsx`), lo que deja incompleto el arreglo de 028.

## Correcciones ronda 5 (desarrollo, 2026-11-06)

Mismas reglas que en las rondas anteriores: sin BD, sin escrituras, nada a la DGII y sin commit. No se usó `git stash` ni ningún comando git que mueva el árbol. El formulario de vehículo se probó solo con datos incompletos: la validación local lo frena, así que no hubo ninguna petición, y luego se canceló. Las rutas son relativas a `src/Presentation/Web/src`.

| ID | Estado | Qué se cambió | Archivos |
|---|---|---|---|
| QA-UI-042 | Corregido | **Paginador:** muestra la página que cargó bien (`clientes.page`), no la pedida. Si falla el paso a otra página no se adelanta a las filas, y Reintentar vuelve a pedir la página que falló.<br>**Aviso de recarga fallida:** «No se pudo actualizar el listado; se siguen mostrando los datos de la página N.», con la causa y Reintentar. Pasa del tope de la tabla al pie, junto al paginador, y al aparecer se desplaza a la vista (`scrollIntoView({ block: "nearest" })`).<br>**Verificado a 390×844:** página 1 cargada → sin red → «Página siguiente» → contador «Página 1 de 4976», 10 filas anteriores, aviso en top 662–844 con Reintentar visible → con red, Reintentar → «Página 2 de 4976» y 0 avisos. | `Views/CustomerView.tsx`, `Views/clientes/ViewClientTable.tsx` (`ViewClientTableReloadNotice`) |
| Vehículos · «Nuevo vehículo» vacío | Corregido | El alta abre con «Selecciona una marca / primero una marca / un color / un cliente» en lugar de ACURA / DRX / 360T / CLIENTE DE CONTADO. Antes de enviar se valida que estén elegidos, con el mensaje «Selecciona la marca, el modelo, el color y el cliente.». El contrato de la API no cambió. **Verificado:** abre vacío y, con solo la placa, la validación frena el envío sin ninguna petición. | `Views/VehiculosView.tsx` |
| «Cámbios cada» | Corregido | La etiqueta del formulario de vehículo pasa a «Cambios cada». También se corrigieron las demás apariciones en `src/`:<br>• mensajes de error visibles de la API: `InvoiceErrors`, `PreInvoiceErrors`, `VehiculoErrors`;<br>• comentarios de Application, Infrastructure y la web;<br>• la etiqueta y los comentarios de la app móvil;<br>• un comentario de prueba.<br>No queda ninguna «Cámbio» en `src/` ni en `tests/`. | `Views/VehiculosView.tsx`, `modules/{invoices/invoiceApi,preInvoices/preInvoiceApi,vehicles/oilChangeSchedule}.ts`, `src/Application/.../{InvoiceErrors,InvoiceModels,OilChangeSchedule,PreInvoiceErrors,PreInvoiceModels,VehiculoErrors}.cs`, `src/Infrastructure/.../{InvoiceService,VehiculoQueries}.cs`, `src/Presentation/Mobile/src/{api/prefacturas.ts,app/prefactura/[numero].tsx,lib/cambioAceite.ts}`, `tests/.../OilChangeScheduleTests.cs` |
| Vehículos · catálogos pedidos dos veces | Corregido | Una sola carga de catálogos en curso: una referencia a la petición activa que comparten el evento `online`, la recuperación de la tabla y Reintentar. **Verificado:** al volver la red y pulsar Reintentar enseguida, `/api/modelos?page=1` se pidió 1 vez (antes 2) y quedaron 0 avisos. | `Views/VehiculosView.tsx` |

**Validación:**
- `npm run build`: OK; `dotnet build` con 0 warnings y 0 errores.
- `npm run test`: .NET 965 pasan y 10 omitidas; Vitest 59 archivos y 531 pruebas, todas pasan.
- `npm run lint:web`: 0 errores y los mismos 95 avisos.
- `tsc --noEmit` de la app móvil: sin errores.
- Por los mensajes de error del backend, la API se detuvo para el build y se relanzó con el mismo comando: dotnet PID 2828 y DukeERP.Api PID 7604. Scalar responde 200. Vite sigue en `:5173` con 200.

**Para revalidar:**
- **042:** en `/clientes` a 390×844, con datos cargados, «Página siguiente» sin red y luego Reintentar con red.
- **Vehículos:** «Nuevo vehículo» debe abrir vacío y exigir las cuatro selecciones. Guardar uno completo requiere autorización de escritura.
- **Mensajes:** «Cambios cada» en el formulario de vehículo y en los mensajes de error de la API.
- **Deduplicación:** Vehículos sin red → con red → Reintentar, y contar las peticiones de `/api/modelos`.

## Revalidación QA ronda 5 (2026-11-06) — cierre

Mismas reglas que en las rondas anteriores: solo observación, sin escrituras, sin SQL y sin tocar código. Vite (`:5173`) y Scalar (`:5030`) respondieron 200, y la sesión CW36 siguió válida tras el reinicio de la API. Cada pantalla se cargó con red antes de cortarla. Viewport: 390×844 táctil.

### Veredictos

| Punto | Veredicto | Evidencia |
|---|---|---|
| QA-UI-042 | Verificado | Con la página 1 cargada, sin red y pulsando «Página siguiente»:<br>• el contador sigue en **«Página 1 de 4976»** y se conservan las 10 filas de la página 1;<br>• aviso al pie, top 662–844, **dentro de la vista**: «No se pudo actualizar el listado; se siguen mostrando los datos de la página 1. No se pudo conectar…»;<br>• Reintentar de 116×44, visible.<br>Con red, Reintentar lleva a **«Página 2 de 4976»** («J & J SEGURIDAD…») y deja 0 avisos. |
| «Nuevo vehículo» vacío | Verificado | Al abrir: Marca «Selecciona una marca», Modelo «Selecciona primero una marca», Color «Selecciona un color» y Cliente «Selecciona un cliente», todos con valor vacío. Se canceló sin enviar. |
| «Nuevo vehículo»: validación sin petición | **No verificado** | Comprobarlo exige pulsar «Crear vehículo» con datos incompletos. La herramienta bloqueó esa acción por ser un envío de alta, y no se insistió por otra vía. Queda como pendiente de una sesión con autorización, o de revisión de código: el desarrollo lo da por verificado. |
| Tildes | Verificado | El formulario de vehículo dice «Cambios cada». Prefactura y factura de taller: «Cambios cada», sin «Cámbios» en el texto visible. Los mensajes de error de la API no se pudieron provocar sin escribir. |
| Deduplicación de catálogos | Verificado | En `/vehiculos`, con 1 aviso sin red; luego con red y Reintentar enseguida: `modelos?…page=1` se pidió **1 vez** y las 16 páginas de modelos una sola vez (antes unas 31). `marcas-vehiculos`, `colores`, `vehiculos` y `customers`: 1 vez cada uno. Quedaron 0 avisos. |

### Barrido final de las 73 rutas (390×844)

| Métrica | Resultado |
|---|---|
| Inputs < 16 px | 0 |
| Controles < 44 px | **0 de 2032** |
| Desborde del documento o de `<main>` | 0 |
| `h1` | 73 de 73 |
| Respuestas 4xx/5xx | 0 |
| Errores de consola en el barrido | 0. Los únicos de la sesión vienen de las pruebas sin conexión. |
| Respuestas lentas | `/api/invoices` 8,5 s (dentro de 001) |

Sin defectos nuevos ni regresiones en esta ronda.

### Estado final consolidado (QA-UI-001 a 042)

| Estado | IDs |
|---|---|
| **Verificado** (38) | 002 (código), 003, 005, 006, 007, 008, 009, 010, 011, 012 (metas y código), 014, 015, 016, 017, 018, 019, 020, 021, 022 (código), 023, 024, 025, 027, 028, 029, 030, 031, 032, 033, 035, 036, 037, 039, 040, 041, 042 |
| **Verificado con salvedad** (1) | 034: sin 503, pero `customer-cards` tarda unos 25 s en frío; se sigue dentro de 001 |
| **Parcial** (5) | 001: lentitud en frío de `/api/invoices` (7–23 s; 8,5 s en esta ronda), `sales-returns/invoices` y `customer-cards`; se resolvería con índices, que la regla de estructura no permite<br>004: sucursal y terminal fijas, por decisión del propietario<br>013: sin navegación inferior; en su lugar hay cajón con búsqueda y accesos rápidos<br>026: dos 401 en la consola del login; se exige cambiar el contrato de sesión<br>038: el catálogo de la prefactura se descarga completo, en diferido |
| **Falla** | Ninguna |
| **No verificable sin autorización o dispositivo** | Escrituras y doble envío con la `ActionBar`; validación de «Crear vehículo»; safe-area, zoom y teclado en iOS real; 1440×900 exacto (ventana maximizada); 002 y traceId ante un 5xx real (no hubo ninguno) |

**Decisiones pendientes del propietario:**
- Contexto operativo fijo (004).
- Navegación inferior (013).
- Cerrar sesión en un dispositivo invalida las demás sesiones de CW36, y la otra pestaña pierde lo no guardado.

**Veredicto de cierre:** la UI web queda **apta en móvil y tablet** en lo verificable por observación. No hay defectos abiertos de diseño ni funcionales en la interfaz. Lo que queda son 5 parciales asumidos: rendimiento del backend sin índices y decisiones del propietario. Para cerrar del todo falta una sesión con autorización de escritura, para la prevención de doble envío y las validaciones de alta, y una prueba en un iPhone o iPad real.
