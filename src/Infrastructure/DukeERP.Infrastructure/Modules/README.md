# Módulos de Infrastructure

Cada módulo contiene sus adaptadores externos: repositorios Dapper, acceso a
vistas, Stored Procedures y servicios externos. Infrastructure implementa los
puertos definidos en Application y puede referenciar Domain.

Dapper y `Microsoft.Data.SqlClient` solo se instalan en este proyecto.
La persistencia técnica general vive fuera de `Modules`, en `Persistence`.
