using System;
using System.Collections.Generic;
using System.Text;

namespace DukeERP.Application.Modules.Banks;

public sealed record TypeCurrency
{
    public int codmon { get; set; }
    public string? desmon { get; set; }

    public string abrmon { get; set; } = string.Empty;
    public decimal tasmon { get; set; }
    public int? codigoIso { get; set; }
    public int nulo { get; set; }
}
