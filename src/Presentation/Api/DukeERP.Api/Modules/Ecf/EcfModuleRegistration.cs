using DukeERP.Application.Modules.Ecf;
using DukeERP.Infrastructure.Modules.Ecf;

namespace DukeERP.Api.Modules.Ecf;

/// <summary>
/// Registro DI de facturación electrónica e-CF. Con <c>Ecf:Habilitado=false</c> (valor por defecto) NO se registra
/// ningún <see cref="IEcfGateway"/> ni escritor de bitácora: envío, consulta y aprobación comercial responden 409.
/// </summary>
public static class EcfModuleRegistration
{
    public static IServiceCollection AddEcfModule(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        var options = configuration.GetSection(EcfOptions.Seccion).Get<EcfOptions>() ?? new EcfOptions();
        var certificado = configuration.GetSection(EcfCertificadoOptions.Seccion).Get<EcfCertificadoOptions>() ?? new EcfCertificadoOptions();
        services.AddSingleton(options);
        services.AddSingleton(certificado);
        services.AddSingleton<IEcfSigner, XmlDsigEcfSigner>();
        services.AddScoped<IEcfDocumentStore, EcfDocumentStore>();
        services.AddScoped<IEcfService, EcfService>();
        if (options.Habilitado)
        {
            services.AddScoped<EcfEmisorRncProvider>();
            services.AddScoped<IEcfBitacoraWriter, EcfBitacoraWriter>();
            services.AddHttpClient<IEcfGateway, DgiiEcfHttpGateway>(client => client.Timeout = TimeSpan.FromSeconds(Math.Clamp(options.TiempoEsperaSegundos, 5, 300)));
        }

        return services;
    }
}
