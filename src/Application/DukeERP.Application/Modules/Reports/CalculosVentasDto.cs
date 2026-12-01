using System;
using System.Collections.Generic;
using System.Text;

namespace DukeERP.Application.Modules.Reports;

public sealed record CalculosVentasDto
{

    public decimal TotalVendido { get; set; }
    public decimal TotalFacturas{ get; set; }
    public decimal TicketPromedio { get; set; }

    public decimal ITBISRecaudado { get; set; }

 
}
