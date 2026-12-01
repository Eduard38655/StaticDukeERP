using System;
using System.Collections.Generic;
using System.Text;

namespace DukeERP.Application.Modules.Employees;

public sealed record DetalleNominaDto
{
    public int NumNom { get; init; }
    public int CodEmp { get; init; }
    public decimal MonNom { get; init; }
    public decimal? NumChe { get; init; }  // numeric(18,0) -> anulable
    public int NumReg { get; init; }
}
