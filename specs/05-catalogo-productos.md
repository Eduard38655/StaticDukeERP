# SPEC 05 — Catálogo de productos

> **Estado:** aprovado · **Depende de:** SPEC 01, SPEC 02 y SPEC 04 · **Fecha:** 2026-08-22
> **Objetivo:** Implementar el catálogo vertical de productos, unidades, marcas, departamentos, componentes, impuestos y precios sin exponer SQL dinámico.

## Por qué existe esta SPEC

El prefijo y los objetos legacy mezclan responsabilidades técnicas. Esta SPEC fija un límite funcional implementable dentro de la arquitectura vigente.

## Alcance

**Incluido:**

- Productos y códigos de referencia o barras.
- Unidades, marcas y departamentos.
- Componentes, impuestos, costos, precios y márgenes.
- Búsqueda, detalle, alta y edición mediante contratos seguros.

**Fuera de alcance:**

- Existencias por almacén.
- Compras, ventas y transferencias.
- Uso de `PA_Inv_Productos` desde la API.

## Inventario SQL propietario

### Tablas (6)

- `dbo.invdbfcomponentes`
- `dbo.invdbfdepartamentos`
- `dbo.invdbfitbis`
- `dbo.invdbfmarcas`
- `dbo.InvdbfProductos`
- `dbo.invdbfunidades`

### Vistas (8)

- `dbo.VIEW_INV_PRODUCTOS`
- `dbo.View_inv_productos_almacen`
- `dbo.view_inv_productos_Unidades`
- `dbo.view_invdbfdepartamentos`
- `dbo.view_invdbfmarcas`
- `dbo.view_invdbfproductos`
- `dbo.view_invdbfproductosUnidad`
- `dbo.view_invdbfunidades`

### Procedimientos (2)

- `dbo.inv_ventas_utilidad_producto`
- `dbo.PA_Inv_Productos`

### Funciones (0)

_Ninguno._

## Modelo de datos y contratos

- `Product`: código, descripción, referencia, código de barras, unidad, marca y departamento.
- `ProductPricing`: costo, precios, beneficios y descuento máximo.
- `ProductComponent`: producto, componente y cantidad.
- `TaxRate`: vigencia y tasas aplicables.

## Contratos públicos propuestos

- `GET /api/products`
- `GET /api/products/{code}`
- `POST /api/products`
- `PUT /api/products/{code}`
- `GET /api/products/catalogs`

Todos los errores HTTP usan `ProblemDetails`; los contratos TypeScript se generan con Orval y no se editan manualmente.

## Plan de implementación

1. Restaurar o conectar `Duke_Comun` y validar las vistas maestras.
2. Crear el módulo `Products` en todas las capas.
3. Definir consultas parametrizadas y paginadas.
4. Proponer procedimientos seguros para altas y cambios cuando no existan.
5. Exponer API y errores de conflicto o validación.
6. Crear listado, filtros y formulario React; después regenerar Orval.

## Criterios de aceptación

- [ ] No se concatena texto recibido dentro de SQL.
- [ ] `PA_Inv_Productos` no es llamado por la aplicación.
- [ ] Las referencias a unidad, marca y departamento se validan.
- [ ] El módulo permanece bloqueado mientras no compile `VIEW_INV_PRODUCTOS`.
- [ ] Build y lint terminan correctamente.

## Decisiones

- **Sí:** contratos SQL parametrizados nuevos cuando sean necesarios.
- No:** escribir directamente las tablas desde Dapper.
- Sí:** restaurar `Duke_Comun` en vez de recrear sus maestros localmente.
- Sí:** definición acelerada sin revisión detallada, solicitada por el propietario.

## Riesgos

| Riesgo | Mitigación |
| --- | --- |
| La tabla local y la tabla compartida tienen columnas distintas | Tomar `Duke_Comun` como contrato maestro una vez restaurada. |
| Precios y costos son sensibles | Aplicar permisos separados de consulta y modificación. |

## Qué no está incluido

- Existencias por almacén.
- Compras, ventas y transferencias.
- Uso de `PA_Inv_Productos` desde la API.

Cada capacidad excluida requiere otra SPEC o una revisión explícita de esta.

