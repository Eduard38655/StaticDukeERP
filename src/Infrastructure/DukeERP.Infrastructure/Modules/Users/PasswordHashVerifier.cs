using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;

namespace DukeERP.Infrastructure.Modules.Users;

internal static class PasswordHashVerifier
{
    private const int StandardHeaderSize = 13;
    private const int LegacyHeaderSize = 17;

    public static bool Verify(string password, string encodedHash)
    {
        ArgumentNullException.ThrowIfNull(password);

        if (string.IsNullOrWhiteSpace(encodedHash))
        {
            return false;
        }

        try
        {
            var decodedHash = Convert.FromBase64String(encodedHash);

            return VerifyStandardIdentityHash(password, decodedHash) ||
                VerifyLegacyIdentityHash(password, decodedHash);
        }
        catch (FormatException)
        {
            return false;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    public static bool VerifyLegacy(string password, string storedPassword)
    {
        var suppliedBytes = Encoding.UTF8.GetBytes(password.Trim());
        var storedBytes = Encoding.UTF8.GetBytes(storedPassword.Trim());

        return suppliedBytes.Length == storedBytes.Length &&
            CryptographicOperations.FixedTimeEquals(suppliedBytes, storedBytes);
    }

    private static bool VerifyStandardIdentityHash(string password, byte[] decodedHash)
    {
        if (decodedHash.Length < StandardHeaderSize || decodedHash[0] != 0x01)
        {
            return false;
        }

        var prf = BinaryPrimitives.ReadUInt32BigEndian(decodedHash.AsSpan(1, 4));
        var iterations = BinaryPrimitives.ReadUInt32BigEndian(decodedHash.AsSpan(5, 4));
        var saltLength = BinaryPrimitives.ReadUInt32BigEndian(decodedHash.AsSpan(9, 4));

        if (!TryGetAlgorithm(prf, out var algorithm) ||
            iterations == 0 ||
            iterations > int.MaxValue ||
            saltLength == 0 ||
            saltLength > int.MaxValue - StandardHeaderSize ||
            decodedHash.Length <= StandardHeaderSize + (int)saltLength)
        {
            return false;
        }

        var salt = decodedHash.AsSpan(StandardHeaderSize, (int)saltLength);
        var expectedSubkey = decodedHash.AsSpan(StandardHeaderSize + (int)saltLength);
        var actualSubkey = Rfc2898DeriveBytes.Pbkdf2(
            password,
            salt,
            (int)iterations,
            algorithm,
            expectedSubkey.Length);

        return CryptographicOperations.FixedTimeEquals(actualSubkey, expectedSubkey);
    }

    private static bool VerifyLegacyIdentityHash(string password, byte[] decodedHash)
    {
        if (decodedHash.Length < LegacyHeaderSize || decodedHash[0] != 0x01)
        {
            return false;
        }

        var prf = BinaryPrimitives.ReadUInt32LittleEndian(decodedHash.AsSpan(1, 4));
        var iterations = BinaryPrimitives.ReadUInt32LittleEndian(decodedHash.AsSpan(5, 4));
        var saltLength = BinaryPrimitives.ReadUInt32LittleEndian(decodedHash.AsSpan(9, 4));
        var subkeyLength = BinaryPrimitives.ReadUInt32LittleEndian(decodedHash.AsSpan(13, 4));

        if (!TryGetAlgorithm(prf, out var algorithm) ||
            iterations == 0 ||
            iterations > int.MaxValue ||
            saltLength == 0 ||
            subkeyLength == 0 ||
            saltLength > int.MaxValue ||
            subkeyLength > int.MaxValue ||
            (ulong)decodedHash.Length != (ulong)LegacyHeaderSize + saltLength + subkeyLength)
        {
            return false;
        }

        var salt = decodedHash.AsSpan(LegacyHeaderSize, (int)saltLength);
        var expectedSubkey = decodedHash.AsSpan(LegacyHeaderSize + (int)saltLength, (int)subkeyLength);
        var actualSubkey = Rfc2898DeriveBytes.Pbkdf2(
            password,
            salt,
            (int)iterations,
            algorithm,
            (int)subkeyLength);

        return CryptographicOperations.FixedTimeEquals(actualSubkey, expectedSubkey);
    }

    private static bool TryGetAlgorithm(uint prf, out HashAlgorithmName algorithm)
    {
        algorithm = prf switch
        {
            0 => HashAlgorithmName.SHA1,
            1 => HashAlgorithmName.SHA256,
            2 => HashAlgorithmName.SHA512,
            _ => default
        };

        return !string.IsNullOrEmpty(algorithm.Name);
    }
}
