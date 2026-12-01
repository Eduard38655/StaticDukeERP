using System.Xml.Linq;
using DukeERP.Application.Modules.Common;
using DukeERP.Domain.Common.Results;

namespace DukeERP.Application.Modules.Ecf;

/// <summary>
/// Origen legacy de un comprobante electrónico. Replica las ramas de <c>pa_ncf_Consulta_Estatus</c>
/// (FACTURAS, DEVOLUCION, FACTURA CXC, COMPRAS, NOTA DEBITO, NOTA CREDITO, GASTO MENOR, FACTURA CXP).
/// </summary>
public enum EcfOrigen
{
    Ventas,
    Devoluciones,
    FacturasCxc,
    Compras,
    NotasDebito,
    NotasCredito,
    GastosMenores,
    FacturasCxp,
}

public static class EcfOrigenes
{
    private static readonly Dictionary<EcfOrigen, (string Ruta, string Proceso, string Bitacora)> Datos = new()
    {
        // Proceso = etiqueta de pa_ncf_Consulta_Estatus [C]; Bitacora = gendbfencf_respuesta.Origen
        // ([C] VENTAS, DEVOLUCION VENTAS, NOTA DE CREDITO CXC; [I] el resto, sin filas legacy).
        [EcfOrigen.Ventas] = ("ventas", "FACTURAS", "VENTAS"),
        [EcfOrigen.Devoluciones] = ("devoluciones", "DEVOLUCION", "DEVOLUCION VENTAS"),
        [EcfOrigen.FacturasCxc] = ("facturas-cxc", "FACTURA CXC", "FACTURA CXC"),
        [EcfOrigen.Compras] = ("compras", "COMPRAS", "COMPRAS"),
        [EcfOrigen.NotasDebito] = ("notas-debito", "NOTA DEBITO", "NOTA DE DEBITO CXC"),
        [EcfOrigen.NotasCredito] = ("notas-credito", "NOTA CREDITO", "NOTA DE CREDITO CXC"),
        [EcfOrigen.GastosMenores] = ("gastos-menores", "GASTO MENOR", "GASTO MENOR"),
        [EcfOrigen.FacturasCxp] = ("facturas-cxp", "FACTURA CXP", "FACTURA CXP"),
    };

    public static string Ruta(EcfOrigen origen) => Datos[origen].Ruta;

    public static string Proceso(EcfOrigen origen) => Datos[origen].Proceso;

    public static string Bitacora(EcfOrigen origen) => Datos[origen].Bitacora;

    public static EcfOrigen? DesdeRuta(string? ruta) =>
        Datos.Where(par => string.Equals(par.Value.Ruta, ruta?.Trim(), StringComparison.OrdinalIgnoreCase))
            .Select(par => (EcfOrigen?)par.Key).FirstOrDefault();

    public static IReadOnlyList<EcfOrigen> Todos => [.. Datos.Keys];

    /// <summary>
    /// Tipos que la empresa emite por origen. Compras/CxP también guardan e-CF recibidos de suplidores (E31):
    /// esos no se generan ni firman aquí (solo admiten aprobación comercial).
    /// </summary>
    public static bool EsEmitido(EcfOrigen origen, string tipo) => origen switch
    {
        EcfOrigen.Compras or EcfOrigen.FacturasCxp => tipo is "41" or "47",
        EcfOrigen.GastosMenores => tipo == "43",
        EcfOrigen.NotasDebito => tipo == "33",
        EcfOrigen.NotasCredito or EcfOrigen.Devoluciones => tipo == "34",
        _ => tipo is "31" or "32" or "44" or "45" or "46",
    };
}

/// <summary>Tipos e-CF admitidos (ncfdbfencf_tipos, serie E) [C].</summary>
public static class EcfTipos
{
    public static readonly IReadOnlyList<string> Todos = ["31", "32", "33", "34", "41", "43", "44", "45", "46", "47"];

    /// <summary>Umbral de factura de consumo: por debajo se envía el resumen RFCE a fc.dgii.gov.do [C 6442 RFCE legacy].</summary>
    public const decimal UmbralConsumo = 250_000m;

    public static string? DesdeNcf(string? ncf)
    {
        var texto = ncf?.Trim();
        return texto is { Length: 13 } && texto[0] == 'E' && texto[1..].All(char.IsAsciiDigit) && Todos.Contains(texto[1..3])
            ? texto[1..3]
            : null;
    }
}

public sealed record EcfConsultaFiltro(
    DateTime Desde,
    DateTime Hasta,
    string? Ncf,
    string? Tipo,
    string? Estatus,
    EcfOrigen? Origen,
    int Page,
    int PageSize);

