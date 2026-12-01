# Ampliación web de contabilidad: propuesta de entrega por contratos

Fecha: 2026-10-23. Responsable: frontend. Estado: propuesta de ampliación y posterior entrega de un slice de lectura según handoff final del coordinador, documentado al final; **no autoriza operaciones comerciales nuevas**. Se mantiene la implementación técnica ya validada. Fuentes: `AGENTS.md`, `src/Presentation/Web/AGENTS.md`, [contrato compartido](accounting-migration-spec.md), [cobertura frontend](accounting-frontend-coverage.md), [trazabilidad](accounting-traceability.csv), [reportes legacy estáticos](evidence/accounting-legacy-findings-2026-10-23.md), código React y API existente.

## Restricción y certeza

La instrucción actual mantiene SQL en **solo lectura**, incluida toda prueba e investigación. No iniciar sesión real en la aplicación cuando genere auditoría ni ejecutar comandos, cierres, posteos o cancelaciones reales. No tocar estructura SQL, permisos ni configuración. Los tests de comandos futuros se harán con dobles mientras continúe esta restricción.

El coordinador comunicó autorización para continuar las alternativas locales tras el fallo LocalDB y confirmó por conexión directa que el servidor punto identifica L/duke con visibilidad de definiciones, coincidente con MCP. Es evidencia del destino L; no se presenta como restauración de las bases en LocalDB ni como identidad del servidor inicial. Las definiciones efectivas y el catálogo se consolidan en `evidence/accounting-sql-catalog-2026-10-23.json`; ese archivo aún no existía al redactar esta propuesta. Backend enviará contratos después de revisarlo. No se implementará funcionalidad a partir de nombres de objetos.

**Confirmado en código:** ruta y mejoras de `/contabilidad`, cuatro consultas, seguridad por sección y clientes POST latentes. **Confirmado estático legacy:** nombres de procesos, campos/etiquetas y expresiones concretas de los formatos inspeccionados. **Propuesto:** organización, rutas nuevas y archivos siguientes. **Pendiente:** contratos comerciales/SQL efectivos, fórmulas/datasets y transiciones no verificadas.

## Una entrada contable y ampliación progresiva

Conservar `/contabilidad`, su enlace autorizado y la página `Views/contabilidad/pages/ContabilidadPage.tsx`. Usar esa página como entrada a áreas contables implementadas; incorporar nuevos componentes y contratos en `src/modules/accounting` y migrar imports gradualmente. No crear una segunda implementación de cuentas/diario en paralelo ni mover todo el código existente antes de tener una necesidad concreta.

La organización propuesta es «Catálogos», «Diario», «Reportes» y, cuando exista contrato completo, «Procesos». Mostrar solo las áreas que el usuario puede consultar y la implementación soporta. El encabezado mantiene título de negocio, rango/contexto visible y acciones propias de cada sección. Un usuario con permiso parcial no carga catálogos ni reportes ajenos. Las acciones requieren su permiso específico además de las capacidades devueltas por el servidor.

Cada área debe ofrecer carga, vacío, error recuperable y retorno al estado anterior. Mantener el filtro/rango activo al abrir/cerrar detalle. No convertir un dato histórico desconocido en un estado activo ni presentar una función pendiente como botón operativo.

## Inventario de componentes reutilizables comprobado

