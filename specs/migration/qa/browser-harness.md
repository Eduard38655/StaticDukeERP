# QA de navegador con API sintética

Este harness sirve exclusivamente el React/Vite actual y respuestas HTTP creadas en memoria. No inicia el backend ASP.NET ni carga su configuración, y no contiene cliente SQL ni upstream remoto. Ningún resultado demuestra persistencia real o paridad de procedimientos SQL.

Herramientas comprobadas: Chrome DevTools MCP `list_pages` respondió correctamente; expone emulación de viewport/touch, navegación, snapshots, capturas y evaluación JavaScript. Python global no tiene Playwright/Selenium/Pyppeteer y Playwright no es dependencia web; no se presupone su disponibilidad.

Iniciar desde la raíz: `node specs/migration/qa/mock-ui-server.mjs`. UI: `http://127.0.0.1:5199`; fixtures: `http://127.0.0.1:5198`. Vite fuerza ambos alias API al origen 5199 y las rutas API se resuelven sólo contra 5198. Una CSP restringe conexiones del navegador al origen de QA. Cualquier ruta de API no simulada devuelve 501: nunca se reenvía al API real.

Control sintético: `POST /__qa/configure` con JSON como `{ "permissions": "createOnly", "failSave": true, "delayMs": 1500, "reset": true }`. Valores de permisos: `all`, `createOnly`, `modifyOnly`, `consultOnly`, `none`. `emptyProducts` permite vacío, `authenticated` cambia la sesión simulada y `mustChangePassword` permite verificar el guard. `GET /__qa/state` devuelve el escenario, número de altas en memoria y registro de métodos/rutas. Estos controles sólo existen en el servidor QA y nunca en el producto.

## Rutas simuladas

- Sesión/CSRF: `/api/users/session`, `/api/users/csrf`, `/api/users/login`, `/api/users/logout`. Permisos forman parte de la respuesta de sesión; no hace falta endpoint separado.
- Clientes: `/api/customers/catalogs`, `/api/customers/obtener-customers`, `/api/customers/get-customer/{id}`, `/api/customers/lookup-rnc`, `/api/customers/insert-customer` (sólo mapa en memoria).
- Productos: `/api/inventario/obtener-items`, `/api/inventario/obtener-item/{id}`.
- Pedidos: `/api/sales-orders`, `/customers`, `/next-number`, `/formats`, `/{number}`, `/{number}/cancel`, `/{number}/print`.
- Cotizaciones: `/api/quotes`, `/next-number`, `/formats`, `/{number}`, `/{number}/cancel`, `/{number}/print`.
- Altas/cambios/anulaciones de documentos sólo cambian un `Map` en memoria del mock. Los totales de la respuesta sirven para interacción UI; su cálculo no es una validación independiente del backend.

Clientes, productos, números e identidades son sintéticos; dominios de correo usan `.invalid`. Documentos de ejemplo incluyen activo, procesado/facturado y anulado. No usar datos del legacy en capturas.

## Consultas de procesos restantes (2026-10-17)

Se añadieron fixtures para los diez GET (listado y `/{number}`) de `/api/purchasing/orders`, `/api/purchasing/receipts`, `/api/purchasing/returns`, `/api/inventory/opening-balances` y `/api/cash-reconciliations`. Hay 23 documentos por tipo para probar la paginación de 20; búsqueda, fechas y `rawStatus` filtran sólo datos sintéticos. Estos módulos rechazan métodos mutantes con 405.

Nuevos controles de `POST /__qa/configure`: `permissionCodes:[12]` limita las concesiones al proceso indicado (`null` restaura todos los permisos sintéticos); `emptyProcesses:true` devuelve listados vacíos; `failProcessReads:true` devuelve 503; `processDetailStatus:404` o `409` simula ausencia o identidad ambigua (`200` restaura detalle). `delayMs` también demora las consultas de procesos. Cambiar el permiso requiere recargar la UI para refrescar la sesión.

Fixtures críticos: estado numérico desconocido 7; moneda alterna conservada por código sin prefijo RD$; inventario inicial con cantidad `12.3456`, costo `98.765432`, cantidad anterior y factores, sin importe/total inventados; cuadre con denominaciones, diferencia textual guardada `-37.4500`, usuario, referencia/fecha/estado por documento asociado. La diferencia no coincide con una resta derivada del fixture, deliberadamente: la UI debe reproducir el dato guardado.

Los fixtures comprueban consumo/interacción del contrato, no SQL ni reglas comerciales. Las pruebas del servidor real usan fakes separados. El registro HTTP permite verificar que las nuevas pantallas sólo envían GET; el POST de control QA nunca es un endpoint de producto.

Actualización 2026-10-18: el harness incluye GET review-state y POST cancel de órdenes/cuadres. Esos dos POST sólo cambian processCancellations, un Map en memoria; las demás operaciones nuevas siguen rechazadas. El detalle y el listado se reconstruyen con el estado guardado en ese Map. failProcessCancel:true simula409; reset borra las anulaciones sintéticas. OCQA0002 y900002 son ejemplos inicialmente anulables. Los conteos de caja tienen etiquetas de negocio; no se exponen nombres SQL al usuario. Esta ampliación no inicia ASP.NET ni accede a una base.

## Contabilidad: fixtures y controlador aislado (2026-10-23)

El harness incluye sólo GET contables de catálogo, tipos, períodos y diario, con permisos600/601/602/676. Todos los métodos mutantes bajo `/api/accounting/` devuelven405. Controles sintéticos: `emptyAccounting`, `failAccountingReads`, `invalidAccountingResponse`; `delayMs` demora también estas lecturas. Los importes y cuentas son ficticios y no se consultan en SQL.

`node specs/migration/qa/accounting-browser-check.mjs` usa Edge headless con un perfil temporal propio y protocolo DevTools mediante WebSocket de Node. Solicita un puerto efímero y lo obtiene exclusivamente del archivo `DevToolsActivePort` de su perfil nuevo; no se conecta a listeners de depuración preexistentes. Lo cierra al terminar y guarda medidas/capturas en `specs/migration/evidence/`. Es una alternativa al MCP Chrome cuando ese conector no es invocable; no controla sesiones personales ni inicia ASP.NET. Requiere el harness5199/5198 iniciado. Los resultados concretos deben leerse del informe de validación contable, no inferirse de la existencia del script.

## Plan y ejecución

La especificación y entrega frontend precedieron a la validación. Los casos ejecutados, tamaños y límites reales constan en [validación final](final-validation.md). Continuar los pendientes sin extrapolar una medición de distribución a un flujo completo. No manipular el guard para sortear fallos de navegación.
