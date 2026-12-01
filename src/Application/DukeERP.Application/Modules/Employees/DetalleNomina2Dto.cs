using System;
using System.Collections.Generic;
using System.Text;

namespace DukeERP.Application.Modules.Employees;

public sealed record DetalleNomina2Dto
{
    public int NumNom { get; init; }
    public int CodEmp { get; init; }
    public int CodTip { get; init; }
    public decimal Valor { get; init; }
}