/// <summary>Fila de la consulta de estatus (mismas columnas que pa_ncf_Consulta_Estatus) con el Track ID ya depurado.</summary>
public sealed record EcfDocumentoResumen(
    string Origen,
    string Proceso,
    string Documento,
    DateTime Fecha,
    string Ncf,
    string Tipo,
    string Rnc,
    string Nombre,
    string Moneda,
    decimal Total,
    string Estatus,
    string TrackId,
    string CodigoSeguridad,
    bool Anulado,
    bool Emitido);

/// <summary>Fila de gendbfencf_respuesta sin XML ni tokens.</summary>
public sealed record EcfBitacoraEntrada(
    int IdRegistro,
    DateTime Fecha,
    DateTime? FechaUltimaActualizacion,
    string Origen,
    string Estado,
    string TrackId,
    string Url,
    string? Mensaje,
    string? Error,
    string CodigoSeguridad,
    DateTime? FechaFirma,
    DateTime? FechaRecepcion,
    bool? SecuenciaUtilizada,
    bool TieneXml);

public sealed record EcfEmisor(
    string Rnc,
    string RazonSocial,
    string? Direccion,
    IReadOnlyList<string> Telefonos,
    string? Correo,
    string? ZonaVenta);

/// <summary>Contraparte del comprobante (comprador; en E41 es el vendedor informal).</summary>
public sealed record EcfParte(
    string? Rnc,
    string? IdentificadorExtranjero,
    string Nombre,
    string? Contacto,
    string? Direccion,
    string? CodigoInterno);

public sealed record EcfFormaPago(int Codigo, decimal Monto);

public sealed record EcfReferencia(string NcfModificado, DateTime? FechaNcfModificado, int CodigoModificacion, string Razon);

/// <summary>Línea normalizada. <see cref="PrecioUnitario"/> es sin ITBIS; <see cref="Descuento"/> es monto.</summary>
public sealed record EcfItem(
    int Linea,
    string Codigo,
    string Nombre,
    int BienOServicio,
    decimal Cantidad,
    int UnidadMedida,
    decimal PrecioUnitario,
    decimal Descuento,
    EcfIndicadorFacturacion Indicador,
    decimal ItbisRetenido = 0m,
    decimal IsrRetenido = 0m);

/// <summary>IndicadorFacturacion DGII: 1 ITBIS 18 %, 3 ITBIS 0 %, 4 exento.</summary>
public enum EcfIndicadorFacturacion
{
    Itbis18 = 1,
    Itbis0 = 3,
    Exento = 4,
}

/// <summary>Documento fuente normalizado desde las tablas legacy, previo a cualquier XML.</summary>
public sealed record EcfDocumentoFuente(
    EcfOrigen Origen,
    string Documento,
    string Ncf,
    DateTime FechaEmision,
    DateTime? FechaVencimientoSecuencia,
    bool Credito,
    DateTime? FechaLimitePago,
    string? TerminoPago,
    string? CodigoVendedor,
    EcfEmisor Emisor,
    EcfParte? Comprador,
    IReadOnlyList<EcfFormaPago> FormasPago,
    decimal MontoGravado18,
    decimal MontoGravado0,
    decimal MontoExento,
    decimal TotalItbis,
    decimal MontoTotal,
    IReadOnlyList<EcfItem> Items,
    EcfReferencia? Referencia,
    bool Anulado,
    string Estatus,
    string TrackId,
    decimal TotalItbisRetenido = 0m,
    decimal TotalIsrRetenido = 0m)
{
    public string Tipo => EcfTipos.DesdeNcf(Ncf) ?? "";

    /// <summary>E32 por debajo de 250 000 se reporta con resumen RFCE [C].</summary>
    public bool UsaResumen => Tipo == "32" && MontoTotal < EcfTipos.UmbralConsumo;
}

public enum EcfSeveridad
{
    Error,
    Advertencia,
}

public sealed record EcfHallazgo(EcfSeveridad Severidad, string Ruta, string Mensaje);

public sealed record EcfXmlGenerado(
    string Tipo,
    string Ncf,
    string Raiz,
    string Xml,
    string? XmlResumen,
    bool Valido,
    IReadOnlyList<EcfHallazgo> Hallazgos,
    IReadOnlyList<string> Notas);

public sealed record EcfXmlFirmado(
    string Tipo,
    string Ncf,
    string Xml,
    string? XmlResumen,
    string CodigoSeguridad,
    DateTime FechaHoraFirma,
    string UrlTimbre,
    bool Valido,
    IReadOnlyList<EcfHallazgo> Hallazgos);

public sealed record EcfConfiguracionEstado(
    bool Habilitado,
    string Ambiente,
    bool CertificadoConfigurado,
    int? EtapaLegacy,
    int? TipoComprobanteLegacy,
    bool NoEnviarLegacy);

