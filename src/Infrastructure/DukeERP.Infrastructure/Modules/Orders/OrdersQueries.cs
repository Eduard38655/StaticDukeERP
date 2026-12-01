 
using Dapper;
using DukeERP.Application.Abstractions.Persistence;
using DukeERP.Application.Modules.Common;
using DukeERP.Application.Modules.Orders;

namespace DukeERP.Infrastructure.Modules.Orders;

public sealed class OrdersQueries : IOrdersQueries
{
    private readonly ISqlConnectionFactory _sqlConnectionFactory;

    public OrdersQueries(ISqlConnectionFactory sqlConnectionFactory)
    {
        ArgumentNullException.ThrowIfNull(sqlConnectionFactory);
        _sqlConnectionFactory = sqlConnectionFactory;
    }

    public async Task<OrdersPageDto> GETAllPrefactura(
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var offset = (page - 1) * pageSize;

        const string sql = """
        -- =========================
        -- 1. TRANSACCIONES
        -- =========================
        SELECT
            e.CodEmp,
            e.nomemp AS Empleado,
            p.codcli AS CodCli,
            c.nomcli AS Cliente,
            p.codusu AS Codusu,
            p.numfac AS Numfac,
            p.factura AS Factura,
            p.fecfac AS Fecfac,
            p.totfac AS Totfac,
            p.totdes AS Totdes,
            p.totitb AS Totitb,
            p.subtot AS Subtot,
            p.feccan AS Fecca,
            p.nulo AS Nulo
        FROM invdbfprefactura AS p
        INNER JOIN duke_comun.dbo.cxcdbfclientes AS c
            ON p.codcli = c.codcli
        INNER JOIN duke2.dbo.nomdbfempleados AS e
            ON p.codusu = e.CodEmp
        WHERE p.nulo <> 3
          AND (
                @Search IS NULL
                OR @Search = ''
                OR CAST(p.numfac AS VARCHAR(50)) LIKE '%' + @Search + '%'
                OR c.nomcli LIKE '%' + @Search + '%'
                OR e.nomemp LIKE '%' + @Search + '%'
              )
        ORDER BY p.fecfac DESC
        OFFSET @Offset ROWS
        FETCH NEXT @PageSize ROWS ONLY;


        -- =========================
        -- 2. CALCULOS
        -- Su COUNT(*) es también el total de registros (mismo FROM y WHERE). Antes se repetía
        -- en una consulta aparte: un recorrido completo más por página (QA-UI-001, 2026-11-06).
        -- =========================
        SELECT
            COUNT(*) AS TotalTransacciones,
            ISNULL(SUM(p.totfac), 0) AS TotalFacturado,
            ISNULL(AVG(p.totfac), 0) AS TicketPromedio,
            COUNT(*) AS TransaccionesActivas
        FROM invdbfprefactura AS p
        INNER JOIN duke_comun.dbo.cxcdbfclientes AS c
            ON p.codcli = c.codcli
        INNER JOIN duke2.dbo.nomdbfempleados AS e
            ON p.codusu = e.CodEmp
        WHERE p.nulo <> 3
          AND (
                @Search IS NULL
                OR @Search = ''
                OR CAST(p.numfac AS VARCHAR(50)) LIKE '%' + @Search + '%'
                OR c.nomcli LIKE '%' + @Search + '%'
                OR e.nomemp LIKE '%' + @Search + '%'
              );
        """;

        await using var connection =
            await _sqlConnectionFactory.OpenConnectionAsync(
                cancellationToken);

        using var multi = await connection.QueryMultipleAsync(
            new CommandDefinition(
                sql,
                new
                {
                    Search = string.IsNullOrWhiteSpace(search)
                        ? null
                        : search.Trim(),
                    Offset = offset,
                    PageSize = pageSize
                },
                cancellationToken: cancellationToken));

        var items =
            (await multi.ReadAsync<PrefacturaDto>()).AsList();

        var calculos =
            await multi.ReadSingleAsync<CalculosOrdersDto>();

        var totalItems = (int)calculos.TotalTransacciones;

        var totalPages = (int)Math.Ceiling(
            totalItems / (double)pageSize);

        return new OrdersPageDto(
            items,
            calculos,
            page,
            pageSize,
            totalItems,
            totalPages);
    }



