using DukeERP.Application.Modules.Catalogos;

namespace DukeERP.Infrastructure.Modules.Catalogos;

/// <summary>
/// Correspondencia SQL de cada catálogo. Los identificadores son constantes de código (nunca entrada
/// del usuario). Los maestros compartidos se califican siempre con Duke_Comun.dbo.
/// </summary>
public sealed record MapeoCatalogoSql(string Tabla, string ColumnaCodigo, string ColumnaDescripcion,
    string ColumnaNulo, IReadOnlyDictionary<string, string> Columnas, string? ConsultaMovimientos = null);

public static class CatalogoMapeos
{
    public static IReadOnlyDictionary<string, MapeoCatalogoSql> Todos { get; } =
        new Dictionary<string, MapeoCatalogoSql>(StringComparer.OrdinalIgnoreCase)
        {
            [CatalogosDefinidos.TiposAjuste.Clave] = new("dbo.invdbftipos", "codtip", "destip", "nulo",
                new Dictionary<string, string> { ["funcion"] = "funtip" },
                "SELECT CASE WHEN EXISTS (SELECT 1 FROM dbo.invdbfajustes WHERE codaju = @Codigo) THEN 1 ELSE 0 END;"),
            [CatalogosDefinidos.Condiciones.Clave] = new("Duke_Comun.dbo.cxcdbfcondiciones", "CodCon", "descon", "nulo",
                new Dictionary<string, string> { ["dias"] = "candia" }),
            [CatalogosDefinidos.ConceptosCxc.Clave] = new("dbo.cxcdbfconceptos", "codcon", "descon", "nulo",
                new Dictionary<string, string> { ["tasaItbis"] = "ItbCon" }),
            [CatalogosDefinidos.TiposCliente.Clave] = new("Duke_Comun.dbo.cxcdbftipos", "codtip", "destip", "nulo",
                new Dictionary<string, string>()),
            [CatalogosDefinidos.Ciudades.Clave] = new("Duke_Comun.dbo.cxcdbfciudades", "codciu", "desciu", "nulo",
                new Dictionary<string, string>()),
            [CatalogosDefinidos.Rutas.Clave] = new("Duke_Comun.dbo.cxcdbfrutas", "CodRut", "desrut", "nulo",
                new Dictionary<string, string> { ["vendedor"] = "codven", ["dia"] = "diarut" }),
            [CatalogosDefinidos.TiposSuplidor.Clave] = new("dbo.cxpdbftipos", "codtip", "destip", "nulo",
                new Dictionary<string, string>()),
            [CatalogosDefinidos.CuentasInventario.Clave] = new("dbo.invdbfconfiguracioncuentas", "codtip", "destip", "nulo",
                new Dictionary<string, string> { ["cuentaInventario"] = "cueinv", ["cuentaCosto"] = "cuecos" }),
            [CatalogosDefinidos.Sucursales.Clave] = new("Duke_Comun.dbo.invdbfsucursal", "codsuc", "dessuc", "nulo",
                new Dictionary<string, string> { ["nombre"] = "nomemp", ["direccion"] = "diremp", ["telefono"] = "telemp" }),
        };

    /// <summary>EXISTS por referencia; el parámetro es @Valor. Un valor 0 o vacío no se valida.</summary>
    public static IReadOnlyDictionary<string, string> Referencias { get; } =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            [CatalogosDefinidos.ReferenciaVendedor] =
                "SELECT CASE WHEN EXISTS (SELECT 1 FROM dbo.nomdbfempleados WHERE CodEmp = @Valor AND venemp = 1 AND nulo = 0) THEN 1 ELSE 0 END;",
            [CatalogosDefinidos.ReferenciaCuentaContable] =
                "SELECT CASE WHEN EXISTS (SELECT 1 FROM dbo.condbfcatalogo WHERE RTRIM(codcue) = @Valor AND nulo = 0) THEN 1 ELSE 0 END;",
            [CatalogosDefinidos.ReferenciaTasaItbisCxc] =
                "SELECT CASE WHEN EXISTS (SELECT 1 FROM Duke_Comun.dbo.cxcdbftasa_itbis WHERE codtas = @Valor AND nulo = 0) THEN 1 ELSE 0 END;",
        };

    /// <summary>Opciones para selectores (@Search opcional; máximo 200 filas).</summary>
    public static IReadOnlyDictionary<string, string> ListadosReferencia { get; } =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            [CatalogosDefinidos.ReferenciaVendedor] = """
                SELECT TOP (200) CAST(CodEmp AS nvarchar(20)) AS Valor, RTRIM(nomemp) AS Texto
                FROM dbo.nomdbfempleados
                WHERE venemp = 1 AND nulo = 0
                  AND (@Search IS NULL OR nomemp LIKE N'%' + @Search + N'%' OR CAST(CodEmp AS nvarchar(20)) = @Search)
                ORDER BY nomemp, CodEmp;
                """,
            [CatalogosDefinidos.ReferenciaCuentaContable] = """
                SELECT TOP (200) RTRIM(codcue) AS Valor, RTRIM(codcue) + N' · ' + RTRIM(descue) AS Texto
                FROM dbo.condbfcatalogo
                WHERE nulo = 0
                  AND (@Search IS NULL OR codcue LIKE @Search + N'%' OR descue LIKE N'%' + @Search + N'%')
                ORDER BY codcue;
                """,
            [CatalogosDefinidos.ReferenciaTasaItbisCxc] = """
                SELECT TOP (200) CAST(codtas AS nvarchar(20)) AS Valor, RTRIM(destas) AS Texto
                FROM Duke_Comun.dbo.cxcdbftasa_itbis
                WHERE nulo = 0 AND (@Search IS NULL OR destas LIKE N'%' + @Search + N'%')
                ORDER BY codtas;
                """,
        };

    public static MapeoCatalogoSql Obtener(CatalogoDefinicion definicion)
    {
        ArgumentNullException.ThrowIfNull(definicion);
        return Todos.TryGetValue(definicion.Clave, out var mapeo)
            ? mapeo
            : throw new InvalidOperationException($"El catálogo '{definicion.Clave}' no tiene mapeo SQL.");
    }
}
