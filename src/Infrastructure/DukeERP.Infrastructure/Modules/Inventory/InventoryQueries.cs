using Dapper;
using DukeERP.Application.Abstractions.Persistence;
using DukeERP.Application.Modules.Common;
using DukeERP.Application.Modules.Inventory;
using DukeERP.Infrastructure.Persistence;
using System.Data;

namespace DukeERP.Infrastructure.Modules.Inventory;

public sealed class InventoryQueries : IInventoryQueries
{
    private readonly ISqlConnectionFactory _connectionFactory;

    public InventoryQueries(
        ISqlConnectionFactory connectionFactory)
    {
        ArgumentNullException.ThrowIfNull(connectionFactory);

        _connectionFactory = connectionFactory;
    }
 
    private const string ProductSelect = """
        p.codpro AS CodPro,
        p.despro AS DesPro,
        p.exipro AS ExiPro,
        p.cospro AS CosPro,
        p.refpro AS RefPro,
        p.barpro AS BarPro,
        p.coduni AS CodUni,
        p.codmar AS CodMar,
        p.coddep AS CodDep,
        p.maxpro AS MaxPro,
        p.minpro AS MinPro,
        p.tippro AS TipPro,
        p.codsup AS CodSup,
        p.locpro AS LocPro,
        p.itbpro AS ItbPro,
        p.bencon AS BenCon,
        p.bencre AS BenCre,
        p.benesp AS BenEsp,
        p.precon AS PreCon,
        p.precre AS PreCre,
        p.preesp AS PreEsp,
        p.desmax AS DesMax,
        p.precom AS PreCom,
        p.moncom AS MonCom,
        p.tipcom AS TipCom,
        p.nulo AS Nulo,
        p.prepro AS PrePro,

        ISNULL(u.desuni, '') AS DesUni,
        ISNULL(u.abruni, '') AS AbrUni,

        ISNULL(m.desmar, '') AS DesMar,

        ISNULL(d.desdep, '') AS DesDep,

        ISNULL(s.nomsup, '') AS NomSup
        """;

