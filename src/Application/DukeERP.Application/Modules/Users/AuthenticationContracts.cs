namespace DukeERP.Application.Modules.Users;

// Credential material stays inside the authentication service and persistence adapter.
public sealed record AuthenticationAccount
{
    public int EmployeeCode { get; init; }
    public string Username { get; init; } = string.Empty;
    public string DisplayName { get; init; } = string.Empty;
    public string? PasswordHash { get; init; }
    public bool IsLocked { get; init; }
    public bool IsInactive { get; init; }
    public bool MustChangePassword { get; init; }
    public Guid SecurityVersion { get; init; }
    public byte[] RowVersion { get; init; } = [];
}

public sealed record AccessGrant(int Code, string Description, bool Consult, bool Create,
    bool Modify, bool Cancel, bool Print);

public sealed record SessionResponse(int EmployeeCode, string Username, string DisplayName,
    bool MustChangePassword, DateTimeOffset ExpiresAt, IReadOnlyList<AccessGrant> Permissions);

public sealed record ChangePasswordRequest(string CurrentPassword, string NewPassword, string Confirmation);

public interface IAuthenticationRepository
{
    Task<AuthenticationAccount?> FindByUsernameAsync(string username, CancellationToken cancellationToken);
    Task<AuthenticationAccount?> FindByIdAsync(int employeeCode, CancellationToken cancellationToken);
    Task<IReadOnlyList<AccessGrant>> GetPermissionsAsync(int employeeCode, CancellationToken cancellationToken);
    Task<bool> ChangePasswordAsync(AuthenticationAccount account, string hash, string? address, CancellationToken cancellationToken);
    Task RevokeSessionsAsync(int employeeCode, string? address, CancellationToken cancellationToken);
    Task AuditAsync(int? employeeCode, string eventName, string? address, CancellationToken cancellationToken);
}

public interface ICredentialHasher
{
    bool Verify(string password, string encodedHash);
    string Hash(string password);
}

public sealed class AuthenticationService(IAuthenticationRepository repository, ICredentialHasher hasher)
{
    public async Task<AuthenticationAccount?> LoginAsync(string username, string password,
        string? address, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(username) || username.Length > 100 || string.IsNullOrEmpty(password) || password.Length > 128)
        {
            return null;
        }

        var account = await repository.FindByUsernameAsync(username.Trim().ToLowerInvariant(), cancellationToken);
        var valid = account is { IsLocked: false, IsInactive: false, PasswordHash: not null } &&
            hasher.Verify(password, account.PasswordHash);
        await repository.AuditAsync(account?.EmployeeCode, valid ? "LoginSuccess" : "LoginFailure", address, cancellationToken);
        return valid ? account : null;
    }

    public async Task<string?> ChangePasswordAsync(AuthenticationAccount account, ChangePasswordRequest request,
        string? address, CancellationToken cancellationToken)
    {
        if (request.NewPassword is null || request.NewPassword.Length is < 4 or > 128 ||
            string.IsNullOrWhiteSpace(request.NewPassword) || request.NewPassword != request.Confirmation)
        {
            return "La clave debe tener entre 4 y 128 caracteres y coincidir con la confirmación.";
        }

        if (request.CurrentPassword is null || request.CurrentPassword.Length > 128 || account.PasswordHash is null ||
            !hasher.Verify(request.CurrentPassword, account.PasswordHash))
        {
            await repository.AuditAsync(account.EmployeeCode, "PasswordChangeFailure", address, cancellationToken);
            return "La clave actual es incorrecta.";
        }

        if (hasher.Verify(request.NewPassword, account.PasswordHash))
        {
            return "La nueva clave debe ser diferente de la actual.";
        }

        return await repository.ChangePasswordAsync(account, hasher.Hash(request.NewPassword), address, cancellationToken)
            ? null : "La cuenta cambió durante la solicitud. Vuelve a iniciar sesión.";
    }
}