| Pieza | Fuente real | Reutilización prevista / límite |
| --- | --- | --- |
| Encabezado | `components/ui/PageHeader.tsx` | Título/contexto/acción; mantener composición adaptable actual. |
| Diálogo | `components/ui/AppDialog.tsx` | `dialog` nativo con título accesible, tamaños, `closeDisabled`, escape controlado y pie. Detalle de asiento y confirmación de cambios. |
| Selección relacional | `components/ui/SearchableSelect.tsx` | SlimSelect, búsqueda abortable, elección simple/múltiple y creación contextual; `PickerSheet` opcional en touch. Cuenta, tipo, período, fuente y empresa solo si su contrato los requiere. |
| Paginación | `Views/clientes/Pagination.tsx` | Ya usado por `modules/documentHistory/DocumentHistoryPage.tsx`. API: page/totalPages/totalItems/currentItems/cargando/onPageChange. Botones actuales 32px: revisar tamaño táctil al integrarlo sin alterar módulos ajenos sin necesidad. No asumir `components/ui/Pagination.tsx`: no existe. |
| Listado/detalle | `modules/documentHistory/DocumentHistoryPage.tsx` | Patrón filtro aplicado, AbortController, listado, AppDialog y recarga; reutilizar composición/estados, no reglas de documentos comerciales ni su contrato monetario. |
| Cliente y sesión | `lib/http.ts`, `modules/security/*`, `store/useAppStore.ts` | Axios/Zod, CSRF, ProblemDetails, epoch, revocación y reset de Zustand. Preservar invalidación por carga/rango ya implementada. |
| Impresión de documento | `modules/inventoryAdjustments/AdjustmentPrintPage.tsx` y `AdjustmentDocumentContent.tsx` | Patrón vista autorizada, GET de impresión separado, cuerpo reutilizable, controls `print:hidden`, CSS y abort al cambiar número. Su formato ticket/media página y totales de inventario no son defaults contables. |
| Impresión y errores API | `modules/invoices/invoiceApi.ts` y `.test.ts` | Distinguen GET de consulta y `/print`; hay pruebas de 403 en impresión. Usar mismo principio para contabilidad con permisos propios. |
| Formato local | `Views/contabilidad/lib/fechas.ts` y `formato.ts` | Fechas civiles/rango real ya probados. No calcular importes finales ni fórmulas/reportes con Number en la UI. |

No existe un motor genérico de reportes contables compartido. Los reportes de `/api/reports` son ventas/facturas y no reemplazan mayor, diario o balanza. Se puede compartir estructura de documento/página, pero cada contrato contable debe publicar su dataset y totales seguros.

## Catálogos y períodos

**Primera entrega posible tras backend:** mejorar lectura, búsqueda y detalle sin introducir mantenimiento no verificado.

- Catálogo: búsqueda por código/descripción, lista con cuenta/nombre/nivel y valores de tipo/naturaleza/grupo/control padre si API los expone con significado verificado. La etiqueta estática C/A y DEB/CRE está respaldada por `conrepcatalogo.FRX`; no convertir automáticamente eso en reglas de elegibilidad de cuentas. Tipo/grupo desconocido conserva código literal. La jerarquía no debe inventarse por longitud del código si existe cuenta control específica.
- Tipos: mostrar propiedades verificadas y secuencia únicamente cuando backend confirme qué representan y si su consulta es apropiada. No permitir editar numeración por existir un campo `ultsec`.
- Períodos: año/orden/descripción/fechas/estado; búsquedas por ejercicio y estado si contrato lo permite. No deducir que `Cerrar` es mensual o fiscal a partir del mismo nombre de programa legacy. Edición y aperturas requieren contrato propio y manejo de conflictos.
- Mantenimiento futuro: formulario en AppDialog, código inmutable si lo exige el contrato, validación API autoritativa, feedback de campo, retención del borrador y recarga real tras guardar. Crear cuenta desde el SlimSelect solo si el contrato de alta existe; acción «Crear cuenta» dentro del desplegable y seleccionar la devuelta al guardar. No simular persistencia en Zustand.

## Consulta y detalle de diario

La lista propuesta muestra una fila o tarjeta por **cabecera**, con número/tipo/fecha/referencia/concepto/estado y débitos/créditos devueltos. Backend propone paginar cabeceras, no renglones aplanados; la UI nunca agrupa una página de líneas para fabricar documentos completos.

Filtros candidatos, pendientes de handoff: fecha desde/hasta, texto/número/referencia, tipo y estado; cuenta/empresa/sucursal solo si hay soporte seguro y permiso. Los cambios de búsqueda se aplican explícitamente o con debounce/abort según contrato; un rango inválido conserva sus entradas y no consulta. Paginación se reinicia al cambiar filtros. Una respuesta atrasada no reemplaza el filtro vigente y cambio de sesión invalida todo pendiente.

