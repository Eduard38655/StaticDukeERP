using System.Net;
using System.Net.Http.Json;
using System.Reflection;
using DukeERP.Api.Controllers;
using DukeERP.Api.Modules.Security;
using DukeERP.Application.Modules.Banks;
using DukeERP.Application.Modules.Common;
using DukeERP.Application.Modules.Cxp;
using DukeERP.Application.Modules.Users;
using DukeERP.Domain.Entities;
using DukeERP.Domain.Modules.Platform;
using DukeERP.Infrastructure.Modules.Users;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace DukeERP.Api.IntegrationTests;

// Administración de usuarios del sistema (16), retenciones (64) y monedas (705). Solo dobles en memoria: sin SQL.
public sealed class UsuariosSeguridadTests
{
    private const int Actor = 5;

    [Theory]
    [InlineData(9, null, null, "CW9")]
    [InlineData(9, " ana.p ", null, "ANA.P")]
    [InlineData(9, null, " jperez ", "JPEREZ")]
    [InlineData(9, "jperez", "JPerez", "JPEREZ")]
    public void NormalizarUsuarioUsaElHeredadoOCwMasCodigo(int codigo, string? pedido, string? legacy, string esperado)
    {
        var resultado = UsuariosSistemaService.NormalizarUsuario(codigo, pedido, legacy);
        Assert.True(resultado.IsSuccess);
        Assert.Equal(esperado, resultado.Value);
    }

    [Theory]
    [InlineData("otro", "JPEREZ", "Usuarios.UsuarioLegacyDistinto")]
    [InlineData("con espacio", null, "Usuarios.UsuarioInvalido")]
    [InlineData("ÑANDU", null, "Usuarios.UsuarioInvalido")]
    [InlineData("A", null, "Usuarios.UsuarioInvalido")]
    [InlineData("ABCDEFGHIJKLMNOP", null, "Usuarios.UsuarioInvalido")]
    public void NormalizarUsuarioRechazaNombresInvalidos(string pedido, string? legacy, string codigoError)
    {
        var resultado = UsuariosSistemaService.NormalizarUsuario(9, pedido, legacy);
        Assert.True(resultado.IsFailure);
        Assert.Equal(codigoError, resultado.Error.Code);
    }

    [Theory]
    [InlineData("1234", "1234", true)]
    [InlineData(" a b ", " a b ", true)]
    [InlineData("123", "123", false)]
    [InlineData("    ", "    ", false)]
    [InlineData("abcd", "abce", false)]
    [InlineData(null, null, false)]
    public void ClaveTemporalSigueLaPoliticaDelCambioDeClave(string? clave, string? confirmacion, bool valida) =>
        Assert.Equal(valida, UsuariosSistemaService.ClaveValida(clave, confirmacion));

    [Fact]
    public async Task CrearGuardaHashVerificableYUsuarioEnMayusculas()
    {
        var store = new MemoryUsuariosStore();
        var service = new UsuariosSistemaService(store, new CredentialHasher());
        var resultado = await service.CrearAsync(9, "nuevo", "temporal 1", "temporal 1", Actor, "10.0.0.1");
        Assert.True(resultado.IsSuccess, resultado.Error.Description);
        var creada = Assert.Single(store.Creadas);
        Assert.Equal((9, "NUEVO", Actor), (creada.Codigo, creada.Usuario, creada.Actor));
        Assert.True(new CredentialHasher().Verify("temporal 1", creada.Hash));
        Assert.DoesNotContain("temporal 1", creada.Hash, StringComparison.Ordinal);
        Assert.True(resultado.Value!.DebeCambiarClave);
    }

    [Theory]
    [InlineData(7, "Usuarios.YaTieneCuenta")]
    [InlineData(8, "Usuarios.EmpleadoInactivo")]
    [InlineData(99, "Usuarios.NoEncontrado")]
    public async Task CrearRechazaEmpleadosNoElegibles(int codigo, string codigoError)
    {
        var store = new MemoryUsuariosStore();
        var resultado = await new UsuariosSistemaService(store, new CredentialHasher())
            .CrearAsync(codigo, null, "temporal", "temporal", Actor, null);
        Assert.Equal(codigoError, resultado.Error.Code);
        Assert.Empty(store.Creadas);
    }

