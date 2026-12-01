# Validación de edición de referencia del inventario inicial

Fecha: 2026-10-18. [Contrato compartido](../opening-reference-spec.md). Implementado en Application/Infrastructure/API y módulo React openingInventory. Alcance exclusivo de referencia en documento pendiente; no implica alta, edición de conteos ni procesamiento/cierre. Prefactura y configuración de conexión intactas. Ninguna escritura real ejecutada.

## Verificación automatizada

- `npm run test`: correcto, **389 backend aprobadas, 6 omitidas, 395 totales; 209 frontend aprobadas en 25 archivos**. Última ejecución después de la corrección de contraste. Cuatro omisiones SQL optativas y dos cancelaciones reales prohibidas; variables SQL opt-in retiradas del proceso de pruebas.
- `npm run lint:web`: correcto, sin errores; advertencias históricas ajenas a este cambio.
- `npm run build`: correcto, .NET sin advertencias/errores, TypeScript/Vite/PWA y preparación IIS completados. Advertencia histórica de chunks superiores a500kB. No hay despliegue.

35 pruebas backend nuevas: 25 sobre servicio/proveedor simulado y 10 HTTP. Cubren entrada inválida sin conexión, identidad ausente/duplicada, anulados/procesados/contabilidad/desconocidos, fechas con hora que el SP truncaría, ámbito fuera de tinyint, líneas no conservables, detalle modificado tras revisión, dependencia nueva, referencia sin cambios, actor autenticado, XML escapado con cantidades4/costo6 exactos, procedimiento y parámetro únicos, resultados múltiples/contradictorios, rollback interno y postcondiciones de cada campo. Las referencias no cambian cantidades ni aplican fórmulas nuevas. La fábrica HTTP lanza ante cualquier apertura SQL; los diez casos comprueban cero aperturas y autentican exclusivamente en memoria. Permisos Consultar/Modificar15, CSRF, sesiones revocadas y cambio obligatorio de clave cubiertos.

Siete pruebas nuevas del cliente verifican GET sin escritura, PUT con solo referencia/huella, referencia vacía, conflicto sin reintento automático, contratos incompletos, huella inválida y número codificado/estado no editable.

## Navegador realmente ejecutado

Chrome DevTools MCP del coordinador en contexto aislado, Vite5199 y API sintética5198 exclusivamente en memoria, sin SQL ni proxy real. El harness se amplió con las dos rutas y rechazo409 inyectable. Sus fixtures activos reflejan fecha sin hora y el sentinel1900-01-01 de Procesado; no constituyen un oráculo de lógica SQL.

| Tamaño | Ancho del diálogo | Resultado |
| --- | --- | --- |
| 390 × 844 | 352 px | Editor e input50 visibles, sin desbordamiento horizontal de página/formulario. |
| 768 × 1024 | 730 px | Editor visible, sin desbordamiento horizontal de página/formulario. |
| 1440 × 900 | 1152 px | Editor y confirmación visibles, sin desbordamiento horizontal de página/formulario. |

Flujo móvil: cambiar referencia, confirmar con409 inyectado; se conserva el borrador, desaparece la confirmación y exige revisar estado. Revisión explícita conserva el texto. Tras nueva confirmación por doble clic se registra **un solo PUT adicional** (dos en total contando el rechazo anterior), se deshabilitan confirmar/cierre durante envío y el detalle recarga la referencia guardada. No hubo reintento automático. Solo consulta: editor oculto y cero solicitudes de reference-review/PUT. Documento de estado no editable: motivo visible y sin input. Se añadió y revalidó también la referencia actualmente guardada separada del borrador, para comparar ambos valores tras conflicto o respuesta perdida.

Capturas sintéticas revisadas: [móvil](../evidence/qa-opening-reference-mobile.png) y [escritorio](../evidence/qa-opening-reference-desktop.png). Medidas/casos: [evidencia](../evidence/opening-reference-ui-2026-10-18.json).

Incidencia corregida, severidad media: el aviso de guardado del historial compartido empleaba colores de preferencia oscura sobre tarjeta clara, con contraste insuficiente. Reproducción: éxito sintético bajo preferencia oscura del sistema y aplicación clara. Se fijaron colores del aviso acordes con su tarjeta. El componente nuevo mantiene colores legibles en la misma combinación; revalidación y suite global posteriores. No se alteraron estilos de Prefactura.

## Evidencia adicional y límites

[Catálogo de dependencias](../evidence/opening-dependencies-2026-10-18.json): L/duke, duke2, duke_comun; definiciones por contenido y metadatos de columnas/índices/triggers/FK. No aparecen triggers ni FK para estas tablas bajo la visibilidad actual. El comando revisa de nuevo las dependencias antes del SP. No se certifican persistencia real, tiempos/bloqueos efectivos, coordinación con clientes legacy, permisos internos del SP ni visibilidad completa de metadatos. Se verificaron con fakes la transacción y el rechazo de cambios inesperados.

Se inspeccionaron estáticamente ocho reportes FRX/FRT pertinentes y se buscaron campos clave en 217 reportes: [expresiones y hashes](../evidence/report-expressions-2026-10-18.json). invrepordenes002 imprime importe bruto `canord * preord` y muestra descuento/ITBIS/total desde valores guardados; no define su fórmula de captura. Los cuadres usan variables de reporte y conjuntos distintos; no prueba fórmula del formulario ni del cierre actual. No apareció la procedencia de Canant/Conant. No se ejecutaron reportes ni ejecutable legacy. Las altas/ediciones numéricas/recepción/cierre siguen pendientes de fuentes originales o evidencia equivalente suficiente; no se declararon terminadas por estas lecturas.
