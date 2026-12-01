using Dapper;
using DukeERP.Application.Abstractions.Persistence;
using DukeERP.Application.Modules.Common;
using DukeERP.Application.Modules.Employees;

namespace DukeERP.Infrastructure.Modules.Employee;

public sealed class EmployeesQueries : IEmployeesQueries
{
    private readonly ISqlConnectionFactory _connectionFactory;

    public EmployeesQueries(ISqlConnectionFactory connectionFactory)
    {
        ArgumentNullException.ThrowIfNull(connectionFactory);

        _connectionFactory = connectionFactory;
    }

 
    public async Task<PagedResult<EmployeeResponse>> GetAllEmployeesAsync(
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        const string countSql = """
            SELECT COUNT(*)
            FROM dbo.nomdbfempleados
            WHERE
                @Search IS NULL
                OR @Search = ''
                OR nomemp LIKE '%' + @Search + '%'
                OR cedemp LIKE '%' + @Search + '%'
                OR CAST(codemp AS VARCHAR(20)) LIKE '%' + @Search + '%';
            """;

        const string sql = """
            SELECT CodEmp, nomemp, diremp, telemp, cedemp, celemp, coddep, codhor, caremp, sueemp, venemp, tipnom, tippag, refemp, cueban, cuopre, fecing, fecnac, sinafp, sinars, sinisr, nulo, balemp, empmec, VacEmp, codalm, disemp, nomusu, pantalla, no_nomina, motsal, EmaEmp, fecsal, Carnet, tipemp, codnac, codcar
            FROM dbo.nomdbfempleados
            WHERE
                @Search IS NULL
                OR @Search = ''
                OR nomemp LIKE '%' + @Search + '%'
                OR cedemp LIKE '%' + @Search + '%'
                OR CAST(codemp AS VARCHAR(20)) LIKE '%' + @Search + '%'
            ORDER BY CodEmp
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;
            """;

        await using var connection =
            await _connectionFactory.OpenConnectionAsync(
                cancellationToken
            );

        var totalItems = await connection.ExecuteScalarAsync<int>(
            new CommandDefinition(
                countSql,
                new
                {
                    Search = search
                },
                cancellationToken: cancellationToken
            )
        );

        var offset = (page - 1) * pageSize;

        var employees =
            await connection.QueryAsync<EmployeeResponse>(
                new CommandDefinition(
                    sql,
                    new
                    {
                        Search = search,
                        Offset = offset,
                        PageSize = pageSize
                    },
                    cancellationToken: cancellationToken
                )
            );

        var totalPages = (int)Math.Ceiling(
            totalItems / (double)pageSize
        );

        return new PagedResult<EmployeeResponse>(
            employees.AsList(),
            page,
            pageSize,
            totalItems,
            totalPages
        );
    }

   
    async Task<bool> IEmployeesQueries.DeleteEmployeesAsync(
        int EmployeeId,
        CancellationToken cancellationToken)
    {
        const string sql = """
            DELETE FROM dbo.nomdbfempleados
            WHERE CodEmp = @EmployeeId;
            """;

        await using var connection =
            await _connectionFactory.OpenConnectionAsync(
                cancellationToken
            );

        var rows = await connection.ExecuteAsync(
            new CommandDefinition(
                sql,
                new
                {
                    EmployeeId
                },
                cancellationToken: cancellationToken
            )
        );

        return rows > 0;
    }


