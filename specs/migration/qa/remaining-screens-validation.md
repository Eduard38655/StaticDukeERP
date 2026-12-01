# Validación de consultas de procesos restantes

Fecha: 2026-10-17. Referencia: [especificación de consulta](../remaining-process-screens-spec.md) y [plan QA](remaining-screens-plan.md). Esta entrega valida consulta de documentos guardados, acceso al menú y aislamiento por permiso. No acredita registro, recepción, devolución nueva, anulación, cierre, persistencia real ni equivalencia operativa con el legacy. Prefactura no forma parte del cambio.

## Entorno y aislamiento

Windows, API .NET con xUnit/TestServer y conexiones de memoria; React/Vite con Vitest y Axios Mock Adapter. Para navegador se usó Chrome DevTools MCP, contexto aislado `dukeerp-remaining-qa` y [harness local](browser-harness.md) en 5199/5198. El harness no inicia ASP.NET, no carga sus conexiones y no tiene upstream SQL. Datos, nombres, documentos y sesión son sintéticos. El POST de `__qa/configure` controla únicamente fixtures locales y no representa una escritura comercial.

Antes del baseline se revisaron scripts, factories y pruebas optativas. Baseline seguro `npm.cmd run test`: 205 aprobadas backend, cinco SQL omitidas, cero fallos; frontend 173 pruebas en 22 archivos aprobadas. En la validación final se confirmó la omisión de las seis pruebas SQL optativas, incluida la nueva de compilación de consultas; ningún flujo de autenticación/negocio se ejerció contra una base real por QA.

## Cobertura de interfaz ejecutada

| Caso | Resultado observado | Evidencia |
| --- | --- | --- |
| Cinco listados y cinco detalles a 390×844, DPR 1, mobile/touch | Correctos. URL y encabezado conservados, 20 de 23 documentos; código 7 crudo y monedas por código, sin asumir RD$. | [DOM móvil](../evidence/qa-remaining-mobile.json). |
| Ancho móvil y diálogo | Página 390 px sin desbordamiento; diálogo 352 px, coordenadas izquierda 19/derecha 371. Desplazamiento interno y pie accesibles en caja. | [Captura caja](../evidence/qa-remaining-cash-390x844.png), inspeccionada también por coordinador. |
| Inventario inicial móvil | Cantidad 12.3456, anterior 2.1234, conversiones 1.2345/0.9876 y costo 98.765432 conservados; sin total/importe inventado. | DOM móvil, pantalla inicial. |
| Cuadre móvil | Denominaciones y nulos visibles; diferencia textual -37.4500 conservada, aunque no coincide con resta derivada del fixture; documento asociado FACQA0001 conserva fecha 17/10/2026 y código 1. | DOM móvil y captura caja. |
| Cinco listados y detalles a 768×1024, DPR 1, touch | Correctos, tarjetas legibles. Página 768 px sin desbordamiento; diálogo 730 px. Precisión inicial y diferencia de caja conservadas. | [DOM tablet/escritorio](../evidence/qa-remaining-tablet-desktop.json). |
| Cinco listados y detalles a 1440×900, DPR 1 | Correctos, tablas y detalles; página 1440 px sin desbordamiento; diálogo 1152 px. Precisión inicial y diferencia de caja conservadas. | DOM tablet/escritorio. |

Los campos y etiquetas específicos visibles en capturas provienen del fixture y demuestran consumo del DTO, no ejecución del SQL real. El contrato de API devuelve etiquetas verificadas por backend.

Escenarios representativos adicionales ejecutados en Órdenes de compra, navegador a 1200×509: página 2 muestra los tres documentos 21–23; buscar `OCQA0023` envía `page=1`, muestra un resultado y conserva el filtro al cerrar el detalle. Vacío devuelve el mensaje previsto. Fallo 503 de listado permite reintentar y restaura 20 resultados. Errores 404 y 409 de detalle muestran mensajes distintos y su reintento carga el documento. Durante carga, `Actualizar` permanece deshabilitado. Rango de fechas invertido muestra alerta y no genera consulta. El registro del harness no contiene métodos comerciales distintos de GET. [Evidencia de escenarios y permisos](../evidence/qa-remaining-scenarios.json).

Se verificaron las cinco sesiones sintéticas con una única concesión de consulta: 12, 13, 14, 15 y 101. Cada sesión abre su ruta y expone únicamente su opción entre las cinco nuevas; los otros cuatro accesos no aparecen. Prefactura conserva su acceso previo. Esto complementa las pruebas HTTP de aislamiento; no implica autenticación contra SQL real.

## Pruebas de API sin SQL real

Se añadieron cinco teorías HTTP a `AuthenticationTests.cs`, una por permiso 12/13/14/15/101. Cada teoría recorre los diez GET: verifica 401 anónimo antes de consultar, 403 con capacidades de crear/modificar/anular/imprimir pero sin consultar, y 200 exclusivamente para listado/detalle del proceso concedido. Los otros procesos permanecen en 403. El doble cuenta exactamente dos llamadas autorizadas y conserva en JSON estado 7 y valor textual -37.4500. `IOperationalDocumentQueries` e `IAuthenticationRepository` se sustituyen por implementaciones en memoria.

Backend añadió pruebas propias de filtros, números inválidos, identidad ambigua, cambios durante lectura, paginación, campos/precisión y metadatos de permisos. Sus resultados focales y la compilación SQL sin filas son evidencia del agente backend; no se presentan como flujo comercial persistido.

## Validación consolidada

| Comando final | Resultado |
| --- | --- |
| `npm.cmd run test` | Código 0. Backend: 235 aprobadas, seis SQL optativas omitidas, cero fallos, 241 casos totales (2 min 11 s). Frontend: 189 pruebas aprobadas en 23 archivos (14,88 s). |
| `npm.cmd run build` | Código 0. .NET: cero advertencias y cero errores. TypeScript, Vite, PWA y preparación IIS correctos. Vite conserva el aviso de chunks superiores a 500 kB. |
| `npm.cmd run lint:web` | Código 0, con advertencias React históricas fuera del módulo nuevo. |

Se ejecutaron secuencialmente sin compilaciones .NET concurrentes. No se identificaron defectos bloqueantes en los casos ejecutados; no hubo correcciones funcionales adicionales solicitadas por QA. La entrega cumple el alcance acotado de consultas probado con dobles y navegador sintético. No se probaron exhaustivamente todas las combinaciones de filtros/errores en cada uno de los cinco tipos; la interacción representativa usa el componente compartido de órdenes y el renderizado sí se ejecutó por tipo y tamaño.

Persistencia, concurrencia con cambios sólo de renglones legacy, runtime de formularios originales y operaciones mutantes permanecen pendientes por límites de evidencia y la prohibición vigente de escribir en bases de datos.

La instrucción vigente exige usar siempre las credenciales/configuración de `appsettings.Development.json`. Se leyó esta nueva regla en `AGENTS.md`. El coordinador comprobó ese destino `(localdb)\MSSQLLocalDB/duke` y obtuvo error 18456 antes de leer metadatos: [evidencia sanitizada](../evidence/remaining-development-target.json). No se repitió la conexión por QA. MCP y la compilación SQL sin filas previos se comprobaron en `L`, bases duke/duke2/duke_comun; no se demostró que sean el mismo destino Development. La API real con Development no queda validada. No se cambió configuración ni se conectó el harness a servidores reales.
