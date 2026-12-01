using System.Data;
using Dapper;
using DukeERP.Application.Abstractions.Persistence;
using DukeERP.Application.Modules.Common;
using DukeERP.Application.Modules.Customers;
using DukeERP.Infrastructure.Persistence;

namespace DukeERP.Infrastructure.Modules.Customers;

public sealed class CustomerQueries : ICustomerQueries
{
    private readonly ISqlConnectionFactory _connectionFactory;

    public CustomerQueries(ISqlConnectionFactory connectionFactory)
    {
        ArgumentNullException.ThrowIfNull(connectionFactory);
        _connectionFactory = connectionFactory;
    }
    public async Task<PagedResult<CustomerDto>> GetAllCustomer(
      string? search,
      int page,
      int pageSize,
      CancellationToken cancellationToken = default)
    {
        const string sql = """
        SELECT
            codcli,
            nomcli,
            dircli,
            telcli,
            codven,
            codciu,
            codtip,
            codrut,
            dianac,
            mesnac,
            noitbi,
            nocheq,
            cueinc,
            codcon,
            rnccli,
            celcli,
            faxcli,
            tipncf,
            nulo,
            balcli,
            fecing,
            emacli,
            limcre,
            refcli,
            repcli,
            alecli,
            monpag,
            fecpag,
            numpag,
            codsec
        FROM duke_comun.dbo.cxcdbfclientes
        WHERE
            @search IS NULL
            OR @search = ''
            OR nomcli LIKE '%' + @search + '%'
            OR rnccli LIKE '%' + @search + '%'
            OR telcli LIKE '%' + @search + '%'
        ORDER BY codcli
        OFFSET @Offset ROWS
        FETCH NEXT @PageSize ROWS ONLY;

        SELECT COUNT(*)
        FROM duke_comun.dbo.cxcdbfclientes
        WHERE
            @search IS NULL
            OR @search = ''
            OR nomcli LIKE '%' + @search + '%'
            OR rnccli LIKE '%' + @search + '%'
            OR telcli LIKE '%' + @search + '%';
        """;

        await using var connection =
            await _connectionFactory.OpenConnectionAsync(
                cancellationToken);

        var offset = (page - 1) * pageSize;

        using var multi = await connection.QueryMultipleAsync(
            new CommandDefinition(
                sql,
                new
                {
                    search,
                    Offset = offset,
                    PageSize = pageSize
                },
                cancellationToken: cancellationToken
            )
        );

        var items = (await multi.ReadAsync<CustomerDto>())
            .AsList();

        var totalItems = await multi.ReadSingleAsync<int>();

        var totalPages = (int)Math.Ceiling(
            totalItems / (double)pageSize
        );

        return new PagedResult<CustomerDto>(
            items,
            page,
            pageSize,
            totalItems,
            totalPages
        );
    }


    public async Task<bool> DeleteCustomerByIdAsync(
      int CustomerId,
      CancellationToken cancellationToken = default)
    {
        const string sql = """
        DELETE FROM duke_comun.dbo.cxcdbfclientes
        WHERE codcli = @CustomerId
        """;

        await using var connection =
            await _connectionFactory.OpenConnectionAsync(cancellationToken);

        var rows = await connection.ExecuteAsync(
            new CommandDefinition(
                sql,
                new { CustomerId },
                cancellationToken: cancellationToken
            )
        );

        return rows > 0;
    }


    public async Task<CustomerDto?> GetCustomerByIdAsync(
        int CustomerId,
        CancellationToken cancellationToken = default)
    {
        const string sql = """
        SELECT *
        FROM duke_comun.dbo.cxcdbfclientes
        WHERE codcli = @CustomerId
        """;
        await using var connection =
            await _connectionFactory.OpenConnectionAsync(cancellationToken);
        var customer = await connection.QuerySingleOrDefaultAsync<CustomerDto>(
            new CommandDefinition(
                sql,
                new { CustomerId },
                cancellationToken: cancellationToken
            )
        );
        return customer;
    }


    public async Task<bool> UpdateCustomerAsync(
      int CustomerId,
      UpdateCustomerDto customer,
      CancellationToken cancellationToken = default)
    {
        const string sql = """
        UPDATE duke_comun.dbo.cxcdbfclientes
        SET
            nomcli = @Nomcli,
            dircli = @Dircli,
            telcli = @Telcli,
            celcli = @Celcli,
            faxcli = @Faxcli,
            emacli = @Emacli,
            rnccli = @Rnccli,
            fecing = @Fecing,
            codciu = @Codciu,
            limcre = COALESCE(@Limcre, limcre)
        WHERE codcli = @CustomerId
        """;

        await using var connection =
            await _connectionFactory.OpenConnectionAsync(cancellationToken);

        var rows = await connection.ExecuteAsync(
            new CommandDefinition(
                sql,
                new
                {
                    CustomerId = CustomerId,
                    customer.Nomcli,
                    customer.Dircli,
                    customer.Telcli,
                    customer.Celcli,
                    customer.Faxcli,
                    customer.Emacli,
                    customer.Rnccli,
                    customer.Fecing,
                    customer.Codciu,
                    customer.Limcre
                },
                cancellationToken: cancellationToken
            )
        );

        return rows > 0;
    }




