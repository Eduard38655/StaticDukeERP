# Cobertura frontend de contabilidad y preparación de la migración integral

Fecha: 2026-10-23. Responsable: agente frontend. Estado: auditoría inicial y posterior implementación del gate técnico, según el apartado final. Las secciones de cobertura/incidencias conservan la línea base previa a las correcciones. Se leyeron `AGENTS.md`, `src/Presentation/Web/AGENTS.md`, `specs/03-contabilidad-general.md`, `specs/migration/README.md` y, para implementar, `accounting-migration-spec.md`.

## Alcance de esta evidencia y restricción vigente

La petición actual exige acceso **solo de lectura** a SQL y selecciona un servidor concreto. Esta instrucción sustituye para este trabajo las autorizaciones anteriores de escritura. Esta auditoría no abrió SQL, no ejecutó procedimientos, no arrancó la API real y no inició sesión. No modifica conexiones ni configuración. REA, verificación de destino MCP/directo y obtención de reglas legacy están a cargo del coordinador; este documento no certifica su resultado.

Las conclusiones marcadas **confirmadas** describen código inspeccionado, no comportamiento observado en navegador ni equivalencia comercial legacy. Las entradas de menú históricas proceden de la matriz existente y deben contrastarse con el legacy/destino actual. No se certifica que una funcionalidad termine o falte en el sistema completo solo por su presencia o ausencia en una pantalla.

La SPEC 03 dice «Implementado» y contiene referencias a Orval superadas por las instrucciones actuales: los contratos vigentes son manuales con Zod. Su estado histórico no acredita la migración integral solicitada ahora.

## Entrada, navegación y permisos confirmados en código

- `src/Presentation/Web/src/App.tsx:43` carga `Views/contabilidad/pages/ContabilidadPage.tsx` y registra `/contabilidad` en la línea 219 bajo `SessionGuard` y `MainLayout`.
- `modules/security/access.ts:51` permite la ruta a quien tenga **Consultar** en cualquiera de 600, 601, 602 o 676. `SessionGuard.tsx` comprueba sesión, cambio obligatorio de clave y autorización de ruta.
- `ContabilidadPage` monta cuatro secciones mediante `Access` y los hooks correspondientes comprueban el mismo permiso antes del GET: cuentas 600, tipos 601, períodos 602 y diario 676.
- `components/Navigation/MenuBar.tsx:269` declara el enlace «Contabilidad», pero el filtro `visibleItems` de la línea 411 solo admite rutas de inventario y excluye `/contabilidad`. Por tanto el enlace no se renderiza en el menú de escritorio, su rail ni el cajón móvil aunque el usuario tenga permiso. No se modificó ese filtro durante la auditoría.
- Los permisos de creación del API son distintos: 626/Crear para asientos y 631/Crear para cierre fiscal. No hay formulario en esta página que use esos permisos. Un usuario con solo esos permisos tampoco obtiene entrada a `/contabilidad` con la matriz de ruta actual.

## Matriz de funcionalidad actual

