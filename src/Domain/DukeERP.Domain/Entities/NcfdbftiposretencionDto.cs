using System;
using System.Collections.Generic;
using System.Text;

namespace DukeERP.Domain.Entities;

public sealed record NcfdbftiposretencionDto
{
    public int codtip { get; init; }
    public string destip { get; init; } = string.Empty;

    public int nulo { get; init; }

}
