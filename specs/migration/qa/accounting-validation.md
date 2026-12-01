# Validación del gate técnico de contabilidad

Fecha: 2026-10-23. Resultado: correcciones técnicas de la base contable actual verificadas con dobles y navegador sintético. **No acredita migración integral ni ejecución de guardados/cierres reales.** Contrato y límites: [especificación compartida](../accounting-migration-spec.md), [auditoría/plan QA](accounting-plan.md), [cobertura backend](../accounting-backend-coverage.md) y [frontend](../accounting-frontend-coverage.md).

## Restricción y entorno

SQL exclusivamente de lectura por instrucción del usuario. QA no abrió SQL ni ejecutó autenticación real, SP comercial, rollback con escrituras, fixtures reales, migraciones ni cambios de configuración. Investigación raíz reporta que MCP identifica `L`, mientras el destino elegido `SERVER1\VILLA_LUBRI_NEW` no fue alcanzado; no se declaró equivalencia entre destinos ni se reutilizó L como sustituto autorizado. Las definiciones efectivas/legacy y persistencia integral siguen pendientes.

REA pudo identificar/abrir el ejecutable, pero no hay motor de análisis profundo configurado (Ghidra/IDA ausentes y Hopper incompatible con Windows). La lectura estática de recursos/reportes no equivale a recuperar reglas del formulario ni a observar su ejecución. QA no ejecutó el legacy.

Suite revisada antes de ejecutarla: Program no abre SQL al iniciar; pruebas HTTP genéricas son anónimas o reemplazan autenticación por memoria; servicios comerciales se prueban con adaptadores de memoria. Los accesos reales opcionales se controlan por gates y sus siete casos resultaron omitidos. Se retiraron **sólo del proceso de pruebas** todos los nombres `DUKEERP_ENABLE_*` y las dos conexiones optativas `DUKEERP_SQL_READONLY_CONNECTION`/`DUKEERP_OPERATIONAL_READONLY_CONNECTION`, sin mostrar sus valores ni modificar variables persistentes. El caso LIVE de inventario inicial quedó omitido; no se ejecutó su fixture ni su limpieza.

## Comandos y resultados reales

| Comando | Resultado |
| --- | --- |
| `dotnet test ... --filter FullyQualifiedName~AccountingCommandServiceTests` | Backend informa 20/20 aprobadas, cero fallidas/omitidas; dobles en memoria sin SQL. |
| Vitest focal de servicios/store/fechas/acceso | Frontend informa 40/40 aprobadas en cuatro archivos; Axios MockAdapter y funciones puras, sin API real. |
| `npm run test` | **Correcto, salida 0: backend 409 aprobadas, 7 omitidas, 416 totales; frontend 249 aprobadas en 29 archivos.** Backend 1 m 23 s; frontend 7.59 s. |
| `npm run build` | **Correcto, salida 0:** .NET con 0 advertencias/0 errores; TypeScript, Vite, PWA y preparación IIS completados. Advertencia histórica de chunks mayores de 500 kB. No se publicó. |
| `npm run lint:web` | **Correcto, salida 0**, advertencias históricas en módulos ajenos a contabilidad; ninguna advertencia del módulo contable cambiado. |
| `git diff --check` | Correcto, sin errores. |
| `node specs/migration/qa/accounting-browser-check.mjs` | Correcto, salida 0; nueve escenarios sintéticos completos. |

Las siete omisiones fueron cuatro lecturas SQL optativas, dos cancelaciones SQL permanentemente omitidas y un fixture LIVE de referencia de inventario inicial. Los tests con el nombre SQL/Writer que usan ADO.NET fake sólo simulan comandos/transacciones en memoria; no son escrituras reales.

## Correcciones verificadas

- Backend: el contraejemplo de débitos 0.006 + 0.006 y crédito 0.012 se rechaza antes de consultar período o escribir, evitando XML redondeado y descuadrado. Centavos exactos, incluido 1.000, conservan su valor. Sólo período Activo permite llamar al writer; ausente/cerrado/desconocido rechazan. Null/vacío y overflow de sumas producen validación. Los veinte casos no utilizan conexión SQL.
- Frontend: rango de fechas civiles validado antes del GET, respuesta antigua ignorada frente a una solicitud nueva y a cambio/reset de sesión, contratos numéricos rechazan cadenas vacías/texto/no finitos. Navegación mantiene permisos 600/601/602/676. No se añadió interfaz de escritura ni se cambió SQL.
- QA: se corrigieron bloqueos de compilación de un archivo local preexistente de pruebas LIVE sin cambiar sus gates ni ejecutarlo. El primer intento focal falló por importación Xunit ausente; el primer `npm run test` reveló CS8602 y CA1869/CA1861 del mismo archivo. Se añadieron importación, comprobación de nulos/anotación de guarda y caché estática de opciones JSON/arrays. La prueba pura de actor pasó 1/1 y la suite global posterior compiló y pasó. No se ocultaron advertencias ni se redujo severidad de analizadores.

## Navegador realmente ejecutado

