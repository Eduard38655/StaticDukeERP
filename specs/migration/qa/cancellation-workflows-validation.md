# Validación de cancelaciones de órdenes y cuadres

Fecha: 2026-10-18. Resultado: alcance implementado y validado con dobles, sin ejecutar escrituras en ninguna base. No equivale a completar las cinco pantallas operativas. Coordinación: investigación raíz, backend, frontend y QA; contratos en [órdenes](../procurement-workflows-spec.md) y [cuadres](../cash-cancellation-spec.md). Prefactura no se modificó.

## Resultado de comandos obligatorios

Última ejecución después de corregir la interfaz:

| Comando | Resultado real |
| --- | --- |
| `npm run test` | Correcto: backend 354 aprobadas, 6 omitidas, 360 totales; frontend 202 aprobadas en 24 archivos. |
| `npm run build` | Correcto: .NET sin errores ni advertencias; TypeScript, Vite, PWA y preparación de dist para IIS completados. Advertencia existente de chunks mayores de 500 kB. No se publicó. |
| `npm run lint:web` | Correcto, sin errores; advertencias históricas conservadas. |

Las seis omisiones corresponden a cuatro consultas SQL optativas y dos cancelaciones reales prohibidas. No se habilitaron conexiones de pruebas SQL. La compilación no certifica persistencia real.

## Cobertura de API y lógica

- Órdenes: estado abierto, cabecera única, sucursal, recepción/vínculos/procesado, huella vigente, actor autenticado, cinco parámetros tipados del SP existente y conservación de cabecera/detalles. Resultados vacíos, duplicados, contradictorios o errores posteriores no producen éxito; rollback interno invalida commit.
- Cuadres: cabecera y multiconjunto de ventas/ingresos de ambas empresas, identidad global única por fuente, sucursal y versión. Cuatro parámetros exactos; verificación posterior de cabecera, ausencia de marcas antiguas y existencia de cada identidad original con `faccer=0` en su fuente y sucursal. El proveedor ADO.NET simulado comprueba orden de lecturas/bloqueos y transacción. Las pruebas focales de caja suman 32 casos aprobados.
- HTTP: anonimato, permisos propios de Consultar/Cancelar, CSRF, cambio obligatorio de clave, revocación de sesión, actor manipulado en cuerpo/cabecera, enlace de fechas y respuestas de error. La fábrica global de conexión lanza ante cualquier apertura; todos estos casos comprueban cero aperturas SQL. Login/auditoría se sustituyen por memoria.
- Cliente: trece casos nuevos de Axios/Zod cubren ambos contratos, contenido del comando, ausencia de actor enviado, números codificados, cancelación de petición, rechazo de respuesta inválida y ausencia de reintento automático tras conflicto.

La [compilación de nueve SELECT](../evidence/cancellation-select-compilation-2026-10-18.json) se realizó con TOP(0), sin filas comerciales ni ejecución de procedimientos. Confirma columnas/tipos de esas lecturas; no prueba su rendimiento ni la ejecución del comando.

## Interacción real en navegador con API sintética

Chrome DevTools MCP del coordinador, contexto aislado y harness local sin SQL ni proxy hacia servicios reales. Evidencia: [mediciones](../evidence/cancellation-ui-2026-10-18.json). El harness se detuvo y la pestaña propia se cerró al finalizar.

| Pantalla | Tamaños realmente revisados | Resultado |
| --- | --- | --- |
| Cancelación de orden | 390 × 844 | Sin desbordamiento horizontal; fecha/motivo conservados tras 409; exige revisión explícita y nueva confirmación. Doble clic envía un único POST adicional después del rechazo previo. Recarga estado guardado y oculta formulario al anular. |
| Cancelación de cuadre | 390 × 844, 768 × 1024, 1440 × 900 | Sin desbordamiento de página/formulario. Aviso de ambas empresas y conteos con nombres de negocio visibles. |
| Cancelación de cuadre, confirmación | 1440 × 900 | Doble clic: un POST; durante envío se deshabilitan confirmar y cerrar. Tras éxito, consulta estado guardado y oculta formulario. |
| Usuario de solo consulta | Documento activo de cuadre | No aparece región de cancelación y no se solicita endpoint de revisión. |

Capturas sintéticas: [orden en móvil](../evidence/qa-cancel-order-mobile-confirm.png), [cuadre en escritorio](../evidence/qa-cancel-cash-desktop-confirm.png).

Incidencia corregida, severidad media: con preferencia oscura del sistema y tarjeta clara de la aplicación, las variantes de texto oscuro/claro de la nueva confirmación producían contraste insuficiente. Reproducción: abrir confirmación bajo esa combinación. Esperado: motivo/fecha y advertencia legibles; observado: texto demasiado claro. Corrección: colores de confirmación coherentes con la tarjeta existente, solo en el componente nuevo. Revalidación visual en móvil/escritorio correcta. Se corrigió además el singular «1 documento» antes de la última ejecución de pruebas/build/lint.

## Límites y alcance pendiente

No se ejecutaron SP mutantes, autenticaciones contra SQL real, pruebas con rollback real, migraciones ni cambios de configuración. Quedan sin verificar persistencia, interoperabilidad concurrente con legacy, bloqueos efectivos, permisos internos/auditoría del SP y rendimiento en datos reales. La estrategia de bloqueos puede abarcar rangos amplios sin índices; tiene timeout por comando y no reintenta automáticamente.

| Función | Estado |
| --- | --- |
| Consulta de órdenes, compras, devoluciones de compras, inventario inicial y cuadres | Implementada; validación histórica enlazada desde el índice. |
| Revisión/cancelación de orden y cuadre | Implementada y validada con dobles y navegador sintético en esta fase. Persistencia real sin verificar. |
| Registro/edición de los cinco procesos, recepción y nuevo cierre/procesamiento | Pendientes de reglas esenciales verificadas del formulario y efectos. |
| Cancelación de compras y devoluciones de compras | Pendiente: defectos de predicados/orígenes confirmados en los procedimientos existentes; no se modifican las bases para corregirlos. |

Las fórmulas incompletas no se sustituyeron por reglas de ventas ni por importes confiados al navegador. La [investigación del ejecutable FoxPro](../evidence/foxpro-static-probe-2026-10-18.md) registra el intento adicional de obtener el código del formulario y su límite. No hay equivalencia comercial integral demostrada ni finalización del pedido completo.
