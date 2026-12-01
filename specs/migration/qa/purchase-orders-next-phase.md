# QA preparatoria de órdenes de compra y recepción

Fecha: 2026-10-17. Estado: criterios propuestos, **sin gate de implementación operativa**. Se leyeron `AGENTS.md` vigente, la especificación de consultas y SPEC 11. Esta última sigue siendo borrador histórico; no autoriza inferir reglas ni usar sus referencias superadas a Orval. No se modificó código de producción, no se ejecutaron pruebas completas adicionales ni se accedió a SQL desde esta auditoría.

Referencias: [consultas implementadas](../remaining-process-screens-spec.md), [QA de consultas](remaining-screens-validation.md), [auditoría del entorno de pruebas](test-isolation-audit.md). La investigación REA/MCP y la conexión Development corresponden al coordinador/backend; sus hallazgos deben preceder una nueva especificación compartida de comandos.

## Certeza y puertas pendientes

**Confirmado por código/documentación actual:** las órdenes tienen consulta con permiso 12, compras con 13 y devoluciones con 14; existen cabeceras/detalles y procedimientos identificados en la evidencia histórica de L. Los lectores preservan valores guardados y rechazan identidad ambigua. Ese contrato de lectura no es un contrato de registro ni acredita precisión admitida por parámetros XML/procedimientos.

**Conexión confirmada:** Development efectivo incluido User Secrets fue autorizado y coincide con MCP en L/duke. [Evidencia](../evidence/remaining-effective-development-target.json). **Pendiente esencial:** confirmar formulario/programa legacy efectivo y variantes (incluida la orden cementera), estados, permisos por operación, cálculos y efectos completos; profundizar dependencias y salvaguardas de edición. Ninguna creación/modificación/recepción real puede ejecutarse para investigar o verificar.

Antes de escribir comandos debe existir una tabla aprobada por investigación con cada regla, evidencia, certeza, entrada, resultado esperado y caso QA. No se habilitan acciones cuyo resultado monetario, estado o persistencia siga ambiguo. Si los objetos existentes no soportan una garantía necesaria, documentar la limitación y mantener esa parte pendiente; no crear ni modificar objetos SQL.

## Preguntas de investigación que fijan el oráculo QA

1. ¿La orden se guarda como borrador o se procesa inmediatamente? ¿Qué significan exactamente `nulo`, `estord`, `procesado` y la compra vinculada? ¿Puede tener varias recepciones/compras y cómo se identifican sin depender de un número externo no único?
2. ¿De dónde proceden proveedor, condición, moneda/tasa, fecha, vencimiento, almacén, comprador, precio/costo y factores? ¿Qué valores se conservan y cuáles pueden editarse? ¿Qué comportamiento tienen maestros inactivos, ausentes o duplicados?
3. ¿El precio incluye impuesto? ¿Se aplican descuento de línea, global y flete antes o después del impuesto? ¿Hay exención, tasa distinta, moneda alterna, reglas especiales o importes manuales? ¿Dónde y a cuántos decimales se redondea cada paso?
4. ¿Qué cantidades, precios, porcentajes y conversiones admite realmente el procedimiento, y qué límites más estrictos impone el formulario? ¿Se conservan productos repetidos por posición/unidad? ¿Hay unidades de compra distintas de la base?
5. ¿Cómo se genera el número y cuál es su alcance de empresa/sucursal? ¿Qué determina un duplicado? ¿Qué garantía existente hay ante doble envío, reintento tras respuesta perdida o edición simultánea web/legacy?
6. ¿Qué puede modificarse antes/después de recepción parcial o total? ¿Se puede reducir por debajo de lo recibido, sustituir proveedor/moneda/unidad o eliminar una línea recibida? ¿Cómo se representa el saldo pendiente?
7. ¿Recepción de orden y registro de compra son la misma operación? ¿Se permite recepción parcial, excedente, faltante, artículo no pedido, compra directa o varias órdenes en una compra? ¿Qué referencia fiscal/comercial es obligatoria o única?
8. ¿Qué efectos producen crear, editar, recibir y anular en cantidades recibidas, inventario/costos, CxP, contabilidad, numeración y auditoría? No asumir que guardar una orden carece de efectos. ¿Qué período/fecha y permisos exigen esos efectos?