    [Fact]
    public async Task CrearRechazaNombreDeOtroEmpleadoYClaveInvalidaAntesDeEscribir()
    {
        var store = new MemoryUsuariosStore { NombresOcupados = { "CAJA" } };
        var service = new UsuariosSistemaService(store, new CredentialHasher());
        Assert.Equal("Usuarios.UsuarioDuplicado", (await service.CrearAsync(9, "caja", "temporal", "temporal", Actor, null)).Error.Code);
        Assert.Equal("Usuarios.ClaveInvalida", (await service.CrearAsync(9, null, "abc", "abc", Actor, null)).Error.Code);
        Assert.Empty(store.Creadas);
    }

    [Fact]
    public async Task ElActorNoPuedeBloquearseNiRestablecerseAunqueSiDesbloquearORevocar()
    {
        var store = new MemoryUsuariosStore();
        var service = new UsuariosSistemaService(store, new CredentialHasher());
        Assert.Equal("Usuarios.AccionSobreSiMismo", (await service.CambiarBloqueoAsync(Actor, true, Actor, null)).Error.Code);
        Assert.Equal("Usuarios.AccionSobreSiMismo",
            (await service.RestablecerClaveAsync(Actor, "temporal", "temporal", Actor, null)).Error.Code);
        Assert.Empty(store.Operaciones);
        Assert.True((await service.RevocarSesionesAsync(Actor, Actor, null)).IsSuccess);
        Assert.True((await service.CambiarBloqueoAsync(7, true, Actor, null)).IsSuccess);
        Assert.True((await service.CambiarBloqueoAsync(7, false, Actor, null)).IsSuccess);
        Assert.Equal(["revocar:5", "bloquear:7", "desbloquear:7"], store.Operaciones);
    }

    [Fact]
    public async Task RestablecerSinCuentaDevuelveNoEncontradoYConCuentaHashNuevo()
    {
        var store = new MemoryUsuariosStore();
        var service = new UsuariosSistemaService(store, new CredentialHasher());
        Assert.Equal("Usuarios.SinCuenta", (await service.RestablecerClaveAsync(9, "temporal", "temporal", Actor, null)).Error.Code);
        Assert.True((await service.RestablecerClaveAsync(7, "temporal", "temporal", Actor, null)).IsSuccess);
        Assert.True(new CredentialHasher().Verify("temporal", store.UltimoHash!));
    }

    [Fact]
    public async Task AuditoriaValidaRangoYLimitaPagina()
    {
        var store = new MemoryUsuariosStore();
        var service = new UsuariosSistemaService(store, new CredentialHasher());
        var invalido = await service.ListarAuditoriaAsync(null, null, new DateTime(2026, 2, 1), new DateTime(2026, 1, 1), 1, 50);
        Assert.Equal("Usuarios.FiltroInvalido", invalido.Error.Code);
        await service.ListarAuditoriaAsync(7, " LoginSuccess ", null, null, 0, 5000);
        Assert.Equal(new FiltroAuditoriaAutenticacion(7, "LoginSuccess", null, null, 1, 200), store.UltimoFiltro);
    }

