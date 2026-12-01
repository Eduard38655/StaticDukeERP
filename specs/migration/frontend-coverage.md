# Cobertura frontend de la migración

Fecha de inspección inicial: 2026-10-16. Responsable: agente frontend. Alcance de este diagnóstico: lectura estática anterior a la implementación 1A; no se ejecutó ninguna transacción comercial. Las remediaciones posteriores se registran en [implementación frontend](frontend-implementation.md); los hallazgos siguientes conservan el estado de la línea base. Este diagnóstico no certifica equivalencia con el legacy. Las reglas indicadas por comentarios y especificaciones anteriores requieren el contraste REA/SQL de investigación.

## Instrucciones y fuentes

Se leyeron `AGENTS.md`, `src/Presentation/Web/AGENTS.md`, `.editorconfig`, los manifiestos raíz/web, `App.tsx`, los módulos `salesOrders`, `quotes`, `security`, `lib/http.ts`, `MainLayout.tsx`, las páginas de pedidos/cotizaciones, sus vistas de impresión y componentes compartidos. `specs/12b-pedidos.md` se consultó como antecedente, no como prueba vigente de reglas SQL ni comportamiento ejecutado.

## Stack comprobado en el código

React 19, Vite 8 y TypeScript 6; React Router 7, Axios, Zod 4, Zustand 5, Tailwind 4, SlimSelect 4, React Hook Form, Base UI y Sileo. Es una SPA Vite; no se encontró estructura Next.js en el punto de entrada. Las versiones son las declaradas en `package.json`, no una certificación del árbol de dependencias instalado.

La organización combina páginas históricas bajo `src/Views`, clientes bajo `src/api`, estado global bajo `src/store` y módulos nuevos bajo `src/modules`. Pedidos y cotizaciones ya existen, con página en `Views` y contratos/cálculos en su módulo. Se debe ampliar esa base antes de crear una implementación paralela.

## Mapa de rutas y cobertura existente

Todas las rutas operativas están dentro de `SessionGuard` y `MainLayout`. Existencia de una ruta no implica cobertura comercial completa ni pruebas de persistencia.

| Área | Rutas o componentes actuales | Cobertura observada estáticamente |
| --- | --- | --- |
| Pedidos | `/inventario/pedido`, `/inventario/pedido/:numped/imprimir`; `Views/pedidos/PedidoView.tsx`, `PedidoPrintView.tsx` | Cliente por código/modal; condiciones; productos; edición de líneas; importes; alta/modificación; historial paginado con filtro por cliente; anulación motivada; impresión y formato; atajos F5/F9/F10. |
| Cotizaciones | `/inventario/cotizacion`, `/inventario/cotizacion/:numcot/imprimir`; `Views/cotizaciones/CotizacionView.tsx`, `CotizacionPrintView.tsx` | Cliente buscable y alta contextual; condición; productos; edición de líneas; importes; alta/modificación; búsqueda paginada; anulación motivada; impresión y formato; atajos. |
| Ventas relacionadas | `/inventario/prefactura`, `/inventario/factura`, `/inventario/factura-general`, `/inventario/facturas`, `/inventario/devoluciones` e impresiones | Páginas y módulos presentes; equivalencia comercial y conversiones no verificadas en esta inspección. |
| Catálogos y clientes | `/clientes`, `/cliente`, `/inventario`, `/marcas`, `/unidades`, `/departamentos`, `/almacen`, `/suplidores` | Rutas/componentes disponibles. Dependencias de selección y alta se deben verificar contra permisos y API de cada operación. |
| Inventario | `/inventario/ajustes`, detalle/impresión, `/inventario/:operacion/:id` | Ajustes con módulo propio y pruebas; otras páginas de gestión existentes. |
| Tesorería y finanzas | `/bancos`, `/bancos/movimientos`, `/bancos/monedas`, `/cuentas-x-pagar`, `/cuentas-x-pagar/egresos`, `/caja-chica`, `/contabilidad` | Rutas presentes; inspección funcional profunda pendiente. |
| Personal y taller | `/empleados`, `/empleados/:employeeId`, `/vehiculos`, `/modelos`, `/colores`, `/marcas-vehiculos`, `/tipos-anulacion` | Rutas presentes; pruebas unitarias existentes para placas y cambios de aceite. |
| Plataforma | `/plataforma`, `/estado`, `/reportes/overview`, `/transacciones`, `/dashboard`, `/cambiar-clave` | Seguridad, estado técnico, reportes y vistas administrativas disponibles. |

## Contratos frontend observados

