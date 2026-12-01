namespace DukeERP.Application.Modules.CajaChica;

public sealed record GastoCajaChica(
    string Numreg,
    DateTime Fecreg,
    string Nomsup,
    string Refreg,
    decimal Totreg,
    string Codcue,
    string Notreg,
    int Nulo,
    int Codusu,
    string Descon,
    int Codcon,
    string Ncfreg,
    int Sucursal,
    string Descue);

public sealed record GastoElegibleCajaChica(
    string Numreg,
    DateTime Fecreg,
    string Ncfreg,
    decimal Totreg,
    string Nomsup,
    int Codsup,
    int Numrep,
    int Sucursal);

public sealed record ReposicionCajaChica(
    int Numrep,
    DateTime Fecreg,
    decimal Totreg,
    int Nulo,
    int Regban,
    int Codusu,
    int? Codban,
    int Sucursal,
    string? Cuecon,
    string? Desreg,
    string? Estreg,
    string Numegr,
    string Desban,
    string Numcue,
    int Codcue,
    decimal Numche,
    string? Codtra);

public sealed record GastoCajaChicaCommand(
    DateTime Fecreg,
    string Nomsup,
    string Refreg,
    decimal Totreg,
    string Codcue,
    int Codcon,
    string Notreg,
    string Ncfreg,
    int Codusu,
    int Sucursal);

public sealed record ReposicionCajaChicaLinea(
    string Numreg,
    DateTime Fecreg,
    int Codsup,
    decimal Monreg,
    string Ncfreg);

public sealed record AsientoCajaChicaLinea(
    string Codcue,
    decimal Mondeb,
    decimal Moncre,
    int Orden);

public sealed record ReposicionCajaChicaCommand(
    DateTime Fecreg,
    int Codusu,
    int Sucursal,
    int Moneda,
    string Concepto,
    decimal Totreg,
    string Comrep,
    IReadOnlyList<ReposicionCajaChicaLinea> Detalles,
    int? CuentaBanco,
    int? TipoMovimientoBanco,
    string? BeneficiarioCheque,
    string? ConceptoCheque,
    long? NumeroCheque,
    int? TipoAsiento,
    IReadOnlyList<AsientoCajaChicaLinea> LineasContables);