    public async Task<(
        bool Success,
        string Message,
        OriginalPrefacturaDto? Prefactura,
        List<PrefacturaDetalleDto> Detalles,
        DetallesPreFacuraCliente? Cliente,
        DetallesPreFacuraEmp? Empleado
    )> PrefacturaDetallesById(
        int numfac,
        CancellationToken cancellationToken = default)
    {
        const string sql = """


            SELECT
                p.numfac AS Numfac,
                p.factura AS Factura,
                p.fecfac AS Fecfac,
                p.reffac AS Reffac,
                p.totfac AS Totfac,
                p.totdes AS Totdes,
                p.codcli AS Codcli,
                p.horfac AS Horfac,
                p.totitb AS Totitb,
                p.nomcli AS Nomcli,
                p.rnccli AS Rnccli,
                p.codusu AS Codusu,
                p.comfac AS Comfac,
                p.subtot AS Subtot,
                p.nulo AS Nulo,
                p.feccan AS Feccan,
                p.notcan AS Notcan,
                p.usucan AS Usucan,
                p.numpla AS Numpla,
                p.desveh AS Desveh,
                p.fosa AS Fosa,
                p.kmscam AS Kmscam,
                p.tiecam AS Tiecam,
                p.emp001 AS Emp001,
                p.emp002 AS Emp002,
                p.emp003 AS Emp003,
                p.cierre AS Cierre,
                p.kms_anterior AS KmsAnterior
            FROM invdbfprefactura AS p
            WHERE p.numfac = @Numfac;



            SELECT
                d.numfac AS Numfac,
                d.codpro AS Codpro,
                d.canven AS Canven,
                d.preven AS Preven,
                d.mondes AS Mondes,
                d.coduni AS Coduni,
                d.monitb AS Monitb,
                d.moncos AS Moncos,
                d.monimp AS Monimp,
                d.numord AS Numord,
                d.pordes AS Pordes,
                d.itbpro AS Itbpro,
                d.despro AS Despro,
                d.contenido AS Contenido
            FROM invdbfdetprefactura AS d
            WHERE d.numfac = @Numfac;




            SELECT
                c.codcli AS Codcli,
                c.nomcli AS Nomcli,
                c.dircli AS Dircli,
                c.celcli AS Celcli,
                c.emacli AS Emacli,
                c.nulo AS Nulo
            FROM duke_comun.dbo.cxcdbfclientes AS c
            INNER JOIN invdbfprefactura AS p
                ON p.codcli = c.codcli
            WHERE p.numfac = @Numfac;

 
            SELECT
                e.CodEmp AS CodEmp,
                e.nomemp AS NomEmp,
                e.celemp AS CelEmp
            FROM duke2.dbo.nomdbfempleados AS e
            INNER JOIN invdbfprefactura AS p
                ON p.codusu = e.CodEmp
            WHERE p.numfac = @Numfac;
            """;

        await using var connection =
            await _sqlConnectionFactory.OpenConnectionAsync(
                cancellationToken);

        using var multi = await connection.QueryMultipleAsync(
            new CommandDefinition(
                sql,
                new
                {
                    Numfac = numfac
                },
                cancellationToken: cancellationToken));

        var prefactura =
            await multi.ReadSingleOrDefaultAsync<OriginalPrefacturaDto>();

        var detalles =
            (await multi.ReadAsync<PrefacturaDetalleDto>()).AsList();

        var cliente =
            await multi.ReadSingleOrDefaultAsync<DetallesPreFacuraCliente>();

        var empleado =
            await multi.ReadSingleOrDefaultAsync<DetallesPreFacuraEmp>();

        if (prefactura is null)
        {
            return (
                false,
                "La prefactura no existe.",
                null,
                new List<PrefacturaDetalleDto>(),
                null,
                null
            );
        }

        return (
            true,
            "Prefactura encontrada correctamente.",
            prefactura,
            detalles,
            cliente,
            empleado
        );
    }

    public async Task<(bool Success, string Message)> DeletebyId(
     int numfac,
     CancellationToken cancellationToken = default)
    {
        const string sql = """
        DELETE FROM invdbfprefactura
        WHERE numfac = @Numfac
          AND fecfac < DATEADD(HOUR, -24, GETDATE());

        SELECT @@ROWCOUNT; 
        """;

        await using var connection =
            await _sqlConnectionFactory.OpenConnectionAsync(
                cancellationToken);

        var rows = await connection.ExecuteScalarAsync<int>(
            new CommandDefinition(
                sql,
                new
                {
                    Numfac = numfac
                },
                cancellationToken: cancellationToken));

        if (rows == 0)
        {
            return (
                false,
                "No se puede borrar la transacción porque tiene menos de 24 horas o no existe."
            );
        }

        return (
            true,
            "La transacción fue eliminada correctamente."
        );
    }


   
}
 