    [Fact]
    public void CadaAccionDeUsuariosUsaElPrograma16ConSuCapacidad()
    {
        var esperadas = new Dictionary<string, Capability>
        {
            ["GetAll"] = Capability.Consultar, ["GetById"] = Capability.Consultar, ["GetAudit"] = Capability.Consultar,
            ["Create"] = Capability.Crear, ["ResetPassword"] = Capability.Modificar, ["Lock"] = Capability.Modificar,
            ["Unlock"] = Capability.Modificar, ["RevokeSessions"] = Capability.Modificar
        };
        var acciones = typeof(SystemUsersController).GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly);
        Assert.Equal(esperadas.Keys.Order(), acciones.Select(item => item.Name).Order());
        Assert.All(acciones, accion =>
        {
            var acceso = accion.GetCustomAttribute<RequireAccessAttribute>()!;
            Assert.Equal((16, esperadas[accion.Name]), (acceso.Code, acceso.Capability));
        });
    }

    [Fact]
    public void RetencionesYMonedasYaNoUsanElCodigoBloqueado()
    {
        static IEnumerable<RequireAccessAttribute> Accesos(Type tipo, string ruta) => tipo.GetMethods()
            .Where(method => method.GetCustomAttributes<Microsoft.AspNetCore.Mvc.Routing.HttpMethodAttribute>()
                .Any(attribute => attribute.Template?.StartsWith(ruta, StringComparison.Ordinal) == true))
            .Select(method => method.GetCustomAttribute<RequireAccessAttribute>()!);
        var retenciones = Accesos(typeof(CxpController), "retenciones").ToArray();
        var monedas = Accesos(typeof(BanksController), "currencies").ToArray();
        Assert.Equal(4, retenciones.Length);
        Assert.Equal(5, monedas.Length);
        Assert.All(retenciones, acceso => Assert.Equal(64, acceso.Code));
        Assert.All(monedas, acceso => Assert.Equal(705, acceso.Code));
        Assert.All(retenciones.Concat(monedas).Where(acceso => acceso.Capability != Capability.Consultar),
            acceso => Assert.Empty(acceso.AlternativeCodes));
        Assert.Equal([68, 79], retenciones.First(acceso => acceso.Capability == Capability.Consultar).AlternativeCodes);
    }

    [Fact]
    public void ReglasDeMonedaYRetencion()
    {
        var moneda = new TypeCurrency { desmon = " DOLAR ", abrmon = "US$", tasmon = 58.25m, codigoIso = 840, nulo = 0 };
        Assert.Null(CurrencyRules.Validar(moneda));
        Assert.Equal("DOLAR", CurrencyRules.Normalizar(moneda).desmon);
        Assert.Equal("Monedas.Tasa", CurrencyRules.Validar(moneda with { tasmon = 0 })!.Code);
        Assert.Equal("Monedas.Tasa", CurrencyRules.Validar(moneda with { tasmon = 1.0000001m })!.Code);
        Assert.Equal("Monedas.Descripcion", CurrencyRules.Validar(moneda with { desmon = new string('X', 51) })!.Code);
        Assert.Equal("Monedas.CodigoIso", CurrencyRules.Validar(moneda with { codigoIso = 1000 })!.Code);
        Assert.Equal("Monedas.Estado", CurrencyRules.Validar(moneda with { nulo = 3 })!.Code);
        Assert.Equal("Monedas.MonedaLocal", CurrencyRules.Validar(moneda, CurrencyRules.MonedaLocal)!.Code);
        Assert.Null(CurrencyRules.Validar(moneda with { tasmon = 1 }, CurrencyRules.MonedaLocal));

        var retencion = new NcfdbftiposretencionDto { codtip = 0, destip = " ALQUILERES ", nulo = 0 };
        Assert.Null(RetencionRules.Validar(retencion));
        Assert.Equal("ALQUILERES", RetencionRules.Normalizar(retencion).destip);
        Assert.Equal("Retenciones.Descripcion", RetencionRules.Validar(retencion with { destip = "  " })!.Code);
        Assert.Equal("Retenciones.Estado", RetencionRules.Validar(retencion with { nulo = 3 })!.Code);
        Assert.Equal("Retenciones.Codigo", RetencionRules.Validar(retencion with { codtip = -2 })!.Code);
    }

    [Fact]
    public async Task HttpUsuariosAplicaPermisosAntiforgeryYActorDeSesion()
    {
        using var factory = new UsuariosFactory();
        using var client = factory.CreateClient();
        await LoginAsync(client);

        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/system-users")).StatusCode);
        factory.Repository.Permissions = [new AccessGrant(16, "PERMISOS", true, false, false, false, false)];
        var lista = await client.GetAsync("/api/system-users?estado=sin-cuenta&search=ana");
        Assert.Equal(HttpStatusCode.OK, lista.StatusCode);
        Assert.Equal(new FiltroUsuariosSistema("ana", EstadoUsuarioFiltro.SinCuenta), factory.Usuarios.UltimaLista);
        var json = await lista.Content.ReadAsStringAsync();
        Assert.DoesNotContain("hash", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("version", json, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync("/api/system-users?estado=raro")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/system-users/audit?codigo=7")).StatusCode);

        var alta = new { codigo = 9, usuario = "nuevo", claveTemporal = "temporal", confirmacion = "temporal" };
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync("/api/system-users", alta)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsync("/api/system-users/7/lock", null)).StatusCode);
        Assert.Empty(factory.Usuarios.Operaciones);

        factory.Repository.Permissions = [new AccessGrant(16, "PERMISOS", true, true, true, false, false)];
        var creado = await client.PostAsJsonAsync("/api/system-users", alta);
        Assert.Equal(HttpStatusCode.Created, creado.StatusCode);
        Assert.DoesNotContain("temporal", await creado.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        Assert.Equal(Actor, Assert.Single(factory.Usuarios.Creadas).Actor);

        var propio = await client.PostAsync($"/api/system-users/{Actor}/lock", null);
        Assert.Equal(HttpStatusCode.Conflict, propio.StatusCode);
        Assert.Contains("Usuarios.AccionSobreSiMismo", await propio.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsync("/api/system-users/7/lock", null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/system-users/7/reset-password",
            new { claveTemporal = "temporal", confirmacion = "temporal" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.PostAsync("/api/system-users/8/revoke-sessions", null)).StatusCode);

        client.DefaultRequestHeaders.Remove("X-Duke-CSRF");
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsync("/api/system-users/7/unlock", null)).StatusCode);
        Assert.Equal(["bloquear:7", "restablecer:7"], factory.Usuarios.Operaciones);
    }

    [Fact]
    public async Task HttpRetencionesYMonedasValidanAntesDeEscribir()
    {
        using var factory = new UsuariosFactory();
        using var client = factory.CreateClient();
        await LoginAsync(client);
        var retencion = new { codtip = 0, destip = "OTRA RENTA", nulo = 0 };
        var moneda = new { codmon = 0, desmon = "DOLAR", abrmon = "US$", tasmon = 58.5m, codigoIso = 840, nulo = 0 };

        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/cxp/retenciones")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/banks/currencies")).StatusCode);
        factory.Repository.Permissions =
        [
            new AccessGrant(79, "REGISTROS", true, false, false, false, false),
            new AccessGrant(475, "MOVIMIENTOS", true, false, false, false, false)
        ];
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/cxp/retenciones")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/banks/currencies")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync("/api/cxp/retenciones", retencion)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync("/api/banks/currencies", moneda)).StatusCode);

        factory.Repository.Permissions =
        [
            new AccessGrant(64, "SUPLIDORES", true, true, true, true, false),
            new AccessGrant(705, "FECHA Y TASA", true, true, true, true, false)
        ];
        Assert.Equal(HttpStatusCode.BadRequest,
            (await client.PostAsJsonAsync("/api/cxp/retenciones", retencion with { destip = " " })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict,
            (await client.PutAsJsonAsync("/api/banks/currencies/1", moneda with { nulo = 1 })).StatusCode);
        Assert.Empty(factory.Escrituras);

        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/cxp/retenciones", retencion with { destip = " OTRA " })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.PutAsJsonAsync("/api/cxp/retenciones/3", retencion)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.DeleteAsync("/api/cxp/retenciones/3")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/banks/currencies", moneda)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.DeleteAsync("/api/banks/currencies/2")).StatusCode);
        Assert.Equal(["AddCxpRetencionesAsync", "UpdateCxpRetencionesAsync", "DeleteCxpRetencionesAsync",
            "InsertTypeCurrency", "DeleteTypeCurrency"], factory.Escrituras.Select(item => item.Metodo));
        Assert.Equal("OTRA", ((NcfdbftiposretencionDto)factory.Escrituras[0].Argumento!).destip);
    }

    private static async Task LoginAsync(HttpClient client)
    {
        await CsrfAsync(client);
        var response = await client.PostAsJsonAsync("/api/users/login", new { username = "operator", password = "current password" });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        await CsrfAsync(client);
    }

    private static async Task CsrfAsync(HttpClient client)
    {
        var token = await client.GetFromJsonAsync<CsrfResponse>("/api/users/csrf");
        client.DefaultRequestHeaders.Remove("X-Duke-CSRF");
        client.DefaultRequestHeaders.Add("X-Duke-CSRF", token!.Token);
    }

    private sealed record CsrfResponse(string Token);

    private sealed class UsuariosFactory : WebApplicationFactory<Program>
    {
        public MemoryAuthRepository Repository { get; } = new();
        public MemoryUsuariosStore Usuarios { get; } = new();
        public List<(string Metodo, object? Argumento)> Escrituras { get; } = [];

        protected override void ConfigureWebHost(Microsoft.AspNetCore.Hosting.IWebHostBuilder builder) =>
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<IAuthenticationRepository>();
                services.AddSingleton<IAuthenticationRepository>(Repository);
                services.RemoveAll<IUsuariosSistemaStore>();
                services.AddSingleton<IUsuariosSistemaStore>(Usuarios);
                services.RemoveAll<ICxpQueries>();
                services.AddSingleton(RecorderProxy.Create<ICxpQueries>(Escrituras));
                services.RemoveAll<IBanksQueries>();
                services.AddSingleton(RecorderProxy.Create<IBanksQueries>(Escrituras));
            });
    }

