# SPEC 13 — Cumplimiento fiscal NCF y e-CF

> **Estado:** Borrador · **Depende de:** SPEC 04, SPEC 07, SPEC 08, SPEC 09, SPEC 11 y SPEC 12 · **Fecha:** 2026-08-22
> **Objetivo:** Implementar secuencias NCF/e-CF, reportes 606–608, consulta de estado, alertas y trazabilidad fiscal.

## Por qué existe esta SPEC

El prefijo y los objetos legacy mezclan responsabilidades técnicas. Esta SPEC fija un límite funcional implementable dentro de la arquitectura vigente.

## Alcance

**Incluido:**

- Secuencias y tipos NCF/e-CF.
- Reportes 606, 607 y 608.
- Resumen y detalle de operaciones.
- Estado, respuesta, errores, token y alertas e-CF.
- Integración fiscal con compras, ventas, CxC, CxP y caja.

**Fuera de alcance:**

- Cambiar reglas fiscales sin validación normativa.
- Enviar correos o documentos desde pruebas sobre producción.
- Alterar históricos fiscales.

## Inventario SQL propietario

### Tablas (18)

- `dbo.gendbfencf_error`
- `dbo.gendbfencf_log`
- `dbo.gendbfencf_respuesta`
- `dbo.gendbfencf_token`
- `dbo.gendbfncf`
- `dbo.gendbfncf_saltos`
- `dbo.invdbfncf`
- `dbo.ncfdbf606`
- `dbo.ncfdbf607`
- `dbo.ncfdbf608`
- `dbo.ncfdbfbot_Envio`
- `dbo.ncfdbfdet606`
- `dbo.ncfdbfdet607`
- `dbo.ncfdbfdet608`
- `dbo.ncfdbfencf_secuencia`
- `dbo.ncfdbfencf_tipos`
- `dbo.ncfdbflog_alerta`
- `dbo.ncfdbftiposretencion`

### Vistas (7)

- `dbo.view_invdbfrncdgii`
- `dbo.view_ncf_606`
- `dbo.View_ncf_Creditos`
- `dbo.View_ncf_detalle_606`
- `dbo.View_ncf_detalle_607`
- `dbo.View_ncf_detalle_608`
- `dbo.View_ncfdbf607`

### Procedimientos (16)

- `dbo.PA_gen_Actualiza_Rnc_DGII`
- `dbo.PA_gen_encf_respuesta`
- `dbo.pa_gen_genera_secuencia_eNCF`
- `dbo.pa_gen_genera_secuencia_ncf`
- `dbo.Pa_gen_llena_DGII`
- `dbo.Pa_Gen_Llena_Tabla_RNC_DGII`
- `dbo.pa_ncf_606`
- `dbo.pa_ncf_607`
- `dbo.pa_ncf_608`
- `dbo.pa_ncf_Consulta_Estatus`
- `dbo.pa_ncf_Detalle_operaciones`
- `dbo.Pa_ncf_Email_Baja_Existencia_encf`
- `dbo.Pa_ncf_Email_vencimiento_encf`
- `dbo.Pa_NCF_Email_vencimiento_p12`
- `dbo.pa_ncf_encf_registro_secuencia`
- `dbo.pa_ncf_Resumen_operaciones`

### Funciones (1)

- `dbo.tipo_ncf`

## Modelo de datos y contratos

- `FiscalSequence`, `FiscalDocument`, `TaxReport606`, `TaxReport607`, `TaxReport608`, `ElectronicFiscalStatus` y `FiscalAlert`.
- Los contratos conservan RNC, NCF, fechas, montos, impuestos, retenciones y códigos DGII.

## Contratos públicos propuestos

- `GET /api/tax/sequences`
- `POST /api/tax/sequences`
- `GET /api/tax/reports/606`
- `GET /api/tax/reports/607`
- `GET /api/tax/reports/608`
- `GET /api/tax/electronic-documents/{trackId}`

Todos los errores HTTP usan `ProblemDetails`; el cliente web valida respuestas con contratos Zod.

## Contrato de transición en DukeERP

- `GET /api/tax/sequences` pagina secuencias y admite `search`, `page` y `pageSize`.
- `POST /api/tax/sequences` registra una secuencia autorizada; la respuesta contiene `success` y `message`.
- `GET /api/tax/reports/606`, `/607` y `/608` requiere `period`, además de `page` y `pageSize`; devuelve cada detalle junto a su encabezado como `{ encabezado, detalle }`.
- Los reportes son de consulta. No se exponen operaciones para editar o eliminar históricos fiscales.
- `GET /api/ncf/registros` conserva el contrato consumido por el store web: `search`, `page`, `pageSize` y una respuesta paginada con `items`.

**Limitación confirmada en la inspección disponible:** el MCP SQL no resolvió una conexión. La consulta local de metadatos a `duke` confirmó las tablas NCF, pero no encontró vistas ni procedimientos de NCF en esa base. Por ello los GET de reportes consultan únicamente resultados existentes en las tablas 606–608; no generan ni alteran reportes. La generación por período queda pendiente hasta verificar el procedimiento u objeto existente en la conexión Development prevista, sin inferir ni crear SQL fiscal.

## Facturación electrónica e-CF (actualización 2026-11-05)

Implementada según [specs/migration/ecf-spec.md](migration/ecf-spec.md): generación del XML e-CF por tipo (31, 32 + RFCE, 33, 34, 41, 43, 44, 45, 46, 47) desde ventas, devoluciones, notas y registros CxC/CxP, compras y caja chica; validación estructural; firma XMLDSig con certificado fuera del repositorio; consulta de documentos y bitácora (`gendbfencf_respuesta`) con tokens ocultos; pestaña «Documentos e-CF (XML)» en `/NCF`. Envío, consulta de estado y aprobación comercial existen detrás de `IEcfGateway` y **solo se registran con `Ecf:Habilitado=true`** (por defecto `false`: 409 «e-CF deshabilitado»). Contratos en `/api/tax/ecf/*`. Criterio cumplido: las consultas de estado no exponen tokens (también se corrigió `GET /api/tax/electronic-documents`).

## Plan de implementación

1. Restaurar `Duke_Comun` y `Utilitarios`.
2. Crear el módulo `TaxCompliance`.
3. Implementar secuencias y tipos fiscales.
4. Añadir consultas 606–608.
5. Integrar resumen, detalle y estado e-CF.
6. Añadir alertas y pantalla de seguimiento.

## Criterios de aceptación

- [ ] Las secuencias no se reutilizan ni exceden su rango.
- [ ] Los reportes se generan para un período explícito.
- [x] Las consultas de estado no exponen tokens.
- [ ] Los correos están deshabilitados en pruebas.
- [ ] Build y lint terminan correctamente.

## Decisiones

- Sí: concentrar NCF y e-CF en un módulo fiscal.
- Sí: usar `msdb` únicamente detrás de un adaptador autorizado.
- No: asumir disponibilidad de `Utilitarios`.
- Sí: definición acelerada sin revisión detallada, solicitada por el propietario.

## Riesgos

| Riesgo | Mitigación |
| --- | --- |
| Reglas fiscales pueden cambiar | Validar la SPEC antes de aprobar implementación. |
| Procedimientos consultan múltiples módulos | Crear contratos de integración explícitos. |

## Qué no está incluido

- Cambiar reglas fiscales sin validación normativa.
- Enviar correos o documentos desde pruebas sobre producción.
- Alterar históricos fiscales.

Cada capacidad excluida requiere otra SPEC o una revisión explícita de esta.
