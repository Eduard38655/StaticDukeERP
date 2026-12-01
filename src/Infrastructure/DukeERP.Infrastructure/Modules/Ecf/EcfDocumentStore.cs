using System.Data.Common;
using Dapper;
using DukeERP.Application.Abstractions.Persistence;
using DukeERP.Application.Modules.Common;
using DukeERP.Application.Modules.Ecf;

namespace DukeERP.Infrastructure.Modules.Ecf;

/// <summary>Lecturas Dapper del módulo e-CF (solo SELECT).</summary>
public sealed class EcfDocumentStore(ISqlConnectionFactory connectionFactory) : IEcfDocumentStore
{
    public async Task<PagedResult<EcfDocumentoResumen>> ListAsync(EcfConsultaFiltro filtro, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filtro);
        var parametros = new
        {
            Desde = (DateTime?)filtro.Desde.Date,
            Hasta = (DateTime?)filtro.Hasta.Date.AddDays(1),
            Documento = (string?)null,
            Origen = filtro.Origen is { } origen ? EcfOrigenes.Ruta(origen) : null,
            filtro.Ncf,
            filtro.Tipo,
            filtro.Estatus,
            Offset = (long)(filtro.Page - 1) * filtro.PageSize,
            filtro.PageSize,
        };
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        var filas = (await connection.QueryAsync<FilaDocumento>(new CommandDefinition(EcfSql.Pagina, parametros, cancellationToken: cancellationToken)))
            .Select(Resumen).ToList();
        var total = await connection.QuerySingleAsync<int>(new CommandDefinition(EcfSql.Conteo, parametros, cancellationToken: cancellationToken));
        return new PagedResult<EcfDocumentoResumen>(filas, filtro.Page, filtro.PageSize, total, total == 0 ? 0 : (int)Math.Ceiling(total / (double)filtro.PageSize));
    }

    public async Task<EcfDocumentoResumen?> GetResumenAsync(EcfOrigen origen, string documento, CancellationToken cancellationToken = default)
    {
        var parametros = new
        {
            Desde = (DateTime?)null,
            Hasta = (DateTime?)null,
            Documento = documento,
            Origen = EcfOrigenes.Ruta(origen),
            Ncf = (string?)null,
            Tipo = (string?)null,
            Estatus = (string?)null,
            Offset = 0L,
            PageSize = 1,
        };
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        var fila = await connection.QueryFirstOrDefaultAsync<FilaDocumento>(new CommandDefinition(EcfSql.Pagina, parametros, cancellationToken: cancellationToken));
        return fila is null ? null : Resumen(fila);
    }

    public async Task<EcfDocumentoFuente?> GetFuenteAsync(EcfOrigen origen, string documento, CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        var emisor = await LeerEmisorAsync(connection, cancellationToken);
        switch (origen)
        {
            case EcfOrigen.Ventas:
            case EcfOrigen.Devoluciones:
            case EcfOrigen.Compras:
            {
                var sql = origen switch
                {
                    EcfOrigen.Ventas => EcfSql.Ventas,
                    EcfOrigen.Devoluciones => EcfSql.Devoluciones,
                    _ => EcfSql.Compras,
                };
                using var lector = await connection.QueryMultipleAsync(new CommandDefinition(sql, new { Documento = documento }, cancellationToken: cancellationToken));
                var cabecera = await lector.ReadFirstOrDefaultAsync<EcfFuenteMapper.Cabecera>();
                if (cabecera is null) return null;
                var lineas = (await lector.ReadAsync<EcfFuenteMapper.Detalle>()).ToList();
                return EcfFuenteMapper.Construir(origen, cabecera, lineas, emisor);
            }

            case EcfOrigen.NotasDebito:
            case EcfOrigen.NotasCredito:
            {
                var debito = origen == EcfOrigen.NotasDebito;
                var cabecera = await connection.QueryFirstOrDefaultAsync<EcfFuenteMapper.Cabecera>(new CommandDefinition(EcfSql.NotasCxc,
                    new { Documento = documento, TipReg = debito ? 1 : 2, Prefijo = debito ? "E33%" : "E34%" }, cancellationToken: cancellationToken));
                return cabecera is null ? null : EcfFuenteMapper.Construir(origen, cabecera, [], emisor);
            }

            default:
            {
                var sql = origen switch
                {
                    EcfOrigen.FacturasCxc => EcfSql.FacturasCxc,
                    EcfOrigen.GastosMenores => EcfSql.GastosMenores,
                    _ => EcfSql.FacturasCxp,
                };
                var cabecera = await connection.QueryFirstOrDefaultAsync<EcfFuenteMapper.Cabecera>(new CommandDefinition(sql,
                    new { Documento = documento }, cancellationToken: cancellationToken));
                return cabecera is null ? null : EcfFuenteMapper.Construir(origen, cabecera, [], emisor);
            }
        }
    }

    public async Task<IReadOnlyList<EcfBitacoraEntrada>> GetBitacoraAsync(string ncf, CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        var filas = await connection.QueryAsync<FilaBitacora>(new CommandDefinition(EcfSql.Bitacora, new { Ncf = ncf.Trim() }, cancellationToken: cancellationToken));
        return filas.Select(f => new EcfBitacoraEntrada(f.IdRegistro, f.Fecha, f.FechaUltimaActualizacion, f.Origen?.Trim() ?? "", f.Estado?.Trim() ?? "",
            EcfRedaccion.TrackId(f.TrackId), f.Url?.Trim() ?? "", EcfRedaccion.Texto(f.Mensaje?.Trim()), EcfRedaccion.Texto(f.Error?.Trim()),
            f.CodigoSeguridad?.Trim() ?? "", f.FechaFirma, f.FechaRecepcion, f.SecuenciaUtilizada, f.TieneXml)).ToList();
    }

    public async Task<string?> GetXmlLegacyAsync(string ncf, CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        return await connection.QueryFirstOrDefaultAsync<string?>(new CommandDefinition(EcfSql.XmlLegacy, new { Ncf = ncf.Trim() }, cancellationToken: cancellationToken));
    }

    public async Task<(int? Etapa, int? TipoComprobante, bool NoEnviar)> GetConfiguracionLegacyAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        var valores = (await connection.QueryAsync<(int Numero, int? Valor)>(new CommandDefinition(EcfSql.Configuracion, cancellationToken: cancellationToken)))
            .ToDictionary(v => v.Numero, v => v.Valor);
        return (valores.GetValueOrDefault(95039), valores.GetValueOrDefault(95100),
            valores.GetValueOrDefault(95101) == 1 || valores.GetValueOrDefault(95309) == 1);
    }

    internal static async Task<EcfEmisor> LeerEmisorAsync(DbConnection connection, CancellationToken cancellationToken)
    {
        var fila = await connection.QueryFirstOrDefaultAsync<FilaEmisor>(new CommandDefinition(EcfSql.Emisor, cancellationToken: cancellationToken));
        return fila is null
            ? new EcfEmisor("", "", null, [], null, null)
            : new EcfEmisor(fila.Rnc ?? "", fila.RazonSocial ?? "", fila.Direccion,
                new[] { fila.Telefono1, fila.Telefono2 }.Where(t => !string.IsNullOrWhiteSpace(t)).Select(t => t!).ToList(), fila.Correo, fila.Zona);
    }

    private static EcfDocumentoResumen Resumen(FilaDocumento fila)
    {
        var origen = EcfOrigenes.DesdeRuta(fila.Origen) ?? EcfOrigen.Ventas;
        var tipo = EcfTipos.DesdeNcf(fila.Ncf) ?? "";
        return new EcfDocumentoResumen(fila.Origen, EcfOrigenes.Proceso(origen), fila.Documento.Trim(), fila.Fecha, fila.Ncf.Trim(), tipo,
            fila.Rnc.Trim(), fila.Nombre.Trim(), fila.Moneda.Trim(), fila.Total, fila.Estatus.Trim(), EcfRedaccion.TrackId(fila.TrackId),
            fila.CodigoSeguridad.Trim(), fila.Nulo != 0, EcfOrigenes.EsEmitido(origen, tipo));
    }

    private sealed class FilaDocumento
    {
        public string Origen { get; init; } = "";
        public string Documento { get; init; } = "";
        public DateTime Fecha { get; init; }
        public string Ncf { get; init; } = "";
        public string Rnc { get; init; } = "";
        public string Nombre { get; init; } = "";
        public string Moneda { get; init; } = "";
        public decimal Total { get; init; }
        public string Estatus { get; init; } = "";
        public string TrackId { get; init; } = "";
        public string CodigoSeguridad { get; init; } = "";
        public int Nulo { get; init; }
    }

    private sealed class FilaBitacora
    {
        public int IdRegistro { get; init; }
        public DateTime Fecha { get; init; }
        public DateTime? FechaUltimaActualizacion { get; init; }
        public string? Origen { get; init; }
        public string? Estado { get; init; }
        public string? TrackId { get; init; }
        public string? Url { get; init; }
        public string? Mensaje { get; init; }
        public string? Error { get; init; }
        public string? CodigoSeguridad { get; init; }
        public DateTime? FechaFirma { get; init; }
        public DateTime? FechaRecepcion { get; init; }
        public bool? SecuenciaUtilizada { get; init; }
        public bool TieneXml { get; init; }
    }

    private sealed class FilaEmisor
    {
        public string? Rnc { get; init; }
        public string? RazonSocial { get; init; }
        public string? Direccion { get; init; }
        public string? Telefono1 { get; init; }
        public string? Telefono2 { get; init; }
        public string? Correo { get; init; }
        public string? Zona { get; init; }
    }
}