public sealed record EcfDetalleDocumento(
    EcfDocumentoResumen Documento,
    IReadOnlyList<EcfBitacoraEntrada> Bitacora,
    EcfConfiguracionEstado Configuracion);

/// <summary>Resultado de un envío/consulta ante la DGII (o su doble de pruebas).</summary>
public sealed record EcfRespuestaDgii(
    string Estado,
    string? TrackId,
    string? Codigo,
    string? Mensaje,
    bool? SecuenciaUtilizada,
    DateTime? FechaRecepcion);

public sealed record EcfEnvio(string Tipo, string Ncf, string XmlFirmado, bool EsResumen);

public sealed record EcfRegistroBitacora(
    EcfOrigen Origen,
    string Documento,
    string Tipo,
    string Ncf,
    string? TrackId,
    string Estado,
    string Url,
    string? Mensaje,
    string? Error,
    int Usuario,
    string CodigoSeguridad,
    DateTime FechaFirma,
    string? Xml,
    string? XmlResumen,
    bool? SecuenciaUtilizada,
    DateTime? FechaRecepcion);

/// <summary>Lecturas SQL de documentos, emisor, bitácora y configuración legacy no secreta.</summary>
public interface IEcfDocumentStore
{
    Task<PagedResult<EcfDocumentoResumen>> ListAsync(EcfConsultaFiltro filtro, CancellationToken cancellationToken = default);

    Task<EcfDocumentoResumen?> GetResumenAsync(EcfOrigen origen, string documento, CancellationToken cancellationToken = default);

    Task<EcfDocumentoFuente?> GetFuenteAsync(EcfOrigen origen, string documento, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<EcfBitacoraEntrada>> GetBitacoraAsync(string ncf, CancellationToken cancellationToken = default);

    /// <summary>Último XML firmado que el legacy guardó en gendbfencf_respuesta (para contraste).</summary>
    Task<string?> GetXmlLegacyAsync(string ncf, CancellationToken cancellationToken = default);

    /// <summary>Valores no secretos de invdbfconfiguracion: 95039 etapa, 95100 tipo de comprobante, 95101/95309 no enviar.</summary>
    Task<(int? Etapa, int? TipoComprobante, bool NoEnviar)> GetConfiguracionLegacyAsync(CancellationToken cancellationToken = default);
}

/// <summary>Firma XMLDSig local (en memoria) con el certificado configurado fuera del repositorio.</summary>
public interface IEcfSigner
{
    bool CertificadoConfigurado { get; }

    /// <summary>Firma el documento. Si <paramref name="agregarFechaHoraFirma"/>, añade FechaHoraFirma antes de la firma.</summary>
    Result<EcfFirma> Firmar(XDocument documento, bool agregarFechaHoraFirma, DateTime fechaHoraFirma);
}

public sealed record EcfFirma(string Xml, string SignatureValue)
{
    /// <summary>Código de seguridad = primeros 6 caracteres del SignatureValue [C: gendbfencf_respuesta.codigo_seguridad].</summary>
    public string CodigoSeguridad => SignatureValue.Length >= 6 ? SignatureValue[..6] : SignatureValue;
}

/// <summary>
/// Cliente DGII (recepción, consulta de resultado y aprobación comercial). La implementación HTTP solo se registra
/// con <c>Ecf:Habilitado=true</c>; en pruebas se usa un doble. Nunca se invoca durante el desarrollo.
/// </summary>
public interface IEcfGateway
{
    Task<EcfRespuestaDgii> EnviarAsync(EcfEnvio envio, CancellationToken cancellationToken = default);

    Task<EcfRespuestaDgii> ConsultarEstadoAsync(string trackId, CancellationToken cancellationToken = default);

    Task<EcfRespuestaDgii> EnviarAprobacionComercialAsync(string xmlFirmado, CancellationToken cancellationToken = default);
}

/// <summary>Escritura de bitácora/estado con objetos existentes (PA_gen_encf_respuesta + columnas encf_* del documento).</summary>
public interface IEcfBitacoraWriter
{
    Task RegistrarAsync(EcfRegistroBitacora registro, CancellationToken cancellationToken = default);
}

public sealed class EcfOptions
{
    public const string Seccion = "Ecf";

    /// <summary>Apagado por defecto: sin envío, consulta ni aprobación comercial (409 «e-CF deshabilitado»).</summary>
    public bool Habilitado { get; set; }

    /// <summary>testecf | certecf | ecf (ruta de los servicios DGII). Por defecto pruebas.</summary>
    public string Ambiente { get; set; } = "testecf";

    public string UrlBase { get; set; } = "https://ecf.dgii.gov.do";

    public string UrlBaseResumen { get; set; } = "https://fc.dgii.gov.do";

    public int TiempoEsperaSegundos { get; set; } = 60;
}
