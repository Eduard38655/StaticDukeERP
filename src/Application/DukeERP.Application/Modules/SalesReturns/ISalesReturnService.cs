using DukeERP.Application.Modules.Common;
using DukeERP.Domain.Common.Results;

namespace DukeERP.Application.Modules.SalesReturns;

public interface ISalesReturnService
{
    Task<PagedResult<SalesReturnInvoiceSummaryDto>> GetInvoicesAsync(
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<SalesReturnInvoiceDto?> GetInvoiceAsync(string number, CancellationToken cancellationToken = default);

    Task<Result<SalesReturnCreatedDto>> CreateAsync(
        CreateSalesReturnCommand command,
        CancellationToken cancellationToken = default);

    Task<PagedResult<SalesReturnSummaryDto>> GetReturnsAsync(
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<SalesReturnPrintDto?> GetForPrintAsync(string number, CancellationToken cancellationToken = default);

    Task<Result<SalesReturnCanceledDto>> CancelAsync(
        string number,
        CancelSalesReturnCommand command,
        CancellationToken cancellationToken = default);
}