`Ver` abre AppDialog con cabecera completa, conceptos adicionales/NCF/origen/actor solo si API entrega esos datos, líneas ordenadas y valores guardados. No elegir la primera coincidencia cuando el número no identifica unívocamente un documento; presentar el 409 de ambigüedad con corrección de búsqueda. No renderizar líneas mezcladas de empresas o sucursales por número coincidente.

Totales históricos se identifican como valores del documento. El cliente no corrige automáticamente un asiento histórico descuadrado, no elimina duplicados ni recalcula importes para que coincidan. Si backend publica diferencias o advertencias, mostrarlas con texto concreto.

## Editor de diario, condicionado a contrato verificado

Propuesta de editor: cabecera con fecha/tipo/referencia/conceptos/NCF según contrato, renglones con cuenta buscable, descripción, débito/crédito y orden. En móvil se edita una línea en panel o diálogo y se mantiene resumen visible; en escritorio puede usarse tabla editable. Cantidades de líneas y tamaños admitidos proceden del backend, no de una decisión arbitraria del cliente.

Backend debe definir precisión, signos permitidos, si una línea admite ambos lados/cero, elegibilidad de cuenta, duplicados por orden, período abierto, número/secuencia, permisos, nulabilidad y límites. Mantener importes como texto decimal en el borrador para no perder la entrada ni introducir cálculos binarios; el servidor valida/recalcula y devuelve resultado autoritativo. No reutilizar como oráculo la igualdad exacta de Number del esquema POST latente.

Actor, empresa/sucursal y proceso se resuelven por contexto servidor; no ofrecer un campo usuario para elegirlo. Deshabilitar doble envío desde el primer evento, conservar borrador tras 400/409/500/red, bloquear cierre durante envío, presentar errores concretos y nunca reenviar automáticamente después de timeout/respuesta perdida. Un éxito confirmado se verifica consultando el documento devuelto; un conflicto exige revisión sin borrar el borrador. No prometer idempotencia duradera si los objetos existentes no la soportan.

No añadir este editor hasta publicación final del contrato API y reglas esenciales. La existencia del POST actual no basta para hacerlo seguro.

## Permisos: consulta y salida impresa son capacidades separadas

`hasAccess` actual exige permiso Consultar y la capacidad pedida; se conserva esta política compartida. `Access` sin código utiliza los de la ruta: para acciones contables mixtas se recomienda código **explícito** y su capacidad, sin confiar en la unión de permisos de la página.

| Capacidad | Código verificado/configurado | Diseño de autorización |
| --- | --- | --- |
| Cuentas | 600 | GET/sección Consultar; Crear/Modificar/Cancelar solo tras contrato específico. |
| Tipos | 601 | Igual separación de consulta y mantenimiento. |
| Períodos | 602 | Consulta; operaciones mensuales pueden depender de 629 y requieren verificación. |
| Consulta entrada | 676 | Listado y detalle de consulta; no concede por sí solo permiso de reportes. |
| Registro entrada | 626 | UI nueva según Consultar + Crear/Modificar/Cancelar y capacidades API verificadas. No asumir que permiso de consulta 676 habilita registrar. |
| Reporte catálogo | 651 | Consulta/vista previa según contrato y salida impresa con 651/Imprimir. El 600 del catálogo no concede impresión. |
| Balanza | 652 | Consulta y acción Imprimir con capacidades propias del 652. |
| Mayor | 653 | Consulta e Imprimir propios, sin heredar 676. |
| Diario general reporte | 654 | Consulta e Imprimir propios; distinto de lista 676. |
| Actividad | 655 | Consulta e Imprimir propios; variantes no se intercambian sin contrato. |
| Entrada individual impresa | Pendiente de binding | Existe formato `conrepregistros01`, pero su permiso runtime no se verificó. No mapearlo automáticamente a 654, 626 o 676. |
| Procesos | 629/630/631/632/633 | Una capacidad por operación confirmada; no compartir botones por nombre `conprocierre`. |

Rutas futuras **propuestas**, no añadidas: `/contabilidad/diario`, `/contabilidad/diario/:number`, `/contabilidad/reportes/:report` y `/contabilidad/reportes/:report/imprimir`. Un mapa cerrado de reportes admitidos resuelve código/capacidad; reporte desconocido debe denegarse. La ruta de impresión se protege en `routeAccess` con capacidad `print` y el GET correspondiente verifica en backend la misma capacidad. La consulta no debe llamar a un endpoint de impresión como fuente de datos ni usar un GET menos autorizado para construir una salida bloqueada.

