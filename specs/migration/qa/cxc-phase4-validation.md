# QA de reportes CxC, fase 4

Fecha: 30-oct-2026. Alcance implementado y revisado: **Clientes** y **Acuerdo de pagos con situación Todos**. La fase 4 permanece parcial: no se validan como terminados Dejados de factura, Histórico de días de pago ni Abiertos/Cerrados de acuerdos.

## Pruebas automáticas

- `CxcReportsTests`: **61 correctas**, 0 fallos, ejecutadas con la DLL compilada en `Temp/duke-cxc-phase4-qa-tests`; compilación con 0 advertencias/errores. Incluyen totales sin anulados, ITBIS inverso de `noitbi`, catálogos ausentes, situación raw sin interpretación, tandas FRX, límite 5000, propagación de errores, filtros inválidos sin acceso a queries y HTTP 401/403/200 con permisos 50 y 55/118. Un permiso de otro reporte no habilita estos endpoints.
- `cxcReports.test.ts`: **27 correctas**, 0 fallos. Cubren valores iniciales, rangos/códigos/nombres, parámetros, contratos Zod, datos ausentes/desconocidos y CSV con escape de fórmulas.
- Validación global registrada por el agente coordinador: **530 pruebas backend correctas y 10 omitidas preexistentes; 362 frontend correctas**. `npm run test` y `npm run build` encontraron bloqueo de DLL por la API abierta en Visual Studio (`MSB3021/MSB3027`); se completó backend en salida temporal y build web separado. No se detuvo la API del usuario. `npm run lint:web` terminó con código 0; advertencias fuera del módulo CxC se conservan.

## Navegador: datos sintéticos, sin SQL

Script reproducible: [cxc-phase4-browser-check.mjs](cxc-phase4-browser-check.mjs). Inicia Vite en puerto 5207 y Edge headless con un perfil temporal propio; todos los endpoints API se responden en memoria. Rechaza métodos mutantes y endpoints no simulados. No inicia ASP.NET, no hace login real ni accede a SQL.

Resultado: **19 comprobaciones correctas**, registradas en [cxc-phase4-ui.json](../evidence/cxc-phase4-ui.json). Se revisaron visualmente las capturas de filtros móvil, resultado móvil del directorio y resultado escritorio de acuerdos.

| Caso | Resultado observado |
| --- | --- |
| Filtros y resultado de Clientes a 390×844, 768×1024 y 1440×900 | Sin desbordamiento horizontal de página. Tabla y pestañas desplazan horizontalmente dentro de su contenedor. Botones de al menos 44 px. |
| Filtros y resultado de Acuerdo de pagos a los mismos tres tamaños | Sin desbordamiento global; aviso visible sobre situación Todos. Monto y situación desconocida se muestran sin inventar Abierto/Cerrado. |
| Acuerdos vacíos | Mensaje de ausencia de resultados, sin fallo del contrato. |
| Lectura de Clientes devuelve 503 | Error visible; el filtro Nombre conserva `CONSERVAR`. |
| Códigos desde 20 hasta 10 | Error visible antes de consultar; ningún GET de `customer-directory`. |
| Doble clic en Generar con lectura demorada | El botón queda deshabilitado; se observa un único GET de acuerdos. |
| Condición en móvil 390×844 | Abre hoja de catálogo buscable con opciones sintéticas. |
| Usuario con solo código 50 | Clientes visible; Acuerdo de pagos no visible. |
| Usuario con solo código 118 | Acuerdo de pagos visible; Clientes no visible. |

Capturas: `specs/migration/evidence/cxc-phase4-{customer-directory,payment-agreements}-{filters,result}-{390x844,768x1024,1440x900}.png` y [hoja de catálogo móvil](../evidence/cxc-phase4-catalog-sheet-390x844.png). Son datos ficticios y no contienen datos de clientes reales.

La primera ampliación del script buscaba `[role=dialog]`; el componente utiliza `<dialog>` nativo. Se corrigió el selector de automatización y se repitió la ejecución completa: 19/19. No fue un defecto del producto.

## Datos reales y límites

La prueba del servicio real y los agregados SQL de ambas empresas se documentan en la especificación y en [evidencia SQL](../evidence/cxc-phase4-sql.md). El navegador sintético comprueba interacción y distribución; no demuestra persistencia, equivalencia del legacy ni autenticación contra datos reales.

| Pendiente | Severidad / reproducción | Esperado / actual | Evidencia |
| --- | --- | --- | --- |
| Situación Abiertos/Cerrados de acuerdos | Alta para completar ese alcance: seleccionar la situación en el legacy | Se requiere correspondencia verificable con `estacu`; tabla vacía y ningún procedimiento/fila permite determinarla. Web ofrece Todos y API rechaza otra situación antes de SQL. | Captura 16; FRX notas002/003; evidencia SQL. |
| Dejados de factura | Alta para completar el reporte: consultar cliente en capturas 15/17 | Falta verificar qué selección produce el cursor FRX; `dejado` no tiene valores distintos de 0/NULL en ambas empresas. No se publica una regla como confirmada. | [Evidencia legacy](../evidence/cxc-phase4-legacy.md), SQL. |
| Histórico de días de pago | Alta para completar el reporte: reproducir filtros de captura 18 | Falta confirmar pagos parciales frente a cancelación total y fecha del rango. No se encontró formato explicativo entre 217 FRX examinados. | Evidencia legacy y captura 18. |
| Acuerdos con filas reales | Media de cobertura: generar acuerdos en cualquiera de las empresas | Contrato real devuelve vacío; mapeo y montos con filas cubiertos sintéticamente. No se insertó data para fabricar cobertura. | Tabla compartida `cxcdbfnotas` vacía. |
| Impresión y comparación final con legacy | Media de cobertura: imprimir ambos con los mismos filtros | CSV y tablas comprobados; no se probó diálogo real de impresión, PDF ni resultado impreso del legacy. | Alcance explícito de este informe. |

No se observaron defectos bloqueantes en el alcance publicado durante estas verificaciones. La falta de reglas verificadas mantiene los otros alcances pendientes; no se interpreta como una aprobación de la fase completa.
