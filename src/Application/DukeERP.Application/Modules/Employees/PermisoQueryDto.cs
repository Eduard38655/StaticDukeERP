using System;
using System.Collections.Generic;
using System.Text;

namespace DukeERP.Application.Modules.Employees;
 
public sealed record PermisoQueryDto
{
    public int NumReg { get; init; }

    public int CodUsu { get; init; }

    public string DesReg { get; init; } = string.Empty;

    public int PerUsu { get; init; }

    public int PerCre { get; init; }

    public int PerMod { get; init; }

    public int PerCan { get; init; }

    public int PerImp { get; init; }

    public int PerCod { get; init; }

    public string Seccion { get; init; } = string.Empty;
}