| Área | Evidencia frontend | Resultado estático | Pendiente para el alcance completo |
| --- | --- | --- | --- |
| Catálogo | `TablaCuentas.tsx`, hook `useCuentas`, GET `/api/accounting/accounts` | Muestra código, descripción y nivel; tabla con scroll y error genérico. Obtiene además tipo/naturaleza/grupo pero no los presenta. | Contrastar jerarquía, cuentas auxiliares/mayores, búsqueda, detalle y mantenimiento con el legacy. No existe editor contable en esta página. |
| Tipos de transacción | `TablaTiposAsiento.tsx`, hook `useTiposAsiento`, GET `/entry-types` | Tabla código/descripción con estados de carga/error. | Verificar propiedades y mantenimiento legacy antes de definir operaciones. |
| Períodos | `TablaPeriodos.tsx`, hook `usePeriodosContables`, GET `/periods` | Lista año, mes/descripción, fechas y estado 0=Activo/1=Cerrado. | Apertura, edición, cierre/reapertura mensual y reglas de períodos no están expuestos. No confundir cierre mensual con cierre fiscal. |
| Consulta de entradas | `DiarioGeneral.tsx`, GET `/journal-entries?desde&hasta` | Fecha inicial por mes actual; cada asiento muestra número, fecha, referencia, concepto, estado, cuentas y totales. | Búsqueda por número/tipo/cuenta, paginación, detalle de documento/origen y filtros adicionales deben derivarse de contratos confirmados. |
| Registro de entradas | `crearAsientoContable` y `crearAsiento` en API/store | Existe cliente POST y esquema de escritura, sin componente ni formulario que los invoque. | Contrato seguro, estados, numeración, líneas, validación, reglas de edición/anulación y concurrencia; después editor táctil. |
| Cierre fiscal | `crearCierreFiscal` y `cerrarPeriodo` en API/store | Cliente POST y esquema sin formulario, historial ni revisión de cierre visibles. | Revisar resultados/efectos y criterios del legacy; no ejecutar cierre real bajo esta autorización. |
| Impresión contable | Búsqueda en App, componentes contables y clientes | No se encontró ruta de impresión, PDF, exportación ni acción de impresión contable. | Mapear formatos legacy y permiso por reporte; cifras desde contrato verificado. |
| Reportes generales existentes | `api/Reports.ts`, `Views/Reportes*` | El contrato `/api/reports` contiene facturas, ventas, ticket promedio e ITBIS; no es un mayor ni balance contable. | No reutilizar su agregación comercial como regla contable. |
| Estados financieros | Búsqueda en el módulo, App y API contable | No se encontró UI para balance general, estado de resultados, configuración de estados o sus renglones. | Investigar si forman parte del legacy efectivo, sus filtros, acumulados, signos y fórmulas; los nombres de tablas de SPEC 03 no prueban flujo. |

## Trazabilidad legacy histórica que requiere investigación actual

Fuente: `specs/migration/legacy-process-web-matrix.csv:134` y `evidence/legacy-configured-processes.json`. La existencia de estos registros está documentada históricamente; su ejecución y reglas no se verificaron aquí.

| Programa | Pantalla/proceso configurado | Correspondencia web actual por código |
| --- | --- | --- |
| 600 / `conarccatalogo` | Catálogo de cuentas | Consulta parcial en `/contabilidad`; mantenimiento pendiente de investigar. |
| 601 / `conarctipos` | Tipos de transacción | Consulta parcial en `/contabilidad`. |
| 602 / `CONMANPERIODOS` | Períodos contables | Consulta parcial en `/contabilidad`. |
| 676 / `conconregistros` | Consulta de entrada de diario | Lista y líneas en `/contabilidad`. |
| 626 / `conproregistros` | Registro de entrada de diario | POST backend y cliente; no editor web. |
| 629 / `conprocierremes` | Cierre de mes | No se encontró UI dedicada. |
| 630 / `conprocierre` | Asientos de cierre | No se encontró UI dedicada; compartir nombre de programa no acredita equivalencia con cierre fiscal. |
| 631 / `conprocierre` | Cierre de fin de año | POST backend y cliente; no formulario web. |
| 632 / `conprocierre` | Posteo de balance inicial | No se encontró UI dedicada. |
| 633 / `conpropase` | Pase a contabilidad | No se encontró UI dedicada ni flujo para revisar documentos de origen. |
| 651 / `conrepcatalogo` | Reporte de catálogo de cuentas | No se encontró impresión con este permiso. |
| 652 / `conrepcatalogo` | Balanza de comprobación | No se encontró reporte web. |
| 653 / `conrepmayor` | Mayor general | No se encontró reporte web. |
| 654 / `conrepdiario` | Diario general | La consulta 676 no implementa por sí sola el reporte/permiso 654. |
| 655 / `conrepactividad` | Actividad de cuentas | No se encontró reporte web. |
| 18 / `invprocuentas` | Configuración de cuentas contables | Dependencia transversal histórica de inventario; no se encontró pantalla contable equivalente. Alcance exacto pendiente. |

## Contratos y estado del cliente

**Confirmado:** `Views/contabilidad/api/servicios.ts` usa `solicitar` de `lib/http.ts`, con Axios compartido, cookies, CSRF para comandos y validación Zod de respuesta. No se usa cliente generado. El cliente compartido invalida respuestas de otra sesión por epoch; `modules/security/resetStores.ts` incluye por glob el store contable en la limpieza de sesión.