Si se incorpora gente con solo reportes o registro, la entrada `/contabilidad` deberá aceptar exclusivamente esos nuevos códigos soportados además de los cuatro actuales. No ampliar esa unión antes de que el destino tenga una sección funcional y permisos finales.

## Reportes y salida

Para cada reporte: filtros aplicados visibles, origen de datos/ejercicio/rango/moneda contextual, tabla adaptada con scroll interno en pantalla, estado sin datos, errores y acción Imprimir separada. La salida debe cargar el dataset completo para el reporte o usar exportación backend explícita; no imprimir solo la página visible del listado como si fuera todo el libro.

`AccountingReportDocument` es una propuesta de componente de presentación para reutilizar en vista autorizada y salida, con cabecera, columnas/agrupación según tipo y totales de backend. Contenido contable específico por reporte:

- Catálogo: código/control/nivel/grupo/tipo/naturaleza; preservar jerarquía verificada.
- Balanza: saldo anterior, débitos/créditos del período y balance, sin calcular arrastre/jerarquía en el navegador. Las expresiones del FRX no bastan para formar su dataset.
- Mayor: apertura, movimientos ordenados, saldo acumulado y totales únicamente según contrato backend confirmado.
- Diario: tipo/número/fecha/referencia/concepto/cuenta/descripción/debito/crédito y tratamiento de anulados definido en contrato.
- Actividad: variantes 001/002 y 003 difieren en signos en artefactos estáticos; no elegir una fórmula común. Filtros y acumulados según evidencia.
- Estados financieros: no reutilizar la balanza por nombre `conrepestados`; `Resultado` ya preparado y configuración de renglones requieren investigación propia.

Impresión usa `print:hidden` para controles, tamaño/orientación acordes con el reporte, encabezado de tabla repetido, cifras no cortadas y márgenes. No copiar formato ticket de ventas como formato contable predeterminado. `window.print()` se habilita solo después de respuesta autorizada completa; no autoimprimir desde una vista de consulta. Guardar como PDF mediante diálogo del navegador es una salida de impresión y requiere el mismo permiso. Exportar CSV/XLSX requiere autorización y contrato explícito, no se incorpora por disponibilidad de una librería.

## Procesos y efectos relacionados

La propuesta de interfaz separa revisión y confirmación de: cierre de mes, asiento de cierre, cierre anual, posteo de balance inicial y pase a contabilidad. Cada proceso debe identificar ejercicio/fechas/fuente/documentos/cuentas afectados, precondiciones, advertencias y qué ocurrirá, con capacidad devuelta por API. No representar «Procesado» por cambio local de un badge.

No habilitar botones para operaciones cuya transacción, resultados SP, reversión o seguridad concurrencia sigan pendientes. Si una función no tiene contrato soportado se documenta como pendiente en el informe de entrega; no se inventa pantalla que aparente completar el proceso. Los registros originados en ventas/compras/CxC/CxP/bancos deben conservar vínculo y permiso de origen, sin duplicar reglas comerciales dentro de React.

## Archivos y orden de trabajo propuestos

| Paso | Archivos previstos | Condición previa / resultado verificable |
| --- | --- | --- |
| 1 | `modules/accounting/accountingApi.ts`, `accountingSchemas.ts`, `accountingApi.test.ts` | API final por subfunción: parámetros tipados, Zod manual, AbortSignal, errores. Mantener servicios actuales o migrarlos al único cliente sin duplicar endpoints. |
| 2 | `modules/accounting/AccountingWorkspace.tsx`, `AccountingCatalogs.tsx` y conexión desde ContabilidadPage | Contratos de lectura confirmados; áreas por permisos, catálogos y períodos funcionales sin degradar lo actual. |
| 3 | `JournalHistory.tsx`, `JournalDetail.tsx`, store/hooks necesarios | API paginada/detalle de identidad definida; cabeceras completas, filtro aplicado, carreras/reset cubiertos. |
| 4 | `AccountingReports.tsx`, `AccountingReportDocument.tsx`, `AccountingPrintPage.tsx`, CSS y tests; App/access | Cada reporte con dataset/fórmulas y permiso verificado, preview/print separados y prueba de denegación por URL directa. |
| 5 | `JournalEditor.tsx`, `JournalLineEditor.tsx`, lógica de borrador/pruebas | Comando seguro publicado y reglas esenciales resueltas; actor servidor, precisión, concurrencia y no doble envío. |
| 6 | Componentes específicos de proceso, nunca un comando genérico abierto | Un gate por proceso; revisión/confirmación y efectos definidos. |

