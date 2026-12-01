using Dapper;
using DukeERP.Application.Abstractions.Persistence;
using DukeERP.Application.Modules.WhereHouse.Vehiculos;

namespace DukeERP.Infrastructure.Modules.Vehiculos;

/// <summary>
/// Lecturas de SPEC 15 (solo SELECT). Unión vehículo↔factura por placa (invdbfventas.numpla = vehdbfvehiculos.plaveh),
/// la misma de <c>view_veh_historial_Uso</c>. Clientes, productos y departamentos se leen de Duke_Comun.
/// </summary>
public sealed class VehicleServiceStore(ISqlConnectionFactory connectionFactory) : IVehicleServiceStore
{
    private const string VehicleSql = """
        SELECT v.codveh AS VehicleId, RTRIM(v.plaveh) AS Plate,
            LTRIM(RTRIM(CONCAT(RTRIM(ISNULL(ma.desmar, '')), ' ', RTRIM(ISNULL(mo.desmod, '')), ' ', NULLIF(v.anoveh, 0)))) AS Vehicle,
            ISNULL(v.codcli, 0) AS CustomerId, RTRIM(ISNULL(cl.nomcli, '')) AS Customer,
            RTRIM(COALESCE(NULLIF(RTRIM(cl.celcli), ''), cl.telcli, '')) AS Phone, ISNULL(v.tiecam, 0) AS VehicleTimeCode
        FROM dbo.vehdbfvehiculos v
        LEFT JOIN dbo.vehdbfmarcas ma ON ma.codmar = v.codmar
        LEFT JOIN dbo.vehdbfmodelos mo ON mo.codmar = v.codmar AND mo.codmod = v.codmod
        LEFT JOIN Duke_Comun.dbo.cxcdbfclientes cl ON cl.codcli = v.codcli
        WHERE v.codveh = @VehicleId AND ISNULL(v.nulo, 0) = 0;
        """;

    public async Task<(LastVehicleService? Vehicle, int Matches)> GetVehicleAsync(int vehicleId, CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        var rows = (await connection.QueryAsync<VehicleRow>(new CommandDefinition(VehicleSql, new { VehicleId = vehicleId },
            cancellationToken: cancellationToken))).ToArray();
        if (rows.Length == 0) return (null, 0);
        var row = rows[0];
        return (new LastVehicleService(row.VehicleId, row.Plate, row.Vehicle, row.CustomerId, row.Customer, row.Phone, row.VehicleTimeCode,
            "", default, 0, null), rows.Length);
    }

    public async Task<(int Total, IReadOnlyList<VehicleServiceRecord> Services)> GetServicesAsync(string plate, int maximum,
        CancellationToken cancellationToken = default)
    {
        const string sql = """
            SELECT COUNT(*) FROM dbo.invdbfventas WHERE nulo = 0 AND numpla = @Plate;
            SELECT TOP (@Maximum) RTRIM(numfac) AS Invoice, fecfac AS Date, ISNULL(totfac, 0) AS Total, ISNULL(kmscam, 0) AS NextChangeMileage,
                NULLIF(tiecam, CONVERT(datetime, '19000101', 112)) AS NextChangeDate, RTRIM(ISNULL(desveh, '')) AS VehicleDescription
            FROM dbo.invdbfventas WHERE nulo = 0 AND numpla = @Plate
            ORDER BY fecfac DESC, numfac DESC;
            """;
        const string detailSql = """
            SELECT RTRIM(d.numfac) AS Invoice, ISNULL(d.codpro, 0) AS ProductCode,
                RTRIM(COALESCE(NULLIF(RTRIM(p.despro), ''), d.despro, '')) AS Description,
                ISNULL(d.canven, 0) AS Quantity, ISNULL(d.preven, 0) AS Price
            FROM dbo.invdbfdetventas d
            LEFT JOIN Duke_Comun.dbo.InvdbfProductos p ON p.codpro = d.codpro
            WHERE d.numfac IN @Invoices
            ORDER BY d.numfac, d.numord;
            """;
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        await using var grid = await connection.QueryMultipleAsync(new CommandDefinition(sql, new { Plate = plate, Maximum = maximum },
            commandTimeout: 60, cancellationToken: cancellationToken));
        var total = await grid.ReadSingleAsync<int>();
        var headers = (await grid.ReadAsync<ServiceRow>()).ToArray();
        if (headers.Length == 0) return (total, []);
        var details = (await connection.QueryAsync<DetailRow>(new CommandDefinition(detailSql,
            new { Invoices = headers.Select(header => header.Invoice).ToArray() }, commandTimeout: 60, cancellationToken: cancellationToken)))
            .GroupBy(detail => detail.Invoice, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => (IReadOnlyList<VehicleServiceProduct>)group
                .Select(detail => new VehicleServiceProduct(detail.ProductCode, detail.Description, detail.Quantity, detail.Price)).ToArray(),
                StringComparer.Ordinal);
        return (total, headers.Select(header => new VehicleServiceRecord(header.Invoice, header.Date, header.Total, header.NextChangeMileage,
            header.NextChangeDate, header.VehicleDescription, details.GetValueOrDefault(header.Invoice) ?? [])).ToArray());
    }

