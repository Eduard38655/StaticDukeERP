using DukeERP.Application.Modules.Common;
using DukeERP.Domain.Common.Results;

namespace DukeERP.Application.Modules.PreInvoices;

public interface IPreInvoiceService
{
    Task<Result<PreInvoiceDto>> CreateAsync(
        CreatePreInvoiceCommand command,
        CancellationToken cancellationToken = default);

    Task<Result<PreInvoiceDto>> CreateFromWebAsync(
        CreatePreInvoiceCommand command,
        CancellationToken cancellationToken = default);

    Task<Result<PreInvoiceDto>> UpdateAsync(
        int number,
        CreatePreInvoiceCommand command,
        CancellationToken cancellationToken = default);

    Task<Result<PreInvoiceDto>> CloseAsync(int number, CancellationToken cancellationToken = default);

    Task<PreInvoiceDto?> GetByNumberAsync(
        int number,
        CancellationToken cancellationToken = default);

    /// <param name="onlyOpen">
    /// Solo pre-facturas abiertas (no anuladas ni cerradas). Prefactura lo usa porque solo
    /// esas se pueden seleccionar; Factura lista también las cerradas para facturarlas.
    /// </param>
    Task<PagedResult<PreInvoiceSummaryDto>> GetPagedAsync(
        string? search,
        int page,
        int pageSize,
        bool onlyOpen = false,
        CancellationToken cancellationToken = default);

    Task<PagedResult<PreInvoiceHistorySummaryDto>> GetHistoryAsync(
        PreInvoiceHistoryQuery query,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<PreInvoiceHistoryDto?> GetHistoryInvoiceAsync(
        string invoiceNumber,
        CancellationToken cancellationToken = default);
}
