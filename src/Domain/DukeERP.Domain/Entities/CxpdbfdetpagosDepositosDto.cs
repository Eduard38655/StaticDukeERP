using System;
using System.Collections.Generic;
using System.Text;

namespace DukeERP.Domain.Entities;

public sealed record CxpdbfdetpagosDepositosDto
{

  public string Numpag { get; set; } = string.Empty;
        public string Numreg { get; set; } = string.Empty;
        public string Numpagade { get; set; } = string.Empty;
        public decimal Monpag { get; set; }
        public decimal Mondes { get; set; }
        public decimal Moncar { get; set; }
        public decimal Balreg { get; set; }
        public decimal Monretitb { get; set; }
        public decimal Monretisr { get; set; }
}
