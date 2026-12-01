# Archivos contables y pantallas modales: validación

Fecha: 2026-10-23. Alcance: [especificación por captura](../accounting-files-spec.md), consulta de configuración y organización de contabilidad por botones que abren modales. No certifica altas, cambios, anulaciones, generación de períodos ni cálculo de estados financieros.

## Restricciones y conexión

Ninguna escritura de datos, estructura, permisos o configuración. MCP confirmó Duke=L/duke; Development efectivo más User Secrets coincide para la conexión principal. No se usaron las otras conexiones como prueba de su runtime. La prueba real de configuración permite sólo SELECT y comprueba identidad y conteos, sin exportar filas. [Validación backend](accounting-files-backend-validation.md).

El usuario solicitó posteriormente no usar más REA; desde esa instrucción no se hicieron llamadas nuevas. Las conclusiones posteriores proceden del código y de lecturas MCP/SQL.

## Resultados

- `npm run test`: 454 backend aprobadas, 9 omitidas; 308 frontend aprobadas antes de reorganizar la interfaz en modales. Las pruebas reales están desactivadas en esta suite.
- `npm run test:web` después de introducir modales: 309 aprobadas en 37 archivos.
- `npm run build`: correcto, backend sin errores ni advertencias; web con advertencia habitual de tamaño de chunks. Salidas .NET aisladas mediante variables MSBuild `UseArtifactsOutput=true` y `ArtifactsPath=<repositorio>/.artifacts/accounting-files`, porque la API abierta bloquea las DLL normales. No se detuvo la API del usuario.
- `npm run lint:web`: correcto; se corrigió la advertencia nueva del helper de búsqueda separándolo del componente. Persisten advertencias preexistentes ajenas al cambio.
- Prueba real de configuración con Development y User Secrets: 1 aprobada, exclusivamente SELECT. No se autenticó con la aplicación ni se invocaron procedimientos de negocio.

## Incidencias y revalidación visual

QA-ACC-FILES-01, media, corregida: al cerrar el modal el foco no regresaba al botón de apertura en la primera ejecución automatizada y fallaba intermitentemente con un `requestAnimationFrame`. Esperado: regresar al disparador y permitir continuar con teclado. Se cierra explícitamente el diálogo nativo antes de desmontarlo y un `useLayoutEffect` local restaura el foco después del commit de React. La primera ejecución también usaba `click()` programático sin enfocar el botón, que no reproduce el foco de un clic físico; el driver ahora lo enfoca. La tercera ejecución pasó las siete pantallas en los tres tamaños y el foco, antes de encontrar una carrera del propio driver al consultar `document.body` durante una navegación. Se corrigió esa espera sin cambiar producción.

El primer intento del driver de la interfaz anterior usó un proceso de fixtures iniciado antes de actualizar el servidor sintético; falló al buscar las nuevas configuraciones. Se reinició exclusivamente el servidor de QA propio. Ese intento no acredita un defecto de datos reales ni una validación aprobada.

Revalidación final: `accounting-files-browser-check.mjs` terminó con código0 y **31 escenarios aprobados**. [Evidencia sintética](../evidence/accounting-files-modal-ui-2026-10-23.json). Se probaron realmente **390×844, 768×1024 y 1440×900**: pantalla inicial sin GET contables ni tablas, siete funciones por botón/modal, sólo solicitudes del permiso seleccionado, límites de ancho de página/modal, detalle de diario anidado, cierre y retorno de foco. Los casos adicionales cubren usuario sólo18, búsqueda sin resultados, error, lista vacía y Escape con recuperación de foco.

Capturas revisadas visualmente: inicio móvil y configuración en los tres tamaños. [Móvil](../evidence/qa-accounting-files-configurations-390x844.png), [tableta](../evidence/qa-accounting-files-configurations-768x1024.png), [escritorio](../evidence/qa-accounting-files-configurations-1440x900.png). Los datos son ficticios. El contenido largo se desplaza dentro del modal; cabecera y cierre siguen accesibles. No se usó la API real para autenticación ni se escribieron datos. La suite frontend final volvió a pasar309 pruebas y el build web final pasó después de corregir el foco.

## Límites

Crear/Guardar no está implementado ni probado. Sigue pendiente precisar si la instrucción «sin tocar base de datos» permite guardar datos con estructura intacta; no se interpreta el silencio como autorización. También faltan reglas esenciales de mantenimiento detalladas por pantalla en la especificación. No se exponen botones de guardado inertes ni permisos inventados para diseño de estados financieros.
