# Handoff frontend: editor de órdenes de compra

Fecha: 2026-10-17. Estado: auditoría de reutilización; **no autoriza implementar reglas ni consumir escrituras**. Se releen `AGENTS.md`, `src/Presentation/Web/AGENTS.md` y [spec de consultas](remaining-process-screens-spec.md). La investigación vigente debe usar exclusivamente la conexión Development; este agente no abrió conexiones ni APIs reales. Prefactura permanece fuera del alcance.

## Base aprovechable y límites confirmados en código

| Pieza | Archivos | Reutilización y brecha |
| --- | --- | --- |
| Selección buscable | `components/ui/SearchableSelect.tsx`, `PickerSheet.tsx` | SlimSelect con búsqueda asíncrona, AbortSignal, acción contextual de creación y hoja táctil. Usar para suplidor, productos, unidad y catálogos verificados; activar `sheet` y `touch` para teléfono/tableta. |
| Contenedor y confirmación | `components/ui/PageHeader.tsx`, `AppDialog.tsx`, `Views/clientes/Pagination.tsx` | Base visual existente; controles táctiles de 44 px limitados al módulo nuevo. No cambiar componentes compartidos utilizados por Prefactura. |
| Proveedores: contratos y lecturas | `api/Suplidores.ts`, `schema/suplidorSchema.ts`, `Types/suplidor/index.ts` | GET `/api/suplidores` admite search/includeInactive/page/pageSize/signal; GET `/{supplierId}` y `/catalogos`. La entidad conserva código, nombre, identificación, condición, estado y otros campos; su significado comercial en compras requiere investigación. No suponer que el permiso de orden permite mantener suplidores. |
| Alta contextual de proveedor | `Views/SuplidoresView.tsx`, `store/useSuplidorStore.ts`, `api/Suplidores.ts` | El formulario está integrado en la página. `createSuplidor` devuelve la entidad creada, pero `useSuplidorStore.crear` reduce el resultado a boolean y pierde el código necesario para seleccionarla. Extraer un diálogo específico o consumir una operación que devuelva la entidad, únicamente si el flujo/permisos lo autorizan. Acción claramente rotulada dentro de SlimSelect y selección al recibir éxito. |
| Búsqueda histórica de proveedor | `Views/CuentasXpagar/SearchSuplidor.tsx` | No usar directamente como selector operacional: carga con includeInactive=true, usa tabla/dialog manual y store global cuya carga no recibe AbortSignal. Sustituir en el módulo nuevo por SlimSelect sin modificar el flujo CxP. |
| Productos generales | `api/Inventory.ts` | Existen schema Inventory y GET `/api/inventario/obtener-items`, `/obtener-item/{id}`. No confundir precios de venta con costo de compra ni heredar validación de stock disponible. Backend debe entregar lookup autorizado, unidades y valores propuestos del proceso verificado. |
| Editor y unidades de ajustes | `modules/inventoryAdjustments/InventoryAdjustmentsPage.tsx`, `adjustmentApi.ts` | Patrón útil de búsqueda producto, selección unidad, caché, cancelación de búsqueda, error y conservación de líneas ante fallo. Su contrato solo admite unidades activas de factor 1 y dos decimales; no sirve como contrato de órdenes ni debe copiarse su validación/cálculo. |
| Editor de ventas | `Views/facturas/components/facturacionShared.tsx` | QuickAddLine/LineTable muestran patrones de selección y edición; contienen semántica de venta, helpers monetarios DOP y restricciones de disponibilidad. No acoplar el nuevo editor de compras a estos componentes ni alterar estos shared porque alcanzan Prefactura. |
| Historial nuevo | `modules/documentHistory/*`, rutas actuales de compras | Reutilizar la navegación y consulta ya existentes. El detalle genérico es de lectura y no contiene identificadores completos ni tokens necesarios para reconstruir un editor seguro. Crear un contrato editable separado, no convertir fields de texto a comandos. |
| HTTP y acceso | `lib/http.ts`, `modules/security/access.ts`, `PermissionAccess.tsx` | Conservar solicitar/Zod/ProblemDetails, sesión/CSRF y permisos centrally. El permiso 12 está confirmado para consulta; create/modify/cancel deben ratificarse en especificación y API, no derivarse de que el usuario pueda consultar. |

