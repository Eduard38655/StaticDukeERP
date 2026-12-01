using System;
using System.Collections.Generic;
using System.Text;

namespace DukeERP.Application.Modules.Banks;

public sealed record CalculosConciliacion
{
    public decimal Total { get; set; }
    public decimal TotalCredito { get; set; }
    public decimal TotalDebito { get; set; }
    public decimal BalAnterior { get; set; }
    public decimal OtroCreditos { get; set; }
    public decimal Cheques { get; set; }
    public decimal OtrosDebitos { get; set; }
}
