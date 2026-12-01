using Dapper;
using DukeERP.Application.Abstractions.Persistence;
using DukeERP.Application.Modules.Reportes;
using DukeERP.Application.Modules.Reports;
using DukeERP.Infrastructure.Persistence;

namespace DukeERP.Infrastructure.Modules.Reports;

public sealed record ReportsQueries : IReportsQueries
{
    private readonly ISqlConnectionFactory _sqlConnectionFactory;

    private static readonly TimeZoneInfo TzRd =
        TimeZoneInfo.FindSystemTimeZoneById(
            "SA Western Standard Time"
        );

    public ReportsQueries(
        ISqlConnectionFactory sqlConnectionFactory)
    {
        _sqlConnectionFactory = sqlConnectionFactory;
    }

    private static DateTime TodayLocal()
    {
        return TimeZoneInfo
            .ConvertTimeFromUtc(
                DateTime.UtcNow,
                TzRd
            )
            .Date;
    }

    private static DateTime StartOfWeek(
        DateTime date)
    {
        var daysFromMonday =
            ((int)date.DayOfWeek + 6) % 7;

        return date
            .Date
            .AddDays(-daysFromMonday);
    }

    private static string NormalizePeriod(
        string? period)
    {
        return period?
            .Trim()
            .ToLowerInvariant() switch
        {
            "day" => "day",
            "week" => "week",
            "month" => "month",
            "year" => "year",
            "custom" => "custom",
            "all" => "all",

            _ => "week"
        };
    }

    private static (
        DateTime StartDate,
        DateTime EndDate
    ) ResolveRange(
        string period,
        DateTime? referenceDate)
    {

        var date =
            (
                referenceDate
                ?? TodayLocal()
            ).Date;

        switch (period)
        {
            case "day":
                {
                    var start =
                        date;

                    var end =
                        date.AddDays(1);
                    return (
                        start,
                        end
                    );
                }

            case "week":
                {
                    var start =
                        StartOfWeek(date);

                    var end =
                        start.AddDays(7);

                    return (
                        start,
                        end
                    );
                }

            case "month":
                {
                    var start =
                        new DateTime(
                            date.Year,
                            date.Month,
                            1
                        );

                    var end =
                        start.AddMonths(1);

                    return (
                        start,
                        end
                    );
                }

            case "year":
                {
                    var start =
                        new DateTime(
                            date.Year,
                            1,
                            1
                        );

                    var end =
                        start.AddYears(1);

                    return (
                        start,
                        end
                    );
                }

            default:
                {
                    var start =
                        date;

                    var end =
                        date.AddDays(1);

                    return (
                        start,
                        end
                    );
                }
        }
    }

    public async Task<IReadOnlyList<ReporteEmpleadoDto>> GetReportEmployees(
        CancellationToken cancellationToken = default)
    {
        const string sql = """
            SELECT CodEmp, NomEmp
            FROM dbo.nomdbfempleados
            WHERE nulo <> 3
            ORDER BY NomEmp, CodEmp;
            """;

        await using var connection = await _sqlConnectionFactory.OpenConnectionAsync(cancellationToken);
        var employees = await connection.QueryAsync<ReporteEmpleadoDto>(
            new CommandDefinition(sql, cancellationToken: cancellationToken));

        return employees.AsList();
    }

