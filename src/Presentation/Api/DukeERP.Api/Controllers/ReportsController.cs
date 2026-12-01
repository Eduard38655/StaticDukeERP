using DukeERP.Api.Modules.Security;
using DukeERP.Domain.Modules.Platform;
using DukeERP.Application.Modules.Reportes;
using Microsoft.AspNetCore.Mvc;

namespace DukeERP.Api.Controllers;

[ApiController]
[Route("api/reports")]
public sealed class ReportsController(
    IReportsQueries queries
) : ControllerBase
{
    [RequireAccess(21, Capability.Consultar)]
    [HttpGet("employees")]
    public async Task<IActionResult> GetReportEmployees(
        CancellationToken cancellationToken = default)
    {
        return Ok(await queries.GetReportEmployees(cancellationToken));
    }

    [RequireAccess(21, Capability.Consultar)]
    [HttpGet]
    public async Task<IActionResult> GetReports(
        [FromQuery] string? period = "week",
        [FromQuery] DateTime? referenceDate = null,
        [FromQuery] DateTime? fromDate = null,
        [FromQuery] DateTime? toDate = null,
        [FromQuery] int? employeeId = null,
        [FromQuery] string? search = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken cancellationToken = default)
    {
        /*
         * ==========================================================
         * NORMALIZAR
         * ==========================================================
         */

        period =
            string.IsNullOrWhiteSpace(period)
                ? "week"
                : period
                    .Trim()
                    .ToLowerInvariant();

        /*
         * ==========================================================
         * VALIDAR FROM / TO
         * ==========================================================
         */

        if (
            fromDate.HasValue !=
            toDate.HasValue
        )
        {
            return BadRequest(new
            {
                success = false,
                message =
                    "Debes seleccionar las fechas Desde y Hasta."
            });
        }

        /*
         * ==========================================================
         * VALIDAR ORDEN
         * ==========================================================
         */

        if (
            fromDate.HasValue &&
            toDate.HasValue &&
            fromDate.Value.Date >
            toDate.Value.Date
        )
        {
            return BadRequest(new
            {
                success = false,
                message =
                    "La fecha Desde no puede ser mayor que la fecha Hasta."
            });
        }

        /*
         * ==========================================================
         * CUSTOM
         * ==========================================================
         */

        if (
            period == "custom" &&
            (
                !fromDate.HasValue ||
                !toDate.HasValue
            )
        )
        {
            return BadRequest(new
            {
                success = false,
                message =
                    "Debes seleccionar Desde y Hasta."
            });
        }

        var result =
            await queries.GetReports(
                period,
                referenceDate,
                fromDate,
                toDate,
                employeeId,
                search,
                Math.Max(
                    page,
                    1
                ),
                Math.Clamp(
                    pageSize,
                    1,
                    100
                ),
                cancellationToken
            );

        return Ok(result);
    }

    /*
     * ==========================================================
     * ENDPOINTS ANTERIORES
     * ==========================================================
     *
     * Los mantengo para no romper otras partes del proyecto.
     *
     * El dashboard principal debe usar /api/reports.
     */

    [RequireAccess(21, Capability.Consultar)]
    [HttpGet("get-all-reports")]
    public async Task<IActionResult> GetAllReports(
        [FromQuery] string? search = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken cancellationToken = default)
    {
        var result =
            await queries.GetAllReports(
                search,
                Math.Max(page, 1),
                Math.Clamp(pageSize, 1, 100),
                cancellationToken
            );

        return Ok(result);
    }

    [RequireAccess(21, Capability.Consultar)]
    [HttpGet("get-reports-by-day")]
    public async Task<IActionResult> GetReportsByDay(
        [FromQuery] DateTime? referenceDate = null,
        [FromQuery] string? search = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken cancellationToken = default)
    {
        var result =
            await queries.FindReportByDay(
                referenceDate,
                search,
                Math.Max(page, 1),
                Math.Clamp(pageSize, 1, 100),
                cancellationToken
            );

        return Ok(result);
    }

    [RequireAccess(21, Capability.Consultar)]
    [HttpGet("get-reports-by-week")]
    public async Task<IActionResult> GetReportsByWeek(
        [FromQuery] DateTime? referenceDate = null,
        [FromQuery] string? search = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken cancellationToken = default)
    {
        var result =
            await queries.FindReportByWeek(
                referenceDate,
                search,
                Math.Max(page, 1),
                Math.Clamp(pageSize, 1, 100),
                cancellationToken
            );

        return Ok(result);
    }

    [RequireAccess(21, Capability.Consultar)]
    [HttpGet("get-reports-by-month")]
    public async Task<IActionResult> GetReportsByMonth(
        [FromQuery] DateTime? referenceDate = null,
        [FromQuery] string? search = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken cancellationToken = default)
    {
        var result =
            await queries.FindReportByMonth(
                referenceDate,
                search,
                Math.Max(page, 1),
                Math.Clamp(pageSize, 1, 100),
                cancellationToken
            );

        return Ok(result);
    }

    [RequireAccess(21, Capability.Consultar)]
    [HttpGet("get-reports-by-year")]
    public async Task<IActionResult> GetReportsByYear(
        [FromQuery] DateTime? referenceDate = null,
        [FromQuery] string? search = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken cancellationToken = default)
    {
        var result =
            await queries.FindReportByYear(
                referenceDate,
                search,
                Math.Max(page, 1),
                Math.Clamp(pageSize, 1, 100),
                cancellationToken
            );

        return Ok(result);
    }
}
