using System.Globalization;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Xml.Linq;
using DukeERP.Application.Modules.Ecf;

namespace DukeERP.Infrastructure.Modules.Ecf;

/// <summary>
/// Cliente HTTP de los servicios e-CF de la DGII (autenticación por semilla firmada, recepción ECF, recepción de
/// resúmenes RFCE, consulta de resultado y aprobación comercial). SOLO se registra con <c>Ecf:Habilitado=true</c>;
/// en desarrollo y pruebas no existe en el contenedor y se usa un doble. Rutas según la documentación pública de la
/// DGII [I]: pendiente de certificación real antes de activarlo. El token se mantiene solo en memoria.
/// </summary>
public sealed class DgiiEcfHttpGateway(HttpClient http, EcfOptions options, IEcfSigner signer, TimeProvider reloj, EcfEmisorRncProvider emisor)
    : IEcfGateway, IDisposable
{
    private readonly SemaphoreSlim candado = new(1, 1);
    private string? token;
    private DateTimeOffset expira;

    public async Task<EcfRespuestaDgii> EnviarAsync(EcfEnvio envio, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(envio);
        var nombre = $"{await emisor.RncAsync(cancellationToken)}{envio.Ncf}.xml";
        var url = envio.EsResumen
            ? $"{Base(options.UrlBaseResumen)}/recepcionfc/api/recepcion/ecf"
            : $"{Base(options.UrlBase)}/recepcion/api/facturaselectronicas";
        using var json = await PostXmlAsync(url, envio.XmlFirmado, nombre, cancellationToken);
        return Respuesta(json.RootElement);
    }

    public async Task<EcfRespuestaDgii> ConsultarEstadoAsync(string trackId, CancellationToken cancellationToken = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get,
            $"{Base(options.UrlBase)}/consultaresultado/api/consultas/estado?trackid={Uri.EscapeDataString(trackId)}");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", await TokenAsync(cancellationToken));
        using var response = await http.SendAsync(request, cancellationToken);
        using var json = await LeerAsync(response, cancellationToken);
        return Respuesta(json.RootElement);
    }

    public async Task<EcfRespuestaDgii> EnviarAprobacionComercialAsync(string xmlFirmado, CancellationToken cancellationToken = default)
    {
        using var json = await PostXmlAsync($"{Base(options.UrlBase)}/aprobacioncomercial/api/aprobacioncomercial", xmlFirmado,
            "ACECF.xml", cancellationToken);
        return Respuesta(json.RootElement);
    }

    private async Task<JsonDocument> PostXmlAsync(string url, string xml, string nombre, CancellationToken cancellationToken)
    {
        using var contenido = new MultipartFormDataContent();
        var archivo = new ByteArrayContent(Encoding.UTF8.GetBytes(xml));
        archivo.Headers.ContentType = new MediaTypeHeaderValue("text/xml");
        contenido.Add(archivo, "xml", nombre);
        using var request = new HttpRequestMessage(HttpMethod.Post, url) { Content = contenido };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", await TokenAsync(cancellationToken));
        using var response = await http.SendAsync(request, cancellationToken);
        return await LeerAsync(response, cancellationToken);
    }

    private async Task<string> TokenAsync(CancellationToken cancellationToken)
    {
        await candado.WaitAsync(cancellationToken);
        try
        {
            if (token is not null && reloj.GetUtcNow() < expira.AddMinutes(-2)) return token;
            var semilla = await http.GetStringAsync(new Uri($"{Base(options.UrlBase)}/autenticacion/api/autenticacion/semilla"), cancellationToken);
            var firmada = signer.Firmar(XDocument.Parse(semilla), agregarFechaHoraFirma: false, reloj.GetLocalNow().DateTime);
            if (!firmada.IsSuccess) throw new InvalidOperationException(firmada.Error.Description);
            using var contenido = new MultipartFormDataContent();
            contenido.Add(new ByteArrayContent(Encoding.UTF8.GetBytes(firmada.Value!.Xml)), "xml", "semilla.xml");
            using var response = await http.PostAsync(new Uri($"{Base(options.UrlBase)}/autenticacion/api/autenticacion/validarsemilla"), contenido,
                cancellationToken);
            using var json = await LeerAsync(response, cancellationToken);
            token = json.RootElement.GetProperty("token").GetString();
            expira = json.RootElement.TryGetProperty("expira", out var vence) && DateTimeOffset.TryParse(vence.GetString(), CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal, out var fecha) ? fecha : reloj.GetUtcNow().AddMinutes(50);
            return token ?? throw new InvalidOperationException("La DGII no devolvió token.");
        }
        finally
        {
            candado.Release();
        }
    }

    private static async Task<JsonDocument> LeerAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        var texto = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!response.IsSuccessStatusCode && string.IsNullOrWhiteSpace(texto))
            throw new HttpRequestException($"La DGII respondió {(int)response.StatusCode}.");
        return JsonDocument.Parse(string.IsNullOrWhiteSpace(texto) ? "{}" : texto);
    }

    internal static EcfRespuestaDgii Respuesta(JsonElement raiz)
    {
        string? Texto(string nombre) => raiz.TryGetProperty(nombre, out var valor) && valor.ValueKind != JsonValueKind.Null
            ? valor.ValueKind == JsonValueKind.String ? valor.GetString() : valor.ToString()
            : null;
        var mensajes = raiz.TryGetProperty("mensajes", out var lista) && lista.ValueKind == JsonValueKind.Array
            ? string.Join("; ", lista.EnumerateArray().Select(m => m.TryGetProperty("valor", out var v) ? v.GetString() : null).Where(m => !string.IsNullOrWhiteSpace(m)))
            : null;
        bool? secuencia = raiz.TryGetProperty("secuenciaUtilizada", out var s) && s.ValueKind is JsonValueKind.True or JsonValueKind.False ? s.GetBoolean() : null;
        DateTime? recepcion = DateTime.TryParse(Texto("fechaRecepcion"), CultureInfo.InvariantCulture, DateTimeStyles.None, out var fecha) ? fecha : null;
        return new EcfRespuestaDgii(Texto("estado") ?? (Texto("trackId") is not null ? "En Proceso" : "Error"), Texto("trackId"), Texto("codigo"),
            string.IsNullOrWhiteSpace(mensajes) ? Texto("mensaje") ?? Texto("error") : mensajes, secuencia, recepcion);
    }

    public void Dispose() => candado.Dispose();

    private string Base(string url) => $"{url.TrimEnd('/')}/{options.Ambiente.Trim()}";
}

/// <summary>RNC del emisor para el nombre de archivo ({RNC}{eNCF}.xml) [C gendbfencf_log.archivo].</summary>
public sealed class EcfEmisorRncProvider(DukeERP.Application.Abstractions.Persistence.ISqlConnectionFactory connectionFactory)
{
    public async Task<string> RncAsync(CancellationToken cancellationToken)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        var emisor = await EcfDocumentStore.LeerEmisorAsync(connection, cancellationToken);
        return EcfFormato.Rnc(emisor.Rnc) ?? emisor.Rnc.Trim();
    }
}
