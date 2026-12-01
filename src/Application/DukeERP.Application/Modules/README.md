# Módulos de Application

Cada módulo replica el nombre usado en Domain y contiene casos de uso,
validaciones, DTO internos y puertos. Application referencia Domain, pero no
conoce Dapper, SQL Server, Infrastructure ni Presentation.

Las abstracciones técnicas generales viven fuera de `Modules`, en
`Abstractions`. Aquí solo se crean módulos reales como `Modules/Ventas`.