Los GET devuelven arrays completos: cuentas, tipos, períodos y `{entry, lines}` para asientos. No hay metadatos de paginación. El store global tiene una sola ranura `asientos`; no conserva el rango asociado, AbortSignal ni secuencia de solicitud. Cada cambio de fecha lanza una consulta y la última respuesta en llegar se asigna sin comprobar si corresponde al rango visible. El epoch compartido evita cruces de sesión; no resuelve solicitudes fuera de orden dentro de una sesión. Este último efecto es una inferencia directa del flujo asíncrono; no se reprodujo en navegador aquí.

El contrato de lectura del asiento solo ofrece número/fecha/referencia/concepto/débitos/créditos/estado y líneas con cuenta/débito/crédito/orden. No entrega descripción de cuenta, tipo de entrada, actor, documento de origen, empresa, sucursal ni revisión para concurrencia. No inventar esos valores en UI ni agrupar documentos de varias fuentes por número si la identidad no está verificada.

`esquemas.ts:9` acepta cualquier string numérico mediante `Number(...)` y no valida finitud después de la transformación. Por construcción acepta `''` como 0 y `'no-numérico'` como `NaN`. Debe endurecerse al adoptar el contrato final para que los errores de API no se conviertan en montos/códigos aparentes. El esquema del estado solo admite 0/1; un estado nuevo produce error de contrato y no debe representarse como activo.

Los esquemas de escritura contienen `codigoUsuario` positivo y los POST lo envían. `AccountingController.cs:40` y `:50` pasan ese valor del cuerpo al comando. El origen confiable del actor requiere revisión backend; la UI no debe elegirlo para nuevas operaciones. No se ejecutó ningún POST para comprobarlo.

El esquema de asiento exige una línea o más, importes no negativos y compara suma de `number` con igualdad exacta. Puede aceptar un asiento de importe total cero si ambos lados suman cero; el backend contiene validación adicional. Puede rechazar sumas decimales conceptualmente iguales por representación binaria. Estas reglas latentes no están conectadas a un formulario actual y no constituyen el oráculo para fórmulas legacy.

## Incidencias y riesgos antes de ampliar la UI

| ID / severidad | Reproducción o inspección | Esperado | Actual / certeza |
| --- | --- | --- | --- |
| ACC-UI-01 / media | Inspeccionar enlace y whitelist de MenuBar | Una pantalla contable habilitada tiene acceso navegable para su permiso. | Ruta excluida de `visibleItems` para todo usuario. Confirmado estático; no navegador. |
| ACC-UI-02 / media | Cambiar rango dos veces mientras primer GET tarda | Datos visibles corresponden al rango visible. | Sin cancelación/versionado de rango; puede ganar respuesta anterior. Riesgo inferido, reproducción sintética pendiente. |
| ACC-UI-03 / media | Cambiar o vaciar fechas en `SelectorRangoFechas` | Validar formato/rango antes de consultar y ofrecer error específico. | Cada cambio consulta; no hay min/max ni comprobación desde<=hasta. Confirmado estático. |
| ACC-UI-04 / media | Respuesta con importe string inválido | Rechazo de contrato con número finito. | Transformación puede producir NaN/0. Confirmado por expresión; prueba automatizada pendiente. |
| ACC-UI-05 / media | Asiento balanceado con sumas decimales distintas en representación binaria | Validación monetaria coherente con precisión backend verificada. | Esquema latente usa igualdad exacta de number. Riesgo confirmado en diseño; sin formulario actual. |
| ACC-UI-06 / por investigar | Fechas de backend con fecha civil frente a ISO/UTC | Misma fecha comercial en zona autorizada. | `new Date(valor)` + fecha local y `toISOString()` para límites; contrato de fechas debe fijarse. No se declara fallo en Santo Domingo sin casos. |
| ACC-UI-07 / por investigar | Rango hasta `YYYY-MM-DD` y asientos con hora | Incluir el día final según regla de negocio. | Backend usa BETWEEN @Desde AND @Hasta y cliente envía fecha sin hora; podría excluir horas del último día. Depende de datos/regla, requiere investigación. |
| ACC-UI-08 / media | Ver diario en teléfono con referencias/conceptos largos y fechas | Sin scroll horizontal de página; filtros táctiles y textos legibles. | Filtros en flex sin wrap y tabla diario sin contenedor horizontal específico. Riesgo de layout; no medido aún. |