    public async Task<EmployeeResponse?> GetEmployeeByIdAsync(
        int EmployeeId,
        CancellationToken cancellationToken = default)
    {
        await using var connection =
            await _connectionFactory.OpenConnectionAsync(
                cancellationToken
            );



        const string employeeSql = """
            SELECT CodEmp, nomemp, diremp, telemp, cedemp, celemp, coddep, codhor, caremp, sueemp, venemp, tipnom, tippag, refemp, cueban, cuopre, fecing, fecnac, sinafp, sinars, sinisr, nulo, balemp, empmec, VacEmp, codalm, disemp, nomusu, pantalla, no_nomina, motsal, EmaEmp, fecsal, Carnet, tipemp, codnac, codcar
            FROM dbo.nomdbfempleados
            WHERE CodEmp = @EmployeeId;
            """;

       

        var employee =
            await connection.QuerySingleOrDefaultAsync<EmployeeResponse>(
                new CommandDefinition(
                    employeeSql,
                    new
                    {
                        EmployeeId
                    },
                    cancellationToken: cancellationToken
                )
            );

        if (employee is null)
        {


            return null;
        }
         

        const string horarioSql = """
            SELECT
                CodHor,
                DesHor,
                entman AS EntMan,
                enttar AS EntTar,
                salman AS SalMan,
                saltar AS SalTar,
                nulo AS Nulo
            FROM dbo.nomdbfhorarios
            WHERE CodHor = @CodHor;
            """;

        var horario =
            await connection.QuerySingleOrDefaultAsync<HorarioDto>(
                new CommandDefinition(
                    horarioSql,
                    new
                    {
                        CodHor = employee.codHor
                    },
                    cancellationToken: cancellationToken
                )
            );

    

   

        const string detalleNominaSql = """
            SELECT
                numnom AS NumNom,
                codemp AS CodEmp,
                monnom AS MonNom,
                numche AS NumChe,
                numreg AS NumReg
            FROM dbo.nomdbfdetnomina
            WHERE codemp = @EmployeeId;
            """;

        var detallesNomina =
            (
                await connection.QueryAsync<DetalleNominaDto>(
                    new CommandDefinition(
                        detalleNominaSql,
                        new
                        {
                            EmployeeId
                        },
                        cancellationToken: cancellationToken
                    )
                )
            ).AsList();

     



        const string detalleNomina2Sql = """
            SELECT
                numnom AS NumNom,
                codemp AS CodEmp,
                codtip AS CodTip,
                valor AS Valor
            FROM dbo.nomdbfdetnomina2
            WHERE codemp = @EmployeeId;
            """;

        var detallesNomina2 =
            (
                await connection.QueryAsync<DetalleNomina2Dto>(
                    new CommandDefinition(
                        detalleNomina2Sql,
                        new
                        {
                            EmployeeId
                        },
                        cancellationToken: cancellationToken
                    )
                )
            ).AsList();


 

        const string permisosSql = """
    SELECT
        p.numreg AS NumReg,
        p.codusu AS CodUsu,
        p.desreg AS DesReg,
        p.perusu AS PerUsu,
        p.percre AS PerCre,
        p.permod AS PerMod,
        p.percan AS PerCan,
        p.perimp AS PerImp,
        p.percod AS PerCod,

        CASE

            -- =============================================
            -- INVENTARIO
            -- =============================================
            WHEN p.desreg IN
            (
                'PRODUCTOS',
                'DEPARTAMENTOS',
                'MARCAS',
                'UNIDADES',
                'COMPONENTES POR PRODUCTO'
            )
            THEN 'inventario'

            -- =============================================
            -- VENTAS
            -- =============================================
            WHEN p.desreg IN
            (
                'FACTURACION',
                'DEVOLUCIONES DE VENTAS',
                'COTIZACIONES',
                'PEDIDOS'
            )
            THEN 'ventas'

            -- =============================================
            -- COMPRAS
            -- =============================================
            WHEN p.desreg IN
            (
                'ORDEN DE COMPRAS',
                'ORDENES DE COMPRAS',
                'COMPRAS',
                'DEVOLUCIONES DE COMPRAS',
                'INVENTARIO INICIAL'
            )
            THEN 'compras'

            -- =============================================
            -- CLIENTES
            -- =============================================
            WHEN p.desreg IN
            (
                'CLIENTES'
            )
            THEN 'clientes'

            -- =============================================
            -- PROVEEDORES
            -- =============================================
            WHEN p.desreg IN
            (
                'SUPLIDORES'
            )
            THEN 'proveedores'

            -- =============================================
            -- NÓMINA
            -- =============================================
            WHEN p.desreg IN
            (
                'EMPLEADOS',
                'HORARIOS',
                'PERMISOS A USUARIOS',
                'INGRESOS / DEDUCCIONES',
                'CREAR NOMINA',
                'REGISTRO DE PRESTAMOS',
                'PRESTAMOS'
            )
            THEN 'nomina'

            -- =============================================
            -- CONFIGURACIONES
            -- =============================================
            WHEN p.desreg IN
            (
                'CONFIGURACION GENERAL'
            )
            THEN 'configuraciones'

            -- =============================================
            -- BANCOS
            -- =============================================
            WHEN p.desreg IN
            (
                'BANCOS',
                'CUENTAS BANCARIAS',
                'TIPOS DE MOVIMIENTOS'
            )
            THEN 'bancos'

            -- =============================================
            -- CONTABILIDAD
            -- =============================================
            WHEN p.desreg IN
            (
                'Catálogo de cuentas',
                'Tipos de Transacción',
                'Períodos contables',
                'Entrada de Diario',
                'Cierre de mes',
                'Posteo Balance Inicial'
            )
            THEN 'contabilidad'

            -- =============================================
            -- REPORTES
            -- =============================================
            WHEN p.desreg IN
            (
                'INVENTARIO A LA FECHA',
                'ESTADISTICAS',
                'DETALLE DE VENTAS',
                'DETALLE DE COMPRAS',
                'ESTADO DE CUENTAS',
                'BALANCE A UNA FECHA',
                'BALANZA DE COMPROBACIÓN',
                'MAYOR GENERAL',
                'DIARIO GENERAL'
            )
            THEN 'reportes'

            ELSE 'otros'

        END AS Seccion

    FROM dbo.nomdbfempleados e

    INNER JOIN dbo.nomdbfpermisos p
        ON e.codemp = p.codusu

    WHERE e.codemp = @EmployeeId

    AND p.desreg IN
    (
        'PRODUCTOS',
        'DEPARTAMENTOS',
        'MARCAS',
        'UNIDADES',
        'COMPONENTES POR PRODUCTO',

        'FACTURACION',
        'DEVOLUCIONES DE VENTAS',
        'COTIZACIONES',
        'PEDIDOS',

        'ORDEN DE COMPRAS',
        'ORDENES DE COMPRAS',
        'COMPRAS',
        'DEVOLUCIONES DE COMPRAS',
        'INVENTARIO INICIAL',

        'CLIENTES',

        'SUPLIDORES',

        'EMPLEADOS',
        'HORARIOS',
        'PERMISOS A USUARIOS',
        'INGRESOS / DEDUCCIONES',
        'CREAR NOMINA',
        'REGISTRO DE PRESTAMOS',
        'PRESTAMOS',

        'CONFIGURACION GENERAL',

        'BANCOS',
        'CUENTAS BANCARIAS',
        'TIPOS DE MOVIMIENTOS',

        'Catálogo de cuentas',
        'Tipos de Transacción',
        'Períodos contables',
        'Entrada de Diario',
        'Cierre de mes',
        'Posteo Balance Inicial',

        'INVENTARIO A LA FECHA',
        'ESTADISTICAS',
        'DETALLE DE VENTAS',
        'DETALLE DE COMPRAS',
        'ESTADO DE CUENTAS',
        'BALANCE A UNA FECHA',
        'BALANZA DE COMPROBACIÓN',
        'MAYOR GENERAL',
        'DIARIO GENERAL'
    )

    ORDER BY
        p.numreg;
    """;

        var permisos =
            (
                await connection.QueryAsync<PermisoDto>(
                    new CommandDefinition(
                        permisosSql,
                        new
                        {
                            EmployeeId
                        },
                        cancellationToken: cancellationToken
                    )
                )
            ).AsList();

       



        return employee with
        {
            Horario = horario,
            DetallesNomina = detallesNomina,
            DetallesNomina2 = detallesNomina2,
            Permisos = permisos
        };
    }
}