    public async Task<ReportsPageDto> GetReports(
        string? period,
        DateTime? referenceDate,
        DateTime? fromDate,
        DateTime? toDate,
        int? employeeId,
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        page =
            Math.Max(
                page,
                1
            );

        pageSize =
            Math.Clamp(
                pageSize,
                1,
                100
            );

        var normalizedPeriod =
            NormalizePeriod(period);

        DateTime startDate;
        DateTime endDate;

        if (
            fromDate.HasValue &&
            toDate.HasValue
        )
        {
            startDate =
                fromDate.Value.Date;

            endDate =
                toDate.Value.Date
                    .AddDays(1);

            normalizedPeriod =
                "custom";
        }
        else
        {

            var range =
                ResolveRange(
                    normalizedPeriod,
                    referenceDate
                );

            startDate =
                range.StartDate;

            endDate =
                range.EndDate;
        }

        var offset =
            (page - 1)
            * pageSize;

        const string sql = """
        IF OBJECT_ID(
            'tempdb..#FilteredReports'
        ) IS NOT NULL
        BEGIN
            DROP TABLE #FilteredReports;
        END;

        SELECT
            v.numfac AS Numfac,
            v.reffac AS Reffac,
            v.fecfac AS Fecfac,
            v.totfac AS Totfac,
            v.nulo AS Estado,
            v.totitb AS Itbis,
            v.subtot AS Subtotal,
            c.nomcli AS Cliente,
            e.nomemp AS Empleado

        INTO #FilteredReports

        FROM dbo.invdbfventas v

        LEFT JOIN duke2.dbo.view_nom_empleados e
            ON v.codusu = e.CodEmp

        LEFT JOIN duke2.dbo.view_cxc_clientes c
            ON v.codcli = c.codcli

        WHERE

            v.nulo <> 3

            AND v.fecfac >= @StartDate

            AND v.fecfac < @EndDate
            AND (@EmployeeId IS NULL OR v.codusu = @EmployeeId)

            AND
            (
                @Search IS NULL

                OR @Search = ''

                OR v.numfac LIKE
                    '%' + @Search + '%'

                OR v.reffac LIKE
                    '%' + @Search + '%'
            );

        CREATE CLUSTERED INDEX
            IX_FilteredReports
        ON #FilteredReports
        (
            Fecfac,
            Numfac
        );

        SELECT
            Numfac,
            Reffac,
            Fecfac,
            Totfac,
            Estado,
            Itbis,
            Subtotal,
            Cliente,
            Empleado

        FROM #FilteredReports

        ORDER BY
            Fecfac DESC,
            Numfac DESC

        OFFSET @Offset ROWS

        FETCH NEXT @PageSize ROWS ONLY;

        SELECT
            COUNT(*)

        FROM #FilteredReports;

        ;WITH Buckets AS
        (
            SELECT
                0 AS Bucket

            UNION ALL

            SELECT
                Bucket + 1

            FROM Buckets

            WHERE
                Bucket + 1 <

                CASE

                    WHEN @Period = 'day'
                        THEN 24

                    WHEN @Period = 'week'
                        THEN 7

                    WHEN @Period = 'month'
                        THEN DATEDIFF(
                            DAY,
                            @StartDate,
                            @EndDate
                        )

                    WHEN @Period = 'year'
                        THEN 12

                    WHEN @Period = 'custom'
                        THEN DATEDIFF(
                            DAY,
                            @StartDate,
                            @EndDate
                        )

                    ELSE
                        1

                END
        )

        SELECT

            CASE

                WHEN @Period = 'day'

                THEN FORMAT(
                    DATEADD(
                        HOUR,
                        b.Bucket,
                        @StartDate
                    ),
                    'h tt',
                    'es-DO'
                )

                WHEN @Period = 'week'

                THEN
                    CASE
                        WHEN b.Bucket = 0
                            THEN 'Lunes'

                        WHEN b.Bucket = 1
                            THEN 'Martes'

                        WHEN b.Bucket = 2
                            THEN 'Miércoles'

                        WHEN b.Bucket = 3
                            THEN 'Jueves'

                        WHEN b.Bucket = 4
                            THEN 'Viernes'

                        WHEN b.Bucket = 5
                            THEN 'Sábado'

                        WHEN b.Bucket = 6
                            THEN 'Domingo'
                    END

                WHEN @Period = 'month'

                THEN
                    CONVERT(
                        varchar(2),
                        b.Bucket + 1
                    )

                WHEN @Period = 'year'

                THEN
                    CASE

                        WHEN b.Bucket = 0
                            THEN 'Enero'

                        WHEN b.Bucket = 1
                            THEN 'Febrero'

                        WHEN b.Bucket = 2
                            THEN 'Marzo'

                        WHEN b.Bucket = 3
                            THEN 'Abril'

                        WHEN b.Bucket = 4
                            THEN 'Mayo'

                        WHEN b.Bucket = 5
                            THEN 'Junio'

                        WHEN b.Bucket = 6
                            THEN 'Julio'

                        WHEN b.Bucket = 7
                            THEN 'Agosto'

                        WHEN b.Bucket = 8
                            THEN 'Septiembre'

                        WHEN b.Bucket = 9
                            THEN 'Octubre'

                        WHEN b.Bucket = 10
                            THEN 'Noviembre'

                        WHEN b.Bucket = 11
                            THEN 'Diciembre'

                    END

                WHEN @Period = 'custom'

                THEN
                    CONVERT(
                        varchar(10),
                        DATEADD(
                            DAY,
                            b.Bucket,
                            @StartDate
                        ),
                        23
                    )

            END AS Label,

            COALESCE(
                SUM(v.Totfac),
                0
            ) AS Total,

            COUNT(
                v.Numfac
            ) AS Facturas

        FROM Buckets b

        LEFT JOIN #FilteredReports v

            ON

            (
                @Period = 'day'

                AND DATEPART(
                    HOUR,
                    v.Fecfac
                ) = b.Bucket
            )

            OR

            (
                @Period = 'week'

                AND DATEDIFF(
                    DAY,
                    @StartDate,
                    v.Fecfac
                ) = b.Bucket
            )

            OR

            (
                @Period = 'month'

                AND DATEDIFF(
                    DAY,
                    @StartDate,
                    v.Fecfac
                ) = b.Bucket
            )

            OR

            (
                @Period = 'year'

                AND DATEDIFF(
                    MONTH,
                    @StartDate,
                    v.Fecfac
                ) = b.Bucket
            )

            OR

            (
                @Period = 'custom'

                AND DATEDIFF(
                    DAY,
                    @StartDate,
                    v.Fecfac
                ) = b.Bucket
            )

        WHERE
            @Period <> 'all'

        GROUP BY
            b.Bucket

        ORDER BY
            b.Bucket

        OPTION (
            MAXRECURSION 370
        );

        SELECT

            COALESCE(
                SUM(Totfac),
                0
            ) AS TotalVendido,

            COALESCE(
                SUM(Itbis),
                0
            ) AS ITBISRecaudado,

            COALESCE(
                ROUND(
                    SUM(Totfac)
                    /
                    NULLIF(
                        COUNT(*),
                        0
                    ),
                    2
                ),
                0
            ) AS TicketPromedio,

            COUNT(*) AS TotalFacturas

        FROM #FilteredReports;
        """;

        await using var connection =
            await _sqlConnectionFactory
                .OpenConnectionAsync(
                    cancellationToken
                );

        var parameters = new
        {
            Period =
                normalizedPeriod,

            StartDate =
                startDate,

            EndDate =
                endDate,

            Search =
                string.IsNullOrWhiteSpace(search)
                    ? null
                    : search.Trim(),

            Offset =
                offset,

            PageSize =
                pageSize
            ,EmployeeId =
                employeeId
        };

        using var multi =
            await connection.QueryMultipleAsync(
                new CommandDefinition(
                    sql,
                    parameters,
                    cancellationToken:
                        cancellationToken
                )
            );

        var items =
            (
                await multi
                    .ReadAsync<ReporteDto>()
            ).AsList();

        var totalItems =
            await multi
                .ReadSingleAsync<int>();

        var chart =
            (
                await multi
                    .ReadAsync<ReporteGraficaDto>()
            ).AsList();

        var calculos =
            await multi
                .ReadSingleAsync<
                    CalculosVentasDto
                >();

        var totalPages =
            totalItems == 0
                ? 0
                : (int)Math.Ceiling(
                    totalItems /
                    (double)pageSize
                );

        var filters =
            new ReportesFiltrosDto(
                normalizedPeriod,
                startDate,
                endDate.AddDays(-1)
            );

        return new ReportsPageDto(
            items,
            page,
            pageSize,
            totalItems,
            totalPages,
            calculos,
            chart,
            filters
        );
    }

