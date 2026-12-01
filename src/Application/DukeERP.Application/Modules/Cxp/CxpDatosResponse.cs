using System;
using System.Collections.Generic;
using System.Text;

namespace DukeERP.Application.Modules.Cxp;

public sealed record CxpDatosResponse
{
    public int codcon { get; set; }
    public string descon { get; set; } = string.Empty;
    public int EstadoConcepto { get; set; }
    public int codusu { get; set; }
    public string nomemp { get; set; } = string.Empty;
    public int coditb { get; set; }
    public int codtip { get; set; }
    public string destip { get; set; } = string.Empty;
    public int estadoRetenciones { get; set; }
    public string tasa1 { get; set; } = string.Empty;
    public string tasa2 { get; set; } = string.Empty;
    public int codgas { get; set; }
    public string desgas { get; set; } = string.Empty;
    public int? codalm { get; set; }
    public string desmon { get; set; } = string.Empty;
    public string abrmon { get; set; } = string.Empty;
    public string nomsup{ get; set; } = string.Empty;
    public string dessuc { get; set; } = string.Empty;
    public int usucan { get; set; }
    public string usuarioCancelacionNombre { get; set; } = string.Empty;


}
 
  
