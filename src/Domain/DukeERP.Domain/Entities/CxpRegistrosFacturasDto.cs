using System;
using System.Collections.Generic;
using System.Text;

namespace DukeERP.Domain.Entities;

public sealed class CxpRegistrosFacturasDto
{
    // ─── Identificación del registro (cxpdbfregistros) ───
    public string Numreg { get; set; } = default!;   // char(10)
    public DateTime Fecreg { get; set; }
    public string Refreg { get; set; } = default!;   // char(15)
    public string? Horreg { get; set; }               // varchar(10)
    public DateTime Fecven { get; set; }
    public string Ncfreg { get; set; } = default!;   // char(19)
    public int Ncfinf { get; set; }
    public int Nulo { get; set; }
    public decimal Tipreg { get; set; }               // numeric(18,2)
    public int? Sucursal { get; set; }

    // ─── Notas / referencias ───
    public string Notre1 { get; set; } = default!;
    public string Notre2 { get; set; } = default!;
    public string Notre3 { get; set; } = default!;

    // ─── Suplidor (cxpdbfsuplidor) ───
    public int Codsup { get; set; }
    public string? Nomsup { get; set; }
    public string? Dirsup { get; set; }
    public string? Telsup { get; set; }
    public string? Rncsup { get; set; }
    public decimal? Balsup { get; set; }
    public int? Codtip { get; set; }
    public int? Codciu { get; set; }
    public string? Cuecon { get; set; }
    public string? Cuegas { get; set; }
    public string? Destip { get; set; }   // cxpdbftipos.destip

    // ─── Concepto / gasto ───
    public int Codcon { get; set; }
    public string? Descon { get; set; }   // cxpdbfconceptos.descon
    public int Codgas { get; set; }
    public string? Desgas { get; set; }   // cxpdbfgastos.desgas

    // ─── Montos ───
    public decimal Importe { get; set; }               // totreg - totitb
    public decimal Totitb { get; set; }
    public decimal Totreg { get; set; }
    public decimal Balreg { get; set; }
    public decimal? Totretisr { get; set; }
    public decimal? Totretitb { get; set; }
    public decimal? Monexe { get; set; }

    // ─── Moneda ───
    public int? Moneda { get; set; }
    public decimal? Tasa { get; set; }
    public string? Desmon { get; set; }               // invdbfmonedas.desmon
    public string? Abrmon { get; set; }               // invdbfmonedas.abrmon

    // ─── Sucursal (view_invdbfsucursal) ───
    public string? Dessuc { get; set; }

    // ─── Desglose ITBIS / servicios ───
    public decimal? ServicioGravado { get; set; }
    public decimal? ServicioExento { get; set; }
    public decimal? ServicioIsc { get; set; }
    public decimal? ServicioOtros { get; set; }
    public decimal? ServicioPropina { get; set; }
    public decimal? ServicioItbis { get; set; }

    // ─── Desglose ITBIS / bienes ───
    public decimal? BienesGravado { get; set; }
    public decimal? BienesExento { get; set; }
    public decimal? BienesIsc { get; set; }
    public decimal? BienesOtros { get; set; }
    public decimal? BienesPropina { get; set; }
    public decimal? BienesItbis { get; set; }

    // ─── Retenciones (referencias) ───
    public int? Codisr { get; set; }
    public int? Coditb { get; set; }

    // ─── Auditoría / cancelación ───
    public string Codtra { get; set; } = default!;   // char(10)
    public int Codusu { get; set; }
    public DateTime Feccan { get; set; }
    public int Usucan { get; set; }
    public string Notcan { get; set; } = default!;
}
