using System.Xml.Linq;
using DukeERP.Application.Modules.Common;
using DukeERP.Domain.Common.Errors;
using DukeERP.Domain.Common.Results;

namespace DukeERP.Application.Modules.Ecf;

public interface IEcfService
{
    Task<EcfConfiguracionEstado> GetConfiguracionAsync(CancellationToken cancellationToken = default);

    Task<Result<PagedResult<EcfDocumentoResumen>>> ListAsync(EcfConsultaFiltro filtro, CancellationToken cancellationToken = default);

    Task<Result<EcfDetalleDocumento>> GetDetalleAsync(EcfOrigen origen, string documento, CancellationToken cancellationToken = default);

    /// <summary>Genera el XML sin firma (y el RFCE si aplica) y lo valida. Solo lectura.</summary>
    Task<Result<EcfXmlGenerado>> GenerarAsync(EcfOrigen origen, string documento, CancellationToken cancellationToken = default);

    /// <summary>Genera y firma en memoria; no se guarda ni se envía nada.</summary>
    Task<Result<EcfXmlFirmado>> FirmarAsync(EcfOrigen origen, string documento, CancellationToken cancellationToken = default);

    Task<Result<string>> GetXmlLegacyAsync(EcfOrigen origen, string documento, CancellationToken cancellationToken = default);

    /// <summary>Envío o reintento a la DGII. 409 «e-CF deshabilitado» mientras Ecf:Habilitado sea false.</summary>
    Task<Result<EcfRespuestaDgii>> EnviarAsync(EcfOrigen origen, string documento, int usuario, CancellationToken cancellationToken = default);

    Task<Result<EcfRespuestaDgii>> ConsultarEstadoAsync(EcfOrigen origen, string documento, int usuario, CancellationToken cancellationToken = default);

    Task<Result<EcfRespuestaDgii>> AprobacionComercialAsync(EcfOrigen origen, string documento, bool aprobado, string? motivo, int usuario,
        CancellationToken cancellationToken = default);
}

