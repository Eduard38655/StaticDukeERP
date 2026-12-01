# SPEC 06 — Bancos y tesorería

> **Estado:** Borrador · **Depende de:** SPEC 03 y SPEC 04 · **Fecha:** 2026-08-22
> **Objetivo:** Implementar bancos, cuentas, movimientos, solicitudes de cheque, codificación y conciliación bancaria como un módulo vertical.

## Por qué existe esta SPEC

El prefijo y los objetos legacy mezclan responsabilidades técnicas. Esta SPEC fija un límite funcional implementable dentro de la arquitectura vigente.

## Alcance

**Incluido:**

- Bancos, cuentas y tipos bancarios.
- Registros y cheques.
- Solicitudes de pago.
- Codificación contable y conciliaciones.

**Fuera de alcance:**

- Pagos completos de CxP.
- Reposición de caja chica.
- Cambios estructurales al esquema bancario.

## Inventario SQL propietario

### Tablas (12)

- `dbo.bandbfbancos`
- `dbo.bandbfchequesConceptos`
- `dbo.bandbfcodificar`
- `dbo.bandbfconciliacion`
- `dbo.bandbfcuentas`
- `dbo.bandbfdetcodificar`
- `dbo.bandbfdetconciliacion`
- `dbo.bandbfdetsolicitud`
- `dbo.bandbfregistros`
- `dbo.bandbfsolicitud`
- `dbo.bandbftarjetas`
- `dbo.bandbftipos`

### Vistas (8)

- `dbo.View_Ban_cheques`
- `dbo.view_Ban_Conciliacion`
- `dbo.view_ban_cuentas_Bancarias`
- `dbo.view_ban_detalle_Codificar`
- `dbo.view_Ban_detalle_Conciliacion`
- `dbo.view_ban_Detalle_solicitud`
- `dbo.view_ban_registros`
- `dbo.view_ban_solicitud`

### Procedimientos (5)

- `dbo.pa_ban_codificacion_contable`
- `dbo.pa_ban_conciliacion`
- `dbo.pa_ban_registros`
- `dbo.pa_ban_solicitud_cheques_cxp`
- `dbo.pa_ban_solicitud_cheques_egresos`

### Funciones (1)

- `dbo.fun_ban_verificar_es_conciliado`

## Modelo de datos y contratos

- `BankAccount`, `BankTransaction`, `CheckRequest`, `AccountingCoding` y `BankReconciliation`.
- Los importes conservan la precisión definida por SQL y los estados legacy se traducen a valores de dominio.

## Contratos públicos propuestos

- `GET /api/banks/reconciliation`
- `GET /api/banks/reconciliation/{reconciliationId}`
- `GET /api/banks/initial-balances`
- `GET /api/banks/initial-balances/{accountId}`
- `GET /api/banks/credit-notes`
- `GET /api/banks/credit-notes/{noteId}`
- `GET /api/banks/check-requests`
- `GET /api/banks/check-requests/{requestId}/details`
- `GET /api/banks/checks`

Los listados admiten `dateFrom`, `dateTo`, `accountId`, `status`, `search`,
`minAmount`, `maxAmount`, `page`, `pageSize`, `sortBy` y `sortDirection`
cuando esos filtros existen para el recurso. Los errores HTTP usan
`ProblemDetails`. Los contratos TypeScript se mantienen con Zod bajo la vista
Banks; no se editan clientes generados.

## Especificación de lectura para las cinco pantallas Banks

Fecha de verificación: 2026-10-19. Alcance investigado: catálogo de columnas
en `duke`, código actual de `BanksController`/`BanksQueries` y contratos
disponibles. La consulta MCP SQL no encontró conexión configurada; se usó
`sqlcmd` con autenticación integrada exclusivamente para `SELECT` de catálogo.
REA MCP no estuvo disponible en la sesión; se consultó su documentación oficial
y se reutiliza la evidencia REA previa del inventario global. La base local
consultada no expuso definiciones de los procedimientos/vistas listados en el
inventario ni filas de referencia que permitan confirmar códigos de estado.

