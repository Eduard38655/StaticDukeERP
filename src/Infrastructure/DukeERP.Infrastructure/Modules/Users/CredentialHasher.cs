using System.Buffers.Binary;
using System.Security.Cryptography;
using DukeERP.Application.Modules.Users;

namespace DukeERP.Infrastructure.Modules.Users;

public sealed class CredentialHasher : ICredentialHasher
{
    public bool Verify(string password, string encodedHash) => PasswordHashVerifier.Verify(password, encodedHash);

    public string Hash(string password)
    {
        ArgumentNullException.ThrowIfNull(password);
        const int iterations = 210000;
        var salt = RandomNumberGenerator.GetBytes(32);
        var subkey = Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, HashAlgorithmName.SHA512, 64);
        var bytes = new byte[13 + salt.Length + subkey.Length];
        bytes[0] = 1;
        BinaryPrimitives.WriteUInt32BigEndian(bytes.AsSpan(1, 4), 2);
        BinaryPrimitives.WriteUInt32BigEndian(bytes.AsSpan(5, 4), iterations);
        BinaryPrimitives.WriteUInt32BigEndian(bytes.AsSpan(9, 4), (uint)salt.Length);
        salt.CopyTo(bytes, 13);
        subkey.CopyTo(bytes, 13 + salt.Length);
        return Convert.ToBase64String(bytes);
    }
}