Nombres/rutas de archivos y endpoints nuevos pueden ajustarse al contrato sin modificar alcance. Ningún archivo de producción se cambió para redactar esta propuesta.

## Handoff solicitado al backend y QA

Backend: publicar campos/nulls, identidad y empresa/sucursal, filtros/límites/paginación, fechas civiles y límite final inclusivo si confirmado, precisión monetaria y resultados de cálculos, estados desconocidos, permisos por lectura/comando/reporte, códigos de error, revisión/concurrencia y resultado de respuesta perdida. Para mantenimiento/procesos, definición completa del SP y efectos antes de habilitar UI.

QA: usar fixture sintético por módulo; permisos parciales y cruzados, 403 de impresión sin fallback al GET de consulta, URL directa, fechas/carreras/reset, identidad ambigua, cantidades monetarias límite, borrador y doble envío de comandos simulados. Revisar 390×844, 768×1024 y 1440×900 más salida impresa multipágina con columnas/totales sin recorte. Registrar los tamaños que realmente se ejecuten, no declararlos aprobados por este plan.

Se preservan las 40 pruebas técnicas nuevas y los resultados del informe QA anterior. Nuevas entregas requieren `npm run test`, `npm run build`, `npm run lint:web`, revisión visual sintética y revalidación tras correcciones. No se ejecutaron nuevas pruebas ni se abrió SQL durante esta planificación.

## Handoff final e implementación posterior: consultas ampliadas

El coordinador aprobó el slice de lectura y publicó el contrato final compatible con [accounting-sql-contracts.md](accounting-sql-contracts.md). Se implementaron `modules/accounting/accountingReadApi.ts`, el hook de consulta y componentes `AccountingCatalogs`, `JournalHistory`, `JournalDetailDialog`, `FiscalClosesPanel` y presentación compartida. La entrada sigue siendo la página existente `/contabilidad`, sin rutas paralelas. Se conservan consulta de períodos y controles técnicos ya validados; las consultas básicas de catálogo/diario en esa página se sustituyen por sus nuevas capacidades, sin cargar ambos endpoints a la vez.

Contratos finales consumidos (GET exclusivamente):

- `catalog?search&includeInactive=false`, permiso600, catálogo completo con padre/clasificación/saldos iniciales/estado/fecha.
- `entry-type-catalog?includeInactive=false`, permiso601, código/descripción/estado/última secuencia y campos `version`/`displayOrder` nullable. No usar los nombres provisionales `visible`/`sortOrder`.
- `journal-history?from&to&number&reference&type&status&page&pageSize`, permiso676. Cabeceras paginadas con `totalItems`/`totalPages`, sin agrupación cliente de renglones.
- `journal-entries/{number}`, permiso676. `{header,concept2,concept3,ncf,userId,createdAt,cancelledAt,cancelledBy,cancellationReason,typeDescription,lines,detailDebits,detailCredits,warnings}`. Número codificado en URL;404/409 se muestran sin fallback. Renglones repetidos se conservan y advertencias/totales guardados se presentan separadamente.
- `fiscal-closes?year&includeCancelled&page&pageSize`, permiso631. Listado paginado y detalle de valores ya guardados. Se agregó631 a la autorización de la ruta para usuarios que solo pueden consultar cierres.