#pragma warning disable CA1852 // DispatchProxy necesita poder derivar el tipo proxy.
    internal class RecorderProxy : DispatchProxy
#pragma warning restore CA1852
    {
        private List<(string, object?)> escrituras = [];

        public static T Create<T>(List<(string, object?)> escrituras) where T : class
        {
            var proxy = DispatchProxy.Create<T, RecorderProxy>();
            ((RecorderProxy)(object)proxy).escrituras = escrituras;
            return proxy;
        }

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            ArgumentNullException.ThrowIfNull(targetMethod);
            var tipo = targetMethod.ReturnType;
            if (tipo == typeof(Task<(string Message, bool Success)>))
            {
                escrituras.Add((targetMethod.Name, args?.FirstOrDefault(arg => arg is NcfdbftiposretencionDto or TypeCurrency)));
                return Task.FromResult(("ok", true));
            }
            if (tipo == typeof(Task<PagedResult<NcfdbftiposretencionDto>>))
                return Task.FromResult(new PagedResult<NcfdbftiposretencionDto>([], 1, 10, 0, 0));
            if (tipo == typeof(Task<PagedResult<TypeCurrency>>))
                return Task.FromResult(new PagedResult<TypeCurrency>([], 1, 10, 0, 0));
            throw new InvalidOperationException($"Llamada inesperada a {targetMethod.Name}.");
        }
    }

    private sealed class MemoryAuthRepository : IAuthenticationRepository
    {
        public AuthenticationAccount Account { get; } = new()
        {
            EmployeeCode = Actor, Username = "operator", DisplayName = "Operator",
            PasswordHash = new CredentialHasher().Hash("current password"), SecurityVersion = Guid.NewGuid(), RowVersion = [1]
        };
        public IReadOnlyList<AccessGrant> Permissions { get; set; } = [];
        public Task<AuthenticationAccount?> FindByUsernameAsync(string username, CancellationToken cancellationToken) =>
            Task.FromResult<AuthenticationAccount?>(username == Account.Username ? Account : null);
        public Task<AuthenticationAccount?> FindByIdAsync(int employeeCode, CancellationToken cancellationToken) =>
            Task.FromResult<AuthenticationAccount?>(employeeCode == Account.EmployeeCode ? Account : null);
        public Task<IReadOnlyList<AccessGrant>> GetPermissionsAsync(int employeeCode, CancellationToken cancellationToken) =>
            Task.FromResult(Permissions);
        public Task<bool> ChangePasswordAsync(AuthenticationAccount account, string hash, string? address, CancellationToken cancellationToken) =>
            Task.FromResult(false);
        public Task RevokeSessionsAsync(int employeeCode, string? address, CancellationToken cancellationToken) => Task.CompletedTask;
        public Task AuditAsync(int? employeeCode, string eventName, string? address, CancellationToken cancellationToken) => Task.CompletedTask;
    }

    /// <summary>Empleados: 5 actor con cuenta, 7 con cuenta, 8 inactivo sin cuenta, 9 activo sin cuenta.</summary>
    private sealed class MemoryUsuariosStore : IUsuariosSistemaStore
    {
        private readonly Dictionary<int, UsuarioSistema> usuarios = new()
        {
            [5] = Usuario(5, "OPERATOR", true, true),
            [7] = Usuario(7, "CAJERO", true, true),
            [8] = Usuario(8, null, false, false),
            [9] = Usuario(9, null, false, true)
        };

        public HashSet<string> NombresOcupados { get; } = new(StringComparer.OrdinalIgnoreCase);
        public List<(int Codigo, string Usuario, string Hash, int Actor)> Creadas { get; } = [];
        public List<string> Operaciones { get; } = [];
        public string? UltimoHash { get; private set; }
        public FiltroUsuariosSistema? UltimaLista { get; private set; }
        public FiltroAuditoriaAutenticacion? UltimoFiltro { get; private set; }

        private static UsuarioSistema Usuario(int codigo, string? usuario, bool cuenta, bool activo) =>
            new(codigo, $"Empleado {codigo}", null, activo, cuenta, usuario, false, false, 0, null, null, null, null, null, false);

        public Task<IReadOnlyList<UsuarioSistema>> ListarAsync(FiltroUsuariosSistema filtro, CancellationToken cancellationToken = default)
        {
            UltimaLista = filtro;
            return Task.FromResult<IReadOnlyList<UsuarioSistema>>(usuarios.Values.ToArray());
        }

        public Task<UsuarioSistema?> ObtenerAsync(int codigo, CancellationToken cancellationToken = default) =>
            Task.FromResult(usuarios.GetValueOrDefault(codigo));

        public Task<bool> NombreEnUsoAsync(string usuario, int codigoExcluido, CancellationToken cancellationToken = default) =>
            Task.FromResult(NombresOcupados.Contains(usuario));

        public Task<ResultadoCuenta> CrearAsync(int codigo, string usuario, string hash, int actor, string? direccion,
            CancellationToken cancellationToken = default)
        {
            Creadas.Add((codigo, usuario, hash, actor));
            usuarios[codigo] = usuarios[codigo] with { TieneCuenta = true, Usuario = usuario, DebeCambiarClave = true };
            return Task.FromResult(ResultadoCuenta.Correcto);
        }

        public Task<ResultadoCuenta> RestablecerClaveAsync(int codigo, string hash, int actor, string? direccion,
            CancellationToken cancellationToken = default)
        {
            if (!usuarios[codigo].TieneCuenta) return Task.FromResult(ResultadoCuenta.NoExiste);
            UltimoHash = hash;
            Operaciones.Add($"restablecer:{codigo}");
            return Task.FromResult(ResultadoCuenta.Correcto);
        }

        public Task<ResultadoCuenta> CambiarBloqueoAsync(int codigo, bool bloquear, int actor, string? direccion,
            CancellationToken cancellationToken = default)
        {
            if (!usuarios[codigo].TieneCuenta) return Task.FromResult(ResultadoCuenta.NoExiste);
            Operaciones.Add($"{(bloquear ? "bloquear" : "desbloquear")}:{codigo}");
            return Task.FromResult(ResultadoCuenta.Correcto);
        }

        public Task<ResultadoCuenta> RevocarSesionesAsync(int codigo, int actor, string? direccion,
            CancellationToken cancellationToken = default)
        {
            if (!usuarios[codigo].TieneCuenta) return Task.FromResult(ResultadoCuenta.NoExiste);
            Operaciones.Add($"revocar:{codigo}");
            return Task.FromResult(ResultadoCuenta.Correcto);
        }

        public Task<PagedResult<EventoAutenticacion>> ListarAuditoriaAsync(FiltroAuditoriaAutenticacion filtro,
            CancellationToken cancellationToken = default)
        {
            UltimoFiltro = filtro;
            return Task.FromResult(new PagedResult<EventoAutenticacion>([], filtro.Page, filtro.PageSize, 0, 0));
        }
    }
}