| Pantalla | Hecho confirmado por esquema/código | Alcance implementado | Límite |
| --- | --- | --- | --- |
| Conciliación | `bandbfregistros` contiene fecha, cuenta, cheque, débitos/créditos y descripción; `bandbfdetconciliacion` enlaza movimientos por `numreg`; `bandbfconciliacion` contiene la cabecera. | Listado paginado y detalle por `numcon`, incluyendo todos los movimientos activos. | No hay tabla/fuente de extractos importados disponible. No se calcula diferencia contra el banco ni se permite registrar/cancelar conciliaciones. |
| Balance inicial | `bandbfcuentas.balini` y `fecini` son los campos de balance y fecha inicial; corresponden a `BandbfCuentasDto`. | Consulta paginada y detalle por código de cuenta, con filtros por cuenta/banco/fecha/estado/importe/búsqueda. | La tabla no contiene moneda. No se cambia el balance ni la fecha desde esta pantalla. |
| Notas de crédito NCF | `cxcdbfdebcre` contiene `numreg`, `numfac`, `codcli`, `TipReg`, `ncfreg`, `ncffac`, importes, `nulo` y datos e-CF; `CxcDebCreDto` representa estas columnas. | Consulta paginada y filtrada, con detalle por `numreg` en la sección Banks. | La clasificación por prefijo NCF `B04`/`E34` es una inferencia fiscal, no verificada con filas/procedimientos de la instalación local. Las operaciones mutantes siguen pendientes: no se encontraron las definiciones de procedimientos necesarias y no se verificó el flujo de negocio. |
| Solicitudes de cheques | `bandbfsolicitud` contiene fecha, suplidor, solicitante, beneficiario, cuenta, importe, `nulo`, cheque y registro asociado; `bandbfdetsolicitud` contiene líneas por solicitud. | Listado, filtros y consulta de detalle; se muestran códigos de estado sin traducir los valores no verificados. | No se implementan alta, aprobación, rechazo, procesamiento ni cancelación: no se inspeccionó el flujo/procedimiento existente y el acceso a la BD es solo lectura. |
| Cheques | `bandbfregistros` contiene `numche`, fecha, cuenta, estado y débitos/créditos; `numche IS NOT NULL` identifica registros numerados con cheque. | Listado independiente, paginado y filtrado por fecha/cuenta/estado/texto/importe. | `bandbfregistros` no contiene un campo de beneficiario. No se crean ni modifican cheques. |

Para todas las pantallas, las fechas usan un límite superior exclusivo al día
siguiente, los rangos inválidos se rechazan, el tamaño de página se limita a
100 y el ordenamiento solo permite campos enumerados por recurso. La operación
actual es de consulta; no se ejecutan procedimientos mutantes ni se cambia la
base.

### Permisos y QA

La matriz estática de procesos identifica los códigos de consulta Banks 400
(cuentas), 402 (bancos), 476 (solicitudes), 477 (cheques) y 478
(conciliación). La correspondencia funcional/configuración de permisos aún no
se certificó en ejecución. QA debe validar cada permiso con una sesión
autorizada y una no autorizada, combinar filtros, revisar límites/ordenamiento,
vacío/error y tamaños 390×844, 768×1024, 1024×768, 1280×800 táctil y
1440×900. La prueba de persistencia real queda fuera del alcance por la
restricción permanente de no modificar la base.

## Plan de implementación

1. Completar las consultas de bancos/cuentas sobre los objetos existentes.
2. Implementar los listados de solicitudes y cheques en Banks, sin cambiar
   estados mientras el flujo/procedimiento no esté verificado.
3. Añadir consulta de conciliación; habilitar registro solo tras confirmar la
   fuente de extractos y el procedimiento existente.
4. Confirmar la clasificación fiscal de notas de crédito con evidencia local.
5. Completar QA de interfaz y permisos con datos simulados, sin escrituras SQL.

## Criterios de aceptación

- [ ] No se modifica un movimiento conciliado.
- [ ] La codificación contable mantiene débitos y créditos balanceados.
- [ ] Las cancelaciones registran usuario, fecha y motivo.
- [ ] Las pruebas mutantes usan una copia no productiva.
- [ ] Build y lint terminan correctamente.

## Decisiones

- Sí: Contabilidad es dependencia obligatoria.
- No: duplicar asientos dentro de Tesorería.
- Sí: definición acelerada sin revisión detallada, solicitada por el propietario.

## Riesgos

| Riesgo | Mitigación |
| --- | --- |
| Los procedimientos encadenan operaciones contables | Ejecutarlos mediante una única unidad transaccional. |
| No hay claves foráneas declaradas | Validar referencias antes de llamar procedimientos. |

## Qué no está incluido

- Pagos completos de CxP.
- Reposición de caja chica.
- Cambios estructurales al esquema bancario.

Cada capacidad excluida requiere otra SPEC o una revisión explícita de esta.