    public Task<ReportsPageDto> GetAllReports(
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        return GetReports(
            "week",
            TodayLocal(),
            null,
            null,
            null,
            search,
            page,
            pageSize,
            cancellationToken
        );
    }

    public Task<ReportsPageDto> FindReportByDay(
        DateTime? referenceDate,
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        return GetReports(
            "day",
            referenceDate ?? TodayLocal(),
            null,
            null,
            null,
            search,
            page,
            pageSize,
            cancellationToken
        );
    }

    public Task<ReportsPageDto> FindReportByWeek(
        DateTime? referenceDate,
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        return GetReports(
            "week",
            referenceDate ?? TodayLocal(),
            null,
            null,
            null,
            search,
            page,
            pageSize,
            cancellationToken
        );
    }

    public Task<ReportsPageDto> FindReportByMonth(
        DateTime? referenceDate,
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        return GetReports(
            "month",
            referenceDate ?? TodayLocal(),
            null,
            null,
            null,
            search,
            page,
            pageSize,
            cancellationToken
        );
    }

    public Task<ReportsPageDto> FindReportByYear(
        DateTime? referenceDate,
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        return GetReports(
            "year",
            referenceDate ?? TodayLocal(),
            null,
            null,
            null,
            search,
            page,
            pageSize,
            cancellationToken
        );
    }
}
