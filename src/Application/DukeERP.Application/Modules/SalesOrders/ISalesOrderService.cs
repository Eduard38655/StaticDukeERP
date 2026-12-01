using DukeERP.Application.Modules.Common;
using DukeERP.Domain.Common.Results;

namespace DukeERP.Application.Modules.SalesOrders;

public interface ISalesOrderService
{
    Task<Result<SalesOrderDto>> CreateAsync(
        SaveSalesOrderCommand command,
        CancellationToken cancellationToken = default);

    Task<Result<SalesOrderDto>> UpdateAsync(
        string number,
        SaveSalesOrderCommand command,
        CancellationToken cancellationToken = default);

    Task<Result<SalesOrderDto>> CancelAsync(
        string number,
        CancelSalesOrderCommand command,
        CancellationToken cancellationToken = default);

    Task<SalesOrderDto?> GetByNumberAsync(
        string number,
        CancellationToken cancellationToken = default);

    Task<PagedResult<SalesOrderSummaryDto>> GetPagedAsync(
        string? search,
        int? customerId,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<string> GetNextNumberAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<SalesOrderFormatDto>> GetFormatsAsync(CancellationToken cancellationToken = default);

    /// <summary>Consulta de clientes del pedido (pantalla legacy "Consulta de Clientes").</summary>
    Task<PagedResult<SalesOrderCustomerLookupDto>> SearchCustomersAsync(
        string? search,
        string? searchBy,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);
}
