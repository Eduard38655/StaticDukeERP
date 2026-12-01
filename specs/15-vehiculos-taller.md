# SPEC 15 — Vehículos y taller

> **Estado:** Borrador · **Depende de:** SPEC 04, SPEC 05, SPEC 08 y SPEC 12 · **Fecha:** 2026-08-22
> **Objetivo:** Implementar vehículos, marcas, modelos, colores, mantenimientos y su relación con clientes, productos y ventas.

## Por qué existe esta SPEC

El prefijo y los objetos legacy mezclan responsabilidades técnicas. Esta SPEC fija un límite funcional implementable dentro de la arquitectura vigente.

## Alcance

**Incluido:**

- Catálogo de vehículos, marcas, modelos y colores.
- Cambios de aceite y mantenimientos configurados.
- Historial de uso y servicios vinculados a ventas.
- Alertas por kilometraje o tiempo.

**Fuera de alcance:**

- Equipos y cuadre de combustibles `equ`.
- Tickets `sin` con tablas ausentes.
- Telemetría o rastreo GPS.

## Inventario SQL propietario

### Tablas (6)

- `dbo.vehdbfaceites`
- `dbo.vehdbfcambios`
- `dbo.vehdbfcolor`
- `dbo.vehdbfmarcas`
- `dbo.vehdbfmodelos`
- `dbo.vehdbfvehiculos`

### Vistas (3)

- `dbo.view_veh_historial_Uso`
- `dbo.view_vehdbfaceites`
- `dbo.view_vehdbfvehiculos`

### Procedimientos (0)

_Ninguno._

### Funciones (0)

_Ninguno._

## Modelo de datos y contratos

- `Vehicle`, `VehicleMake`, `VehicleModel`, `VehicleColor`, `MaintenanceRule` y `VehicleServiceHistory`.
- Un vehículo puede relacionarse con un cliente y sus servicios con productos facturados.

## Contratos públicos propuestos

- `GET /api/fleet/vehicles`
- `POST /api/fleet/vehicles`
- `PUT /api/fleet/vehicles/{code}`
- `GET /api/fleet/vehicles/{code}/history`
- `GET /api/fleet/maintenance-alerts`

Todos los errores HTTP usan `ProblemDetails`; los contratos TypeScript se generan con Orval y no se editan manualmente.

## Plan de implementación

1. Restaurar maestros de clientes y productos.
2. Crear el módulo `Fleet`.
3. Implementar catálogos y vehículos.
4. Añadir reglas de mantenimiento.
5. Construir historial desde ventas y detalles.
6. Añadir alertas, endpoints y pantallas.

## Criterios de aceptación

- [ ] Un vehículo valida marca, modelo, color y cliente cuando correspondan.
- [ ] El historial no modifica documentos de venta.
- [ ] Las alertas indican el criterio que las produjo.
- [ ] El módulo permanece bloqueado mientras sus vistas no compilen.
- [ ] Build y lint terminan correctamente.

## Decisiones

- Sí: mantener Vehículos como módulo separado de Ventas.
- No: incluir `equ` o `sin` hasta recuperar sus tablas.
- Sí: definición acelerada sin revisión detallada, solicitada por el propietario.

## Riesgos

| Riesgo | Mitigación |
| --- | --- |
| Las vistas dependen de clientes y productos compartidos | Restaurar `Duke_Comun` antes de habilitar consultas. |
| Kilometraje legacy puede ser inconsistente | Validar valores crecientes sin reescribir históricos. |

## Qué no está incluido

- Equipos y cuadre de combustibles `equ`.
- Tickets `sin` con tablas ausentes.
- Telemetría o rastreo GPS.

Cada capacidad excluida requiere otra SPEC o una revisión explícita de esta.