Las severidades son provisionales para priorización técnica; QA debe registrar reproducción real y ajustar impacto. No se reportan como defectos observados de ejecución.

## Handoff propuesto después de investigación y contratos

1. Mantener y completar la funcionalidad existente; consolidar progresivamente en `src/modules/accounting` para el nuevo trabajo sin crear una segunda página paralela ni eliminar contratos sin consumidores migrados.
2. El backend debe publicar capacidades verificadas, identidad documental, catálogos, filtros y respuesta paginada, precisión, fecha civil, estados y errores. Separar catálogo/períodos, consulta/registro de diario, procesos y reportes; no presentar cierre mensual, asiento de cierre, cierre fiscal y balance inicial como la misma acción.
3. Mostrar en navegación únicamente capacidades implementadas con permisos verificados; añadir contabilidad a la whitelist cuando su alcance acordado esté listo. No quitar el filtro global y exponer módulos ajenos.
4. Usar `SearchableSelect` (SlimSelect) para cuenta/tipo/período/documento/empresa/sucursal cuando esos campos estén confirmados; puede ofrecer `PickerSheet` en teléfono/tableta. La creación contextual exige contrato de mantenimiento verificado y debe seleccionar la entidad recién creada. No inventar alta de cuentas basada solo en su GET.
5. El editor de asiento deberá conservar borrador tras error, mostrar desglose del servidor, evitar doble envío, confirmar transiciones relevantes, recuperar ante respuesta desconocida y usar actor autenticado. No habilitar acción cuyo cálculo, estado o efecto siga pendiente.
6. Los reportes deben respetar los permisos 651–655 y los formatos/cálculos de evidencia real; impresión y exportación requieren sus propios contratos y QA.
7. Respetar la restricción de esta sesión: pruebas frontend con datos sintéticos y API simulada; SQL únicamente SELECT inspeccionado. Ninguna autenticación real ni comando para probar la UI si genera auditoría/escrituras.

## Validación efectivamente realizada

Solo lectura estática del repositorio con `rg` y `Get-Content`. Búsqueda de tests contables frontend `*.test.*`/`*.spec.*` por nombres/rutas/referencias: no se encontró cobertura específica; existen tests compartidos de seguridad/HTTP pero no certifican UI contable. No se ejecutó navegador, no se midieron viewports, no se llamaron endpoints ni SQL y no se ejecutaron test/build/lint en esta pasada documental.

Antes de entregar implementación: coordinador/QA ejecutarán los comandos obligatorios `npm run test`, `npm run build`, `npm run lint:web` con los tests SQL optativos desactivados y verificarán los tamaños realmente usados (propuestos 390×844, 768×1024, 1440×900), carga/vacío/error, rangos inválidos, respuesta fuera de orden, permisos por sección/acción/reporte, contraste y teclado/touch. Los casos de escritura serán simulados mientras siga vigente solo lectura. Ninguno de estos resultados futuros se presenta como aprobado aquí.

## Implementación posterior del gate técnico

Tras recibir el contrato compartido [accounting-migration-spec.md](accounting-migration-spec.md), se implementaron únicamente correcciones de las consultas existentes. Se reutiliza la página actual, sin crear otro módulo o modificar SQL, configuración, API ni fórmulas contables. No se añadieron acciones de escritura.

- Navegación: `MenuBar` agrega exclusivamente `/contabilidad` a su lista permitida y conserva `canVisit`. La ruta mantiene permisos 600/601/602/676; no se amplía ninguna otra ruta del menú.
- Fechas: `lib/fechas.ts` valida calendario gregoriano real (incluidos bisiestos), formato civil y orden del rango. El store rechaza rangos inválidos antes del GET. El selector muestra alerta accesible, permite corregir ambos campos y ofrece controles de al menos 44px. El mes inicial se construye desde fechas locales sin conversión UTC.
- Respuestas vigentes: cada carga conserva la identidad de su estado pendiente y el epoch de sesión. Solo publica éxito/error si ambos siguen vigentes. Nueva carga, rango inválido o reset invalidan la identidad anterior; cambio de sesión invalida el epoch. Las respuestas viejas no repueblan datos ni sustituyen el estado del rango actual. La limpieza de sesión compartida sigue funcionando mediante `resetStores`.
- Contratos: Zod acepta `number` finitos o strings decimales no vacíos cuyo resultado es finito. Rechaza texto, NaN, infinito, espacios vacíos y notación hexadecimal. Se conservan endpoints, nombres de campos, filtros y shape público de los GET. No se modificaron los esquemas de comandos ni su actor; esos asuntos permanecen pendientes del gate comercial.
- Layout: filtros adaptables, contenedores `min-w-0`, encabezados largos con salto de palabra y tablas con scroll interno/foco accesible. El diario deja de depender de que dos fechas y un icono quepan en una fila estrecha.