`modules/salesOrders/salesOrderApi.ts` consume `/api/sales-orders`; `modules/quotes/quoteApi.ts` consume `/api/quotes`. Ambos incluyen GET de lista paginada, documento, `next-number`, `formats`, `{number}/print`; POST de alta y `{number}/cancel`; PUT de modificación. Pedidos añade `/customers`, búsqueda por nombre/código/RNC/teléfono y filtro de historial por cliente. Estos son contratos consumidos actualmente, pendientes de ratificación por backend/investigación.

El cuerpo de alta/modificación contiene fecha nullable, referencia, identificador/nombre de cliente, condición, comentario y líneas con producto/cantidad/precio/descuento porcentual. No envía subtotal, impuesto ni total. La respuesta añade número, fechas, datos del cliente, vendedor, importes, estado, factura vinculada, editabilidad y líneas calculadas; pedidos añade ruta. No aparece token de concurrencia ni clave de idempotencia en estas interfaces.

Los estados aceptados son `Activo/Anulado/Procesado` en pedidos y `Activa/Anulada/Facturada` en cotizaciones. El frontend interpreta `isEditable`; corresponde al backend imponer permisos/transiciones. No se observó una acción de conversión pedido/cotización a factura en las dos páginas inspeccionadas. El antecedente `12b` declara conversión de pedido pendiente.

`lib/http.ts` centraliza cookies, CSRF, cancelación de peticiones al cambiar sesión, validación Zod y errores ProblemDetails. Establece sucursal y terminal en 1 mediante cabeceras: investigación/backend deben confirmar el contexto efectivo y el plan multiempresa/sucursal. No debe introducirse contexto independiente en cada pantalla.

## Reutilización y móvil/tablet

| Componente | Capacidad existente | Atención antes de reutilizar |
| --- | --- | --- |
| `SearchableSelect` | SlimSelect buscable, selección simple/múltiple, búsqueda asíncrona y acción contextual de creación. | Prop `sheet` habilita hoja móvil/tablet; no basta con usar el componente para habilitar esa hoja. |
| `PickerSheet` y `useCompactViewport` | Selección por tarjetas a pantalla completa; umbral 1279 px y opción de detectar puntero táctil. | Probar orientación y tablets de ancho 1280 px; `includeTouch` es optativo. |
| `facturacionShared.QuickAddLine` | Entrada de productos por código/búsqueda y helpers monetarios; opciones de disposición por ancho de contenedor y hoja táctil. | Pedidos/cotizaciones usan opciones predeterminadas. Revisar ancho útil con barra lateral y propagar errores de alta múltiple. |
| `CustomerLookupModal` | Búsqueda paginada por campo, teclado, detalles y botón Elegir. | Tabla y detalle extensos pueden comprimir el espacio de resultados en teléfono; no se verificó visualmente. No contiene alta contextual. |
| `CustomerCreationDialog` | Alta contextual ya conectada en cotizaciones y selección posterior del cliente creado. | Conservar permiso 39 create y no duplicar lógica de catálogo. |
| `PageHeader`, `Field`, `TotalRow`, `Pagination`, `AppDialog` | Base visual y controles compartidos. | Evitar diálogos manuales nuevos cuando el componente compartido cubra foco, cierre y tamaño. |
| `SessionGuard`, `Access`, `useAccess` | Acceso por ruta y capacidad de consulta/alta/modificación/anulación/impresión. | Probar combinaciones parciales de permisos, no solo administrador. |

El layout usa menú lateral desde `lg`, cajón y barra superior en tamaños inferiores, altura dinámica y desplazamiento en el contenido. Ambas páginas presentan tarjetas de líneas en tamaños menores que `lg` y tabla desde `lg`. Existen estados de error, vacío, carga en búsquedas y confirmación de guardado; en error de POST/PUT el borrador permanece porque solo se limpia tras éxito. El booleano `saving` evita acciones mientras el render refleja el envío; esto no certifica idempotencia ante pérdida de respuesta o reintentos.

No se probó ningún dispositivo ni viewport durante este diagnóstico. QA debe verificar al menos 390×844, 768×1024, 1024×768, 1280×800 táctil y 1440×900, registrando los tamaños realmente ejecutados. Prioridades: teclado virtual, no desbordar el ancho, botones alcanzables, edición decimal, selección con un toque, búsqueda/paginación y diálogos con teclado abierto. Se observaron botones de quitar de 28 px y controles de 36 px: revisar objetivos táctiles y accesibilidad.

## Brechas y decisiones pendientes

