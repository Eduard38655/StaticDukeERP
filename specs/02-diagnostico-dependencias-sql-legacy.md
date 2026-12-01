# SPEC 02 — Diagnóstico de dependencias SQL legacy

> **Estado:** Implementado · **Depende de:** SPEC 01 · **Fecha:** 2026-08-22
> **Objetivo:** Inventariar y clasificar los objetos SQL de `duke`, sus dependencias rotas y las bases externas requeridas para habilitar la implementación segura de los módulos de DukeERP.

## Por qué existe esta SPEC

La instancia contiene contratos legacy incompletos: 74 de 124 vistas no compilan y existen referencias a bases ausentes. Esta SPEC establece una línea base verificable antes de implementar procesos que puedan afectar información financiera.

## Alcance

**Incluido:**

- Inventario completo de los 445 objetos de usuario detectados.
- Validación de compilación de vistas mediante consultas sin filas.
- Clasificación por módulo, disponibilidad y dependencia externa.
- Registro de `Duke_Comun`, `duke2` y `Utilitarios` como bases requeridas y ausentes.
- Registro de los subsistemas incompletos `act`, `pre`, `equ` y `sin`.
- Detección de SQL dinámico y referencias no resolubles.

**Fuera de alcance:**

- Ejecutar procedimientos de negocio.
- Modificar esquema o datos.
- Restaurar bases externas.
- Corregir objetos legacy.

## Inventario SQL propietario

### Tablas (0)

_Ninguno._

### Vistas (1)

- `dbo.View_ncf608`

### Procedimientos (9)

- `dbo.pa_act_depreciacion`
- `dbo.pa_equ_cuadre_combustibles_cancelacion`
- `dbo.pa_pre_cargar_mora`
- `dbo.pa_pre_cargar_mora_cacino`
- `dbo.pa_pre_cliente_balance`
- `dbo.pa_pre_cobros`
- `dbo.pa_pre_nota_credito`
- `dbo.pa_pre_prestamos_casinos`
- `dbo.pa_sin_registros_tickets`

### Funciones (1)

- `dbo.fun_pre_calculo_mora`

## Modelo de datos y contratos

- `SqlObjectInventory`: base, esquema, nombre, tipo, módulo propietario y estado.
- `SqlDependency`: origen, destino, disponibilidad y clasificación.
- `ModuleReadiness`: módulo, bloqueos, dependencias y condición de inicio.

## Plan de implementación

1. Repetir el inventario con consultas de catálogo de solo lectura.
2. Capturar columnas, parámetros, definiciones y dependencias.
3. Compilar cada vista mediante `SELECT TOP (0)`.
4. Separar dependencias reales de artefactos del analizador.
5. Asignar cada objeto a una SPEC propietaria.
6. Publicar la matriz de preparación y repetirla cuando se restauren las bases ausentes.

## Criterios de aceptación

- [x] El inventario contiene exactamente 168 tablas, 124 vistas, 148 procedimientos y 5 funciones.
- [x] Los 445 objetos tienen un único módulo propietario.
- [x] Las 74 vistas rotas quedan identificadas por nombre y dependencia.
- [x] No se ejecuta DDL, DML ni procedimientos de negocio.
- [x] Los procesos `act`, `pre`, `equ` y `sin` permanecen bloqueados.

Verificado contra la instancia local `duke` el 2026-08-22. Detalle completo en
[`specs/reports/02-diagnostico-sql-legacy.md`](reports/02-diagnostico-sql-legacy.md).

## Decisiones

- **Sí:** usar la instancia actual como línea base de solo lectura.
- **Sí:** restaurar o conectar las bases ausentes antes de corregir contratos.
- **No:** sustituir dependencias externas con tablas improvisadas.
- **Sí:** definición acelerada sin revisión detallada, solicitada por el propietario.

## Riesgos

| Riesgo | Mitigación |
| --- | --- |
| El catálogo cambia después del análisis | Guardar fecha y repetir el inventario antes de implementar. |
| Dependencias de SQL dinámico no aparecen completas | Combinar catálogo, definiciones y pruebas de compilación. |
| La instancia no representa producción | Validar el inventario en el ambiente autorizado antes de aprobar módulos. |

## Qué no está incluido

- Ejecutar procedimientos de negocio.
- Modificar esquema o datos.
- Restaurar bases externas.
- Corregir objetos legacy.

Cada capacidad excluida requiere otra SPEC o una revisión explícita de esta.

