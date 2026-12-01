using DukeERP.Application.Modules.Reports;

namespace DukeERP.Application.Modules.Reportes;

public interface IReportsQueries
{
    Task<IReadOnlyList<ReporteEmpleadoDto>> GetReportEmployees(
        CancellationToken cancellationToken = default);

    Task<ReportsPageDto> GetReports(
        string? period,
        DateTime? referenceDate,
        DateTime? fromDate,
        DateTime? toDate,
        int? employeeId,
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<ReportsPageDto> GetAllReports(
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<ReportsPageDto> FindReportByDay(
        DateTime? referenceDate,
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<ReportsPageDto> FindReportByWeek(
        DateTime? referenceDate,
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<ReportsPageDto> FindReportByMonth(
        DateTime? referenceDate,
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<ReportsPageDto> FindReportByYear(
        DateTime? referenceDate,
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);
}
