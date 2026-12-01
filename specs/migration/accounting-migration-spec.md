# Contabilidad legacy → DukeERP: investigación y contrato compartido

Fecha: 2026-10-23. Objetivo: migrar toda la contabilidad de C:\Sistema_SPS a la arquitectura existente con reglas y efectos verificados. Estado: investigación SQL ampliada; consultas y reportes verificados implementados; equivalencia operativa integral pendiente.

## Restricción de esta sesión

Por instrucción expresa del usuario, todo acceso SQL es SOLO LECTURA. No ejecutar INSERT/UPDATE/DELETE, SP mutantes, autenticación de aplicación con auditoría, cierres reales, ni pruebas que escriban aunque después hagan rollback. No modificar objetos SQL, permisos, configuración ni User Secrets. La corrección posterior del usuario selecciona (localdb)\MSSQLLocalDB con duke/duke2/duke_comun y autenticación SQL; sustituye al destino SERVER1\VILLA_LUBRI_NEW suministrado inicialmente. Credenciales solo en memoria/configuración local existente, nunca en entregables.

MCP identifica sus alias en L, SQL 17.0.1145.4. LocalDB está en ejecución y su utilidad informa versión 17.0.4025.3: son instancias distintas. La comprobación actual de las tres conexiones LocalDB falla con 18456; el error.log de esa instancia confirma estado 5 y categoría login_name_not_found. No se consultaron objetos contables en LocalDB ni se sustituyó por Windows/otra instancia. Se solicitó al usuario escoger conexión válida. [Diagnóstico actual, sin credenciales](evidence/accounting-localdb-access-2026-10-23.json).

**Continuación posterior:** tras la respuesta afirmativa, Windows permitió leer el catálogo de LocalDB y no listó las tres bases. Se anunció y continuó por la alternativa L: conexión directa con credenciales suministradas en memoria confirmó L y VIEW DEFINITION en duke/duke2/duke_comun, coincidiendo con MCP. [Resolución y configuración efectiva](evidence/accounting-connection-resolution-2026-10-23.json). Development ya usa L/duke mediante User Secrets; no se cambió configuración. El párrafo anterior conserva el diagnóstico histórico, no un bloqueo actual de acceso a L.

El intento anterior a SERVER1 falló y no resolvió DNS; se conserva como historia en la evidencia inicial. Metadatos de L son evidencia de L exclusivamente y no acreditan el contrato de LocalDB.

[Configuración estática del legacy local](evidence/accounting-legacy-target-2026-10-23.json): configuracion.DBF contiene servidor punto para duke y duke2. main.PRG/main_old.PRG referencian genmenprincipal/invmanentrada y no contienen literales del servidor solicitado. Esto no prueba conexión efectiva runtime y no autoriza sustituir el destino explícito.

## Fuentes y cobertura

- [Acceso REA/MCP actual](evidence/accounting-access-2026-10-23.json): REA 6.5.0, PE32 x86 y SHA-256 del ejecutable; recurso PE inspeccionado sin ejecutarlo. Ghidra/IDA no configurados y Hopper no compatible con el host.
- [Metadatos MCP actuales de L](evidence/accounting-mcp-metadata-2026-10-23.json): 11 tablas contables/de configuración; las cuatro definiciones de vistas no disponibles por permisos. Lista vacía de SP no prueba ausencia; describir pa_con_registros falla.
- [Cobertura backend](accounting-backend-coverage.md) y [frontend](accounting-frontend-coverage.md): hechos de código estático, sin certificación runtime legacy.
- [QA y gates](qa/accounting-plan.md).
- [Matriz de trazabilidad de los 15 procesos](accounting-traceability.csv), [menú corroborado en L](evidence/accounting-programs-2026-10-23.json) y [reportes inspeccionados](evidence/accounting-legacy-findings-2026-10-23.md).
- [Definiciones SQL actuales y reglas confirmadas](accounting-sql-contracts.md), [catálogo directo de tres bases](evidence/accounting-sql-catalog-2026-10-23.json), [calidad de datos agregada](evidence/accounting-data-quality-2026-10-23.json), [contrato de consultas/reportes](accounting-read-spec.md) y [QA de la entrega ampliada](qa/accounting-read-validation.md).
- SPEC 03 es antecedente de base implementada; no acredita contabilidad integral ni vigencia de Orval.
- Matriz histórica: legacy-process-web-matrix.csv, entradas 600/601/602/676/626/629–633/651–655 y dependencia 18. Se revalidará contra la instancia explícita; nombres por sí solos no determinan reglas.

