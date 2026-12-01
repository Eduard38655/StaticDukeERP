# Cobertura de las pantallas restantes del menú legacy

Fecha: 2026-10-17. Responsable: agente frontend. Inspección estática de código y documentos; no se inició sesión, no se llamó a una API real ni se procesaron documentos. Ninguna conclusión de este informe certifica persistencia o equivalencia funcional ejecutada.

## Instrucciones y fuentes

Se leyeron `AGENTS.md`, `src/Presentation/Web/AGENTS.md`, `.editorconfig`, `specs/migration/README.md`, `frontend-coverage.md`, `11-compras-abastecimiento.md`, `10-inventario-almacenes.md`, `12a-devoluciones-ventas.md` y `18-ajustes-inventario.md`. No se encontraron instrucciones anidadas adicionales dentro de Web. Se inspeccionaron `App.tsx`, `components/Navigation/MenuBar.tsx`, `modules/security/access.ts`, los módulos existentes, `Views/OrdenesView.tsx`, el detalle CxP de compras y el catálogo de suplidores.

El antecedente de Compras/Inventario es borrador y menciona generación Orval. La instrucción vigente del repositorio prevalece: contratos TypeScript manuales con Zod. Los códigos de programa siguientes proceden de la [matriz estática anterior](legacy-process-web-matrix.csv); investigación/backend deben contrastarlos con el destino SQL actual antes de utilizarlos.

## Cobertura actual comprobada

| Pantalla de la imagen | Estado confirmado en código | Ruta / evidencia | Trabajo necesario |
| --- | --- | --- | --- |
| Prefactura | Existente; excluida de cambios por petición expresa. | `/inventario/prefactura`, `Views/PreFacturaView.tsx`, módulo `preInvoices`. | Preservar pantalla, contratos, cálculos y flujo. |
| Facturación | Existen taller, general y listado. | `/inventario/factura`, `/inventario/factura-general`, `/inventario/facturas`; `Views/facturas`, `modules/invoices`. | No duplicar ni cambiar reglas; revisar únicamente exposición de navegación dentro del alcance autorizado. |
| Cotizaciones | Existente con impresión y módulo API/cálculos. | `/inventario/cotizacion`, `/inventario/cotizacion/:numcot/imprimir`; `Views/cotizaciones`, `modules/quotes`. | No crear pantalla paralela. |
| Pedidos | Existente con impresión y módulo API/cálculos. | `/inventario/pedido`, `/inventario/pedido/:numped/imprimir`; `Views/pedidos`, `modules/salesOrders`. | No crear pantalla paralela. |
| Devoluciones de ventas | Existente, no es una pantalla ausente. | `/inventario/devoluciones`, `/:number/imprimir`; `Views/devoluciones`, `modules/salesReturns`; [spec implementada](../12a-devoluciones-ventas.md). | Revalidar dependencias/QA y mostrar acceso autorizado; no reimplementar. |
| Ajustes de inventario | Existente, con registro, historial, detalle, impresión y cancelación condicionada. | `/inventario/ajustes`, `/:number/imprimir`; `modules/inventoryAdjustments`; [spec implementada](../18-ajustes-inventario.md). | Revalidar opciones y conservar desactivación de cancelación cuando contrato/configuración no la permita. Nunca aplicar el script SQL sugerido por el documento histórico. |
| Orden de compras | No se encontró página, módulo, ruta ni permiso de ruta dedicado. | Ausencia en inventario `Views`, `modules`, `App.tsx`, `access.ts`. | Nueva pantalla dependiente de investigación y API verificadas. |
| Compras | No se encontró pantalla de registro/gestión dedicada. Existe un detalle de consulta en CxP. | `Views/CuentasXpagar/DialogCompras.tsx`, `/api/cxp/compras-by-ids/...` y `compras-by-registro/...`. | El diálogo de CxP no sustituye recepción de compras; reutilizar presentación de campos solo si coincide contrato. |
| Devoluciones de compras | No se encontró implementación dedicada. | Sin ruta, cliente API ni módulo correspondiente. | Nueva pantalla dependiente de compras/recepciones verificadas. |
| Inventario inicial | No se encontró implementación dedicada. | Sin ruta, cliente API ni módulo correspondiente; está excluido explícitamente del ajuste existente. | Nueva pantalla, sin reutilizar una operación de ajuste como sustituto comercial. |
| Cuadre de caja | No se encontró implementación dedicada. | `/caja-chica` implementa caja chica; no equivale a cuadre. | Precisar proceso, importes y posibles cierres antes de definir controles. |

`/transacciones` presenta facturación/transacciones mediante `Views/OrdenesView.tsx`, `useOrderStore`, `numfac` e indicadores de ventas. El nombre del componente no demuestra una pantalla de órdenes de compra y no debe reutilizarse como tal.

## Hallazgo de navegación

