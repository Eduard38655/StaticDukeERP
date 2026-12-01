using DukeERP.Application.Modules.Common;
using System;
using System.Collections.Generic;
using System.Text;

namespace DukeERP.Application.Modules.Orders;

public interface IOrdersQueries
{

    Task<OrdersPageDto> GETAllPrefactura(
           string? search,
           int page,
           int pageSize,
           CancellationToken cancellationToken = default);

    Task<(
        bool Success,
        string Message,
        OriginalPrefacturaDto? Prefactura,
        List<PrefacturaDetalleDto> Detalles,
        DetallesPreFacuraCliente? Cliente,
        DetallesPreFacuraEmp? Empleado
    )> PrefacturaDetallesById(
       int numfac,
        CancellationToken cancellationToken = default);


    Task<(bool Success, string Message)> DeletebyId(
        int numfac,
        CancellationToken cancellationToken = default);



}