## Mapa funcional y reglas por verificar

| Área | Uso/resultado requerido | Datos y efectos por verificar | Estado |
| --- | --- | --- | --- |
| Catálogo 600/651 | Consultar, mantener e imprimir jerarquía de cuentas | codcue/cuecon/tipcue/natcue/grucue/nivcue, bajas, balances iniciales y uso de auxiliares | Consulta actual confirmada en código; reglas legacy pendientes |
| Tipos 601 | Consultar/mantener tipos y numeración | codtip, ultsec, ver/numord y alcance empresarial de secuencia | Consulta actual confirmada; mantenimiento pendiente |
| Períodos 602/629 | Crear/consultar y cerrar/reabrir mes según permiso | Límites de fechas, superposiciones, estper, función de estado, dependencias de cierres | Consulta actual; transiciones pendientes |
| Asientos 676/626 | Buscar/ver, registrar, modificar, anular e imprimir según contrato real | Identidad, tipo/número, fecha, referencia/conceptos/NCF, líneas, cuenta, débito/crédito/orden, actor, permisos, posteo, concurrencia, auditoría | GET/POST básicos en código; contrato SP efectivo pendiente |
| Asientos de cierre 630 | Construir/revisar/procesar asiento de cierre | Cuentas de resultado, distribución, exclusiones, signos y precisión | Pendiente |
| Cierre anual 631 | Revisar y cerrar ejercicio | Períodos, cálculo, cuenta cierre, balance, duplicación, reversión y efectos | POST básico actual no prueba equivalencia |
| Balance inicial 632 | Postear saldos iniciales | Origen debini/creini, año destino, cuenta/grupo/naturaleza, duplicados | Pendiente |
| Pase a contabilidad 633/18 | Revisar/postear documentos origen | Inventario/ventas/compras/CxC/CxP/bancos, configuración, moneda/sucursal, asiento inverso, estado codtra y auditoría | Pendiente |
| Balanza 652 | Reporte por período/cuenta con totales | Apertura, movimientos, acumulados y signos/jerarquía | Pendiente |
| Mayor 653 / actividad 655 | Historial y saldo de cuenta | Arrastre, orden, estados, rango, auxiliares, moneda/empresa | Pendiente |
| Diario 654 | Reporte de asientos y cuadre | Orden, anulados, subtotales y permiso impresión separado de consulta 676 | Consulta básica existente no equivale al reporte |
| Estados financieros | Balance/resultado según formatos existentes | condbfestados/detestados/resultados, fórmulas y clasificación | Artefactos/tablas candidatos; flujo pendiente |

## Gate técnico independiente: defectos demostrables en código actual

Este gate autoriza correcciones que no cambian fórmulas legacy ni SQL y se validan íntegramente con dobles.

### Backend: precisión y estado de período

Confirmado: JournalEntryWriter serializa todos los importes con 0.00 después de que AccountingCommandService valida el balance decimal original. Ejemplo reproducible: dos débitos 0.006 y crédito 0.012 pasan el balance previo pero producen detalle 0.01 + 0.01 frente a 0.01.

Contrato corregido: rechazar un débito/crédito que no pueda representarse exactamente a dos decimales ANTES de consultar período o llamar al writer; no redondear entrada silenciosamente. Permitir valores matemáticamente exactos como 1.000. Error 400 Accounting.JournalEntryAmountPrecision. Conservar el requisito existente de balance y total positivo. No inventar en este gate reglas de reversión/negativos, elegibilidad de cuentas ni clasificación.

Solo PeriodLookupStatus.Activo habilita el writer. NoExiste/Cerrado conservan errores actuales y cualquier valor desconocido devuelve Accounting.PeriodStatusUnknown sin escribir. Manejar null/vacío y desbordamiento de suma como validación antes de writer para evitar 500 de entrada. No modificar SQL, parámetros ni transacción/SP sin definición verificada. Riesgos de resultados SP/transacción siguen abiertos.

Pruebas: el ejemplo 0.006/0.012 no llega a consultas/writer; centavos exactos balanceados sí llegan con período Activo; estado desconocido/Cerrado/NoExiste no llega al writer; vacío/descuadre conservan rechazo.

