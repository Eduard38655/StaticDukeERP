namespace DukeERP.Application.Modules.Employees;

public sealed record PermisosResponse
{
    public List<PermisoDto> Inventario { get; init; } = new();

    public List<PermisoDto> Ventas { get; init; } = new();

    public List<PermisoDto> Compras { get; init; } = new();

    public List<PermisoDto> Clientes { get; init; } = new();

    public List<PermisoDto> Proveedores { get; init; } = new();

    public List<PermisoDto> Nomina { get; init; } = new();

    public List<PermisoDto> Configuraciones { get; init; } = new();

    public List<PermisoDto> Bancos { get; init; } = new();

    public List<PermisoDto> Contabilidad { get; init; } = new();

    public List<PermisoDto> Reportes { get; init; } = new();

    public List<PermisoDto> Otros { get; init; } = new();
}
