
using System.Security;

namespace DukeERP.Application.Modules.Orders;

// DTO para el detalle de la prefactura
public sealed record PrefacturaDetalleDto(
    int Numfac,
    int Codpro,
    decimal Canven,
    decimal Preven,
    decimal Mondes,
    int Coduni,
    decimal Monitb,
    decimal Moncos,
    decimal Monimp,
    int Numord,
    decimal Pordes,
    int Itbpro,
    string Despro,
    decimal? Contenido
);

// DTO para el encabezado de la prefactura
public sealed record OriginalPrefacturaDto(
    int Numfac,
    string Factura,
    DateTime Fecfac,
    string Reffac,
    decimal Totfac,
    decimal Totdes,
    int Codcli,
    string Horfac,
    decimal Totitb,
    string Nomcli,
    string Rnccli,
    int Codusu,
    string Comfac,
    decimal Subtot,
    byte Nulo,
    DateTime Feccan,
    string Notcan,
    int Usucan,
    string? Numpla,
    string Desveh,
    string Fosa,
    string Kmscam,
    DateTime? Tiecam,
    int Emp001,
    int Emp002,
    int Emp003,
    int Cierre,
    decimal? KmsAnterior
);

public sealed record DetallesPreFacuraEmp(

    int CodEmp,
    string nomemp,
    string celemp
    );

public sealed record DetallesPreFacuraCliente(
    int codcli,
    string nomcli,
    string dircli,
    string celcli,
    string emacli,
    int nulo



    );

 
public sealed record InvdbfProductosDto(
    int Codpro,
    string Despro,
    decimal Exipro,
    decimal Cospro,
    string Refpro,
    string Barpro,
    int Coduni,
    int Codmar,
    int Coddep,
    int Maxpro,
    int Minpro,
    int Tippro,
    int Codsup,
    string Locpro,
    int Itbpro,
    decimal Bencon,
    decimal Bencre,
    decimal Benesp,
    decimal Precon,
    decimal Precre,
    decimal Preesp,
    decimal Desmax,
    decimal Precom,
    decimal Moncom,
    int Tipcom,
    int Nulo,
    decimal Prepro,
    int? Conpro,
    string? Descor
);
 