Contrato adicional de entrada: una colección nula/vacía conserva Accounting.JournalEntryEmpty; un desbordamiento decimal al acumular devuelve 400 Accounting.JournalEntryAmountOutOfRange antes de consultar. Esto valida representación y sumas del servicio, no certifica el rango monetario ni la elegibilidad SQL del destino pendiente.

### Frontend: consultas existentes y acceso

Mantener /contabilidad y permisos 600/601/602/676. Hacer navegable la ruta ya existente sin exponer otros módulos. Confirmar que las respuestas del rango viejo no reemplazan las del rango vigente y que un cambio/reset de sesión invalida solicitudes pendientes.

Validar fechas civiles reales y desde <= hasta antes de GET; mostrar mensaje de rango y mantener posibilidad de corrección. No modificar filtros SQL ni prometer inclusión de horas del día final sin investigación. Normalizar números solo desde valores finitos/strings numéricos no vacíos y rechazar NaN/infinito/textos inválidos. Conservar los contratos públicos de lectura. Filtros y tablas deben caber en teléfono/tableta y permitir desplazamiento interno de tablas.

Pruebas: contrato numérico inválido rechazado; respuesta fuera de orden ignorada; rango inválido no consulta; permisos siguen filtrando y /contabilidad es navegable. QA visual con API sintética, sin login/SQL reales.

## Secuencia para la migración integral

1. Resolver destino explícito e inspeccionar definiciones/tablas/vistas/funciones/SP/triggers/índices/FK y dependencias en las tres bases, siempre SELECT. No conceder permisos para solucionar acceso.
2. Correlacionar menú/formularios/reportes FoxPro con SQL, documentar reglas con certeza confirmada/inferida/pendiente y recuperar fuente o evidencia de interacción segura cuando falten fórmulas.
3. Publicar contratos por subfunción con cálculos/precisión/estados/permisos/errores/numeración/efectos/concurrencia verificados. Cada subfunción necesita su propio gate antes de desarrollo.
4. Backend implementa y entrega contratos; React usa módulos verticales, Zod/Axios/Zustand y SlimSelect para selecciones relacionales.
5. QA con dobles para escrituras y SELECT para evidencia real, más móvil/tableta/escritorio, correcciones y revalidación. Guardado/cierres reales permanecen sin ejecutar bajo esta restricción.

## Criterios de aceptación

- [x] Destino de investigación resuelto e identificado; coincidencia L/MCP y diferencia con LocalDB documentadas.
- [ ] Todos los procesos de contabilidad trazados a reglas verificadas y objetos existentes.
- [ ] Contratos de altas/ediciones/anulaciones/cierres/posteo/reportes completos y verificados.
- [ ] Backend y React cubren todos los contratos confirmados.
- [ ] Sin reglas monetarias o transiciones esenciales inferidas presentadas como confirmadas.
- [x] Gate técnico: precisión, estado desconocido, menú, rangos y respuestas fuera de orden corregidos y probados.
- [x] npm run test, npm run build y npm run lint:web pasan tras cambios, sin accesos SQL de escritura.
- [x] QA registra tamaños reales y evidencia de permisos/errores/interacción.
- [ ] Informe final separa código, pruebas sintéticas, lecturas SQL reales y limitaciones.

[Validación del gate técnico](qa/accounting-validation.md): 409 pruebas backend aprobadas y 7 omitidas; 249 frontend aprobadas; build/lint correctos. Nueve escenarios con API sintética, 390×844, 768×1024 y 1440×900. Sin persistencia SQL ni ejecución legacy. Estos resultados no cierran los criterios de migración integral anteriores.

## Riesgos abiertos

El acceso SQL directo a L resolvió la lectura de definiciones. El ejecutable FoxPro no está decompilado y no se localizaron formularios fuente; un reporte estático no define captura ni ejecución. El SP de cambio de cuenta referencia dos tablas ausentes, que no se crean. Los SP de registro y cierre conservan límites confirmados; no se amplían a ciegas. Falta el origen de BalAnt/balance/Resultado y las reglas de cierre mensual/posteo/pase. La restricción de solo lectura impide certificar persistencia real y cierre runtime. Las nuevas lecturas y los reportes651/654 sí están implementados y validados según su propio contrato acotado.
