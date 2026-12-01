# Auditoría de cobertura frontend del menú de procesos

Fecha: 2026-10-17. Fuente: imagen del usuario, rutas/componentes/clientes API actuales y [QA previo con fixtures](qa/remaining-screens-validation.md). Se releen AGENTS raíz y Web y [spec compartida](remaining-process-screens-spec.md). Esta auditoría no abre SQL, no inicia sesión ni consume APIs reales. La elección autorizada de Development efectivo y su comprobación corresponde al coordinador; no se declara validada desde frontend.

## Cobertura frente a la imagen

| Proceso de la imagen | Pantalla actual | Cobertura confirmada en fuente | Lo pendiente para migración operativa |
| --- | --- | --- | --- |
| Facturación | `/inventario/factura`, `/inventario/factura-general`, `/inventario/facturas` | Interfaces previas de emisión, historial y consulta/impresión; clientes API existentes. | Equivalencia legacy/runtime en Development no acreditada por esta auditoría. No se modifica. |
| Prefactura | `/inventario/prefactura` | Implementación previa y acceso existente. | Fuera del alcance por instrucción expresa; no se inspecciona ni modifica su flujo. |
| Devoluciones de ventas | `/inventario/devoluciones` e impresión | Cliente para búsqueda de factura, alta, historial, impresión y anulación. | No es pantalla ausente. Validación runtime/persistencia comercial pendiente; no ejecutar escrituras reales. |
| Ajustes de inventario | `/inventario/ajustes` e impresión | Registro, opciones/productos/unidades, historial, consulta e impresión; cancelación condicionada por contrato. | No es pantalla ausente. Cancelación no se habilita instalando/cambiando SQL; conservar límites vigentes. |
| Cotizaciones | `/inventario/cotizacion` e impresión | Consulta, alta/modificación, anulación e impresión en el cliente existente. | No duplicar ni cambiar reglas; equivalencia runtime no se infiere de la existencia del código. |
| Pedidos | `/inventario/pedido` e impresión | Consulta, alta/modificación, anulación e impresión en el cliente existente. | No duplicar ni cambiar reglas; conversiones y dependencias requieren su propia evidencia. |
| Orden de compras | `/inventario/ordenes-compra` | Historial, filtros, paginación y detalle guardado, únicamente GET. | Falta editor/registro/modificación/anulación, opciones operacionales, numeración, cálculos y enlace de recepción verificables. |
| Compras | `/inventario/compras` | Historial y detalle guardado, únicamente GET. | Falta registro/recepción, selección de orden y saldos recibibles, efectos comerciales/contables y cancelación verificados. El detalle CxP existente no los sustituye. |
| Devoluciones de compras | `/inventario/devoluciones-compra` | Historial y detalle guardado, únicamente GET. | Falta factura origen, cantidades retornables, editor y registro/anulación, cálculos y efectos de reversión verificados. |
| Inventario inicial | `/inventario/inventario-inicial` | Consulta de apertura guardada, cantidades y conversiones actuales/anteriores y costo persistido. | Falta apertura editable/registro y reglas verificadas de repetición, estado y efectos de existencias. No transformar ajustes en apertura. |
| Cuadre de caja | `/inventario/cuadre-caja` | Consulta de cuadre guardado, denominaciones, montos/diferencia y documentos asociados. | Falta captura de conteo, selección del período/documentos, cierre y tratamiento de concurrencia verificados. Caja chica no equivale a cuadre. |

Las once entradas de la imagen tienen destinos web; cinco destinos nuevos siguen siendo consultas. Una entrada visible no representa un proceso transaccional terminado. El menú expone solo rutas del alcance implementadas y autorizadas; Facturación se presenta como tres accesos existentes, mientras Compras agrupa tres procesos. No se añaden accesos ficticios de registro.

## Revisión de las cinco consultas actuales

Confirmado en código: cliente común de solo dos operaciones GET, tipos Zod, claves de ruta distintas para desmontar estado al cambiar de proceso, AbortController y descarte de respuestas anteriores, borrador de filtros conservado al abrir/cerrar detalle, códigos crudos de estado, importes persistidos sin suma entre monedas y precisión de hasta seis decimales. Los factores/cantidades anteriores de apertura y fecha/estado de documentos de caja se muestran sin derivar movimientos.

La selección móvil de «Todos los estados» se contrastó estáticamente con SearchableSelect/PickerSheet: elegir la opción de valor vacío emite cadena vacía y el filtro omite rawStatus; no se confirmó defecto que justifique cambiar esos shared. No se modifican porque también participan en otros flujos.

La QA previa ejecutó cinco listados/detalles a 390×844, 768×1024 y 1440×900, además de escenarios representativos de error/reintento/filtros/permisos. Son evidencias de fixtures anteriores; esta auditoría no las vuelve a presentar como ejecución nueva ni como runtime real.

## Hallazgo adicional FE-C01

- Severidad: menor; recuperación alternativa disponible mediante Buscar, que vuelve a página 1.
- Reproducción: consultar página 2 de un listado con más de veinte documentos; Actualizar devuelve una página vacía porque ahora existen menos de veinte resultados, conservando page=2 y totalPages=1.
- Esperado: una acción directa para volver a una página con resultados conservando los filtros aplicados.
- Actual confirmado en fuente: DocumentHistoryPage muestra Pagination únicamente cuando items.length>0. En la rama vacía no existe botón para retroceder y la ayuda sugiere modificar los filtros, aunque estos pueden ser válidos.
- Corrección implementada, limitada a DocumentHistoryPage.tsx: mostrar «Volver a primera página» cuando una respuesta vacía tenga page>1 y reenviar el mismo filtro aplicado con page=1. La acción activa carga y limpia el error anterior; no usa los valores aún no aplicados del formulario. No se modifica Pagination ni rutas/permisos/componentes de Prefactura.
- Reproducción y revalidación de navegador con fixture: solicitadas a QA; se documentarán antes de declarar el caso cerrado.

No se descubrieron otras correcciones funcionales justificadas mediante las fuentes revisadas. Los formularios de registro/recepción/cierre siguen bloqueados por reglas esenciales pendientes, no por falta de componentes visuales. [Handoff del editor de órdenes](frontend-purchase-order-editor-handoff.md) enumera las dependencias y contratos requeridos para la siguiente fase.

La [profundización backend de órdenes](backend-remaining-coverage.md#profundización-para-el-editor-de-órdenes-de-compra), contrastada por ese agente con Development efectivo autorizado, concreta la brecha: el lector omite tipos de orden/impuesto, total de costo, unidad por código y algunos valores de descuentos/conversión/recepción. Su DTO no basta para editar. El procedimiento de órdenes tampoco presenta almacén, condición de pago o tasa de cambio de cabecera; no añadir esos controles por analogía con Compras. La fórmula monetaria del formulario sigue pendiente, y la rama de modificar puede resetear anulación/vínculos/recepción mientras omite persistir cambios de moneda. No se abrirá un editor basándose en el historial ni en esos efectos sin especificar protecciones y diferencias deliberadas.