| ID | Hallazgo | Evidencia de código / impacto | Responsable siguiente |
| --- | --- | --- | --- |
| FE-01 | El botón Procesar/Guardar exige `modify` incluso en un documento nuevo. | `PedidoView.tsx` línea 483 y `CotizacionView.tsx` línea 500 usan `Access capability="modify"`; `readOnly` permite alta con `create`. Un usuario autorizado solo a crear pierde el botón táctil mientras F10 conserva la vía de alta. | QA reproducir; frontend corregir tras especificación ratificada. |
| FE-02 | La condición de pago usa `<select>` nativo. | Pedido línea 429; cotización línea 448. Incumple la convención de selector buscable relacional. Formato también usa selector nativo. | Frontend, dentro de la fase de interfaz. |
| FE-03 | Pedido usa código+modal para cliente y no ofrece alta contextual. | `CustomerLookupModal` no contiene acción de crear; cotización sí la ofrece. | Investigación delimitar flujo y permisos; frontend adaptar conforme a guía. |
| FE-04 | Pedidos y cotizaciones usan fórmulas distintas de redondeo ITBIS. | Pedido: diferencia entre bruto descontado y base neta; cotización: 18% de base neta. Puede producir diferencias de centavos; los comentarios no prueban el comportamiento vigente del legacy. | Investigación confirmar con REA/SQL antes de modificar; backend ratificar regla. |
| FE-05 | Al abrir documentos se recomputan importes con información de catálogo actual. | `loadOrder`/`loadQuote` reconstruyen `taxable` con impuesto guardado O catálogo y exención con cliente actual; los totales mostrados salen de `useMemo`, no de los totales persistidos. Fallo de consulta de cliente deja exención falsa. Puede diferir de históricos. | Investigación definir consulta histórica vs recálculo al editar; backend contrato; QA casos de catálogo cambiado. |
| FE-06 | La búsqueda compartida deshabilita productos sin existencia para pedidos y cotizaciones. | `toProductOption` → `buildProductOption(..., false)`; no hay evidencia comercial nueva de que corresponda impedir cotizar/pedir sin stock. | Investigación verificar regla; no eliminar bloqueo por suposición. |
| FE-07 | Clientes de catálogos dependen de permisos de otros módulos. | Cotización usa `/customers` general; ambas cargan catálogos y productos por API compartida; pedidos dispone de lookup específico. | Backend/QA probar vendedor con permiso limitado sin conceder permisos extra por conveniencia. |
| FE-08 | Prevención de duplicados/concurrencia incompleta en contrato consumido. | Solicitud no incluye idempotencia ni versión. Bloqueo `saving` no cubre respuesta perdida/reintento ni edición simultánea. | Investigación/backend decidir garantías; frontend consumir contrato acordado. |
| FE-09 | Búsquedas asíncronas de página no propagan AbortSignal al cliente de productos/clientes. | `searchProducts`/`searchCustomers` solo aceptan texto, aunque el selector permite señal. | Frontend revisar respuestas fuera de orden y navegación durante búsqueda. |

Los hallazgos FE-04 a FE-08 son riesgos o preguntas basados en código; su efecto comercial exacto sigue pendiente de verificación. No se deben sustituir reglas ni calcular diferencias históricas usando datos reales exportados en este documento.

## Cobertura de pruebas observada

Hay Vitest de cálculo para pedidos/cotizaciones, mocks Axios para búsqueda/listado/error de pedidos, helpers de facturación, acceso/sesión/HTTP, prefacturas, facturas, devoluciones, ajustes, CxP y reportes. No se encontró `quoteApi.test.ts`, pruebas de componente de ambas páginas ni pruebas de navegador de estos flujos en el inventario `src` consultado. Los casos de cálculos documentan ejemplos anteriores, sin validar por sí mismos su origen legacy.

Este agente no ejecutó tests/build/lint para el diagnóstico; QA coordina la batería obligatoria de todo cambio. Antes de cerrar la fase frontend deben ejecutarse los tres comandos raíz, pruebas de contratos finales y QA real móvil/tablet/escritorio. Se requiere incluir altas con permiso create sin modify, documentos no editables, catálogos incompletos, exenciones, decimales/descuentos, productos sin stock, fallo/reintento, apertura histórica e impresión.

## Traspaso necesario antes de implementar

Investigación debe entregar especificación vigente con reglas comerciales confirmadas, política de stock y precios, numeración, redondeo por línea/documento, exención e históricos, permisos, estados y conversiones. Backend debe ratificar contratos de lectura/escritura, catálogo accesible, errores y garantías de duplicados/concurrencia. Con esas puertas cumplidas, frontend podrá corregir las brechas verificadas, conservar el stack existente y documentar cualquier diferencia deliberada de experiencia web.