Todos los tipos/nulls/arrays se validan manualmente con Zod y números finitos. `useAccountingRead` aborta solicitudes al reemplazar carga/desmontar y comprueba epoch de sesión antes de publicar éxito/error. Se suscribe a cambios de sesión para recargar cuando el usuario cambia manteniendo permisos/ruta. Datos de una clave/rango anterior no se muestran bajo un filtro nuevo. Los nuevos componentes solo se montan mediante `Access` con código explícito, evitando solicitudes de áreas sin permiso.

Filtros de diario se aplican por «Consultar entradas», conservando borrador y rango aplicado. Se validan fechas civiles, orden y años1753..9998 antes del GET. Tipo y estado usan SlimSelect; el filtro de tipo no exige permiso601: ofrece códigos observados y permite buscar código exacto de hasta2 caracteres. Cierres validan año o vacío antes de consultar. Fechas nuevas se presentan preservando el día civil guardado sin desplazamiento UTC de una fecha simple. Todas las tablas desplazan internamente y los controles tienen altura táctil44px.

No se implementaron reporte/impresión651–655, editor, mantenimiento, configuración18 ni ejecución de cierres/posteos. No hay botones de crear/editar/imprimir/cerrar que aparenten esas capacidades. Sus gates comerciales siguen pendientes.

Validación focal real: `npm --prefix src/Presentation/Web run test -- src/modules/accounting src/Views/contabilidad src/components/Navigation/MenuBar.test.tsx src/modules/security/access.test.ts`: **69 pruebas aprobadas en9 archivos**. Incluye los casos técnicos anteriores y nuevos contratos/rangos/años, paginación, nulls, renglones repetidos, advertencias/totales distintos, errores403/404/409 sin fallback, permisos parciales y ausencia de comandos/impresión. Se ejecutó typecheck correcto y lint con código0, conservando advertencias históricas ajenas. Las pruebas usan mocks/render estático: cero SQL/API/login reales. El coordinador realiza QA global y navegador sintético con los contratos nuevos; sus resultados posteriores se registran aparte.

## Segundo handoff: dos reportes con permiso de impresión propio

Se completó la parte de catálogo651 y diario654 del paso4 sobre contratos finales publicados por el coordinador. Nuevos componentes: `AccountingReportsPanel.tsx`, `AccountingPrintPage.tsx` y `accountingPrint.css`. Son rutas independientes de impresión bajo `/contabilidad/reportes/catalogo/imprimir` y `/contabilidad/reportes/diario/imprimir`; no se añadió otra entrada contable paralela.

La ruta/menú general reconoce usuarios que solo tienen permiso de reportes, pero únicamente con Consultar+Imprimir. Cada URL directa usa su propio código651 o654 y capacidadprint; permisos de consulta600/676 no alcanzan para obtener el reporte. El panel monta solo los formularios autorizados y no consulta APIs al mostrarlos. Tipos/estados relacionales usan SlimSelect.

El catálogo usa GET `reports/catalog` con búsqueda de hasta70 caracteres e includeInactive, respuesta array de catálogo completo. Diario usa GET `reports/journal` con los filtros de historial sin paginación pública y devuelve generatedAt/rango/documentos completos y totales generales. No se imprime la página visible del historial. Máximo50 documentos verificado por backend y descrito al usuario; error400ReportTooLarge o409ChangedDuringRead se muestra sin reintento automático. Los totales generales son los recibidos del servidor y excluyen anuladas; por documento se distinguen totales de cabecera y renglones, con advertencias conservadas.

La vista de salida imprime catálogo horizontal/diario vertical, tablas con encabezados repetidos, sin overflow recortado de pantalla y controles ocultos. PDF mediante el diálogo del navegador utiliza el mismo permiso de impresión. No se implementó exportación externa ni autoimpresión.

Se mantienen pendientes balanza652, mayor653, actividad655, estados financieros y los procesos/escrituras que requieren reglas adicionales. Este handoff no cambia esa limitación ni ejecuta SQL real.

Focales después de estos cambios: **81 aprobadas en9 archivos**, typecheck correcto y lint código0 con advertencias históricas. Se cubren permisos cruzados/directos, panel por capacidad, endpoints propios sin fallback a consulta, errores400/403/409 y shape/totales sin sumas cliente. El coordinador tiene el handoff de QA visual/global y salida impresa; sus resultados se registran en QA.