    public async Task<IReadOnlyList<ModelUsageRow>> GetModelUsageAsync(int modelId, int year, int? departmentId,
        CancellationToken cancellationToken = default)
    {
        // view_veh_historial_Uso tal cual (productos facturados a vehículos de ese modelo y año), agrupada por producto.
        const string sql = """
            SELECT h.codpro AS ProductCode, MAX(RTRIM(ISNULL(h.despro, ''))) AS Description, ISNULL(MAX(h.coddep), 0) AS DepartmentCode,
                MAX(RTRIM(ISNULL(d.desdep, ''))) AS Department, COUNT(*) AS Uses, ISNULL(MAX(h.exipro), 0) AS Stock
            FROM dbo.view_veh_historial_Uso h
            LEFT JOIN Duke_Comun.dbo.invdbfdepartamentos d ON d.coddep = h.coddep
            WHERE h.nulo = 0 AND h.codmod = @ModelId AND h.anoveh = @Year AND (@DepartmentId IS NULL OR h.coddep = @DepartmentId)
            GROUP BY h.codpro
            ORDER BY Uses DESC, h.codpro;
            """;
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        return (await connection.QueryAsync<ModelUsageRow>(new CommandDefinition(sql,
            new { ModelId = modelId, Year = year, DepartmentId = departmentId }, commandTimeout: 90, cancellationToken: cancellationToken))).ToArray();
    }

    public async Task<IReadOnlyList<ChangeCycle>> GetCyclesAsync(CancellationToken cancellationToken = default)
    {
        const string sql = """
            SELECT codcam AS Code, RTRIM(ISNULL(descam, '')) AS Description, ISNULL(kmscam, 0) AS Kilometers, ISNULL(tiecam, 0) AS Months
            FROM dbo.vehdbfcambios WHERE ISNULL(nulo, 0) = 0 ORDER BY codcam;
            """;
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        return (await connection.QueryAsync<ChangeCycle>(new CommandDefinition(sql, cancellationToken: cancellationToken))).ToArray();
    }

    public async Task<IReadOnlyList<LastVehicleService>> GetLastServicesAsync(DateTime since, string? search, CancellationToken cancellationToken = default)
    {
        // Última factura activa por placa desde @Since; si la placa está repetida en vehdbfvehiculos se toma el código mayor.
        const string sql = """
            WITH ult AS (
                SELECT RTRIM(numpla) AS Plate, numfac, fecfac, kmscam, tiecam,
                    ROW_NUMBER() OVER (PARTITION BY RTRIM(numpla) ORDER BY fecfac DESC, numfac DESC) AS rn
                FROM dbo.invdbfventas
                WHERE nulo = 0 AND fecfac >= @Since AND RTRIM(ISNULL(numpla, '')) <> ''
            ), veh AS (
                SELECT codveh, plaveh, codmar, codmod, anoveh, codcli, tiecam,
                    ROW_NUMBER() OVER (PARTITION BY RTRIM(plaveh) ORDER BY codveh DESC) AS rn
                FROM dbo.vehdbfvehiculos WHERE ISNULL(nulo, 0) = 0 AND RTRIM(ISNULL(plaveh, '')) <> ''
            )
            SELECT veh.codveh AS VehicleId, u.Plate,
                LTRIM(RTRIM(CONCAT(RTRIM(ISNULL(ma.desmar, '')), ' ', RTRIM(ISNULL(mo.desmod, '')), ' ', NULLIF(veh.anoveh, 0)))) AS Vehicle,
                ISNULL(veh.codcli, 0) AS CustomerId, RTRIM(ISNULL(cl.nomcli, '')) AS Customer,
                RTRIM(COALESCE(NULLIF(RTRIM(cl.celcli), ''), cl.telcli, '')) AS Phone, ISNULL(veh.tiecam, 0) AS VehicleTimeCode,
                RTRIM(u.numfac) AS LastInvoice, u.fecfac AS LastServiceDate, ISNULL(u.kmscam, 0) AS NextChangeMileage,
                NULLIF(u.tiecam, CONVERT(datetime, '19000101', 112)) AS NextChangeDate
            FROM ult u
            JOIN veh ON RTRIM(veh.plaveh) = u.Plate AND veh.rn = 1
            LEFT JOIN dbo.vehdbfmarcas ma ON ma.codmar = veh.codmar
            LEFT JOIN dbo.vehdbfmodelos mo ON mo.codmar = veh.codmar AND mo.codmod = veh.codmod
            LEFT JOIN Duke_Comun.dbo.cxcdbfclientes cl ON cl.codcli = veh.codcli
            WHERE u.rn = 1 AND (@Search IS NULL OR u.Plate LIKE @Search ESCAPE '^' OR cl.nomcli LIKE @Search ESCAPE '^');
            """;
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        return (await connection.QueryAsync<LastVehicleService>(new CommandDefinition(sql, new { Since = since, Search = Like(search) },
            commandTimeout: 90, cancellationToken: cancellationToken))).ToArray();
    }

    private static string? Like(string? value) => string.IsNullOrWhiteSpace(value) ? null :
        "%" + value.Trim().Replace("^", "^^", StringComparison.Ordinal).Replace("%", "^%", StringComparison.Ordinal)
            .Replace("_", "^_", StringComparison.Ordinal).Replace("[", "^[", StringComparison.Ordinal) + "%";

    private sealed record VehicleRow(int VehicleId, string Plate, string Vehicle, int CustomerId, string Customer, string Phone, int VehicleTimeCode);

    private sealed record ServiceRow(string Invoice, DateTime Date, decimal Total, decimal NextChangeMileage, DateTime? NextChangeDate,
        string VehicleDescription);

    private sealed record DetailRow(string Invoice, int ProductCode, string Description, decimal Quantity, decimal Price);
}