Pruebas focales ejecutadas: `npm --prefix src/Presentation/Web run test -- src/Views/contabilidad src/components/Navigation/MenuBar.test.tsx`: **40 aprobadas en 4 archivos**. Incluyen fechas imposibles/bisiestos/rango invertido, rango inválido sin consulta y recuperación, respuesta vieja después de éxito actual, error viejo, invalidación al corregir a rango inválido, reset antes de éxito/error, epoch de otra sesión, contratos numéricos inválidos/reales y navegación por cada permiso sin exponer otros módulos. Los tests de API usan Axios MockAdapter y los de menú render estático; cero SQL ni login real.

QA recibió el handoff para navegador sintético y los comandos globales. Sus resultados y los tamaños realmente probados se documentarán en el informe de QA; esta subsección no los da por ejecutados.

## Entrega posterior: lectura ampliada de catálogo, diario y cierres

El handoff final del coordinador habilitó los contratos de solo lectura definidos en [accounting-sql-contracts.md](accounting-sql-contracts.md). Se implementó `src/modules/accounting` y se conectó a la misma página `/contabilidad`. Su alcance y contratos finales se detallan en [el plan actualizado](accounting-frontend-plan.md#handoff-final-e-implementación-posterior-consultas-ampliadas).

La cobertura actual de esa página es: catálogo600 completo buscable con padre/clasificación/saldos iniciales/fecha/estado; tipos601 con secuencia/version/orden; períodos602 conservados; historial676 paginado por cabecera y filtros fecha/número/referencia/tipo/estado, detalle modal completo con advertencias y totales de cabecera/renglones separados; cierres fiscales631 guardados con filtros y detalle. La ruta admite también631 para consulta de cierres sin conceder creación ni reportes. Los componentes anteriores de consulta simple siguen en código, pero ya no se montan a la vez que su reemplazo ampliado, evitando cargas duplicadas.

Los contratos son manuales Zod; todas las nuevas solicitudes son GET con AbortSignal. El hook ignora cargas viejas y respuestas de otra sesión; se recarga al cambiar epoch y elimina visualmente datos de claves antiguas. Filtros inválidos no se aplican y conservan entrada. Las fechas nuevas preservan el día civil guardado. Los valores desconocidos se muestran como códigos crudos, sin inventar estados ni fórmulas.

**No se añadieron** altas, edición, anulaciones, cierre/procesamiento, configuración18, estados calculados ni reportes/impresión651–655. Esas partes no se declaran completadas por los lectores nuevos. No se ejecutó SQL ni autenticación real desde frontend.

Pruebas focales posteriores: **69 aprobadas en9 archivos**, con contratos GET, errores403/404/409, filtro/paginación, campos nullable, números finitos, permiso parcial por sección/ruta, ausencia de botones mutantes/impresión, renglones repetidos, totales históricos diferentes y conservación de fecha. Typecheck correcto; lint código0 con advertencias históricas. QA global y visual del slice nuevo corresponden al coordinador; consultar su informe final para tamaños y resultados efectivamente ejecutados.

## Ampliación posterior: impresión verificada de catálogo y diario

El coordinador publicó el contrato de dos reportes sustentados en la definición/dataset y expresiones FRX verificadas. Se agregó un panel «Reportes contables» a la misma página, con enlaces solo para quien tenga Consultar e Imprimir en651 o654 respectivamente. El acceso general `/contabilidad` reconoce también usuarios de solo reportes, pero no concede esa entrada por Consultar651/654 sin Imprimir ni concede otros módulos.

- Catálogo: `/contabilidad/reportes/catalogo/imprimir`, `routeAccess` exige651/print, y GET `/api/accounting/reports/catalog?search&includeInactive`. Muestra cuenta/descripción/control/nivel/grupo/tipo/naturaleza, con códigos desconocidos literales. Incluir inactivas añade estado visible. No utiliza el GET de consulta600 para eludir permisos.
- Diario: `/contabilidad/reportes/diario/imprimir`, exige654/print, y GET `/api/accounting/reports/journal?from&to&number&reference&type&status`. Consume `{generatedAt,from,to,documents:JournalDetail[],totalDebits,totalCredits}` sin paginar la salida. El servidor limita a50 entradas; el panel y página lo explican y solicitan reducir filtros cuando se supera.400/403/409 se mantienen visibles, sin fallback a676 ni reintento automático.
- Cada documento conserva los renglones, advertencias y totales de cabecera/renglones separados. Los totales generales vienen del backend y excluyen anuladas según el contrato confirmado del FRX; React no suma ni inventa un saldo.
- Hoja catálogo letter horizontal, diario letter vertical, encabezados repetibles y tablas sin mínimo de ancho al imprimir. El usuario ejecuta «Imprimir / Guardar PDF» cuando terminó de cargar; no se autoimprime. Los controles se ocultan en impresión y el cuerpo usa fondo claro con tinta legible. Es salida del navegador, sin escritura SQL.

Los reportes652/653/655, estados calculados, editor, mantenimiento y procesos operativos siguen fuera del gate implementado. Impresión de una entrada individual no se habilitó mediante una asociación de permiso no verificada.

Validación focal tras los reportes: **81 pruebas aprobadas en9 archivos**. Se agregaron contratos de endpoints propios, filtros sin page/pageSize, ausencia de fallback ante400/403/409, rechazo de reporte incompleto, totales recibidos de API, URLs directas, permisos cruzados651/654 y acceso al panel solo con Imprimir. Typecheck correcto y lint código0 con las mismas advertencias históricas. QA global/navegador/PDF del coordinador continúa por separado; no se presentan esos checks como ejecutados por frontend.

## Archivos contables y pantallas separadas en modales

Se añadió la consulta de configuración de cuentas de inventario/costo con permiso18, contrato propio GET /api/accounting/account-configurations y validación Zod. Presenta códigos guardados (incluidos ceros iniciales), descripciones solo cuando el maestro es inequívoco, advertencias del servidor, búsqueda local e inclusión de inactivas. No reutiliza el formulario de cuentas bancarias ni concede acceso al catálogo600. Las lecturas se cancelan al cerrar; el hook compartido conserva aislamiento de sesión.

La página /contabilidad se reorganizó según la indicación del usuario: botones independientes para catálogo, tipos, períodos, configuración, entradas, cierres y reportes. Cada botón aparece únicamente con su permiso y abre AppDialog accesible. El inicio no monta tablas ni consultas comerciales. Solo la pantalla abierta carga sus datos; el cierre la desmonta, admite Escape y devuelve el foco al botón. El detalle de diario conserva su modal propio dentro del modal de entradas. Los reportes mantienen sus rutas y permisos de impresión.

Se corrigió el encabezado de períodos de Año a Período: el alias heredado anio contiene numper, cuya identidad no equivale al año calendario. Los estados distintos de0/1 se conservan y muestran como desconocidos, sin convertirlos en Cerrado. En tipos, la columna ver se presenta como Indicador (ver); su nombre anterior Versión no estaba respaldado y no se equipara al checkbox de modificación/cancelación del legado.

Las acciones de crear/modificar/anular, generar/borrar períodos, actualizar niveles y diseñar/procesar estados financieros continúan pendientes del contrato comercial; no se añadieron botones de guardado sin persistencia. Ninguna escritura SQL ni autenticación real se ejecutó desde frontend.

Validación focal después de la separación:95 pruebas aprobadas en10 archivos. El nuevo controlador sintético specs/migration/qa/accounting-files-browser-check.mjs verifica los modales en390x844,768x1024 y1440x900, permisos, consultas al abrir, foco, Escape, detalle anidado y estados de configuración. Su ejecución y las capturas efectivas corresponden al coordinador; esta nota no afirma que el navegador haya aprobado antes de esa ejecución.
