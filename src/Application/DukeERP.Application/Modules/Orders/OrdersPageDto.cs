using System;
using System.Collections.Generic;
using System.Text;

namespace DukeERP.Application.Modules.Orders;

public sealed record OrdersPageDto(
    List<PrefacturaDto> Items,
    CalculosOrdersDto Calculos,
    int Page,
    int PageSize,
    int TotalItems,
    int TotalPages
);
