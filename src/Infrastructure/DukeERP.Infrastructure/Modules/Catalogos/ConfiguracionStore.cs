using System.Xml.Linq;
using Dapper;
using DukeERP.Application.Abstractions.Persistence;
using DukeERP.Application.Modules.Catalogos;
using DukeERP.Domain.Common.Results;
using DukeERP.Infrastructure.Persistence;

namespace DukeERP.Infrastructure.Modules.Catalogos;

public sealed class ConfiguracionStore(ISqlConnectionFactory connectionFactory) : IConfiguracionStore
{
    private const string Bloqueo = "DukeERP:invdbfconfiguracion:write";

    public async Task<IReadOnlyList<ConfiguracionRegistro>> ListarAsync(CancellationToken cancellationToken = default)
    {
        const string sql = """
            SELECT CAST(numero AS int) AS Numero, RTRIM(descri) AS Descripcion, RTRIM(tipo_dato) AS TipoDato,
                modulo AS Modulo, ver AS Ver, valor1 AS Valor1, valor2 AS Valor2, valor3 AS Valor3,
                texto_combo AS TextoCombo
            FROM dbo.invdbfconfiguracion
            ORDER BY numero;
            """;
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        return (await connection.QueryAsync<ConfiguracionRegistro>(new CommandDefinition(sql,
            cancellationToken: cancellationToken))).AsList();
    }

    /// <summary>
    /// dbo.pa_gen_configuracion abre y confirma su propia transacción; por eso se usa un bloqueo de sesión
    /// y no una transacción .NET. No se usa Actualiza_Configuracion: replica (DELETE + INSERT) la
    /// configuración de duke en todas las demás bases.
    /// </summary>
    public async Task<Result> GuardarAsync(XElement detalle, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(detalle);
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        await SqlApplicationLock.AcquireSessionAsync(connection, Bloqueo, cancellationToken);
        try
        {
            var (exito, mensaje) = await LegacyProcedimiento.EjecutarXmlAsync(connection, "dbo.pa_gen_configuracion",
                detalle, null, cancellationToken);
            return exito ? Result.Success() : Result.Failure(ConfiguracionErrors.ProcedimientoFallo(mensaje!));
        }
        finally
        {
            await SqlApplicationLock.ReleaseSessionAsync(connection, Bloqueo, CancellationToken.None);
        }
    }

    public async Task<IReadOnlyList<TasaDolarHistorial>> ListarTasasDolarAsync(int maximo,
        CancellationToken cancellationToken = default)
    {
        const string sql = """
            SELECT TOP (@Maximo) Id, fecha AS Fecha, RTRIM(hora) AS Hora, tasa AS Tasa, RTRIM(fuente) AS Fuente
            FROM dbo.gendbftasa_dolar
            ORDER BY fecha DESC, Id DESC;
            """;
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        return (await connection.QueryAsync<TasaDolarHistorial>(new CommandDefinition(sql, new { Maximo = maximo },
            cancellationToken: cancellationToken))).AsList();
    }
}
