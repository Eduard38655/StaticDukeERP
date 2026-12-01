# Validación backend de archivos contables

Fecha: 2026-10-23. Alcance: consulta de configuración de cuentas, sin escrituras SQL ni cambios de estructura o configuración. Continúa la investigación de contabilidad y la comprobación MCP actual de `Duke`, servidor `L`, base `duke`.

## Contrato implementado

`GET /api/accounting/account-configurations?includeInactive=false` requiere `18 Consultar`. Devuelve `code`, `description`, `inventoryAccountCode`, `costAccountCode`, `rawStatus`, `inventoryAccountDescription`, `costAccountDescription` y `warnings` por configuración. Consulta `dbo.invdbfconfiguracioncuentas`; las descripciones proceden de `dbo.condbfcatalogo` únicamente cuando hay una coincidencia inequívoca. Las uniones agregadas conservan cada configuración y sus códigos aunque falte el maestro o existan cuentas repetidas. Los estados desconocidos se conservan. No se calculan asientos ni se infiere un significado comercial para cada código.

El adaptador utiliza la fábrica SQL de la aplicación. No contiene destinos ni credenciales fijos. No hay comandos de creación, modificación o cancelación nuevos. El diseño de estados financieros queda pendiente de verificar su permiso y comportamiento antes de exponerlo.

## Resultados reales

- Pruebas `AccountingFileTests`: **3 aprobadas, 0 fallidas, 1 omitida** por requerir activación explícita SQL. Cubren anonimato, denegación con permiso 600, autorización con 18, propagación de `includeInactive`, códigos sin maestro o con maestro repetido, cuenta vacía y estado desconocido. Los dobles no abren SQL y rechazan escrituras.
- Prueba opt-in `DevelopmentConfigurationReaderPreservesStoredCountsUsingOnlySelect`: **1 aprobada, 0 fallidas, 0 omitidas**, 555 ms. Leyó Development y aplicó User Secrets del ensamblado API en memoria, verificó identidad `L/duke`, ejecutó el adaptador bajo un guard que permite solo SELECT y comprobó los conteos total/activo contra las tablas. No ejecutó autenticación, procedimientos ni operaciones mutantes. No exportó registros.
- La primera compilación por la ruta habitual falló con MSB3027/MSB3021: Visual Studio y DukeERP.Api tenían las DLL abiertas. No se detuvieron procesos. La recompilación y las pruebas anteriores pasaron con salida aislada mediante `-p:UseArtifactsOutput=true -p:ArtifactsPath=C:\Users\ce_19\source\repos\DukeERP\.artifacts\accounting-files`.

Esta comprobación acredita la lectura y el contrato implementados; no acredita guardado ni equivalencia operacional de los mantenimientos del legado. Los comandos globales y la validación visual corresponden al informe de coordinación/QA de la entrega.
