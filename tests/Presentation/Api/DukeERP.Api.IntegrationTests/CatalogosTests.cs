using System.Net;
using System.Net.Http.Json;
using System.Reflection;
using System.Xml.Linq;
using DukeERP.Api.Controllers;
using DukeERP.Api.Modules.Platform;
using DukeERP.Api.Modules.Security;
using DukeERP.Application.Modules.Catalogos;
using DukeERP.Application.Modules.Common;
using DukeERP.Application.Modules.Users;
using DukeERP.Application.Modules.WhereHouse.Vehiculos;
using DukeERP.Domain.Common.Errors;
using DukeERP.Domain.Common.Results;
using DukeERP.Domain.Modules.Platform;
using DukeERP.Infrastructure.Modules.Catalogos;
using DukeERP.Infrastructure.Modules.Users;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace DukeERP.Api.IntegrationTests;

// Todas las pruebas usan dobles en memoria: ninguna abre conexión SQL.
public sealed class CatalogosTests
{
    private static readonly string[] Banderas = ["Perusu", "Percre", "Permod", "Percan", "Perimp"];

    [Fact]
    public void CadaCatalogoTieneMapeoSqlCompletoYMaestrosCompartidosCalificados()
    {
        foreach (var definicion in CatalogosDefinidos.Todos)
        {
            var mapeo = CatalogoMapeos.Obtener(definicion);
            Assert.All(definicion.Campos, campo => Assert.True(mapeo.Columnas.ContainsKey(campo.Nombre), $"{definicion.Clave}.{campo.Nombre}"));
            Assert.Equal(definicion.Campos.Count, mapeo.Columnas.Count);
            Assert.All(definicion.Campos.Where(campo => campo.Referencia is not null), campo =>
            {
                Assert.True(CatalogoMapeos.Referencias.ContainsKey(campo.Referencia!));
                Assert.True(CatalogoMapeos.ListadosReferencia.ContainsKey(campo.Referencia!));
            });
        }
        foreach (var clave in new[] { "condiciones", "tipos-cliente", "ciudades", "rutas", "sucursales" })
        {
            Assert.StartsWith("Duke_Comun.dbo.", CatalogoMapeos.Todos[clave].Tabla, StringComparison.Ordinal);
        }
        foreach (var clave in new[] { "tipos-ajuste", "conceptos-cxc", "tipos-suplidor", "cuentas-inventario" })
        {
            Assert.StartsWith("dbo.", CatalogoMapeos.Todos[clave].Tabla, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void CadaCatalogoExponeCuatroAccionesConSuCodigoLegacy()
    {
        var acciones = typeof(CatalogsController).GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .Select(method => (Method: method, Access: method.GetCustomAttribute<RequireAccessAttribute>(),
                Route: method.GetCustomAttributes<Microsoft.AspNetCore.Mvc.Routing.HttpMethodAttribute>().Single()))
            .ToArray();
        Assert.All(acciones, accion => Assert.NotNull(accion.Access));
        foreach (var definicion in CatalogosDefinidos.Todos)
        {
            var propias = acciones.Where(item => item.Route.Template!.Split('/')[0] == definicion.Clave).ToArray();
            Assert.Equal(4, propias.Length);
            Assert.All(propias, item => Assert.Equal(definicion.CodigoLegacy, item.Access!.Code));
            Assert.Equal(
                new[] { Capability.Consultar, Capability.Crear, Capability.Modificar, Capability.Cancelar }.Order(),
                propias.Select(item => item.Access!.Capability).Order());
        }
    }

    [Theory]
    [InlineData("aceites", 121)]
    [InlineData("filtros-aire", 122)]
    [InlineData("filtros-aceite", 123)]
    public void MantenimientoVehiculoUsaElCodigoDeCadaPantalla(string segmento, int codigo)
    {
        var acciones = typeof(MantenimientoVehiculoController).GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .Where(method => method.GetCustomAttributes<Microsoft.AspNetCore.Mvc.Routing.HttpMethodAttribute>()
                .Single().Template!.Split('/')[0] == segmento)
            .ToArray();
        Assert.Equal(6, acciones.Length);
        Assert.All(acciones, method => Assert.Equal(codigo, method.GetCustomAttribute<RequireAccessAttribute>()!.Code));
    }

    [Fact]
    public void ControladoresDesbloqueadosNoConservanCodigoMenosUno()
    {
        foreach (var controller in new[] { typeof(MantenimientoVehiculoController), typeof(PlatformController),
            typeof(CatalogsController), typeof(UtilitiesController), typeof(GeneralConfigurationController),
            typeof(UserPermissionsController), typeof(ProductComponentsController) })
        {
            Assert.All(controller.GetMethods().Select(method => method.GetCustomAttribute<RequireAccessAttribute>())
                .Where(attribute => attribute is not null), attribute => Assert.True(attribute!.Code >= 0, controller.Name));
        }
        var cxp = typeof(CxpController).GetMethods();
        Assert.All(cxp.Where(method => method.Name.Contains("Gastos", StringComparison.Ordinal)),
            method => Assert.Equal(66, method.GetCustomAttribute<RequireAccessAttribute>()!.Code));
        Assert.All(cxp.Where(method => method.Name.Contains("Conceptos", StringComparison.Ordinal)),
            method => Assert.Equal(67, method.GetCustomAttribute<RequireAccessAttribute>()!.Code));
        Assert.Equal(17, typeof(PlatformController).GetMethod("Audit")!.GetCustomAttribute<RequireAccessAttribute>()!.Code);
        Assert.Equal(17, typeof(PlatformController).GetMethod("Messages")!.GetCustomAttribute<RequireAccessAttribute>()!.Code);
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(2, false)]
    [InlineData(3, true)]
    [InlineData(29, true)]
    [InlineData(6, false)]
    public void CategoriaDeFiltroDeAireSeDeduceDelDepartamento(int departamento, bool esAireOAceite)
    {
        var categoria = MantenimientoVehiculoCategorias.DesdeDepartamento(departamento);
        Assert.Equal(esAireOAceite, categoria is MantenimientoVehiculoCategorias.Aceite or MantenimientoVehiculoCategorias.FiltroAire);
    }

    [Fact]
    public void ValidacionDeCatalogoNormalizaYRechazaValoresIncorrectos()
    {
        var ruta = CatalogoService.Validar(CatalogosDefinidos.Rutas, new("  RUTA NORTE ", null,
            new Dictionary<string, object?> { ["vendedor"] = 5m, ["dia"] = null }));
        Assert.True(ruta.IsSuccess);
        Assert.Equal("RUTA NORTE", ruta.Value!.Descripcion);
        Assert.Equal(5, ruta.Value.Campos["vendedor"]);
        Assert.Null(ruta.Value.Campos["dia"]);

        Assert.Equal("Catalogo.CampoRequerido", CatalogoService.Validar(CatalogosDefinidos.Rutas,
            new("RUTA", null, new Dictionary<string, object?>())).Error.Code);
        Assert.Equal("Catalogo.CampoInvalido", CatalogoService.Validar(CatalogosDefinidos.Rutas,
            new("RUTA", null, new Dictionary<string, object?> { ["vendedor"] = 5m, ["dia"] = 8m })).Error.Code);
        Assert.Equal("Catalogo.CampoInvalido", CatalogoService.Validar(CatalogosDefinidos.TiposAjuste,
            new("AJUSTE", null, new Dictionary<string, object?> { ["funcion"] = 1.5m })).Error.Code);
        Assert.Equal("Catalogo.CampoDesconocido", CatalogoService.Validar(CatalogosDefinidos.Ciudades,
            new("SANTIAGO", null, new Dictionary<string, object?> { ["pais"] = "DO" })).Error.Code);
        Assert.Equal("Catalogo.DescripcionLarga", CatalogoService.Validar(CatalogosDefinidos.Ciudades,
            new(new string('X', 51), null, null)).Error.Code);
        Assert.Equal("Catalogo.DescripcionRequerida", CatalogoService.Validar(CatalogosDefinidos.Ciudades,
            new("   ", null, null)).Error.Code);

        var cuentas = CatalogoService.Validar(CatalogosDefinidos.CuentasInventario, new("REPUESTOS", null,
            new Dictionary<string, object?> { ["cuentaInventario"] = " 1-1-03 ", ["cuentaCosto"] = null }));
        Assert.Equal("1-1-03", cuentas.Value!.Campos["cuentaInventario"]);
        Assert.Equal(string.Empty, cuentas.Value.Campos["cuentaCosto"]);
        var sucursal = CatalogoService.Validar(CatalogosDefinidos.Sucursales, new("NORTE", null,
            new Dictionary<string, object?> { ["telefono"] = "  " }));
        Assert.Null(sucursal.Value!.Campos["telefono"]);
    }

    [Fact]
    public async Task CodigosProtegidosYEstadoInvalidoNoLleganAlStore()
    {
        var store = new MemoryCatalogoStore();
        var service = new CatalogoService(store);
        var protegido = await service.ActualizarAsync(CatalogosDefinidos.TiposAjuste, 1,
            new("INVENTARIO INICIAL", 0, new Dictionary<string, object?> { ["funcion"] = 1m }));
        Assert.Equal("Catalogo.Protegido", protegido.Error.Code);
        Assert.Equal("Catalogo.Protegido", (await service.AnularAsync(CatalogosDefinidos.TiposAjuste, 1)).Error.Code);
        Assert.Equal("Catalogo.EstadoInvalido", (await service.ActualizarAsync(CatalogosDefinidos.Ciudades, 3,
            new("SANTIAGO", 2, null))).Error.Code);
        Assert.Equal(0, store.Writes);
    }

    [Fact]
    public void MapeoDeFilaConvierteTiposYRecortaTexto()
    {
        var item = SqlCatalogoStore.Mapear(CatalogosDefinidos.Rutas, new Dictionary<string, object?>
        {
            ["Codigo"] = 3, ["Descripcion"] = "RUTA 03   ", ["Nulo"] = 0, ["c_vendedor"] = 5, ["c_dia"] = DBNull.Value
        });
        Assert.Equal(3, item.Codigo);
        Assert.Equal("RUTA 03", item.Descripcion);
        Assert.Equal(5, item.Campos["vendedor"]);
        Assert.Null(item.Campos["dia"]);
    }

    [Fact]
    public async Task ConfiguracionValidaPorTipoOcultaSecretosYConstruyeXmlCompleto()
    {
        var store = new MemoryConfiguracionStore();
        var service = new ConfiguracionService(store);
        var items = await service.ListarAsync(null, null);
        Assert.DoesNotContain(items, item => item.Numero == 900);
        var secreto = Assert.Single(items, item => item.Numero == 5);
        Assert.True(secreto.Secreto);
        Assert.Null(secreto.Valor2);
        Assert.Equal(["CREDITO FISCAL", "CONSUMIDOR FINAL"], Assert.Single(items, item => item.Numero == 8).Opciones);

        Assert.Equal("Configuracion.ValorInvalido", (await service.GuardarAsync([new(2, 3m, null, null)])).Error.Code);
        Assert.Equal("Configuracion.ValorInvalido", (await service.GuardarAsync([new(8, 3m, null, null)])).Error.Code);
        Assert.Equal("Configuracion.NoEditable", (await service.GuardarAsync([new(900, 1m, null, null)])).Error.Code);
        Assert.Equal("Configuracion.Duplicado", (await service.GuardarAsync([new(2, 1m, null, null), new(2, 0m, null, null)])).Error.Code);
        Assert.Null(store.Saved);

        Assert.True((await service.GuardarAsync([new(2, 1m, null, null), new(5, null, null, null), new(8, 2m, null, null)])).IsSuccess);
        var detalles = store.Saved!.Element("Detallelist")!.Elements("Detalle").ToArray();
        Assert.Equal(3, detalles.Length);
        Assert.Equal("1.00", detalles[0].Element("Valor1")!.Value);
        Assert.Equal("ORIGINAL", detalles[0].Element("Valor2")!.Value);
        Assert.Equal("2020-01-02T00:00:00", detalles[0].Element("Valor3")!.Value);
        Assert.Equal("secreto-actual", detalles[1].Element("Valor2")!.Value);
        Assert.Equal("2.00", detalles[2].Element("Valor1")!.Value);
    }

    [Fact]
    public async Task FechaYTasaActualizaLasOpcionesNueveYDiez()
    {
        var store = new MemoryConfiguracionStore();
        var service = new ConfiguracionService(store);
        Assert.Equal("Configuracion.ValorInvalido", (await service.GuardarFechaTasaAsync(new DateTime(2026, 11, 5), 0m)).Error.Code);
        Assert.True((await service.GuardarFechaTasaAsync(new DateTime(2026, 11, 5, 15, 30, 0), 60.4256m)).IsSuccess);
        var detalles = store.Saved!.Descendants("Detalle").ToArray();
        Assert.Equal(["9", "10"], detalles.Select(item => item.Element("Numero")!.Value));
        Assert.Equal("2026-11-05T00:00:00", detalles[0].Element("Valor3")!.Value);
        Assert.Equal("60.43", detalles[1].Element("Valor1")!.Value);
    }

    [Fact]
    public async Task PermisosConstruyenMatrizCompletaConOtrosPermisosYProtegenAutoBloqueo()
    {
        var store = new MemoryPermisosStore();
        var service = new PermisosUsuarioService(store);
        var actual = await service.ObtenerAsync(7);
        Assert.True(actual.IsSuccess);
        var duplicado = Assert.Single(actual.Value!.Programas, item => item.Codigo == 5);
        Assert.True(duplicado.Consultar);
        Assert.False(duplicado.Crear); // filas repetidas: solo se concede si todas lo conceden.

        // Programa 1 cambia, 6 no tenía fila; el permiso adicional 2 no estaba asignado al usuario.
        var result = await service.GuardarAsync(7, 99,
            [new(1, true, true, false, false, true), new(6, true, false, false, false, false)], [new(2, true)]);
        Assert.True(result.IsSuccess);
        var detalles = store.Saved!.Elements("Detalle").ToArray();
        Assert.Equal("7", store.Saved.Element("Codusu")!.Value);
        Assert.Equal(4 + 1 + 2, detalles.Length); // filas actuales (con duplicado) + nueva + otros
        var producto = detalles.Single(item => item.Element("Numreg")!.Value == "1" && item.Element("Tipreg")!.Value != "5");
        Assert.Equal(["1", "1", "0", "0", "1"], Banderas.Select(name => producto.Element(name)!.Value));
        Assert.Equal(50, detalles.Single(item => item.Element("Numreg")!.Value == "16").Element("Desreg")!.Value.Length);
        var duplicados = detalles.Where(item => item.Element("Numreg")!.Value == "5" && item.Element("Tipreg")!.Value != "5").ToArray();
        Assert.Equal(["TIPOS DE AJUSTES", "AJUSTES ANTERIOR"], duplicados.Select(item => item.Element("Desreg")!.Value));
        Assert.Equal(["1", "0"], duplicados.Select(item => item.Element("Percod")!.Value));
        Assert.Equal(["1", "0"], duplicados.Select(item => item.Element("Percre")!.Value)); // sin cambio: se conservan tal cual
        Assert.Equal("1", detalles.Single(item => item.Element("Numreg")!.Value == "6").Element("Perusu")!.Value);
        var otros = detalles.Where(item => item.Element("Tipreg")!.Value == "5").ToArray();
        Assert.Equal(["1", "2"], otros.Select(item => item.Element("Numreg")!.Value));
        Assert.Equal(["0", "1"], otros.Select(item => item.Element("Perusu")!.Value));

        store.Saved = null;
        Assert.Equal("Permisos.AutoBloqueo", (await service.GuardarAsync(7, 7, [new(16, true, false, false, false, false)], [])).Error.Code);
        Assert.Equal("Permisos.ProgramaInexistente", (await service.GuardarAsync(7, 99, [new(999, true, false, false, false, false)], [])).Error.Code);
        Assert.Equal("Permisos.UsuarioNoEncontrado", (await service.GuardarAsync(8, 99, [], [])).Error.Code);
        store.OtrosCatalogo.Clear();
        store.OtrosUsuario.Clear();
        Assert.Equal("Permisos.SinOtrosPermisos", (await service.GuardarAsync(7, 99, [], [])).Error.Code);
        Assert.Null(store.Saved);
    }

    [Theory]
    [InlineData(100, TipoAjustePrecio.Porcentaje, 10, 110)]
    [InlineData(99.99, TipoAjustePrecio.Porcentaje, 7.5, 107.49)]
    [InlineData(10.005, TipoAjustePrecio.Porcentaje, 0, 10.01)]
    [InlineData(100, TipoAjustePrecio.Monto, -25.5, 74.5)]
    public void CalculoDePrecioRedondeaADosDecimales(decimal precio, TipoAjustePrecio tipo, decimal valor, decimal esperado) =>
        Assert.Equal(esperado, CambioPrecioService.Calcular(precio, tipo, valor));

    [Fact]
    public async Task CambioDePrecioValidaFiltroLimitesYNegativos()
    {
        var store = new MemoryPreciosStore();
        var service = new CambioPrecioService(store);
        var sinFiltro = await service.PrevisualizarAsync(new(new(null, null, null, null), true, false, false, TipoAjustePrecio.Porcentaje, 5));
        Assert.Equal("CambioPrecio.SinFiltro", sinFiltro.Error.Code);
        var sinCampos = await service.PrevisualizarAsync(new(new(1, null, null, null), false, false, false, TipoAjustePrecio.Porcentaje, 5));
        Assert.Equal("CambioPrecio.SinCampos", sinCampos.Error.Code);
        var negativo = await service.PrevisualizarAsync(new(new(1, null, null, null), true, false, false, TipoAjustePrecio.Monto, -500));
        Assert.Equal("CambioPrecio.PrecioNegativo", negativo.Error.Code);

        var vista = await service.PrevisualizarAsync(new(new(1, null, null, null), true, false, true, TipoAjustePrecio.Porcentaje, 10));
        Assert.True(vista.IsSuccess);
        Assert.Equal(2, vista.Value!.Total);
        Assert.Equal(1, vista.Value.BajoCosto);
        Assert.Equal(110m, vista.Value.Muestra[0].Nuevo.PrecioContado);
        Assert.Equal(90m, vista.Value.Muestra[0].Nuevo.PrecioCredito);
        Assert.Empty(store.Applied);

        Assert.True((await service.AplicarAsync(new(new(1, null, null, null), true, false, true, TipoAjustePrecio.Porcentaje, 10))).IsSuccess);
        Assert.Equal(2, store.Applied.Count);

        store.Productos.AddRange(Enumerable.Range(10, CambioPrecioErrors.MaximoProductos).Select(Producto));
        var demasiados = await service.PrevisualizarAsync(new(new(1, null, null, null), true, false, false, TipoAjustePrecio.Monto, 1));
        Assert.Equal("CambioPrecio.DemasiadosProductos", demasiados.Error.Code);
    }

    [Fact]
    public void TasasDeItbisNoSePuedenSolapar()
    {
        TasaItbisPeriodo[] existentes =
        [
            new(1, new DateTime(1950, 1, 1), new DateTime(2012, 12, 31), 16, 0),
            new(2, new DateTime(2013, 1, 1), new DateTime(9999, 12, 31), 18, 8)
        ];
        Assert.Equal("TasaItbis.Solapado", TasaItbisService.Validar(null,
            new(new DateTime(2026, 1, 1), new DateTime(2026, 12, 31), 18, 16), existentes)!.Code);
        Assert.Null(TasaItbisService.Validar(2, new(new DateTime(2013, 1, 1), new DateTime(2026, 12, 31), 18, 16), existentes));
        Assert.Null(TasaItbisService.Validar(null, new(new DateTime(2027, 1, 1), new DateTime(9999, 12, 31), 18, 16),
            [existentes[0], existentes[1] with { Hasta = new DateTime(2026, 12, 31) }]));
        Assert.Equal("TasaItbis.RangoInvalido", TasaItbisService.Validar(null,
            new(new DateTime(2027, 1, 2), new DateTime(2027, 1, 1), 18, 16), [])!.Code);
        Assert.Equal("TasaItbis.TasaInvalida", TasaItbisService.Validar(null,
            new(new DateTime(2027, 1, 1), new DateTime(2027, 1, 1), 118, 16), [])!.Code);
    }

    [Fact]
    public async Task ComponentesValidanCantidadYAutorreferenciaAntesDelStore()
    {
        var service = new ComponenteService(new MemoryComponenteStore());
        Assert.Equal("Componente.MismoProducto", (await service.GuardarAsync(5, 5, 1, true)).Error.Code);
        Assert.Equal("Componente.CantidadInvalida", (await service.GuardarAsync(5, 6, 0, true)).Error.Code);
        Assert.True((await service.GuardarAsync(5, 6, 2.555m, true)).IsSuccess);
        Assert.Equal(2.56m, (await service.GuardarAsync(5, 6, 2.555m, true)).Value!.Cantidad);
    }

    [Fact]
    public void EmpresaValidaRncYCorreo()
    {
        static EmpresaDatos Datos(string rnc, string correo) => new("DUKE SRL", "C/ 1", "809", correo, rnc, null, null, null, null, null, null);
        Assert.True(EmpresaService.Validar(Datos("101-01010-1", "info@duke.do")).IsSuccess);
        Assert.True(EmpresaService.Validar(Datos("00100000001", "")).IsSuccess);
        Assert.False(EmpresaService.Validar(Datos("1234", "info@duke.do")).IsSuccess);
        Assert.False(EmpresaService.Validar(Datos("101010101", "no-es-correo")).IsSuccess);
        Assert.False(EmpresaService.Validar(new("", "", "", "", "", null, null, null, null, null, null)).IsSuccess);
    }

    [Fact]
    public async Task HttpAplicaConsultaCreacionYPermisoPorCatalogo()
    {
        using var factory = new CatalogosFactory();
        using var client = factory.CreateClient();
        await LoginAsync(client);

        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/catalogos/ciudades")).StatusCode);
        factory.Repository.Permissions = [new AccessGrant(43, "CIUDADES", true, false, false, false, false)];
        var lista = await client.GetAsync("/api/catalogos/ciudades?search=SANTIAGO");
        Assert.Equal(HttpStatusCode.OK, lista.StatusCode);
        Assert.Equal("SANTIAGO", factory.Catalogos.LastFilter!.Search);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/catalogos/rutas")).StatusCode);

        var crear = new { descripcion = "LA VEGA", campos = new Dictionary<string, object?>() };
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync("/api/catalogos/ciudades", crear)).StatusCode);
        Assert.Equal(0, factory.Catalogos.Writes);
        factory.Repository.Permissions = [new AccessGrant(43, "CIUDADES", true, true, false, false, false)];
        var creado = await client.PostAsJsonAsync("/api/catalogos/ciudades", crear);
        Assert.True(creado.StatusCode == HttpStatusCode.Created, await creado.Content.ReadAsStringAsync());
        Assert.Equal(1, factory.Catalogos.Writes);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.DeleteAsync("/api/catalogos/ciudades/3")).StatusCode);

