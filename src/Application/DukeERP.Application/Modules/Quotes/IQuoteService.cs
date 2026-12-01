using DukeERP.Application.Modules.Common;
using DukeERP.Domain.Common.Results;

namespace DukeERP.Application.Modules.Quotes;

public interface IQuoteService
{
    Task<Result<QuoteDto>> CreateAsync(
        SaveQuoteCommand command,
        CancellationToken cancellationToken = default);

    Task<Result<QuoteDto>> UpdateAsync(
        string number,
        SaveQuoteCommand command,
        CancellationToken cancellationToken = default);

    Task<Result<QuoteDto>> CancelAsync(
        string number,
        CancelQuoteCommand command,
        CancellationToken cancellationToken = default);

    Task<QuoteDto?> GetByNumberAsync(
        string number,
        CancellationToken cancellationToken = default);

    Task<PagedResult<QuoteSummaryDto>> GetPagedAsync(
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<string> GetNextNumberAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<QuoteFormatDto>> GetFormatsAsync(CancellationToken cancellationToken = default);
}
