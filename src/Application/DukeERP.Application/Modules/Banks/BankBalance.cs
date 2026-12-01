using System;
using System.Collections.Generic;
using System.Text;

namespace DukeERP.Application.Modules.Banks;

public sealed record BankBalance
{
    public int IdBanco { get; set; }
    public decimal SaldoAcumuladoCuenta { get; set; }
    public decimal SaldoAcumuladoBanco { get; set; }
    public decimal TotalCredito { get; set; } // could be bank total
    public decimal TotalDebito { get; set; } // could be bank total
}