Chrome DevTools MCP estaba enumerado, pero `new_page` devolvió que la herramienta no estaba disponible para el modelo. Se utilizó **Microsoft Edge headless con perfil temporal propio y CDP mediante WebSocket de Node**, sin sesión personal. El harness Vite 5199/API sintética 5198 no inicia ASP.NET, no contiene cliente SQL ni upstream externo y rechaza con 501 rutas no simuladas. Los endpoints contables mutantes devuelven 405. Browser y harness propios se cerraron al finalizar.

Revisión del controlador QA: se sustituyó su puerto fijo por `--remote-debugging-port=0`; el puerto se lee únicamente del archivo `DevToolsActivePort` del perfil temporal recién creado. Así no reclama listeners de depuración ajenos. Se repitió exclusivamente la validación visual después del ajuste, sin repetir suites productivas ya aprobadas.

Se inspeccionaron visualmente las capturas de móvil, diario móvil, rango inválido móvil y escritorio. [Medidas y solicitudes por escenario](../evidence/accounting-ui-2026-10-23.json). Las capturas son sintéticas: ninguna cuenta/importe/documento proviene de la base.

| Caso real | Tamaño | Resultado |
| --- | --- | --- |
| Catálogo, tipos, períodos y diario cargados | **390×844**, **768×1024**, **1440×900** | scrollWidth de página 390/768/1440 respectivamente; sin desbordamiento horizontal de página. Tablas anchas usan desplazamiento interno. Fechas de 44 px de alto; controles 156 px en móvil y 145 px en tableta/escritorio. |
| Referencia y concepto muy largos sin espacios | Los tres tamaños anteriores | El texto se parte dentro del documento; no amplía el ancho de la página. Los importes grandes permanecen dentro de una región de tabla desplazable. |
| Sesión sintética sólo permiso 600 | 1440×900 | Sólo aparece catálogo; el registro contiene exclusivamente GET de `/api/accounting/accounts`, sin solicitar diario/tipos/períodos. |
| Diario vacío | 1440×900 | Mensaje explícito de ausencia de asientos. |
| Diario con 503 | 1440×900 | Alerta «No se pudo cargar el diario general». |
| Catálogo con cadena numérica no válida | 1440×900 | Se rechaza respuesta y aparece error de catálogo; no se muestran NaN ni filas válidas falsas. |
| Diario demorado 1800 ms | 1440×900 | Estado Cargando visible durante la consulta y carga posterior correcta. |
| Desde 2026-12-31 posterior a Hasta 2026-10-31 | **390×844** | Alerta accesible «La fecha Desde no puede ser mayor que Hasta», ambos inputs aria-invalid=true; conserva fechas para corregir y oculta asientos del rango anterior. **Cero GET adicionales** al introducir el rango inválido. |

El modo de desarrollo React ejecuta dos GET iniciales en algunos escenarios; son lecturas sintéticas y no constituyen doble guardado. El registro del rango inválido conserva únicamente esos dos GET del rango válido inicial; no aparece ninguna petición con el rango inválido. La concurrencia fuera de orden y el reset se comprobaron mediante pruebas de store, no mediante concurrencia SQL.

Capturas: [móvil](../evidence/qa-accounting-390x844.png), [diario móvil](../evidence/qa-accounting-journal-390x844.png), [tableta](../evidence/qa-accounting-768x1024.png), [escritorio](../evidence/qa-accounting-1440x900.png), [rango inválido móvil](../evidence/qa-accounting-invalid-range-mobile.png). Driver reproducible: [accounting-browser-check.mjs](accounting-browser-check.mjs).

## Incidencias y límites

| ID | Severidad | Reproducción y esperado/actual | Estado |
| --- | --- | --- | --- |
| QA-ACC-001 | Alta para validación | Compilar tests antes de corrección: CS0246/CS0616 y, al resolver importación, CS8602/CA1869/CA1861 del archivo LIVE preexistente. Esperado compilar sin habilitar SQL. | **Corregida y revalidada:** focal 1/1 y suite global aprobada; LIVE omitido. |
| ACC-B01/B02 | Alta | Precisión se validaba antes del redondeo XML y estado de período desconocido permitía writer. | **Corregidas/revalidadas** en 20 casos de servicio; no se ejecutó SP. |
| QA-ACC-002 | Bloqueo de migración integral | Destino indicado no alcanzado y MCP apunta a L; esperado inspeccionar contratos del destino elegido. | **Abierta:** raíz investiga acceso/evidencia. No atribuir paridad entre servidores. |
| ACC-B03–B07 | Pendiente de contrato efectivo | Reglas individuales/cuentas, resultados/transacciones SP, concurrencia, fecha final e identidad del diario requieren definiciones/legacy verificadas. | **Abiertas**, documentadas en cobertura backend. No modificadas a ciegas. |

No se certifican en esta entrega reglas completas de asientos, mantenimiento de catálogo/tipos/períodos, anulación/reversión, posteo, cierres, balanza/mayor/estados financieros ni integración de origen. Tampoco persistencia, bloqueos efectivos, auditoría ni coordinación legacy. El gate técnico tiene resultados reproducibles; la migración contable integral conserva los pendientes explícitos de investigación.