        var invalido = await client.PostAsJsonAsync("/api/catalogos/ciudades", new { descripcion = "X", campos = new { pais = true } });
        Assert.Equal(HttpStatusCode.BadRequest, invalido.StatusCode);
    }

    [Fact]
    public async Task HttpMantenimientoVehiculoRechazaDepartamentoDeOtraPantalla()
    {
        using var factory = new CatalogosFactory();
        using var client = factory.CreateClient();
        await LoginAsync(client);
        factory.Repository.Permissions = [new AccessGrant(121, "Aceites", true, true, true, true, false)];
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/vehiculos/mantenimientos/aceites")).StatusCode);
        Assert.Equal("aceite", factory.Mantenimientos.LastCategory);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/vehiculos/mantenimientos/filtros-aire")).StatusCode);
        var filtro = new { codMod = 1, anio = 2020, anioFin = 2024, codPro = 10, canPro = 1, codDep = 3 };
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/vehiculos/mantenimientos/aceites", filtro)).StatusCode);
        Assert.Equal(0, factory.Mantenimientos.Writes);
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/vehiculos/mantenimientos/aceites", filtro with { codDep = 1 })).StatusCode);
        Assert.Equal(1, factory.Mantenimientos.Writes);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.DeleteAsync("/api/vehiculos/mantenimientos/aceites/1/2020/2024/10/2")).StatusCode);
    }

    [Fact]
    public async Task HttpPermisosUsanElActorDeLaSesion()
    {
        using var factory = new CatalogosFactory();
        using var client = factory.CreateClient();
        await LoginAsync(client);
        factory.Repository.Permissions = [new AccessGrant(16, "PERMISOS", true, false, true, false, false)];
        var propio = await client.PutAsJsonAsync("/api/permisos-usuarios/5", new
        {
            programas = new[] { new { codigo = 16, consultar = false, crear = false, modificar = false, cancelar = false, imprimir = false } },
            otros = Array.Empty<object>()
        });
        Assert.Equal(HttpStatusCode.Conflict, propio.StatusCode);
        Assert.Contains("Permisos.AutoBloqueo", await propio.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        Assert.Null(factory.Permisos.Saved);
        Assert.Equal(HttpStatusCode.OK, (await client.PutAsJsonAsync("/api/permisos-usuarios/7", new
        {
            programas = new[] { new { codigo = 1, consultar = true, crear = false, modificar = false, cancelar = false, imprimir = false } },
            otros = Array.Empty<object>()
        })).StatusCode);
        Assert.NotNull(factory.Permisos.Saved);
    }

    private static ProductoPrecio Producto(int codigo) =>
        new(codigo, $"PRODUCTO {codigo}", null, 1, "ACEITES", 1, "MARCA", 95, 100, 90, 80);

    private static async Task LoginAsync(HttpClient client)
    {
        await CsrfAsync(client);
        var response = await client.PostAsJsonAsync("/api/users/login", new { username = "operator", password = "current password" });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        // El token antifalsificación queda ligado a la identidad: se renueva tras iniciar sesión.
        await CsrfAsync(client);
    }

    private static async Task CsrfAsync(HttpClient client)
    {
        var token = await client.GetFromJsonAsync<CsrfResponse>("/api/users/csrf");
        client.DefaultRequestHeaders.Remove("X-Duke-CSRF");
        client.DefaultRequestHeaders.Add("X-Duke-CSRF", token!.Token);
    }

    private sealed record CsrfResponse(string Token);

    private sealed class CatalogosFactory : WebApplicationFactory<Program>
    {
        public MemoryAuthRepository Repository { get; } = new();
        public MemoryCatalogoStore Catalogos { get; } = new();
        public MemoryMantenimientos Mantenimientos { get; } = new();
        public MemoryPermisosStore Permisos { get; } = new();

        protected override void ConfigureWebHost(Microsoft.AspNetCore.Hosting.IWebHostBuilder builder) =>
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<IAuthenticationRepository>();
                services.AddSingleton<IAuthenticationRepository>(Repository);
                services.RemoveAll<ICatalogoStore>();
                services.AddSingleton<ICatalogoStore>(Catalogos);
                services.RemoveAll<IMantenimientoVehiculoQueries>();
                services.AddSingleton<IMantenimientoVehiculoQueries>(Mantenimientos);
                services.RemoveAll<IPermisosUsuarioStore>();
                services.AddSingleton<IPermisosUsuarioStore>(Permisos);
            });
    }

    private sealed class MemoryAuthRepository : IAuthenticationRepository
    {
        public AuthenticationAccount Account { get; } = new()
        {
            EmployeeCode = 5, Username = "operator", DisplayName = "Operator",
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

    private sealed class MemoryCatalogoStore : ICatalogoStore
    {
        public int Writes { get; private set; }
        public CatalogoFiltro? LastFilter { get; private set; }

        public Task<PagedResult<CatalogoItem>> ListarAsync(CatalogoDefinicion definicion, CatalogoFiltro filtro,
            CancellationToken cancellationToken = default)
        {
            LastFilter = filtro;
            return Task.FromResult(new PagedResult<CatalogoItem>([new(1, "SANTIAGO", 0, new Dictionary<string, object?>())], 1, 20, 1, 1));
        }

        public Task<Result<CatalogoItem>> CrearAsync(CatalogoDefinicion definicion, CatalogoValores valores,
            CancellationToken cancellationToken = default)
        {
            Writes++;
            return Task.FromResult(Result<CatalogoItem>.Success(new(32, valores.Descripcion, 0, valores.Campos)));
        }

        public Task<Result<CatalogoItem>> ActualizarAsync(CatalogoDefinicion definicion, int codigo, CatalogoValores valores,
            int nulo, CancellationToken cancellationToken = default)
        {
            Writes++;
            return Task.FromResult(Result<CatalogoItem>.Success(new(codigo, valores.Descripcion, nulo, valores.Campos)));
        }

        public Task<Result> AnularAsync(CatalogoDefinicion definicion, int codigo, CancellationToken cancellationToken = default)
        {
            Writes++;
            return Task.FromResult(Result.Success());
        }

        public Task<IReadOnlyList<OpcionReferencia>> ListarReferenciaAsync(string referencia, string? search,
            CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<OpcionReferencia>>([]);
    }

    private sealed class MemoryMantenimientos : IMantenimientoVehiculoQueries
    {
        public string? LastCategory { get; private set; }
        public int Writes { get; private set; }
        private static MantenimientoVehiculoDto Item => new() { CodMod = 1, AnoVeh = 2020, AnoFin = 2024, CodPro = 10, CanPro = 1, CodDep = 1 };

        public Task<IReadOnlyList<ProductoVehiculoDto>> GetProductsAsync(string category, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<ProductoVehiculoDto>>([]);

        public Task<PagedResult<MantenimientoVehiculoDto>> GetAllAsync(string category, string? search, int? modelId, int? year,
            int page, int pageSize, CancellationToken cancellationToken = default)
        {
            LastCategory = category;
            return Task.FromResult(new PagedResult<MantenimientoVehiculoDto>([], page, pageSize, 0, 0));
        }

        public Task<MantenimientoVehiculoDto?> GetByIdAsync(MantenimientoVehiculoKey key, CancellationToken cancellationToken = default) =>
            Task.FromResult<MantenimientoVehiculoDto?>(Item);

        public Task<Result<MantenimientoVehiculoDto>> CreateAsync(MantenimientoVehiculoInput input, CancellationToken cancellationToken = default)
        {
            Writes++;
            return Task.FromResult(Result<MantenimientoVehiculoDto>.Success(Item));
        }

        public Task<Result<MantenimientoVehiculoDto>> UpdateAsync(MantenimientoVehiculoKey key, MantenimientoVehiculoInput input,
            CancellationToken cancellationToken = default)
        {
            Writes++;
            return Task.FromResult(Result<MantenimientoVehiculoDto>.Success(Item));
        }

        public Task<Result> DeleteAsync(MantenimientoVehiculoKey key, CancellationToken cancellationToken = default)
        {
            Writes++;
            return Task.FromResult(Result.Success());
        }
    }

    private sealed class MemoryConfiguracionStore : IConfiguracionStore
    {
        private static readonly DateTime Fecha = new(2020, 1, 2);
        public XElement? Saved { get; private set; }

        public Task<IReadOnlyList<ConfiguracionRegistro>> ListarAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<ConfiguracionRegistro>>(
            [
                new(2, "Itbis Incluido En Precios", "BOLEAN", 1, 1, 0, "ORIGINAL", Fecha, null),
                new(5, "CLAVE PARA EL COSTO", "CHARACTER", 1, 1, 0, "secreto-actual", Fecha, null),
                new(8, "Tipo Ncf Predeterminado", "INTEGER", 1, 1, 1, "", Fecha, "CREDITO FISCAL,CONSUMIDOR FINAL"),
                new(9, "FECHA DE PROCESOS", "DATE", 1, 1, 0, "", Fecha, null),
                new(10, "TASA DOLLAR", "NUMERIC", 1, 1, 58, "", Fecha, null),
                new(900, "OCULTA", "BOLEAN", 1, 0, 0, "", Fecha, null)
            ]);

        public Task<Result> GuardarAsync(XElement detalle, CancellationToken cancellationToken = default)
        {
            Saved = detalle;
            return Task.FromResult(Result.Success());
        }

        public Task<IReadOnlyList<TasaDolarHistorial>> ListarTasasDolarAsync(int maximo, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<TasaDolarHistorial>>([]);
    }

    private sealed class MemoryPermisosStore : IPermisosUsuarioStore
    {
        public List<ProgramaLegacy> Programas { get; } =
        [
            new(1, "PRODUCTOS", "invarc", 1, 1, 1),
            new(5, "TIPOS DE AJUSTES", "invarc", 1, 1, 5),
            new(6, "COMPONENTES POR PRODUCTO", "invarc", 1, 1, 6),
            new(16, new string('P', 60), "invpro", 2, 1, 11)
        ];
        public List<OtroPermisoRegistro> OtrosCatalogo { get; } = [new(1, "Modificar precios en ventas", 0), new(2, "Vender con precios en cero", 0)];
        public List<OtroPermisoRegistro> OtrosUsuario { get; } = [new(1, "Modificar precios en ventas", 0)];
        public XElement? Saved { get; set; }

        public Task<IReadOnlyList<UsuarioPermisos>> ListarUsuariosAsync(string? search, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<UsuarioPermisos>>([new(5, "Operador", "operator", true), new(7, "Cajero", "caja", true)]);

        public Task<UsuarioPermisos?> ObtenerUsuarioAsync(int codigo, CancellationToken cancellationToken = default) =>
            Task.FromResult<UsuarioPermisos?>(codigo is 5 or 7 ? new(codigo, "Usuario", "u", true) : null);

        public Task<IReadOnlyList<ProgramaLegacy>> ListarProgramasAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<ProgramaLegacy>>(Programas);

        public Task<IReadOnlyList<PermisoRegistro>> ListarPermisosAsync(int usuario, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<PermisoRegistro>>(
            [
                new(1, "PRODUCTOS", true, false, false, false, false, 0),
                new(5, "TIPOS DE AJUSTES", true, true, false, false, false, 1),
                new(5, "AJUSTES ANTERIOR", true, false, false, false, false, 0),
                new(16, new string('P', 60), true, false, true, false, false, 0)
            ]);

        public Task<IReadOnlyList<OtroPermisoRegistro>> ListarOtrosPermisosAsync(int usuario, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<OtroPermisoRegistro>>(OtrosUsuario.ToArray());

        public Task<IReadOnlyList<OtroPermisoRegistro>> ListarCatalogoOtrosPermisosAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<OtroPermisoRegistro>>(OtrosCatalogo.ToArray());

        public Task<Result> GuardarAsync(int usuario, XElement detalle, CancellationToken cancellationToken = default)
        {
            Saved = detalle;
            return Task.FromResult(Result.Success());
        }
    }

    private sealed class MemoryPreciosStore : ICambioPrecioStore
    {
        public List<ProductoPrecio> Productos { get; } = [Producto(1), Producto(2) with { PrecioContado = 200, PrecioCredito = 200, PrecioEspecial = 200 }];
        public List<NuevoPrecio> Applied { get; } = [];

        public Task<PagedResult<ProductoPrecio>> ListarAsync(FiltroPrecios filtro, int page, int pageSize,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new PagedResult<ProductoPrecio>(Productos, page, pageSize, Productos.Count, 1));

        public Task<IReadOnlyList<ProductoPrecio>> SeleccionarAsync(FiltroPrecios filtro, int maximo,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<ProductoPrecio>>(Productos.Take(maximo + 1).ToArray());

        public Task<Result<int>> AplicarAsync(IReadOnlyList<NuevoPrecio> cambios, CancellationToken cancellationToken = default)
        {
            Applied.AddRange(cambios);
            return Task.FromResult(Result<int>.Success(cambios.Count));
        }

        public Task<IReadOnlyList<OpcionReferencia>> ListarDepartamentosAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<OpcionReferencia>>([]);

        public Task<IReadOnlyList<OpcionReferencia>> ListarMarcasAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<OpcionReferencia>>([]);
    }

    private sealed class MemoryComponenteStore : IComponenteStore
    {
        public Task<IReadOnlyList<ComponenteProducto>> ListarAsync(int producto, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<ComponenteProducto>>([]);

        public Task<IReadOnlyList<OpcionReferencia>> BuscarProductosAsync(string? search, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<OpcionReferencia>>([]);

        public Task<Result<ComponenteProducto>> GuardarAsync(int producto, int componente, decimal cantidad, bool crear,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Result<ComponenteProducto>.Success(new(producto, componente, null, null, cantidad)));

        public Task<Result> EliminarAsync(int producto, int componente, CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success());
    }
}