    public async Task<CustomerCatalogsDto> GetCatalogsAsync(
        CancellationToken cancellationToken = default)
    {
        const string sql = """
            SELECT CodCon AS Code, LTRIM(RTRIM(descon)) AS Description
            FROM duke_comun.dbo.cxcdbfcondiciones
            WHERE nulo = 0
            ORDER BY candia, CodCon;

            SELECT codtip AS Code, LTRIM(RTRIM(destip)) AS Description
            FROM duke_comun.dbo.cxcdbftipos
            WHERE nulo = 0
            ORDER BY destip, codtip;

            SELECT codciu AS Code, LTRIM(RTRIM(desciu)) AS Description
            FROM duke_comun.dbo.cxcdbfciudades
            WHERE nulo = 0
            ORDER BY desciu, codciu;

            SELECT coddep AS Code, LTRIM(RTRIM(desdep)) AS Description
            FROM duke_comun.dbo.invdbfdepartamentos
            WHERE nulo = 0
            ORDER BY desdep, coddep;
            """;

        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        using var multi = await connection.QueryMultipleAsync(
            new CommandDefinition(sql, cancellationToken: cancellationToken));

        var conditions = (await multi.ReadAsync<CustomerCatalogOptionDto>()).AsList();
        var customerTypes = (await multi.ReadAsync<CustomerCatalogOptionDto>()).AsList();
        var cities = (await multi.ReadAsync<CustomerCatalogOptionDto>()).AsList();
        var departments = (await multi.ReadAsync<CustomerCatalogOptionDto>()).AsList();
        return new CustomerCatalogsDto(conditions, customerTypes, cities, departments);
    }

    public async Task<CustomerDto?> InsertCustomerAsync(
        CreateCustomerDto customer,
        CancellationToken cancellationToken = default)
    {
        var discounts = customer.Discounts
            .GroupBy(item => item.DepartmentId)
            .Select(group => group.Last())
            .ToArray();

        if (string.IsNullOrWhiteSpace(customer.Nomcli)
            || customer.Nomcli.Trim().Length > 100
            || customer.Dircli.Trim().Length > 200
            || customer.Telcli.Trim().Length > 50
            || customer.Celcli.Trim().Length > 20
            || customer.Rnccli.Trim().Length > 20
            || customer.Emacli.Trim().Length > 150
            || customer.Codciu <= 0
            || customer.Codtip <= 0
            || customer.Codcon <= 0
            || customer.Limcre < 0
            || discounts.Any(item => item.DepartmentId <= 0 || item.DiscountPercent is < 0 or > 100))
        {
            return null;
        }

        const string insertCustomerSql = """
            INSERT INTO duke_comun.dbo.cxcdbfclientes
                (codcli, nomcli, dircli, telcli, codven, codciu, codtip, codrut,
                 dianac, mesnac, noitbi, nocheq, cueinc, codcon, rnccli, celcli,
                 faxcli, tipncf, nulo, balcli, fecing, emacli, limcre, refcli,
                 repcli, alecli, monpag, fecpag, numpag, codsec)
            VALUES
                (@Codcli, @Nomcli, @Dircli, @Telcli, 1, @Codciu, @Codtip, 1,
                 0, 0, 0, 0, 0, @Codcon, @Rnccli, @Celcli,
                 '', 32, 0, 0, @Fecing, @Emacli, @Limcre, '',
                 '', '', 0, @EmptyDate, '', 1);
            """;

        const string selectCustomerSql = """
            SELECT
                codcli, nomcli, dircli, telcli, codven, codciu, codtip, codrut,
                dianac, mesnac, noitbi, nocheq, cueinc, codcon, rnccli, celcli,
                faxcli, tipncf, nulo, balcli, fecing, emacli, limcre, refcli,
                repcli, alecli, monpag, fecpag, numpag, codsec AS Codesec
            FROM duke_comun.dbo.cxcdbfclientes
            WHERE codcli = @Codcli;
            """;

        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);

