using System.Buffers.Binary;
using System.Security.Cryptography;
using DukeERP.Infrastructure.Modules.Users;
using Xunit;

namespace DukeERP.Api.IntegrationTests;

public sealed class PasswordHashVerifierTests
{
    private const string Password = "Clave segura 123";

    [Fact]
    public void VerifyAcceptsStandardIdentityV3Hash()
    {
        var hash = CreateStandardHash(Password);

        Assert.True(PasswordHashVerifier.Verify(Password, hash));
        Assert.False(PasswordHashVerifier.Verify("incorrecta", hash));
    }

    [Fact]
    public void VerifyAcceptsLegacyLittleEndianHash()
    {
        var hash = CreateLegacyHash(Password);

        Assert.True(PasswordHashVerifier.Verify(Password, hash));
        Assert.False(PasswordHashVerifier.Verify("incorrecta", hash));
    }

    [Theory]
    [InlineData("")]
    [InlineData("no-es-base64")]
    public void VerifyRejectsMalformedHashes(string hash)
    {
        Assert.False(PasswordHashVerifier.Verify(Password, hash));
    }

    [Fact]
    public void VerifyLegacyIgnoresFixedWidthPadding()
    {
        Assert.True(PasswordHashVerifier.VerifyLegacy("1234", "1234      "));
        Assert.False(PasswordHashVerifier.VerifyLegacy("1235", "1234      "));
    }

    private static string CreateStandardHash(string password)
    {
        const int iterations = 100_000;
        var salt = Enumerable.Range(1, 16).Select(value => (byte)value).ToArray();
        var subkey = Rfc2898DeriveBytes.Pbkdf2(
            password,
            salt,
            iterations,
            HashAlgorithmName.SHA512,
            32);
        var payload = new byte[13 + salt.Length + subkey.Length];

        payload[0] = 0x01;
        BinaryPrimitives.WriteUInt32BigEndian(payload.AsSpan(1, 4), 2);
        BinaryPrimitives.WriteUInt32BigEndian(payload.AsSpan(5, 4), iterations);
        BinaryPrimitives.WriteUInt32BigEndian(payload.AsSpan(9, 4), (uint)salt.Length);
        salt.CopyTo(payload, 13);
        subkey.CopyTo(payload, 13 + salt.Length);

        return Convert.ToBase64String(payload);
    }

    private static string CreateLegacyHash(string password)
    {
        const int iterations = 10_000;
        var salt = Enumerable.Range(17, 16).Select(value => (byte)value).ToArray();
        var subkey = Rfc2898DeriveBytes.Pbkdf2(
            password,
            salt,
            iterations,
            HashAlgorithmName.SHA512,
            32);
        var payload = new byte[17 + salt.Length + subkey.Length];

        payload[0] = 0x01;
        BinaryPrimitives.WriteUInt32LittleEndian(payload.AsSpan(1, 4), 2);
        BinaryPrimitives.WriteUInt32LittleEndian(payload.AsSpan(5, 4), iterations);
        BinaryPrimitives.WriteUInt32LittleEndian(payload.AsSpan(9, 4), (uint)salt.Length);
        BinaryPrimitives.WriteUInt32LittleEndian(payload.AsSpan(13, 4), (uint)subkey.Length);
        salt.CopyTo(payload, 17);
        subkey.CopyTo(payload, 17 + salt.Length);

        return Convert.ToBase64String(payload);
    }
}
