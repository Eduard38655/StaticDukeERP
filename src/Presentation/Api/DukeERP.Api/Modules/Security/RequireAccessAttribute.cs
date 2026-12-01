using DukeERP.Application.Modules.Users;
using DukeERP.Domain.Modules.Platform;

namespace DukeERP.Api.Modules.Security;

[AttributeUsage(AttributeTargets.Method | AttributeTargets.Class)]
public sealed class RequireAccessAttribute(int code, Capability capability = Capability.Consultar,
    bool allowPasswordChange = false) : Attribute
{
    public int Code { get; } = code;
    public Capability Capability { get; } = capability;
    public bool AllowPasswordChange { get; } = allowPasswordChange;

    /// <summary>Códigos adicionales que también autorizan la acción con la misma capacidad (cualquiera basta).</summary>
    public int[] AlternativeCodes { get; init; } = [];

    public bool IsAllowed(IReadOnlyList<AccessGrant> grants)
    {
        if (Code == 0) return true;
        return Allows(grants, Code) || AlternativeCodes.Any(code => code > 0 && Allows(grants, code));
    }

    private bool Allows(IReadOnlyList<AccessGrant> grants, int code)
    {
        var grant = grants.SingleOrDefault(item => item.Code == code);
        if (grant is null || !grant.Consult) return false;
        return Capability switch
        {
            Capability.Consultar => grant.Consult,
            Capability.Crear => grant.Create,
            Capability.Modificar => grant.Modify,
            Capability.Cancelar => grant.Cancel,
            Capability.Imprimir => grant.Print,
            _ => false
        };
    }
}
