# SPEC 04 — Plataforma operativa, acceso y auditoría

> **Estado:** Implementado · **Depende de:** SPEC 01 y SPEC 02 · **Fecha:** 2026-08-22
> **Objetivo:** Implementar configuración operativa, contexto de sucursal, permisos, auditoría y mensajería compartidos por los módulos de DukeERP.

## Por qué existe esta SPEC

El prefijo y los objetos legacy mezclan responsabilidades técnicas. Esta SPEC fija un límite funcional implementable dentro de la arquitectura vigente.

## Alcance

**Incluido:**

- Configuración general, monedas, secuencias, sucursales y terminales.
- Programas y permisos legacy.
- Auditoría, bitácora, formatos de reporte y mensajería.
- Contexto operativo consumido por otros módulos.

**Fuera de alcance:**

- Nómina y expedientes laborales.
- Autenticación externa o federada.
- Envío fiscal e-CF.

## Inventario SQL propietario

### Tablas (18)

- `dbo.correo_mensajeria`
- `dbo.gendbfAlerta_terminales`
- `dbo.gendbfauditoria_cancelacion`
- `dbo.gendbfauditorias`
- `dbo.gendbfbitacora`
- `dbo.gendbfformatos_Reporte`
- `dbo.gendbfmensajeria`
- `dbo.gendbftasa_dolar`
- `dbo.invdbfconfiguracion`
- `dbo.invdbfmonedas`
- `dbo.invdbfprogramas`
- `dbo.invdbfreportes`
- `dbo.Invdbfsecuencias`
- `dbo.invdbfsucursal`
- `dbo.invdbfterminales`
- `dbo.invdbftipos`
- `dbo.nomdbfpermisos`
- `dbo.nomdbfpermisos2`

### Vistas (9)

- `dbo.view_inv_det_Terminales`
- `dbo.view_Inv_Permisos`
- `dbo.view_Inv_terminales`
- `dbo.view_invdbfempresas`
- `dbo.View_invdbflocalizacion`
- `dbo.view_invdbfmonedas`
- `dbo.view_invdbfsql`
- `dbo.view_invdbfsucursal`
- `dbo.view_nom_det_permisos`

### Procedimientos (14)

- `dbo.Actualiza_Configuracion`
- `dbo.Backup_Manual`
- `dbo.PA_Comprime_Backup`
- `dbo.pa_gen_auditoria_cancelacion`
- `dbo.pa_gen_bitacora`
- `dbo.pa_gen_configuracion`
- `dbo.pa_gen_genera_secuencia`
- `dbo.pa_gen_permisos`
- `dbo.pa_gen_permisos_usuarios`
- `dbo.pa_inv_cuadre_caja`
- `dbo.pa_inv_cuadre_caja_cancelacion`
- `dbo.pa_inv_registros`
- `dbo.pro_Agrega_registro_Configuracion`
- `dbo.SPR_Agrega_registro_Configuracion`

### Funciones (1)

- `dbo.fun_gen_Dia_Semana`

## Modelo de datos y contratos

- `OperationalContext`: usuario, sucursal, terminal y moneda.
- `PermissionGrant`: programa y capacidades de consultar, crear, modificar, cancelar e imprimir.
- `AuditRecord`: usuario, operación, entidad, fecha y resultado.
- `MessageQueueItem`: destinatario, asunto, estado, intentos y error.

## Contratos públicos propuestos

- `GET /api/platform/context`
- `GET /api/platform/configuration`
- `GET /api/platform/permissions`
- `GET /api/platform/audit`
- `GET /api/platform/messages`

Todos los errores HTTP usan `ProblemDetails`; los contratos TypeScript se generan con Orval y no se editan manualmente.

## Plan de implementación

1. Crear el módulo `Platform` compartido sin dependencias de módulos de negocio.
2. Modelar contexto operativo y permisos.
3. Implementar adaptadores para configuración, secuencias, auditoría y mensajería.
4. Añadir autorización por capacidades en la API.
5. Exponer consultas administrativas y una pantalla técnica.
6. Integrar el contexto con los módulos posteriores.

## Criterios de aceptación

- [x] Cada solicitud obtiene usuario, sucursal y terminal de un contexto validado.
- [x] Los permisos no se confían al cliente React.
- [x] La API no devuelve secretos ni cadenas de conexión.
- [x] Los endpoints degradan de forma explícita cuando falta `Duke_Comun`.
- [x] Build y lint terminan correctamente.

Verificado contra la instancia local `duke` el 2026-08-23: `GET /api/platform/*`
responde con datos reales cuando la conexión `Duke` está configurada y con
`503 Platform.DukeComunUnavailable` cuando no lo está; `GET /api/platform/context`
valida sucursal/terminal contra `invdbfsucursal`/`invdbfterminales`. El contexto
operativo y la autorización por capacidades quedan disponibles como bloque
reutilizable; su integración dentro de los módulos de negocio existentes
(Contabilidad) queda para las SPEC posteriores, conforme al paso 6 del plan de
implementación.

## Decisiones

- **Sí:** mantener esta capacidad transversal fuera de los módulos de negocio.
- No:** duplicar permisos en cada módulo.
- Sí:** tratar `Duke_Comun` como dependencia requerida.
- Sí:** definición acelerada sin revisión detallada, solicitada por el propietario.

## Riesgos

| Riesgo | Mitigación |
| --- | --- |
| Tablas maestras residen en una base ausente | Bloquear operaciones afectadas hasta restaurarla. |
| Permisos legacy mezclan empleados y programas | Adaptarlos detrás de contratos de Application. |

## Qué no está incluido

- Nómina y expedientes laborales.
- Autenticación externa o federada.
- Envío fiscal e-CF.

Cada capacidad excluida requiere otra SPEC o una revisión explícita de esta.

