using System;
using System.Collections.Generic;
using System.Text;

namespace DukeERP.Application.Modules.Reports;

public sealed record VentasPorSemanaDto
{
    public DateTime Fecha { get; set; }
    public string Dia { get; set; } = string.Empty;
    public decimal VentasTotales { get; set; }
}

