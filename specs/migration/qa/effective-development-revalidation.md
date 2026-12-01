# Revalidación: Development efectivo y recuperación del historial

Fecha: 2026-10-17. Referencias: [especificación](../remaining-process-screens-spec.md), [conexión comprobada](../evidence/remaining-effective-development-target.json), [auditoría frontend](../frontend-process-flows-audit.md).

## Cambios y alcance

El propietario autorizó Development efectivo, incluido User Secrets de la API. El gate de pruebas resuelve sólo JSON Development y ese secreto; no incorpora base/Production, variables de configuración ni argumentos. Mantiene el habilitador explícito y equivalencia completa del candidato. Se añadieron 16 casos de precedencia y errores con JSON ficticio en memoria, además de los 20 anteriores. Los dos casos de cancelación real permanecen omitidos siempre. No se abrió SQL desde las suites.

La comprobación manual de conexión se hizo por separado: MCP primero, después SELECT de identidad y catálogos desde Development autorizado. Servidor real L, base duke, 269 columnas, nueve SP y seis vistas. SELECT adicional de claves foráneas, triggers e índices de las dos tablas de órdenes no devolvió filas bajo la visibilidad de esta conexión. No se ejecutaron SP comerciales, login de aplicación, guardados, cancelaciones ni cambios de configuración o bases. La inspección portable REA de recursos PE no ejecutó el legacy.

## FE-C01: página vacía sin retorno

Severidad menor. Reproducción por inspección: abrir página 2; reducir el conjunto de resultados; actualizar; la respuesta vacía ocultaba Pagination porque estaba dentro de la rama items.length > 0. Esperado: poder regresar a la primera página conservando filtros. Obtenido antes: solo mensaje de vacío. Corrección en DocumentHistoryPage: acción explícita cuando page.page > 1, copia los filtros aplicados y cambia page a 1, con estado de carga y error reiniciado.

Se revisó el código corregido. El retest de interacción quedó pendiente: Chrome DevTools list_pages rechazó el perfil ocupado; CUA getState falló al arrancar con helper_sandbox_lock_failed. No se cerraron navegadores ajenos ni se cambió configuración. Se inició y detuvo únicamente el harness sintético propio (5199/5198); no quedaron listeners en esos puertos. Las capturas previas a 390×844, 768×1024 y 1440×900 pertenecen a la entrega anterior, no acreditan esta corrección. No hay nuevos tamaños visuales verificados.

## Validación automatizada

Primer pase detectó CS1674 por usar IConfigurationRoot directamente en using; se corrigió conservando Dispose mediante conversión a IDisposable y se relanzó la suite.

| Comando | Resultado |
| --- | --- |
| npm.cmd run test | Código 0: backend 271 aprobadas, seis omitidas, 277 totales (1 min 9 s); frontend 189 aprobadas en 23 archivos (10,95 s). |
| npm.cmd run lint:web | Código 0, con avisos previos fuera del alcance. |
| npm.cmd run build | Código 0: backend con cero advertencias y errores; TypeScript, Vite, PWA y preparación IIS completados. Aviso previo de chunks mayores de 500 kB. No se desplegó. |
| git diff --check | Sin errores. |

La suite vació DUKEERP_ENABLE_SQL_READONLY_TESTS, DUKEERP_SQL_READONLY_CONNECTION, DUKEERP_OPERATIONAL_READONLY_CONNECTION y ConnectionStrings__Duke en el proceso de ejecución. Las seis omisiones incluyen cuatro consultas SQL optativas y dos cancelaciones permanentemente omitidas. No se activó SQL vivo para probar la nueva precedencia.

## Limitaciones comerciales

Las cinco consultas no incorporan creación, modificación, recepción, devolución nueva, apertura ni cierre. El procedimiento de edición de órdenes reinicia estados/vínculos/cantidades recibidas y omite actualizar moneda; los importes vienen del XML, sin fórmula comercial. Los hallazgos y campos faltantes para un editor están en [cobertura backend](../backend-remaining-coverage.md). Faltan fuentes o evidencia equivalente de las fórmulas del formulario y salvaguardas verificadas; no se habilitó guardar sobre reglas inferidas. Prefactura permanece intacta.
