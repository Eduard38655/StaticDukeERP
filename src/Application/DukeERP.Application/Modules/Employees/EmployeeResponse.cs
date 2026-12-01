namespace DukeERP.Application.Modules.Employees;

public sealed record EmployeeResponse
{
    public int codEmp { get; init; }

    public string nomEmp { get; init; } = string.Empty;

    public string dirEmp { get; init; } = string.Empty;

    public string telEmp { get; init; } = string.Empty;

    public string cedEmp { get; init; } = string.Empty;

    public string? celEmp { get; init; }

    public int codDep { get; init; }

    public int codHor { get; init; }

    public string carEmp { get; init; } = string.Empty;

    public decimal sueEmp { get; init; }

    public int venEmp { get; init; }

    public int tipNom { get; init; }

    public int tipPag { get; init; }

    public string refEmp { get; init; } = string.Empty;

    public string cueBan { get; init; } = string.Empty;

    public decimal cuoPre { get; init; }

    public DateTime fecIng { get; init; }

    public DateTime fecNac { get; init; }

    public int sinAfp { get; init; }

    public int sinArs { get; init; }

    public int sinIsr { get; init; }

    public int nulo { get; init; }

    public decimal balEmp { get; init; }

    public int? empMec { get; init; }

    public int? vacEmp { get; init; }

    public int? codAlm { get; init; }

    public string? disEmp { get; init; }

    public string? nomUsu { get; init; }

    public int? pantalla { get; init; }

    public int? noNomina { get; init; }

    public string? motSal { get; init; }

    public string? emaEmp { get; init; }

    public DateTime? fecSal { get; init; }

    public string? carnet { get; init; }

    public int? tipEmp { get; init; }

    public string? codNac { get; init; }

    public string? codCar { get; init; }

    // Relaciones
    public HorarioDto? Horario { get; init; }

    public List<DetalleNominaDto> DetallesNomina { get; init; } = new();

    public List<DetalleNomina2Dto> DetallesNomina2 { get; init; } = new();

    public List<PermisoDto> Permisos { get; init; } = new();
}
