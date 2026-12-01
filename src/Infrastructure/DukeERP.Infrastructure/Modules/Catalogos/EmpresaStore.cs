using System.Data;
using Dapper;
using DukeERP.Application.Abstractions.Persistence;
using DukeERP.Application.Modules.Catalogos;
using DukeERP.Domain.Common.Results;
using DukeERP.Infrastructure.Persistence;

namespace DukeERP.Infrastructure.Modules.Catalogos;

/// <summary>Duke_Comun.dbo.invdbfempresas: maestro compartido por todas las bases operativas.</summary>
public sealed class EmpresaStore(ISqlConnectionFactory connectionFactory) : IEmpresaStore
{
    private const string SelectSql = """
        SELECT TOP (1) codemp AS Codigo, RTRIM(nomemp) AS Nombre, RTRIM(diremp) AS Direccion, RTRIM(telemp) AS Telefono,
            RTRIM(emaemp) AS Correo, RTRIM(rncemp) AS Rnc, RTRIM(razon_social) AS RazonSocial,
            RTRIM(Nombre_comercial) AS NombreComercial, RTRIM(actividad_economica) AS ActividadEconomica,
            RTRIM(telefono_emisor) AS TelefonoEmisor, RTRIM(telefono_emisor2) AS TelefonoEmisor2,
            RTRIM(website) AS SitioWeb, CAST(nulo AS int) AS Nulo
        FROM Duke_Comun.dbo.invdbfempresas
        """;

    public async Task<Empresa?> ObtenerAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        var fila = await connection.QuerySingleOrDefaultAsync<Fila>(new CommandDefinition(
            SelectSql + " ORDER BY nulo, codemp;", cancellationToken: cancellationToken));
        return fila?.ToEmpresa();
    }

    public async Task<Result<Empresa>> ActualizarAsync(decimal codigo, EmpresaDatos datos,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(datos);
        const string sql = """
            UPDATE Duke_Comun.dbo.invdbfempresas
            SET nomemp = @Nombre, diremp = @Direccion, telemp = @Telefono, emaemp = @Correo, rncemp = @Rnc,
                razon_social = @RazonSocial, Nombre_comercial = @NombreComercial,
                actividad_economica = @ActividadEconomica, telefono_emisor = @TelefonoEmisor,
                telefono_emisor2 = @TelefonoEmisor2, website = @SitioWeb
            WHERE codemp = @Codigo;
            """;
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
        try
        {
            await SqlApplicationLock.AcquireAsync(connection, transaction, "DukeERP:invdbfempresas:write", cancellationToken);
            var filas = await connection.ExecuteAsync(new CommandDefinition(sql, new
            {
                Codigo = codigo, datos.Nombre, datos.Direccion, datos.Telefono, datos.Correo, datos.Rnc,
                datos.RazonSocial, datos.NombreComercial, datos.ActividadEconomica, datos.TelefonoEmisor,
                datos.TelefonoEmisor2, datos.SitioWeb
            }, transaction, cancellationToken: cancellationToken));
            if (filas != 1)
            {
                await transaction.RollbackAsync(cancellationToken);
                return Result<Empresa>.Failure(EmpresaErrors.NoEncontrada);
            }
            var fila = await connection.QuerySingleAsync<Fila>(new CommandDefinition(
                SelectSql + " WHERE codemp = @Codigo;", new { Codigo = codigo }, transaction, cancellationToken: cancellationToken));
            await transaction.CommitAsync(cancellationToken);
            return Result<Empresa>.Success(fila.ToEmpresa());
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw;
        }
    }

    private sealed class Fila
    {
        public decimal Codigo { get; set; }
        public string? Nombre { get; set; }
        public string? Direccion { get; set; }
        public string? Telefono { get; set; }
        public string? Correo { get; set; }
        public string? Rnc { get; set; }
        public string? RazonSocial { get; set; }
        public string? NombreComercial { get; set; }
        public string? ActividadEconomica { get; set; }
        public string? TelefonoEmisor { get; set; }
        public string? TelefonoEmisor2 { get; set; }
        public string? SitioWeb { get; set; }
        public int Nulo { get; set; }

        public Empresa ToEmpresa() => new(Codigo, new(Nombre ?? string.Empty, Direccion ?? string.Empty,
            Telefono ?? string.Empty, Correo ?? string.Empty, Rnc ?? string.Empty, RazonSocial, NombreComercial,
            ActividadEconomica, TelefonoEmisor, TelefonoEmisor2, SitioWeb), Nulo);
    }
}