    // Los maestros de unidades/marcas/departamentos viven en Duke_Comun (dato
    // compartido entre duke/duke2), no en la base operativa actual: las tablas
    // homónimas en duke/duke2 están vacías. Sin calificar con Duke_Comun, estos
    // LEFT JOIN siempre resuelven NULL y el contrato Zod del frontend (strings
    // no-nulos) rechaza la respuesta completa.
    private const string ProductJoins = """
        FROM VIEW_INV_PRODUCTOS   AS p

        LEFT JOIN Duke_Comun.dbo.invdbfunidades AS u
            ON p.coduni = u.coduni

        LEFT JOIN Duke_Comun.dbo.invdbfmarcas AS m
            ON p.codmar = m.codmar

        LEFT JOIN Duke_Comun.dbo.invdbfdepartamentos AS d
            ON p.coddep = d.coddep

        LEFT JOIN cxpdbfsuplidor AS s
            ON p.codsup = s.codsup
        """;

 
    public async Task<PagedResult<InventoryDto>>
        GetAllInventoriesAsync(
            string? search,
            int page,
            int pageSize,
            CancellationToken cancellationToken = default)
    {
        page = Math.Max(page, 1);

        pageSize = Math.Max(pageSize, 1);

        var searchValue =
            string.IsNullOrWhiteSpace(search)
                ? null
                : search.Trim();

        const string countSql = """
            SELECT COUNT(*)
            FROM VIEW_INV_PRODUCTOS AS p
            WHERE
                (
                    @Search IS NULL
                    OR @Search = ''
                    OR p.despro LIKE '%' + @Search + '%'
                    OR p.refpro LIKE '%' + @Search + '%'
                    OR p.barpro LIKE '%' + @Search + '%'
                    OR CAST(p.codpro AS VARCHAR(20)) LIKE '%' + @Search + '%'
                )
                AND ISNULL(p.nulo, 0) <> 3;
            """;

        var dataSql = $"""
            SELECT
                {ProductSelect}

            {ProductJoins}

            WHERE
                (
                    @Search IS NULL
                    OR @Search = ''
                    OR p.despro LIKE '%' + @Search + '%'
                    OR p.refpro LIKE '%' + @Search + '%'
                    OR p.barpro LIKE '%' + @Search + '%'
                    OR CAST(p.codpro AS VARCHAR(20)) LIKE '%' + @Search + '%'
                )
                AND ISNULL(p.nulo, 0) <> 3

            ORDER BY p.codpro

            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;
            """;

        await using var connection =
            await _connectionFactory.OpenConnectionAsync(
                cancellationToken
            );

        var totalItems =
            await connection.ExecuteScalarAsync<int>(
                new CommandDefinition(
                    countSql,
                    new
                    {
                        Search = searchValue
                    },
                    cancellationToken:
                        cancellationToken
                )
            );

        var items =
            await connection.QueryAsync<InventoryDto>(
                new CommandDefinition(
                    dataSql,
                    new
                    {
                        Search = searchValue,

                        Offset =
                            (page - 1) * pageSize,

                        PageSize = pageSize
                    },
                    cancellationToken:
                        cancellationToken
                )
            );

        var itemList = items.AsList();

        var totalPages =
            totalItems == 0
                ? 0
                : (int)Math.Ceiling(
                    totalItems /
                    (double)pageSize
                );

        return new PagedResult<InventoryDto>(
            itemList,
            page,
            pageSize,
            totalItems,
            totalPages
        );
    }

   
    public async Task<InventoryDto?>
        GetInventoryByIdAsync(
            int inventoryId,
            CancellationToken cancellationToken = default)
    {
        var sql = $"""
            SELECT
                {ProductSelect}

            {ProductJoins}

            WHERE p.codpro = @Id
              AND ISNULL(p.nulo, 0) <> 3;
            """;

        await using var connection =
            await _connectionFactory.OpenConnectionAsync(
                cancellationToken
            );

        var product =
            await connection
                .QuerySingleOrDefaultAsync<InventoryDto>(
                    new CommandDefinition(
                        sql,
                        new
                        {
                            Id = inventoryId
                        },
                        cancellationToken:
                            cancellationToken
                    )
                );

        return product;
    }


    public async Task<(bool Success, string Message)> DeleteItemByIdAsync(int inventoryId, CancellationToken cancellationToken = default)
    { const string sql = """
             
            IF NOT EXISTS ( SELECT 1 FROM duke_comun.dbo.invdbfproductos WHERE codpro = @ProductId ) BEGIN SELECT CAST(0 AS BIT) AS Success,
            'No existe un producto con ese código.' AS Message; END ELSE IF EXISTS ( SELECT 1 FROM duke_comun.dbo.invdbfcomponentes
            WHERE codpro = @ProductId ) OR EXISTS ( SELECT 1 FROM duke_comun.dbo.invdbfdetajustes WHERE codpro = @ProductId )
            OR EXISTS ( SELECT 1 FROM duke_comun.dbo.invdbfdetcompras WHERE codpro = @ProductId )
            OR EXISTS ( SELECT 1 FROM duke_comun.dbo.invdbfdetconduces WHERE codpro = @ProductId )
            OR EXISTS ( SELECT 1 FROM duke_comun.dbo.invdbfdetcotizaciones WHERE codpro = @ProductId )
            OR EXISTS ( SELECT 1 FROM duke_comun.dbo.invdbfdetdevcompras WHERE codpro = @ProductId )
            OR EXISTS ( SELECT 1 FROM duke_comun.dbo.invdbfdetdevventas WHERE codpro = @ProductId )
            OR EXISTS ( SELECT 1 FROM duke_comun.dbo.InvdbfdetinventarioInicial WHERE codpro = @ProductId )
            OR EXISTS ( SELECT 1 FROM duke_comun.dbo.invdbfdetordenes WHERE codpro = @ProductId )
            OR EXISTS ( SELECT 1 FROM duke_comun.dbo.invdbfdetpedidos WHERE codpro = @ProductId )
            OR EXISTS ( SELECT 1 FROM duke_comun.dbo.invdbfdetprefactura WHERE codpro = @ProductId )
            OR EXISTS ( SELECT 1 FROM duke_comun.dbo.InvDbfDetTransferencia WHERE codpro = @ProductId )
            OR EXISTS ( SELECT 1 FROM duke_comun.dbo.invdbfdetventas WHERE codpro = @ProductId )
            OR EXISTS ( SELECT 1 FROM duke_comun.dbo.invdbfdetventas2 WHERE codpro = @ProductId )
            OR EXISTS ( SELECT 1 FROM duke_comun.dbo.invdbfinventarios WHERE codpro = @ProductId )
            OR EXISTS ( SELECT 1 FROM duke_comun.dbo.vehdbfaceites WHERE codpro = @ProductId )
            BEGIN UPDATE duke_comun.dbo.invdbfproductos SET nulo = 3 WHERE codpro = @ProductId;
            SELECT CAST(1 AS BIT) AS Success, 'El producto está siendo utilizado y fue marcado como inactivo.' AS Message;
            END ELSE BEGIN DELETE FROM duke_comun.dbo.invdbfproductos WHERE codpro = @ProductId;
            SELECT CAST(1 AS BIT) AS Success, 'El producto fue eliminado correctamente.' AS Message; END

            """;
        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);