**Confirmado:** `MenuBar.tsx` declara entradas de Facturación, Devoluciones y Ajustes, pero `visibleItems` filtra explícitamente a las únicas rutas `/inventario/prefactura`, `/inventario/pedido` y `/inventario/cotizacion`, además de `canVisit`. Por tanto una pantalla puede estar implementada y resultar invisible en la navegación. Facturación, Devoluciones y Ajustes no deben contarse como implementaciones nuevas.

**Propuesta pendiente de implementación:** ampliar la lista de navegación a las pantallas del alcance que dispongan de contrato y permiso verificados, manteniendo el filtro `canVisit`. Conservar sin cambios el elemento/ruta de Prefactura. No eliminar globalmente el filtro para exponer módulos ajenos al alcance.

La seguridad actual distingue `consult`, `create`, `modify`, `cancel`, `print`. Los módulos existentes usan pares registro/consulta: Devoluciones `[8,115]`, Ajustes `[9,34]`, Facturación `[7,100]`. Los antecedentes de procesos nuevos son Orden Compra `12/102`, Compras `13/37`, Devoluciones Compra `14/38`, Inventario Inicial `15` y Cuadre `101`. Son candidatos de trazabilidad, no autorización final: la fila legacy de devolución compra apunta a `INVPROCOMPRAS` y la de cuadre a `invprocuentas`; el nombre configurado por sí solo no resuelve el comportamiento real.

## Plan de interfaz reutilizable

Todo lo siguiente es **propuesta**, condicionada a especificación compartida y contrato backend final; no se ha implementado una pantalla vacía ni se inventó un endpoint.

| Módulo propuesto | Ruta propuesta | Composición y dependencias |
| --- | --- | --- |
| `modules/purchaseOrders` | `/inventario/ordenes-compra` | Registro, historial paginado, consulta e impresión. Selector de suplidor, productos/unidades y condiciones solo según campos verificados; totales devueltos por API, estados y acciones permitidas por contrato. |
| `modules/purchases` | `/inventario/compras` | Registro/recepción y consulta. Referencia a orden solo si existe relación verificada; proveedor, documento/NCF, fechas, moneda/tasa, almacén y desglose únicamente cuando confirmados. No convertir una consulta CxP en registro de inventario. |
| `modules/purchaseReturns` | `/inventario/devoluciones-compra` | Selección buscable de compra activa, saldo disponible por renglón, edición de cantidades, resumen, historial e impresión. No calcular saldo retornable desde el catálogo actual. |
| `modules/openingInventory` | `/inventario/inventario-inicial` | Documento de apertura con productos/unidades, almacén, cantidades/costos y resumen según evidencia. No asumir equivalencia con ajustes ni permitir repetir aperturas sin regla verificada. |
| `modules/cashReconciliation` | `/inventario/cuadre-caja` | Filtro y resumen por fecha/cajero/terminal si el legacy los soporta; medios de pago, contado/declarado/diferencia y detalle de origen conforme a contrato. Acciones de cerrar/procesar quedan pendientes de investigación. |

Reutilizar `PageHeader`, `AppDialog`, `SearchableSelect` (SlimSelect), `PickerSheet`, `Pagination`, estado de sesión de Zustand y `lib/http.ts` (`solicitar`, cookies/CSRF, Zod, cancelación y ProblemDetails). Incorporar tipos/schemas/clientes API y tests dentro de cada módulo nuevo, sin copiar clientes de Prefactura. Los filtros y peticiones de catálogos deben aceptar `AbortSignal` para evitar resultados fuera de orden.

El catálogo de suplidores ya dispone de `api/Suplidores.ts`, `schema/suplidorSchema.ts`, `Types/suplidor`, `useSuplidorStore` y `Views/SuplidoresView.tsx`. La UI actual de creación está dentro de esa página: la creación contextual requeriría extraer un diálogo reutilizable cuando el contrato/permisos la permitan. En tal caso añadir la acción claramente rotulada dentro de SlimSelect y seleccionar el resultado tras respuesta exitosa. No otorgar permiso de mantenimiento de suplidores para habilitar un lookup operacional.

Para renglones, reutilizar patrones de tarjetas móviles/tabla de escritorio de ajustes y documentos de venta; no acoplar cálculos de compras a helpers de venta sin verificar impuestos/descuentos/costos. Cada editor debe conservar borrador ante error, mostrar errores de campo y generales, confirmar una sola vez las operaciones especificadas y bloquear doble envío durante la solicitud. La idempotencia y concurrencia deben consumir garantías explícitas del servidor; un botón deshabilitado no garantiza ausencia de duplicados.

## Puertas pendientes y QA

