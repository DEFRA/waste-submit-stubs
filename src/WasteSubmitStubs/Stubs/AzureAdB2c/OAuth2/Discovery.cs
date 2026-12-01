using Microsoft.Extensions.Options;

namespace WasteSubmitStubs.Stubs.AzureAdB2c.OAuth2;

/// <summary>
/// Stubs B2C's OpenID Connect metadata, <c>GET {tenant}/{policy}/v2.0/.well-known/openid-configuration</c>, and its
/// signing keys, <c>GET {tenant}/{policy}/discovery/v2.0/keys</c>, so a consumer that validates ID tokens can find the
/// stub's key. waste-submit-reg-packaging-fe doesn't call either yet: it reads the ID token's claims without
/// validating it.
/// </summary>
/// <remarks>
/// Copied from, not re-implemented: the OpenID Connect Discovery 1.0 metadata fields, with the paths of Microsoft's
/// <see href="https://learn.microsoft.com/en-us/azure/active-directory-b2c/openid-connect">OpenID Connect</see> docs
/// (ms.date 2025-03-21).
/// </remarks>
public static class Discovery
{
    public const string MetadataRoute = "/{tenant}/{policy}/v2.0/.well-known/openid-configuration";
    public const string KeysRoute = "/{tenant}/{policy}/discovery/v2.0/keys";

    public static RouteGroupBuilder MapDiscovery(this RouteGroupBuilder group)
    {
        group.MapGet(MetadataRoute, (string tenant, string policy, HttpContext context, IOptions<AzureAdB2cOptions> options) =>
        {
            var authority = $"{AzureAdB2cEndpoints.BaseUrl(context)}/{tenant}/{policy}";
            return Results.Json(new Dictionary<string, object>
            {
                ["issuer"] = AzureAdB2cEndpoints.Issuer(context, options.Value.TenantId),
                ["authorization_endpoint"] = $"{authority}/oauth2/v2.0/authorize",
                ["token_endpoint"] = $"{authority}/oauth2/v2.0/token",
                ["end_session_endpoint"] = $"{authority}/oauth2/v2.0/logout",
                ["jwks_uri"] = $"{authority}/discovery/v2.0/keys",
                ["response_modes_supported"] = new[] { "query" },
                ["response_types_supported"] = new[] { "code" },
                ["scopes_supported"] = new[] { "openid", "offline_access" },
                ["subject_types_supported"] = new[] { "pairwise" },
                ["id_token_signing_alg_values_supported"] = new[] { "RS256" },
                ["token_endpoint_auth_methods_supported"] = new[] { "client_secret_post" },
                ["claims_supported"] = new[] { "sub", "oid", "emails", "name", "tfp", "iss", "iat", "exp", "aud", "nbf", "auth_time", "nonce", "ver" }
            });
        });

        group.MapGet(KeysRoute, (B2cTokens tokens) => Results.Json(new
        {
            keys = new[]
            {
                new { kid = tokens.KeyId, use = "sig", kty = "RSA", alg = "RS256", n = tokens.Modulus, e = tokens.Exponent }
            }
        }));

        return group;
    }
}
