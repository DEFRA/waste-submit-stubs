namespace WasteSubmitStubs.Stubs.AzureAdB2c;

/// <summary>Settings for the Azure AD B2C stub, bound from the <c>AzureAdB2c</c> section.</summary>
public sealed class AzureAdB2cOptions
{
    public const string SectionName = "AzureAdB2c";

    /// <summary>
    /// The tenant ID the stub's tokens are issued by (<c>iss</c> is <c>{base}/{TenantId}/v2.0/</c>, as B2C's is).
    /// Synthetic.
    /// </summary>
    public Guid TenantId { get; init; }

    /// <summary>
    /// The app registrations the stub accepts, keyed by client ID. A client ID that isn't listed gets B2C's
    /// <c>AADB2C90018</c> error page.
    /// </summary>
    public Dictionary<string, ClientOptions> Clients { get; init; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// The email address that signs in, with no sign-in page, when set. Its <c>+scenario</c> tag, if any, picks
    /// the scenario. For perf runs, where nobody fills in a page. Set with <c>AzureAdB2c__AutoSignInEmail</c>.
    /// </summary>
    public string? AutoSignInEmail { get; init; }

    /// <summary>
    /// An email address that B2C doesn't know, so the sign-in page says it can't find the account.
    /// </summary>
    public string UnknownEmail { get; init; } = "not-registered@example.com";

    /// <summary>The password that the sign-in page rejects, as B2C does a wrong password.</summary>
    public string WrongPassword { get; init; } = "wrong-password";

    /// <summary>How long an authorisation code can be redeemed for. B2C's are "about 10 minutes".</summary>
    public int CodeLifetimeSeconds { get; init; } = 600;

    /// <summary>How long ID tokens are valid for.</summary>
    public int IdTokenLifetimeSeconds { get; init; } = 3600;

    /// <summary>How long the <c>token-timeout</c> scenario waits before it returns <c>504</c>.</summary>
    public int TokenTimeoutMs { get; init; } = 30000;

    /// <summary>
    /// An RSA private key, PEM encoded, to sign tokens with. Leave it empty to make one at startup, which is enough
    /// for one replica. With several replicas, set the same key on each so they all serve the same JWKS. Synthetic
    /// keys only: set it with <c>AzureAdB2c__SigningKeyPem</c>, never in a file in this repo.
    /// </summary>
    public string? SigningKeyPem { get; init; }

    /// <summary>
    /// The key that signs the stub's authorisation codes and refresh tokens, so they carry their own state and any
    /// replica can redeem them. Not a secret: it only stops a code being edited by hand.
    /// </summary>
    public string GrantSigningKey { get; init; } = "waste-submit-stubs/azure-ad-b2c/grants";
}

/// <summary>One app registration.</summary>
public sealed class ClientOptions
{
    /// <summary>What the client is, for <c>/admin/info</c>.</summary>
    public string Name { get; init; } = "";

    /// <summary>The client secret the token endpoint expects. Synthetic.</summary>
    public string Secret { get; init; } = "";

    /// <summary>The redirect URIs registered for the client, matched exactly, as B2C matches them.</summary>
    public List<string> RedirectUris { get; init; } = [];
}