Investigación debe confirmar campos, etiquetas, obligatoriedad, búsquedas, límites, redondeos, impuestos, devoluciones parciales, numeración, estados, transiciones, permisos y efectos sobre inventario/CxP/caja. Backend debe entregar los endpoints reales y schemas, opciones válidas, capacidad de edición/cancelación/impresión, errores esperados y garantías de concurrencia/idempotencia. La ausencia de definición verificable mantiene pendiente la parte afectada.

La UI nueva debe ofrecer carga, vacío, error recuperable, borrador, resultado y consulta histórica. La pantalla histórica debe usar importes persistidos devueltos por API sin recalcular con precios/catálogos actuales. Toda acción relacional usa SlimSelect; usar hoja táctil cuando corresponda al ancho/puntero.

QA debe probar con API simulada e identidad ficticia, sin autenticar contra base real ni guardar/anular/cerrar documentos reales. Verificar como mínimo 390×844, 768×1024, 1024×768, 1280×800 táctil y 1440×900; registrar tamaños realmente ejecutados, no declarar estos objetivos como pruebas realizadas. Cubrir permisos parciales, teclado/foco, selección táctil, líneas decimales, importe histórico, respuesta tardía, error/reintento conservando datos, doble envío, estados no editables e impresión. Ejecutar `npm run test`, `npm run build`, `npm run lint:web` al completar el cambio coordinado.

## Implementación de la fase de consulta

Después del diagnóstico, el coordinador aprobó la [especificación compartida](remaining-process-screens-spec.md) para consulta exclusivamente. Backend publicó el contrato final y confirmó compilación antes de conectar las rutas frontend. La propuesta de editores/registro anterior sigue pendiente; no forma parte de la implementación.

Se implementaron las cinco rutas propuestas mediante `modules/documentHistory/DocumentHistoryPage.tsx`, con cliente Axios/Zod manual y GET dedicados. Cada ruta usa una key de tipo para desmontar el estado previo al cambiar de pantalla. La selección/detalle conserva filtros y página al regresar; las peticiones anteriores se abortan y descartan al cambiar de consulta o cerrar el documento.

La interfaz muestra historial paginado, texto acotado, fechas y SlimSelect para códigos de estado exactos observados o buscados. Presenta tabla en escritorio, tarjetas en teléfono/tableta y detalle en AppDialog; incluye carga, vacío, error y reintento. No interpreta el estado como activo/anulado, ni recalcula importes. Conserva hasta seis decimales, moneda por código guardado, cantidades/conversiones anteriores y actuales del inventario inicial, y fecha/estado de los documentos de cuadre. Los campos adicionales de denominaciones/pagos/diferencia se muestran con sus etiquetas del contrato.

La navegación permite únicamente procesos de la imagen con implementación, incluyendo los accesos existentes de facturación, devoluciones y ajustes y las cinco consultas nuevas. Los cinco permisos nuevos se aíslan por ruta (12, 13, 14, 15, 101). No se modificaron las pantallas, cálculos, contratos ni permisos existentes de Prefactura, Facturación, Cotizaciones o Pedidos.

Aplicación de `frontend-design`: se mantuvo el lenguaje visual del ERP (tokens existentes, encabezado compartido, controles SlimSelect y diálogo). La estructura distintiva sigue el libro de documentos del ERP: encabezados e importes guardados, detalle de renglones y códigos exactos. El aviso de alcance y las acciones usan términos de trabajo sin exponer SQL. No se incorporaron dependencias, animaciones ni un diseño alternativo del sistema.

Validación ejecutada por frontend: 23/23 pruebas focalizadas pasan (15 de contratos GET, errores 404/409, precisión, nulabilidad y cancelación; 8 de permisos, incluida matriz de aislamiento nueva); `npm run lint:web` termina con código 0, con avisos anteriores fuera de los archivos nuevos y ningún aviso nuevo de este módulo; `npm --prefix src/Presentation/Web run build` termina con código 0 (TypeScript, Vite, PWA y preparación IIS); `git diff --check` sin errores. Los ajustes finales de icono Compras y objetivos táctiles de paginación deben incluirse en la revalidación global coordinada por QA. El tamaño de los chunks existentes produce aviso de Vite, sin fallo de build. QA visual y comandos globales siguen coordinados con QA; sus resultados finales deben consultarse en el informe de esta fase. Ninguna prueba de este agente llamó a una base real ni se autenticó en una API real.

## Implementación posterior: 18 de octubre

Se añadió DocumentCancellation para órdenes y cuadres, con API tipada/Zod, permisos, revisión vigente, fecha/motivo, confirmación, bloqueo de cierre/doble envío y recuperación de errores conservando la entrada. Tras éxito se recargan detalle e historial. No se añadió alta/edición/recepción/cierre. Prefactura intacta. [Validación actual](qa/cancellation-workflows-validation.md): 202 pruebas frontend aprobadas y revisión visual sintética a 390 × 844, 768 × 1024 y 1440 × 900 según pantalla/caso.