        var consulta = await connection.QuerySingleAsync<(bool Success, string Message)>(
            new CommandDefinition(sql, new { ProductId = inventoryId }, cancellationToken: cancellationToken));

        return consulta;
    }

    public async Task<bool> AddInventoryItemAsync(
      OriginalnvDto request,
      CancellationToken cancellationToken = default)
    {
        await using var connection =
            await _connectionFactory.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(
            IsolationLevel.Serializable,
            cancellationToken);

        try
        {
            var lastCod =
                await connection.ExecuteScalarAsync<int?>(
                new CommandDefinition(
                    """
                SELECT MAX(codpro)
                FROM VIEW_INV_PRODUCTOS;
                """,
                    transaction: transaction,
                    cancellationToken: cancellationToken));

            var newCod = (lastCod ?? 0) + 1;

        const string sql = """
        INSERT INTO VIEW_INV_PRODUCTOS
        (
            codpro,
            despro,
            exipro,
            cospro,
            refpro,
            barpro,
            coduni,
            codmar,
            coddep,
            maxpro,
            minpro,
            tippro,
            codsup,
            locpro,
            itbpro,
            bencon,
            bencre,
            benesp,
            precon,
            precre,
            preesp,
            desmax,
            precom,
            moncom,
            tipcom,
            nulo,
            prepro
        )
        VALUES
        (
            @CodPro,
            @DesPro,
            @ExiPro,
            @CosPro,
            @RefPro,
            @BarPro,
            @CodUni,
            @CodMar,
            @CodDep,
            @MaxPro,
            @MinPro,
            @TipPro,
            @CodSup,
            @LocPro,
            @ItbPro,
            @BenCon,
            @BenCre,
            @BenEsp,
            @PreCon,
            @PreCre,
            @PreEsp,
            @DesMax,
            @PreCom,
            @MonCom,
            @TipCom,
            @Nulo,
            @PrePro
        );
        """;

            var rows = await connection.ExecuteAsync(
                new CommandDefinition(
                    sql,
                    new
                    {
                        CodPro = newCod,

                    request.DesPro,
                    request.ExiPro,
                    request.CosPro,
                    request.RefPro,
                    request.BarPro,
                    request.CodUni,
                    request.CodMar,
                    request.CodDep,
                    request.MaxPro,
                    request.MinPro,
                    request.TipPro,
                    request.CodSup,
                    request.LocPro,
                    request.ItbPro,
                    request.BenCon,
                    request.BenCre,
                    request.BenEsp,
                    request.PreCon,
                    request.PreCre,
                    request.PreEsp,
                    request.DesMax,
                    request.PreCom,
                    request.MonCom,
                    request.TipCom,
                    request.Nulo,
                        request.PrePro
                    },
                    transaction: transaction,
                    cancellationToken: cancellationToken));

            await transaction.CommitAsync(cancellationToken);
            return rows > 0;
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw;
        }
    }

    public async Task<InventoryDto?>
        UpdateProductFullAsync(
            int inventoryId,
            InventoryDto request,
            CancellationToken cancellationToken = default)
    {
        const string sql = """
            UPDATE VIEW_INV_PRODUCTOS  
            SET
                despro = @DesPro,
                exipro = @ExiPro,
                cospro = @CosPro,
                refpro = @RefPro,
                barpro = @BarPro,
                coduni = @CodUni,
                codmar = @CodMar,
                coddep = @CodDep,
                maxpro = @MaxPro,
                minpro = @MinPro,
                tippro = @TipPro,
                codsup = @CodSup,
                locpro = @LocPro,
                itbpro = @ItbPro,
                bencon = @BenCon,
                bencre = @BenCre,
                benesp = @BenEsp,
                precon = @PreCon,
                precre = @PreCre,
                preesp = @PreEsp,
                desmax = @DesMax,
                precom = @PreCom,
                moncom = @MonCom,
                tipcom = @TipCom,
                nulo = @Nulo,
                prepro = @PrePro
            WHERE codpro = @CodPro;
            """;

        await using var connection =
            await _connectionFactory.OpenConnectionAsync(
                cancellationToken
            );

        var rows =
            await connection.ExecuteAsync(
                new CommandDefinition(
                    sql,
                    new
                    {
                        CodPro = inventoryId,

                        request.DesPro,
                        request.ExiPro,
                        request.CosPro,
                        request.RefPro,
                        request.BarPro,
                        request.CodUni,
                        request.CodMar,
                        request.CodDep,
                        request.MaxPro,
                        request.MinPro,
                        request.TipPro,
                        request.CodSup,
                        request.LocPro,
                        request.ItbPro,
                        request.BenCon,
                        request.BenCre,
                        request.BenEsp,
                        request.PreCon,
                        request.PreCre,
                        request.PreEsp,
                        request.DesMax,
                        request.PreCom,
                        request.MonCom,
                        request.TipCom,
                        request.Nulo,
                        request.PrePro
                    },
                    cancellationToken:
                        cancellationToken
                )
            );

        if (rows == 0)
        {
            return null;
        }

        return await GetInventoryByIdAsync(
            inventoryId,
            cancellationToken
        );
    }
    public async Task<(bool Success, string Message)> DeleteById(
    int numfac,
    CancellationToken cancellationToken = default)
    {
        const string sql = """
        SELECT fecfac
        FROM invdbfprefactura
        WHERE numfac = @Numfac;

        UPDATE invdbfprefactura
        SET nulo = 3
        WHERE numfac = @Numfac
          AND fecfac < DATEADD(HOUR, -24, GETDATE());
        """;

        await using var connection =
            await _connectionFactory.OpenConnectionAsync(cancellationToken);

        using var multi = await connection.QueryMultipleAsync(
            new CommandDefinition(
                sql,
                new
                {
                    Numfac = numfac
                },
                cancellationToken: cancellationToken));

        var fecha = await multi.ReadSingleOrDefaultAsync<DateTime?>();

        if (fecha is null)
        {
            return (false, "La prefactura no existe.");
        }

        var rows = await multi.ReadSingleAsync<int>();

        if (rows == 0)
        {
            return (
                false,
                "No se puede anular la prefactura porque aún no han pasado 24 horas."
            );
        }

        return (true, "La prefactura fue anulada correctamente.");
    }





}