        try
        {
            await SqlApplicationLock.AcquireAsync(
                connection,
                transaction,
                "DukeERP:cxcdbfclientes:write",
                cancellationToken);

            var validCatalogCount = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
                """
                SELECT
                    CASE WHEN EXISTS (SELECT 1 FROM duke_comun.dbo.cxcdbfciudades WHERE codciu = @Codciu AND nulo = 0) THEN 1 ELSE 0 END
                  + CASE WHEN EXISTS (SELECT 1 FROM duke_comun.dbo.cxcdbftipos WHERE codtip = @Codtip AND nulo = 0) THEN 1 ELSE 0 END
                  + CASE WHEN EXISTS (SELECT 1 FROM duke_comun.dbo.cxcdbfcondiciones WHERE CodCon = @Codcon AND nulo = 0) THEN 1 ELSE 0 END;
                """,
                new { customer.Codciu, customer.Codtip, customer.Codcon },
                transaction,
                cancellationToken: cancellationToken));

            var departmentIds = (await connection.QueryAsync<int>(new CommandDefinition(
                "SELECT coddep FROM duke_comun.dbo.invdbfdepartamentos WHERE nulo = 0;",
                transaction: transaction,
                cancellationToken: cancellationToken))).ToArray();

            if (validCatalogCount != 3 || discounts.Any(item => !departmentIds.Contains(item.DepartmentId)))
            {
                await transaction.RollbackAsync(cancellationToken);
                return null;
            }

            var customerId = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
                "SELECT ISNULL(MAX(codcli), 0) + 1 FROM duke_comun.dbo.cxcdbfclientes;",
                transaction: transaction,
                cancellationToken: cancellationToken));

            var parameters = new
            {
                Codcli = customerId,
                Nomcli = customer.Nomcli.Trim(),
                Dircli = customer.Dircli.Trim(),
                Telcli = customer.Telcli.Trim(),
                customer.Codciu,
                customer.Codtip,
                customer.Codcon,
                Rnccli = customer.Rnccli.Trim(),
                Celcli = customer.Celcli.Trim(),
                Fecing = DateTime.Today,
                Emacli = customer.Emacli.Trim(),
                customer.Limcre,
                EmptyDate = new DateTime(1900, 1, 1)
            };
            await connection.ExecuteAsync(new CommandDefinition(
                insertCustomerSql,
                parameters,
                transaction,
                cancellationToken: cancellationToken));

            var requestedDiscounts = discounts.ToDictionary(item => item.DepartmentId, item => item.DiscountPercent);
            var discountRows = departmentIds.Select(departmentId => new
            {
                Codcli = customerId,
                Coddep = departmentId,
                Pordes = requestedDiscounts.GetValueOrDefault(departmentId)
            });
            await connection.ExecuteAsync(new CommandDefinition(
                """
                INSERT INTO duke_comun.dbo.cxcdbfcliente_descuento_departamento (codcli, coddep, pordes)
                VALUES (@Codcli, @Coddep, @Pordes);
                """,
                discountRows,
                transaction,
                cancellationToken: cancellationToken));

            var created = await connection.QuerySingleAsync<CustomerDto>(new CommandDefinition(
                selectCustomerSql,
                new { Codcli = customerId },
                transaction,
                cancellationToken: cancellationToken));
            await transaction.CommitAsync(cancellationToken);
            return created;
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw;
        }
    }

    public async Task<RncLookupDto> LookupRncAsync(
        string rnc,
        CancellationToken cancellationToken = default)
    {
        var normalizado = (rnc ?? string.Empty).Replace("-", string.Empty).Replace(" ", string.Empty);

        if (string.IsNullOrEmpty(normalizado))
        {
            return new RncLookupDto { RncNormalizado = normalizado };
        }

        const string sql = """
            SELECT c.Codcli, c.Nomcli, c.Rnccli, c.Limcre, c.Fuente
            FROM (
                SELECT codcli AS Codcli, nomcli AS Nomcli, rnccli AS Rnccli, limcre AS Limcre, 'Duke' AS Fuente
                FROM Duke.dbo.cxcdbfclientes
                WHERE REPLACE(REPLACE(rnccli, '-', ''), ' ', '') = @Rnc
                UNION ALL
                SELECT codcli, nomcli, rnccli, limcre, 'Duke2'
                FROM Duke2.dbo.cxcdbfclientes
                WHERE REPLACE(REPLACE(rnccli, '-', ''), ' ', '') = @Rnc
                UNION ALL
                SELECT codcli, nomcli, rnccli, limcre, 'Duke_comun'
                FROM Duke_comun.dbo.cxcdbfclientes
                WHERE REPLACE(REPLACE(rnccli, '-', ''), ' ', '') = @Rnc
            ) AS c;

            SELECT TOP 1 Nombre_Empresa AS NombreEmpresa, Estatus
            FROM Utilitarios..dgii_rnc
            WHERE RNC = @Rnc;
            """;

        await using var connection = await _connectionFactory.OpenConnectionAsync(cancellationToken);
        using var multi = await connection.QueryMultipleAsync(
            new CommandDefinition(
                sql,
                new { Rnc = normalizado },
                cancellationToken: cancellationToken
            )
        );

        var clientesEncontrados = (await multi.ReadAsync<ClienteExistenteDto>()).AsList();
        var clienteExistente = clientesEncontrados.FirstOrDefault(cliente => cliente.Fuente == "Duke_comun");
        var dgii = await multi.ReadSingleOrDefaultAsync<DgiiRncDto>();

        return new RncLookupDto
        {
            RncNormalizado = normalizado,
            ClienteExistente = clienteExistente,
            ClientesEncontrados = clientesEncontrados,
            Dgii = dgii,
        };
    }
}
