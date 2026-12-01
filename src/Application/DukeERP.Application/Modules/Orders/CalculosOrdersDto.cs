using System;

namespace DukeERP.Application.Modules.Orders;

public sealed class CalculosOrdersDto
{
   
    public decimal TicketPromedio { get; set; }
    public decimal TotalTransacciones { get; set; }
    public decimal TotalFacturado { get; set; }
    public decimal TransaccionesActivas { get; set; }

}
