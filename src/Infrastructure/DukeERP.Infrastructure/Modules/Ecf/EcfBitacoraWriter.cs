using System.Data;
using Dapper;
using DukeERP.Application.Abstractions.Persistence;
using DukeERP.Application.Modules.Ecf;
using DukeERP.Infrastructure.Modules.InventoryProcesses;
using DukeERP.Infrastructure.Persistence;

namespace DukeERP.Infrastructure.Modules.Ecf;

/// <summary>
/// Bitácora de envíos con objetos existentes, sin crear estructura: PA_gen_encf_respuesta tal cual (inserta en
/// gendbfencf_respuesta) y actualización de encf_estatus/encf_trackid/encf_codigo_seguridad/encf_fecha_firma del
/// documento, que el cliente FoxPro hacía sin SP. Solo se usa con Ecf:Habilitado=true (nunca en desarrollo).
/// gendbfencf_log (ruta de archivo, token) y gendbfencf_token no se escriben: el token vive solo en memoria.
/// </summary>
public sealed class EcfBitacoraWriter(ISqlConnectionFactory connectionFactory) : IEcfBitacoraWriter
{
    public async Task RegistrarAsync(EcfRegistroBitacora registro, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(registro);
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await SqlApplicationLock.AcquireAsync(connection, transaction, $"DukeERP:ecf:{registro.Ncf}", cancellationToken);
        await ProcedureResultReader.ReadAllAsync(connection, new CommandDefinition("dbo.PA_gen_encf_respuesta", new
        {
            documento = Corte(registro.Documento, 50),
            trackid = Corte(registro.TrackId, 150),
            id_encf = int.TryParse(registro.Tipo, out var tipo) ? tipo : 0,
            Origen = EcfOrigenes.Bitacora(registro.Origen),
            estado = Corte(registro.Estado, 50),
            encf = registro.Ncf,
            url = Corte(registro.Url, 1000),
            error = Corte(registro.Error, 4000),
            mensaje = Corte(registro.Mensaje, 4000),
            idusuario = registro.Usuario,
            codigo_seguridad = Corte(registro.CodigoSeguridad, 20),
            fecha_firma = registro.FechaFirma,
            xml = registro.Xml,
            xml_resumen = registro.XmlResumen,
            secuencia_utilizada = registro.SecuenciaUtilizada,
            fecha_recepcion = registro.FechaRecepcion,
        }, transaction, commandType: CommandType.StoredProcedure, cancellationToken: cancellationToken), cancellationToken);

        var (tabla, clave) = Tabla(registro.Origen);
        // Columnas destino: encf_estatus varchar(20), encf_trackid varchar(50), encf_codigo_seguridad varchar(10) [C INFORMATION_SCHEMA].
        var sql = $"""
            UPDATE dbo.{tabla}
            SET encf_estatus = @Estatus,
                encf_trackid = CASE WHEN @TrackId IS NULL THEN encf_trackid ELSE @TrackId END,
                encf_codigo_seguridad = CASE WHEN @Codigo = '' THEN encf_codigo_seguridad ELSE @Codigo END,
                encf_fecha_firma = CASE WHEN @Codigo = '' THEN encf_fecha_firma ELSE @FechaFirma END
            WHERE {clave} = @Documento;
            """;
        await connection.ExecuteAsync(new CommandDefinition(sql, new
        {
            Estatus = Corte(registro.Estado, 20),
            TrackId = string.IsNullOrWhiteSpace(registro.TrackId) || registro.TrackId.Length > 50 ? null : registro.TrackId,
            Codigo = Corte(registro.CodigoSeguridad, 10) ?? "",
            registro.FechaFirma,
            registro.Documento,
        }, transaction, cancellationToken: cancellationToken));
        await transaction.CommitAsync(cancellationToken);
    }

    internal static (string Tabla, string Clave) Tabla(EcfOrigen origen) => origen switch
    {
        EcfOrigen.Ventas => ("invdbfventas", "numfac"),
        EcfOrigen.Devoluciones => ("invdbfdevventas", "numdev"),
        EcfOrigen.FacturasCxc => ("cxcdbfregistros", "numreg"),
        EcfOrigen.Compras => ("invdbfcompras", "numfac"),
        EcfOrigen.NotasDebito or EcfOrigen.NotasCredito => ("cxcdbfdebcre", "numreg"),
        EcfOrigen.GastosMenores => ("cajdbfregistros", "numreg"),
        _ => ("cxpdbfregistros", "numreg"),
    };

    private static string? Corte(string? valor, int maximo) => valor is null ? null : valor.Length > maximo ? valor[..maximo] : valor;
}
