using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Options;
using WasteSubmitStubs.Datasets;

namespace WasteSubmitStubs.Stubs.AzureAdB2c;

/// <summary>
/// What an authorisation code or refresh token carries. The stub keeps no state, so the grant holds everything the
/// token endpoint needs, signed so it can't be edited, and any replica can redeem it.
/// </summary>
public sealed record B2cGrant(
    [property: JsonPropertyName("typ")] string Type,
    [property: JsonPropertyName("cid")] string ClientId,
    [property: JsonPropertyName("uri")] string RedirectUri,
    [property: JsonPropertyName("ten")] string Tenant,
    [property: JsonPropertyName("pol")] string Policy,
    [property: JsonPropertyName("eml")] string Email,
    [property: JsonPropertyName("scn")] string Scenario,
    [property: JsonPropertyName("scp")] string Scope,
    [property: JsonPropertyName("non")] string? Nonce,
    [property: JsonPropertyName("iat")] long IssuedAt)
{
    public const string Code = "code";
    public const string Refresh = "refresh";
}

/// <summary>Signs the stub's ID tokens, and signs and reads its grants.</summary>
public sealed class B2cTokens : IDisposable
{
    private readonly RSA _rsa;
    private readonly byte[] _grantKey;
    private readonly AzureAdB2cOptions _options;

    public B2cTokens(IOptions<AzureAdB2cOptions> options)
    {
        _options = options.Value;
        _rsa = RSA.Create(2048);
        if (!string.IsNullOrWhiteSpace(_options.SigningKeyPem))
        {
            _rsa.ImportFromPem(_options.SigningKeyPem);
        }

        _grantKey = SHA256.HashData(Encoding.UTF8.GetBytes(_options.GrantSigningKey));
        var publicKey = _rsa.ExportParameters(includePrivateParameters: false);
        Modulus = WebEncoders.Base64UrlEncode(publicKey.Modulus!);
        Exponent = WebEncoders.Base64UrlEncode(publicKey.Exponent!);
        KeyId = WebEncoders.Base64UrlEncode(SHA256.HashData(publicKey.Modulus!))[..16];
    }

    /// <summary>True when the key came from <c>SigningKeyPem</c>, so every replica has the same one.</summary>
    public bool KeyIsConfigured => !string.IsNullOrWhiteSpace(_options.SigningKeyPem);

    public string KeyId { get; }

    public string Modulus { get; }

    public string Exponent { get; }

    /// <summary>
    /// The object ID of a user who isn't in <c>organisations.json</c>: the same address always gives the same ID, on
    /// every replica.
    /// </summary>
    public static Guid ObjectId(string email) =>
        DeterministicGuid.Create("azure-ad-b2c/user/" + email.Trim().ToLowerInvariant());

    public string Protect(B2cGrant grant)
    {
        var payload = JsonSerializer.SerializeToUtf8Bytes(grant);
        return WebEncoders.Base64UrlEncode(payload) + "." + WebEncoders.Base64UrlEncode(HMACSHA256.HashData(_grantKey, payload));
    }

    /// <summary>Reads a grant, or returns null if it isn't one the stub signed.</summary>
    public B2cGrant? Unprotect(string? value)
    {
        var parts = value?.Split('.');
        if (parts is not { Length: 2 })
        {
            return null;
        }

        try
        {
            var payload = WebEncoders.Base64UrlDecode(parts[0]);
            var signature = WebEncoders.Base64UrlDecode(parts[1]);
            return CryptographicOperations.FixedTimeEquals(signature, HMACSHA256.HashData(_grantKey, payload))
                ? JsonSerializer.Deserialize<B2cGrant>(payload)
                : null;
        }
        catch (Exception exception) when (exception is FormatException or JsonException)
        {
            return null;
        }
    }

    /// <summary>A signed RS256 JWT.</summary>
    public string Sign(IReadOnlyDictionary<string, object?> claims, bool corruptSignature = false)
    {
        var header = JsonSerializer.SerializeToUtf8Bytes(new Dictionary<string, string>
        {
            ["typ"] = "JWT",
            ["alg"] = "RS256",
            ["kid"] = KeyId
        });
        var signingInput = WebEncoders.Base64UrlEncode(header) + "." +
                           WebEncoders.Base64UrlEncode(JsonSerializer.SerializeToUtf8Bytes(claims));
        var signature = _rsa.SignData(Encoding.ASCII.GetBytes(signingInput), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        if (corruptSignature)
        {
            signature[0] ^= 0xFF;
        }

        return signingInput + "." + WebEncoders.Base64UrlEncode(signature);
    }

    public void Dispose() => _rsa.Dispose();
}
