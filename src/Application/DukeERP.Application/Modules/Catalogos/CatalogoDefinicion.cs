namespace DukeERP.Application.Modules.Catalogos;

public enum TipoCampoCatalogo
{
    Entero,
    Numero,
    Texto
}

/// <summary>Campo adicional de un catálogo simple (además de código, descripción y nulo).</summary>
/// <param name="Nombre">Nombre del campo en el contrato HTTP (camelCase).</param>
/// <param name="Referencia">Clave de una referencia validada en SQL (por ejemplo <c>vendedor</c>).</param>
/// <param name="AdmiteNulo">La columna SQL acepta NULL; un valor vacío se guarda como NULL.</param>
/// <param name="BloqueadoConMovimientos">No puede cambiar cuando el registro ya fue usado en documentos.</param>
public sealed record CampoCatalogo(
    string Nombre,
    string Etiqueta,
    TipoCampoCatalogo Tipo,
    bool Requerido = false,
    decimal? Minimo = null,
    decimal? Maximo = null,
    int? Longitud = null,
    string? Referencia = null,
    bool AdmiteNulo = false,
    bool BloqueadoConMovimientos = false);

/// <summary>
/// Catálogo legacy de forma (código, descripción, nulo + campos). La correspondencia con tablas
/// y columnas SQL vive en Infrastructure; aquí solo están las reglas de negocio y el código legacy.
/// </summary>
public sealed record CatalogoDefinicion(
    string Clave,
    string Titulo,
    int CodigoLegacy,
    int LongitudDescripcion,
    IReadOnlyList<CampoCatalogo> Campos,
    IReadOnlyList<int> CodigosProtegidos);

public static class CatalogosDefinidos
{
    public const string ReferenciaVendedor = "vendedor";
    public const string ReferenciaCuentaContable = "cuenta-contable";
    public const string ReferenciaTasaItbisCxc = "tasa-itbis-cxc";

    // Programa 5 INVMANTIPOS → dbo.invdbftipos (duke). funtip: 1 entrada, 2 salida (confirmado por datos y AdjustmentService).
    // El tipo 1 (INVENTARIO INICIAL) lo usa el inventario inicial: se protege.
    public static CatalogoDefinicion TiposAjuste { get; } = new("tipos-ajuste", "Tipos de ajustes", 5, 50,
        [new("funcion", "Función (1 entrada, 2 salida)", TipoCampoCatalogo.Entero, Requerido: true, Minimo: 1, Maximo: 2,
            BloqueadoConMovimientos: true)],
        [1]);

    // Programa 40 cxcmancondiciones → Duke_Comun.dbo.cxcdbfcondiciones. candia = días de crédito.
    public static CatalogoDefinicion Condiciones { get; } = new("condiciones", "Condiciones de pago", 40, 50,
        [new("dias", "Días de crédito", TipoCampoCatalogo.Entero, Requerido: true, Minimo: 0, Maximo: 9999)],
        []);

    // Programa 41 cxcmanconceptos → dbo.cxcdbfconceptos (duke; la copia de Duke_Comun está vacía).
    // ItbCon: código de tasa en Duke_Comun.dbo.cxcdbftasa_itbis (inferido: SERVICIOS VARIOS=3=18%).
    public static CatalogoDefinicion ConceptosCxc { get; } = new("conceptos-cxc", "Conceptos de CxC", 41, 50,
        [new("tasaItbis", "Tasa de ITBIS", TipoCampoCatalogo.Entero, Minimo: 0, Maximo: 999,
            Referencia: ReferenciaTasaItbisCxc, AdmiteNulo: true)],
        []);

    // Programa 42 cxcmantipos → Duke_Comun.dbo.cxcdbftipos.
    public static CatalogoDefinicion TiposCliente { get; } = new("tipos-cliente", "Tipos de clientes", 42, 50, [], []);

    // Programa 43 cxcmanciudades → Duke_Comun.dbo.cxcdbfciudades.
    public static CatalogoDefinicion Ciudades { get; } = new("ciudades", "Ciudades", 43, 50, [], []);

    // Programa 44 cxcmanrutas → Duke_Comun.dbo.cxcdbfrutas. codven = vendedor (dbo.nomdbfempleados.CodEmp con venemp = 1).
    // diarut: día de visita (inferido; 0 = sin día).
    public static CatalogoDefinicion Rutas { get; } = new("rutas", "Rutas", 44, 50,
        [
            new("vendedor", "Vendedor", TipoCampoCatalogo.Entero, Requerido: true, Minimo: 1,
                Referencia: ReferenciaVendedor),
            new("dia", "Día de visita", TipoCampoCatalogo.Entero, Minimo: 0, Maximo: 7, AdmiteNulo: true)
        ],
        []);

    // Programa 65 cxpmantipos → dbo.cxpdbftipos (duke).
    public static CatalogoDefinicion TiposSuplidor { get; } = new("tipos-suplidor", "Tipos de suplidores", 65, 50, [], []);

    // Programa 18 invprocuentas → dbo.invdbfconfiguracioncuentas (duke). Cuentas de dbo.condbfcatalogo.
    public static CatalogoDefinicion CuentasInventario { get; } = new("cuentas-inventario",
        "Configuración de cuentas contables", 18, 150,
        [
            new("cuentaInventario", "Cuenta de inventario", TipoCampoCatalogo.Texto, Longitud: 25,
                Referencia: ReferenciaCuentaContable),
            new("cuentaCosto", "Cuenta de costo", TipoCampoCatalogo.Texto, Longitud: 25,
                Referencia: ReferenciaCuentaContable)
        ],
        []);

    // Programa 700 (EMPRESA) → Duke_Comun.dbo.invdbfsucursal, misma fuente que dbo.view_invdbfsucursal.
    public static CatalogoDefinicion Sucursales { get; } = new("sucursales", "Sucursales", 700, 150,
        [
            new("nombre", "Nombre comercial", TipoCampoCatalogo.Texto, Longitud: 100, AdmiteNulo: true),
            new("direccion", "Dirección", TipoCampoCatalogo.Texto, Longitud: 150, AdmiteNulo: true),
            new("telefono", "Teléfono", TipoCampoCatalogo.Texto, Longitud: 100, AdmiteNulo: true)
        ],
        []);

    public static IReadOnlyList<CatalogoDefinicion> Todos { get; } =
        [TiposAjuste, Condiciones, ConceptosCxc, TiposCliente, Ciudades, Rutas, TiposSuplidor, CuentasInventario, Sucursales];

    public static CatalogoDefinicion? Buscar(string clave) =>
        Todos.FirstOrDefault(item => string.Equals(item.Clave, clave, StringComparison.OrdinalIgnoreCase));
}