## Contratos que backend debe publicar antes del editor

Las rutas de escritura no se proponen como existentes. Se requiere una entrega explícita con ejemplos ficticios de:

1. **Opciones y lookups del proceso:** suplidores permitidos con búsqueda/paginación, producto/unidad y factor aplicable, almacenes, condiciones, monedas/tasa y demás catálogos efectivamente presentes. Contrato de costo propuesto y editabilidad, impuestos/exención, permisos y límites/precisión de cada campo. Lookup accesible con permiso operacional sin exigir administración de catálogos.
2. **Documento editable:** número, fecha, proveedor/códigos guardados, moneda/tasa, estado y capacidades canEdit/canCancel/etc.; identificador estable de cada renglón, unidad/factor y valores guardados; versión/concurrencia. No reconstruir el documento desde el catálogo actual ni desde el DTO de historial.
3. **Comando y respuesta de registro/modificación:** campos admitidos, nulabilidad, longitudes, precisión, redondeo por línea/documento y qué calcula el servidor. Número definitivo y desglose de importes calculados en respuesta. No enviar totales derivados por el cliente como autoridad.
4. **Consistencia y errores:** token de concurrencia, clave de idempotencia/reintento, tratamiento de respuesta perdida, duplicados, estados no editables, períodos cerrados y referencias eliminadas/inactivas. ProblemDetails con errores por campo/renglón y códigos que la UI pueda distinguir sin analizar mensajes SQL.
5. **Recepción/cancelación:** vínculo verificable orden→compra, saldo por renglón y efectos del cambio/anulación. No presentar botones de recepción/cancelación hasta que su contrato y reglas estén verificados.

## Archivos previstos, aún pendientes de autorización funcional

Propuesta: módulo vertical `modules/purchaseOrders` con `PurchaseOrdersPage.tsx`, `PurchaseOrderEditor.tsx`, `PurchaseOrderLines.tsx`, `purchaseOrderApi.ts` (schemas Zod manuales), `purchaseOrderDraft.ts` y pruebas focalizadas de contratos/errores. Mantener `modules/documentHistory` como consulta reusable; integrar registro/historial de órdenes sin modificar Prefactura ni extraer sus helpers. El componente de creación contextual de suplidor solo se añade si el contrato confirma que puede crearse desde este flujo.

Borrador propuesto en memoria, separado de las entidades y totales guardados. Conservar texto decimal mientras se edita, incluidas entradas incompletas, y validar al confirmar el renglón conforme a la precisión final. Conservar datos al fallar validación/registro y advertir antes de descartarlos. Limpiar al cambiar sesión/contexto. No añadir localStorage ni persistencia automática sin especificar alcance/retención. Bloqueo síncrono de envío con ref más estado visual; reutilizar la clave de idempotencia según el contrato en reintentos. Un boolean saving por sí solo no garantiza ausencia de duplicados.

## Gaps que impiden implementar ahora

Pendientes: evidencia REA actual del formulario; conexión Development verificable; campos/obligatoriedad, unidad/factor, costo/precio, descuento/impuestos/flete, límites/precisión, numeración y estados/transiciones; permisos de acciones; concurrencia/idempotencia; integración con recepción/CxP/inventario. La spec actual autoriza solamente consulta y no cubre estos comandos.

Este entregable modifica solo documentación. No se verificó runtime comercial ni persistencia y no se ejecutaron guardados/autenticación ni escrituras SQL. Se inspeccionaron fuentes estáticas; algunos reads adicionales fallaron por `helper_sandbox_lock_failed` antes de iniciarse, sin elevar permisos. Las pruebas futuras del editor deben usar fakes/mocks y QA a tamaños reales, seguida de test/build/lint globales.
