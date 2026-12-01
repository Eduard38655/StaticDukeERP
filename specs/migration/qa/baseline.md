# Baseline QA de migración

Este documento conserva los hallazgos iniciales. Los cierres, repeticiones y límites actuales se registran en [validación final](final-validation.md); los estados pendientes de este baseline son históricos.

Fecha: 2026-10-16. Agente: QA. Referencia inicial: `302ebf7e5eb9bfc01ca36054b83db9a1e831358d`; árbol compartido con cambios documentales en curso. Instrucciones leídas: raíz `AGENTS.md` y `src/Presentation/Web/AGENTS.md`. No se modificó código funcional ni datos del legacy/SQL.

## Entorno y alcance real

- Windows / PowerShell; Node `v24.14.0`, npm `11.14.1`, .NET SDK `10.0.302`.
- El sandbox falló al inicializar (`helper_sandbox_lock_failed`); comandos ejecutados mediante escalación autorizada de la herramienta.
- Baseline de código actual, anterior a una nueva implementación de pedidos/cotizaciones. No acredita paridad funcional con el legacy.
- No se ha probado ninguna pantalla en navegador, dispositivo físico ni emulación. Tamaños móvil/tablet/escritorio realmente verificados: **ninguno**.
- No se ejecutaron altas, modificaciones, anulaciones ni impresiones contra el sistema original. Las pruebas SQL optativas quedaron omitidas por configuración ausente.

## Resultados

| Comando | Resultado | Observación |
|---|---|---|
| `npm.cmd run test` | Falló, exit 1 | 191 backend: 182 correctas, 4 fallidas, 5 omitidas. El encadenamiento corta antes de frontend. |
| `npm.cmd run build` | Correcto, exit 0 | .NET: 0 advertencias / 0 errores. TypeScript, Vite, PWA y preparación IIS correctos; Vite advierte de chunks mayores de 500 kB. |
| `npm.cmd run lint:web` | Correcto, exit 0 | Conserva advertencias React existentes; no equivale a cero advertencias. |
| `npm.cmd run test:web` | Correcto, exit 0 | 21 archivos y 160 pruebas correctas. Ejecutado aparte porque `test` corta tras el backend. |

Una primera ejecución simultánea de test/build chocó con la DLL de Domain (`CS2012`, archivo utilizado por otro proceso). Se repitió test después de terminar la compilación .NET; los cuatro fallos siguientes pertenecen a esa repetición. Ejecutar las próximas comprobaciones de compilación .NET secuencialmente.

## Infraestructura y cobertura existente

Backend: xUnit, `Microsoft.AspNetCore.Mvc.Testing`, proyecto `tests/Presentation/Api/DukeERP.Api.IntegrationTests` dirigido a .NET 10. Frontend: Vitest y Axios Mock Adapter; pruebas junto a módulos de producción. No se observó una dependencia dedicada a E2E de navegador en el `package.json` web.

| Área | Evidencia de código | Cobertura comprobable y límites |
|---|---|---|
| Pedidos: cálculos | `SalesOrderCalculationTests.cs`, `salesOrderCalculations.test.ts` | Base/ITBIS incluidos, descuentos, exención, vencimiento y totales; las referencias históricas en comentarios son evidencia previa, pendiente de cruzar con investigación vigente. |
| Pedidos: validación/XML | `SalesOrderCalculationTests.cs` | Cabecera/líneas inválidas, producto duplicado y nodos XML; no prueba ejecución del procedimiento ni persistencia. |
| Pedidos: contrato cliente API | `salesOrderApi.test.ts` | Búsqueda de cliente, historial filtrado y conservación del mensaje 409 de cancelación mediante respuestas simuladas. |
| Cotizaciones: cálculo/XML | `QuoteCalculationTests.cs`, `quoteCalculations.test.ts` | Casos de base/descuento/ITBIS, exención, vencimiento y XML; no se observó un archivo `quoteApi.test.ts`. |
| Rutas | `ControllersContractTests.cs` | Existencia de endpoints; varias rutas se prueban sin autenticación, por tanto esto no acredita ejecución autorizada del negocio. |
| SQL opcional | `SqlReadOnlyFactAttribute` | Omite las pruebas sin `DUKEERP_SQL_READONLY_CONNECTION`; las cinco omitidas pertenecen a otros módulos, no constituyen validación SQL de pedidos/cotizaciones. |

No hay aquí evidencia de persistencia real, rollback, concurrencia entre web y legacy, idempotencia, numeración simultánea, aislamiento por empresa/sucursal ni ciclo completo de permisos de pedidos/cotizaciones.

## Incidencias iniciales

