namespace DukeERP.Domain.Entities;

public class GendbfNcfSaltosDto
{
    public string Ncf { get; set; } = null!;             // varchar(19) NOT NULL
    public byte Usado { get; set; }                      // tinyint NOT NULL
}