public sealed class EcfService(
    IEcfDocumentStore store,
    IEcfSigner signer,
    EcfOptions options,
    TimeProvider reloj,
    IEnumerable<IEcfGateway> gateways,
    IEnumerable<IEcfBitacoraWriter> bitacoras) : IEcfService
{
    public static readonly Error Deshabilitado = Error.Conflict("Ecf.Deshabilitado",
        "e-CF deshabilitado: el envío, la consulta y la aprobación comercial ante la DGII están apagados (Ecf:Habilitado=false).");

    private static readonly Error SinCertificado = Error.Conflict("Ecf.CertificadoNoConfigurado",
        "No hay certificado de firma configurado (Ecf:Certificado:Ruta fuera del repositorio).");

    private const int MaximoDias = 366;

    public async Task<EcfConfiguracionEstado> GetConfiguracionAsync(CancellationToken cancellationToken = default)
    {
        var (etapa, tipo, noEnviar) = await store.GetConfiguracionLegacyAsync(cancellationToken);
        return new EcfConfiguracionEstado(Habilitado, options.Ambiente, signer.CertificadoConfigurado, etapa, tipo, noEnviar);
    }

    public async Task<Result<PagedResult<EcfDocumentoResumen>>> ListAsync(EcfConsultaFiltro filtro, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filtro);
        if (filtro.Hasta.Date < filtro.Desde.Date)
            return Result<PagedResult<EcfDocumentoResumen>>.Failure(Invalido("La fecha inicial no puede ser posterior a la final."));
        if ((filtro.Hasta.Date - filtro.Desde.Date).TotalDays > MaximoDias)
            return Result<PagedResult<EcfDocumentoResumen>>.Failure(Invalido("El rango máximo es de un año."));
        if (filtro.Tipo is { Length: > 0 } tipo && !EcfTipos.Todos.Contains(tipo))
            return Result<PagedResult<EcfDocumentoResumen>>.Failure(Invalido("Tipo e-CF no admitido."));
        var normalizado = filtro with
        {
            Page = Math.Max(1, filtro.Page),
            PageSize = Math.Clamp(filtro.PageSize, 1, 100),
            Ncf = string.IsNullOrWhiteSpace(filtro.Ncf) ? null : filtro.Ncf.Trim().ToUpperInvariant(),
            Tipo = string.IsNullOrWhiteSpace(filtro.Tipo) ? null : filtro.Tipo.Trim(),
            Estatus = string.IsNullOrWhiteSpace(filtro.Estatus) ? null : filtro.Estatus.Trim(),
        };
        return Result<PagedResult<EcfDocumentoResumen>>.Success(await store.ListAsync(normalizado, cancellationToken));
    }

    public async Task<Result<EcfDetalleDocumento>> GetDetalleAsync(EcfOrigen origen, string documento, CancellationToken cancellationToken = default)
    {
        var resumen = await store.GetResumenAsync(origen, Normalizar(documento), cancellationToken);
        if (resumen is null) return Result<EcfDetalleDocumento>.Failure(NoEncontrado());
        var bitacora = await store.GetBitacoraAsync(resumen.Ncf, cancellationToken);
        return Result<EcfDetalleDocumento>.Success(new EcfDetalleDocumento(resumen, bitacora, await GetConfiguracionAsync(cancellationToken)));
    }

    public async Task<Result<EcfXmlGenerado>> GenerarAsync(EcfOrigen origen, string documento, CancellationToken cancellationToken = default)
    {
        var fuente = await FuenteEmitidaAsync(origen, documento, cancellationToken);
        if (!fuente.IsSuccess) return Result<EcfXmlGenerado>.Failure(fuente.Error);
        return Result<EcfXmlGenerado>.Success(Generar(fuente.Value!));
    }

    /// <summary>Generación pura (sin SQL), reutilizable por el arnés de QA.</summary>
    public static EcfXmlGenerado Generar(EcfDocumentoFuente fuente)
    {
        ArgumentNullException.ThrowIfNull(fuente);
        var ecf = EcfXmlBuilder.Ecf(fuente);
        var hallazgos = EcfXmlValidator.Validar(ecf, requiereFirma: false).ToList();
        string? resumen = null;
        if (fuente.UsaResumen)
        {
            var rfce = EcfXmlBuilder.Resumen(fuente, null);
            hallazgos.AddRange(EcfXmlValidator.Validar(rfce, requiereFirma: false).Select(h => h with { Ruta = "RFCE:" + h.Ruta }));
            resumen = Texto(rfce);
        }

        var notas = new List<string>();
        if (fuente.Anulado) notas.Add("El documento está anulado en el sistema; el XML se genera solo para consulta.");
        if (fuente.UsaResumen) notas.Add("Factura de consumo menor de 250 000: se envía el resumen RFCE; el ECF completo se firma para obtener el código de seguridad.");
        return new EcfXmlGenerado(fuente.Tipo, fuente.Ncf.Trim(), "ECF", Texto(ecf), resumen, EcfXmlValidator.EsValido(hallazgos), hallazgos, notas);
    }

    public async Task<Result<EcfXmlFirmado>> FirmarAsync(EcfOrigen origen, string documento, CancellationToken cancellationToken = default)
    {
        if (!signer.CertificadoConfigurado) return Result<EcfXmlFirmado>.Failure(SinCertificado);
        var fuente = await FuenteEmitidaAsync(origen, documento, cancellationToken);
        if (!fuente.IsSuccess) return Result<EcfXmlFirmado>.Failure(fuente.Error);
        return Firmar(fuente.Value!, signer, reloj.GetLocalNow().DateTime, options.Ambiente);
    }

    /// <summary>Firma pura en memoria (ECF y, si aplica, RFCE con el código de seguridad del ECF).</summary>
    public static Result<EcfXmlFirmado> Firmar(EcfDocumentoFuente fuente, IEcfSigner firmante, DateTime ahora, string ambiente)
    {
        ArgumentNullException.ThrowIfNull(fuente);
        ArgumentNullException.ThrowIfNull(firmante);
        var fechaFirma = new DateTime(ahora.Year, ahora.Month, ahora.Day, ahora.Hour, ahora.Minute, ahora.Second, DateTimeKind.Unspecified);
        var ecf = firmante.Firmar(EcfXmlBuilder.Ecf(fuente), agregarFechaHoraFirma: true, fechaFirma);
        if (!ecf.IsSuccess) return Result<EcfXmlFirmado>.Failure(ecf.Error);
        var codigo = ecf.Value!.CodigoSeguridad;
        var hallazgos = EcfXmlValidator.Validar(XDocument.Parse(ecf.Value.Xml), requiereFirma: true).ToList();
        string? resumen = null;
        if (fuente.UsaResumen)
        {
            var rfce = firmante.Firmar(EcfXmlBuilder.Resumen(fuente, codigo), agregarFechaHoraFirma: false, fechaFirma);
            if (!rfce.IsSuccess) return Result<EcfXmlFirmado>.Failure(rfce.Error);
            resumen = rfce.Value!.Xml;
            hallazgos.AddRange(EcfXmlValidator.Validar(XDocument.Parse(resumen), requiereFirma: true).Select(h => h with { Ruta = "RFCE:" + h.Ruta }));
        }

        return Result<EcfXmlFirmado>.Success(new EcfXmlFirmado(fuente.Tipo, fuente.Ncf.Trim(), ecf.Value.Xml, resumen, codigo, fechaFirma,
            EcfTimbre.Url(fuente, ambiente, codigo, fechaFirma), EcfXmlValidator.EsValido(hallazgos), hallazgos));
    }

    public async Task<Result<string>> GetXmlLegacyAsync(EcfOrigen origen, string documento, CancellationToken cancellationToken = default)
    {
        var resumen = await store.GetResumenAsync(origen, Normalizar(documento), cancellationToken);
        if (resumen is null) return Result<string>.Failure(NoEncontrado());
        var xml = await store.GetXmlLegacyAsync(resumen.Ncf, cancellationToken);
        return xml is null
            ? Result<string>.Failure(Error.NotFound("Ecf.XmlLegacyNoEncontrado", "El sistema anterior no guardó XML para este comprobante."))
            : Result<string>.Success(xml);
    }

    public async Task<Result<EcfRespuestaDgii>> EnviarAsync(EcfOrigen origen, string documento, int usuario, CancellationToken cancellationToken = default)
    {
        if (Gateway() is not { } gateway) return Result<EcfRespuestaDgii>.Failure(Deshabilitado);
        if (usuario <= 0) return Result<EcfRespuestaDgii>.Failure(SinActor());
        var fuente = await FuenteEmitidaAsync(origen, documento, cancellationToken);
        if (!fuente.IsSuccess) return Result<EcfRespuestaDgii>.Failure(fuente.Error);
        var doc = fuente.Value!;
        if (doc.Anulado) return Result<EcfRespuestaDgii>.Failure(Error.Conflict("Ecf.Anulado", "No se envía un documento anulado."));
        if (doc.Estatus.StartsWith("Aceptado", StringComparison.OrdinalIgnoreCase))
            return Result<EcfRespuestaDgii>.Failure(Error.Conflict("Ecf.YaAceptado", "La DGII ya aceptó este comprobante."));
        if (!signer.CertificadoConfigurado) return Result<EcfRespuestaDgii>.Failure(SinCertificado);
        var firmado = Firmar(doc, signer, reloj.GetLocalNow().DateTime, options.Ambiente);
        if (!firmado.IsSuccess) return Result<EcfRespuestaDgii>.Failure(firmado.Error);
        var xml = firmado.Value!;
        if (!xml.Valido)
            return Result<EcfRespuestaDgii>.Failure(Invalido("El XML generado no supera la validación estructural; revise los hallazgos antes de enviar."));

        var respuesta = await gateway.EnviarAsync(new EcfEnvio(doc.Tipo, doc.Ncf.Trim(), xml.XmlResumen ?? xml.Xml, xml.XmlResumen is not null),
            cancellationToken);
        await RegistrarAsync(doc, respuesta, xml, usuario, cancellationToken);
        return Result<EcfRespuestaDgii>.Success(respuesta with { Mensaje = EcfRedaccion.Texto(respuesta.Mensaje) });
    }

    public async Task<Result<EcfRespuestaDgii>> ConsultarEstadoAsync(EcfOrigen origen, string documento, int usuario,
        CancellationToken cancellationToken = default)
    {
        if (Gateway() is not { } gateway) return Result<EcfRespuestaDgii>.Failure(Deshabilitado);
        if (usuario <= 0) return Result<EcfRespuestaDgii>.Failure(SinActor());
        var fuente = await store.GetFuenteAsync(origen, Normalizar(documento), cancellationToken);
        if (fuente is null) return Result<EcfRespuestaDgii>.Failure(NoEncontrado());
        if (string.IsNullOrWhiteSpace(fuente.TrackId) || fuente.TrackId == EcfRedaccion.Oculto)
            return Result<EcfRespuestaDgii>.Failure(Error.Conflict("Ecf.SinTrackId", "El comprobante no tiene Track ID para consultar (los resúmenes RFCE responden al enviarse)."));
        var respuesta = await gateway.ConsultarEstadoAsync(fuente.TrackId, cancellationToken);
        await RegistrarAsync(fuente, respuesta with { TrackId = respuesta.TrackId ?? fuente.TrackId }, null, usuario, cancellationToken);
        return Result<EcfRespuestaDgii>.Success(respuesta with { Mensaje = EcfRedaccion.Texto(respuesta.Mensaje) });
    }

    public async Task<Result<EcfRespuestaDgii>> AprobacionComercialAsync(EcfOrigen origen, string documento, bool aprobado, string? motivo, int usuario,
        CancellationToken cancellationToken = default)
    {
        if (Gateway() is not { } gateway) return Result<EcfRespuestaDgii>.Failure(Deshabilitado);
        if (usuario <= 0) return Result<EcfRespuestaDgii>.Failure(SinActor());
        if (!aprobado && string.IsNullOrWhiteSpace(motivo)) return Result<EcfRespuestaDgii>.Failure(Invalido("Indique el motivo del rechazo."));
        if (!signer.CertificadoConfigurado) return Result<EcfRespuestaDgii>.Failure(SinCertificado);
        var fuente = await store.GetFuenteAsync(origen, Normalizar(documento), cancellationToken);
        if (fuente is null) return Result<EcfRespuestaDgii>.Failure(NoEncontrado());
        if (origen is not (EcfOrigen.Compras or EcfOrigen.FacturasCxp) || EcfOrigenes.EsEmitido(origen, fuente.Tipo))
            return Result<EcfRespuestaDgii>.Failure(Error.Conflict("Ecf.NoRecibido", "La aprobación comercial solo aplica a e-CF recibidos de suplidores."));
        if (EcfFormato.Rnc(fuente.Comprador?.Rnc) is not { } rncSuplidor || EcfFormato.Rnc(fuente.Emisor.Rnc) is not { } rncEmpresa)
            return Result<EcfRespuestaDgii>.Failure(Invalido("Faltan los RNC del suplidor o de la empresa."));
        var ahora = reloj.GetLocalNow().DateTime;
        // En un e-CF recibido el emisor es el suplidor y el comprador es la empresa.
        var acecf = EcfXmlBuilder.AprobacionComercial(rncSuplidor, fuente.Ncf.Trim(), fuente.FechaEmision, fuente.MontoTotal, rncEmpresa, aprobado, motivo, ahora);
        var firma = signer.Firmar(acecf, agregarFechaHoraFirma: false, ahora);
        if (!firma.IsSuccess) return Result<EcfRespuestaDgii>.Failure(firma.Error);
        var respuesta = await gateway.EnviarAprobacionComercialAsync(firma.Value!.Xml, cancellationToken);
        return Result<EcfRespuestaDgii>.Success(respuesta with { Mensaje = EcfRedaccion.Texto(respuesta.Mensaje) });
    }

    private bool Habilitado => options.Habilitado && gateways.Any();

    private IEcfGateway? Gateway() => options.Habilitado ? gateways.FirstOrDefault() : null;

    private async Task RegistrarAsync(EcfDocumentoFuente fuente, EcfRespuestaDgii respuesta, EcfXmlFirmado? xml, int usuario,
        CancellationToken cancellationToken)
    {
        var registro = new EcfRegistroBitacora(fuente.Origen, fuente.Documento, fuente.Tipo, fuente.Ncf.Trim(),
            respuesta.TrackId, respuesta.Estado, xml?.UrlTimbre ?? "", EcfRedaccion.Texto(respuesta.Mensaje),
            null, usuario, xml?.CodigoSeguridad ?? "", xml?.FechaHoraFirma ?? reloj.GetLocalNow().DateTime,
            xml?.XmlResumen ?? xml?.Xml, xml?.XmlResumen, respuesta.SecuenciaUtilizada, respuesta.FechaRecepcion);
        foreach (var bitacora in bitacoras) await bitacora.RegistrarAsync(registro, cancellationToken);
    }

    private async Task<Result<EcfDocumentoFuente>> FuenteEmitidaAsync(EcfOrigen origen, string documento, CancellationToken cancellationToken)
    {
        var fuente = await store.GetFuenteAsync(origen, Normalizar(documento), cancellationToken);
        if (fuente is null) return Result<EcfDocumentoFuente>.Failure(NoEncontrado());
        if (!EcfOrigenes.EsEmitido(origen, fuente.Tipo))
            return Result<EcfDocumentoFuente>.Failure(Error.Conflict("Ecf.NoEmitido",
                $"El comprobante {fuente.Ncf.Trim()} no lo emite la empresa (e-CF recibido o tipo no aplicable a este origen)."));
        return Result<EcfDocumentoFuente>.Success(fuente);
    }

    private static string Texto(XDocument documento) => documento.Root!.ToString(SaveOptions.DisableFormatting);

    private static string Normalizar(string documento) => (documento ?? "").Trim().ToUpperInvariant();

    private static Error NoEncontrado() => Error.NotFound("Ecf.NoEncontrado", "No se encontró el comprobante electrónico.");

    private static Error Invalido(string mensaje) => Error.Validation("Ecf.Invalido", mensaje);

    private static Error SinActor() => Error.Unauthorized("Ecf.ActorRequerido", "No se pudo identificar al usuario.");
}
