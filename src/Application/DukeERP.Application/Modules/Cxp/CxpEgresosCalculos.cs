using System;
using System.Collections.Generic;
using System.Text;

namespace DukeERP.Application.Modules.Cxp;

public sealed record CxpEgresosCalculos
{
    public decimal TotalEgreso { get; set; }
    public decimal TotalEfectivo { get; set; }
    public decimal TotalCheque { get; set; }
    public decimal TotalTarjeta { get; set; }
    public decimal TotalTransferencia { get; set; }
    public decimal TotalOtros { get; set; }
    public decimal BalancePendiente { get; set; }
}