### QA-BASE-001: fallos de conversión de prefactura

- Severidad: alta para regresión general; responsable backend. No demuestra que falle el módulo de pedidos.
- Reproducción: ejecutar `npm.cmd run test` sin cambios funcionales de esta migración.
- Esperado: pruebas de conversión/cierre pasan y los dobles de datos cumplen el contrato de Dapper.
- Obtenido: `InvalidOperationException` al materializar `InvoiceService.InvoiceCustomerRow`, `InvoiceService.cs:128`.
- Evidencia: fallan `ClosedPreInvoiceConvertsFromStoredDataOnceIncludingCredit(kind: 0)`, la variante `kind: 1`, `PaymentMismatchAndProcedureFailureDoNotProcessPreInvoice` y `ConcurrentCloseAndConversionSerializeAndCannotConvertTwice`.
- Confirmado por lectura: `PreInvoiceLifecycleTests.cs` utiliza `MemoryDatabase`, `DbConnection` propio y `DataSource = "Memory"`; no ejecuta SQL contra una base de datos real.
- Pendiente: backend distinguir desajuste del doble de pruebas frente a contrato productivo antes de corregir. La instrucción vigente prohíbe cualquier modificación de bases de datos; sólo dobles/memoria para operaciones mutantes.

### QA-BASE-002: alta oculta cuando sólo se concede crear

- Severidad: alta en móvil/tablet; responsable frontend. Hallazgo estático, pendiente reproducción UI.
- Reproducción propuesta: usuario con `create=true`, `modify=false`, abrir pedido o cotización nueva y completar datos válidos.
- Esperado: acción principal visible según permiso de crear; permiso de modificar sólo al editar.
- Obtenido por lectura: submit está envuelto en `<Access capability="modify">` en `pedidos/PedidoView.tsx:483` y `cotizaciones/CotizacionView.tsx:500`; `readOnly` y F10 distinguen crear de modificar.
- Evidencia: fuentes citadas; no se ha enviado ni guardado ningún documento para comprobarlo.

### QA-BASE-003: selecciones relacionales nativas

- Severidad: media; responsable frontend. Hallazgo estático.
- Reproducción propuesta: abrir condición de pago y formato de impresión en ambos módulos.
- Esperado: SlimSelect con búsqueda para selecciones relacionales conforme a instrucciones del proyecto.
- Obtenido por lectura: `<select>` para condición y formato (`PedidoView.tsx:429,477`, `CotizacionView.tsx:448,494`). El selector de salida pantalla/impresora es una opción local y debe evaluarse aparte.
- Evidencia: fuentes citadas; pendiente comportamiento táctil y accesibilidad en navegador.

## Criterio QA

La especificación histórica `specs/12b-pedidos.md` declara implementado un alcance, pero sus casillas marcadas no reemplazan la revalidación. QA funcional espera especificación compartida, reglas esenciales verificadas, contrato final, entorno de prueba seguro y cambios entregados. Matriz propuesta: [test-matrix.md](test-matrix.md). No se puede declarar pedidos/cotizaciones completamente migrados con este baseline.

## Reproducción navegador de A1 antes de corregir

Tras recibir y leer [especificación compartida](../orders-quotes-spec.md), se inició el [harness sintético](browser-harness.md), sin backend real ni SQL. Chromium controlado por Chrome DevTools, contexto aislado `dukeerp-qa-synthetic`, emulación 390×844, DPR 1, mobile/touch (navigator.maxTouchPoints=1; viewport React comprobado 390×844).

**QA-BASE-004 / A1.** Severidad bloqueante, responsable frontend. Pasos: sesión sintética autorizada con permisos all; navegar directamente a `/inventario/pedido`; repetir con `/inventario/cotizacion`. Esperado: permanece la ruta pedida y se muestra su formulario. Obtenido: ambas terminan en `/inventario/prefactura`; se renderiza la pantalla de taller. Evidencia: [captura sintética antes de corregir](../evidence/qa-a1-before-390x844.png), origen `http://127.0.0.1:5199`; fuente `SessionGuard.tsx:39`. La captura muestra únicamente datos/control sintéticos; los errores de catálogos de prefactura son 501 deliberados del mock, no un fallo del API real. Network inspeccionado: GET session 200, productos 200, catálogos de prefactura sin fixture 501; ninguna solicitud real de autenticación o escritura. No se sorteó el guard. Pendiente revalidar después de la corrección frontend.

La frase anterior de tamaños verificados en baseline se refiere al primer corte: ahora existe esta reproducción 390×844, sin validar aún usabilidad de formularios de pedidos/cotizaciones ni otros tamaños.