Las respuestas deben conservar diferencias deliberadas respecto al legacy con justificación explícita. La frecuencia de una fórmula entre filas históricas no basta para declararla regla universal.

## Matriz de aceptación futura con dobles

Cada fila sigue pendiente de especificación y ejecución. El resultado concreto se obtiene de la evidencia verificada, no de este plan.

| Caso | Estímulo | Verificación exigida |
| --- | --- | --- |
| OC-01 Alta válida | Cabecera y dos líneas con valores permitidos. | API recalcula conforme a reglas verificadas, identifica documento inequívocamente y devuelve estado/cabecera/detalle coherentes. Comparar XML/contrato de procedimiento, sin SQL real. |
| OC-02 Permisos | Anónimo, consultar solo, crear solo, modificar solo y permiso de otro proceso. | 401/403 antes de abrir conexión o ejecutar comando cuando corresponde. Confirmar permiso/capacidad efectiva de cada operación antes de codificar el esperado. |
| OC-03 Contexto | Cliente envía actor/sucursal/empresa diferentes. | Contexto autorizado del servidor prevalece; aislamiento y error según contrato verificado. No confiar en campos del navegador. |
| OC-04 Cabecera inválida | Proveedor inexistente/inactivo, fecha inválida, referencia excesiva o moneda no admitida. | Error de campo/negocio trazable y cero ejecución mutante en el doble. Límites obtenidos del contrato efectivo. |
| OC-05 Líneas inválidas | Vacío, producto/unidad no permitidos, cantidad cero/negativa, exceso de escala o longitud. | Rechazo antes de persistir; no redondear silenciosamente una cantidad que el contrato prohíbe. |
| OC-06 Precisión y redondeo | Fracciones límite, descuentos, impuesto incluido/excluido, exentos y flete. | Vectores de cálculo con resultados independientes y revisados; cubrir orden de operaciones y acumulación de centavos. No copiar el algoritmo productivo como oráculo. |
| OC-07 Moneda y tasa | Dos monedas, tasa fraccionaria y tasa no válida. | Identidad de moneda, tasa y montos preservados según regla; no sumar monedas distintas ni aceptar totales arbitrarios del cliente. |
| OC-08 Identidad de líneas | Mismo producto en dos posiciones/unidades. | No combinar por código cuando el legacy distingue posiciones; modificaciones/recepciones apuntan al renglón exacto. |
| OC-09 Edición válida | Abrir, cambiar una línea, agregar otra y guardar con permiso correspondiente. | Cambios admitidos según estado; importes recalculados centralmente y referencias conservadas. |
| OC-10 Edición restringida | Documento recibido parcial/total, anulado o vinculado. | Aplicar transiciones y restricciones verificadas; no borrar efectos ni documentos para simular modificación. |
| OC-11 Edición simultánea | Dos clientes leen la misma versión y guardan cambios distintos. | Segundo comando no pierde cambios silenciosamente; la garantía real depende del mecanismo existente verificado. Fake demuestra rama de conflicto, no bloqueo SQL/legacy. |
| OC-12 Numeración | Altas simultáneas, fallo del SP y respuesta perdida. | No inventar número antes de confirmación; verificar garantía existente y comportamiento de reintento. No prometer idempotencia duradera basándose sólo en memoria del proceso. |
| OC-13 Fallo intermedio | Procedimiento devuelve error, varios resultsets, falla de lectura posterior o transacción ya abortada. | Ningún éxito falso; límites transaccionales y manejo de rollback comprobados con fake. No ejecutar una escritura real aunque luego se haga rollback. |
| OC-14 Serialización | Cultura española y caracteres especiales en comentario/descripción. | XML/JSON válido, decimales invariantes, nulos y longitudes preservados; sin concatenación peligrosa. |
| RC-01 Recepción completa | Recibir todos los renglones pendientes. | Cantidades, vínculos y estado final según evidencia; efectos esperados de inventario/CxP/contabilidad comprobados por llamadas al doble. |
| RC-02 Recepciones parciales | Dos recepciones sucesivas de una línea. | Acumulado/saldo por identidad de línea y estado intermedio/final correctos según regla. No recalcular con una clave de producto ambigua. |
| RC-03 Exceso y faltante | Cantidad superior a pendiente, cero o rechazo parcial. | Rechazo o tolerancia sólo si está verificada; no asumir que la regla de devoluciones se aplica a recepción. |
| RC-04 Conversión de unidad | Unidad de compra distinta, factor fraccionario y costo asociado. | Cantidad base, costo y saldo conforme al procedimiento verificado; cubrir escala en ambos sentidos. |
| RC-05 Identidad de compra | Factura externa repetida, proveedor distinto, referencia/NCF/vínculo ambiguos. | Aplicar unicidad real y evitar cruzar detalles; no inventar clave compuesta o seleccionar el primer registro. |
| RC-06 Recepción concurrente | Dos recepciones sobre el mismo saldo pendiente. | Garantía de no exceder saldo conforme a mecanismo existente; el fake debe reproducir conflicto y repetición, sin afirmar prueba real de concurrencia SQL. |
| RC-07 Efectos cruzados | Falla al coordinar inventario, CxP o contabilidad. | Resultado y atomicidad del contrato verificado; no compensar mediante escrituras ad hoc no investigadas. |
| UX-01 Flujo táctil | Buscar proveedor/producto, elegir unidad, editar cantidad y revisar desglose. | SlimSelect buscable, controles táctiles, lectura de cantidades/importes, teclado adecuado y foco útil. Creación contextual sólo si tiene contrato soportado. |
| UX-02 Error y reintento | Timeout, pérdida de conexión o conflicto después de pulsar guardar. | Borrador conservado y mensaje recuperable. Diferenciar rechazo confirmado de resultado desconocido; prevenir doble envío. |
| UX-03 Entrada múltiple | Doble toque, Enter y atajo durante solicitud pendiente. | Una sola petición desde la UI; API debe tener su propia protección verificada. Rehabilitar acciones después del fallo sin perder datos. |
| UX-04 Consulta posterior | Operación simulada satisfactoria y reapertura del historial. | Se muestra documento retornado/consultado, sin conservar importes de un borrador distinto; filtros y navegación existentes no regresan. |
| UX-05 Tamaños y accesibilidad | 390×844, 768×1024 y 1440×900, teclado/touch. | Registrar tamaños realmente ejecutados; probar edición/recepción además de distribución, foco de errores/diálogos y navegación. |

## Datos sintéticos y niveles de evidencia

Preparar proveedor/productos ficticios, gravado/exento sólo cuando existan esas variantes, dos monedas, unidades/factores, productos repetidos por posición, referencias ambiguas, documentos en cada estado confirmado y recepciones parciales. Generar importes esperados desde una hoja de casos revisada o cálculo independiente, no desde `makeDocument` ni el servicio bajo prueba.

Separar evidencia de cálculo puro, contrato XML/HTTP, orquestación con `DbConnection` de memoria, interacción navegador y metadatos SQL Development. Ninguna de ellas por sí sola demuestra ejecución/persistencia del procedimiento ni paridad runtime del formulario original. Mantener esas limitaciones explícitas mientras rija la prohibición de escrituras.

## Cierre de la futura fase

Investigar y resolver reglas esenciales → publicar especificación y contratos → backend → frontend → ejecutar casos con dobles y navegador → corregir y repetir afectados → consolidar test/build/lint auditados. Este documento no autoriza registrar ni recibir órdenes en ninguna base de datos. No se reejecutó la suite completa en esta pasada documental.
