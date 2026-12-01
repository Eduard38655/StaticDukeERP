using System;
using System.Collections.Generic;
using System.Text;

namespace DukeERP.Domain.Entities;

public sealed class InvdbfDetComprasDto
{
    public string Numfac { get; set; } = string.Empty;          // char(10) NOT NULL
    public int Codpro { get; set; }                             // int NOT NULL
    public decimal? Cancom { get; set; }                        // numeric(18,6) NULL
    public decimal? Precom { get; set; }                        // numeric(18,6) NULL
    public decimal Mondes { get; set; }                         // numeric(18,2) NOT NULL
    public int Coduni { get; set; }                             // int NOT NULL
    public decimal Monitb { get; set; }                         // numeric(18,2) NOT NULL
    public decimal Moncos { get; set; }                         // numeric(18,2) NOT NULL
    public decimal Monimp { get; set; }                         // numeric(18,2) NOT NULL
    public int Numord { get; set; }                             // int NOT NULL
    public decimal Pordes { get; set; }                         // numeric(18,2) NOT NULL
    public decimal? Candev { get; set; }                        // numeric(18,6) NULL
    public decimal? Conuni { get; set; }                        // numeric(18,6) NULL
    public decimal? Contenido { get; set; }                     // numeric(18,6) NULL
    public decimal? Cosdev { get; set; }                        // numeric(18,2) NULL
    public decimal? TasaItbis { get; set; }                     // numeric(18,2) NULL
    public decimal? Montoisrretenido { get; set; }              // numeric(18,2) NULL
    public decimal? Montoitbisretenido { get; set; }            // numeric(18,2) NULL
    public decimal? Recargomonto { get; set; }                  // numeric(18,2) NULL
    public decimal? Recargoporcentaje { get; set; }             // numeric(18,2) NULL
    public decimal? Canent { get; set; }                        // numeric(18,2) NULL
    public string? Despro { get; set; }
    public string? Desuni { get; set; }
}
