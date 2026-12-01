using DukeERP.Application.Modules.Common;
using DukeERP.Domain.Common.Results;

namespace DukeERP.Application.Modules.Invoices;

public interface IInvoiceService
{
    Task<Result<InvoiceCreatedDto>> CreateGeneralAsync(
        CreateGeneralInvoiceCommand command,
        CancellationToken cancellationToken = default);

    Task<Result<InvoiceCreatedDto>> CreateFromPreInvoiceAsync(
        CreateInvoiceCommand command,
        CancellationToken cancellationToken = default);

    /// <summary>Factura desde cero (pantalla de Facturación), opcionalmente referenciando una pre-factura.</summary>
    Task<Result<InvoiceCreatedDto>> CreateAsync(
        CreateInvoiceDirectCommand command,
        CancellationToken cancellationToken = default);

    Task<InvoicePrintDto?> GetForPrintAsync(
        string number,
        CancellationToken cancellationToken = default);

    Task<PagedResult<InvoiceSummaryDto>> GetPagedAsync(
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);
}
