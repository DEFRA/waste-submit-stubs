namespace WasteSubmitStubs.Stubs.AzureAdB2c;

/// <summary>Where in the sign-in a scenario takes effect.</summary>
public enum ScenarioStage
{
    /// <summary>B2C sends the browser back to the redirect URI with an <c>error</c> instead of a <c>code</c>.</summary>
    Authorize,

    /// <summary>The redirect has a code, and the token endpoint fails when the app redeems it.</summary>
    Token,

    /// <summary>The token endpoint returns <c>200</c>, with an ID token that's wrong in some way.</summary>
    IdToken
}

/// <summary>
/// One outcome the stub can simulate. <see cref="Error"/> and <see cref="Description"/> are what B2C sends: the
/// OAuth error and its <c>AADB2Cxxxxx</c> message.
/// </summary>
public sealed record B2cScenario(
    string Name,
    ScenarioStage Stage,
    string Summary,
    string? Error = null,
    string? Description = null,
    int Status = StatusCodes.Status200OK);

/// <summary>
/// Every scenario the stub can simulate, picked by a <c>+scenario</c> tag on the email address signed in with
/// (<c>tester+server-error@example.com</c>), or by the sign-in page's list.
/// </summary>
/// <remarks>
/// The <c>AADB2Cxxxxx</c> codes and messages are from Microsoft's
/// <see href="https://learn.microsoft.com/en-us/azure/active-directory-b2c/error-codes">Azure AD B2C error codes</see>
/// (ms.date 2025-03-13), read on 2026-11-27. Microsoft doesn't say which OAuth <c>error</c> value or HTTP status goes
/// with most codes; where the stub's choice isn't from its docs, the scenario's summary says "inferred". Check them
/// against a B2C test tenant when one returns that error.
/// </remarks>
public static class B2cScenarios
{
    public const string Success = "success";

    public static readonly IReadOnlyList<B2cScenario> All =
    [
        new(Success, ScenarioStage.Authorize, "Signs in, and the token endpoint returns a valid ID token"),

        // Errors on the redirect back to the app.
        new("user-cancelled", ScenarioStage.Authorize,
            "The user cancels at B2C. From Microsoft's authorization code flow docs",
            "access_denied", "AADB2C90091: The user has cancelled entering self-asserted information."),
        new("forgot-password", ScenarioStage.Authorize,
            "The user selects Forgot your password, on a policy without the password reset built in",
            "access_denied", "AADB2C90118: The user has forgotten their password."),
        new("server-error", ScenarioStage.Authorize,
            "B2C fails while processing the sign-in. The server_error value is inferred",
            "server_error", "AADB2C90037: An error occurred while processing the request. Please locate the CorrelationId from the response."),
        new("service-unavailable", ScenarioStage.Authorize,
            "B2C is temporarily unavailable. The temporarily_unavailable value is inferred",
            "temporarily_unavailable", "AADB2C90035: The service is temporarily unavailable. Please retry after a few minutes."),
        new("identity-provider-error", ScenarioStage.Authorize,
            "B2C can't reach the identity provider behind it. The server_error value is inferred",
            "server_error", "AADB2C90289: We encountered an error connecting to the identity provider. Please try again later."),
        new("user-not-found", ScenarioStage.Authorize,
            "The policy requires an existing user and there isn't one. The server_error value is inferred",
            "server_error", "AADB2C99002: This user does not exist and profile 'AAD-UserReadUsingObjectId' requires the user to have already been created."),
        new("state-mismatch", ScenarioStage.Authorize,
            "B2C returns a code, but with a different state from the one the app sent, as a forged callback would"),

        // Errors from the token endpoint, when the app redeems the code.
        new("token-expired-grant", ScenarioStage.Token,
            "The code has expired. From Microsoft's OpenID Connect docs; the 400 status is inferred",
            "invalid_grant", "AADB2C90080: The provided grant has expired. Please re-authenticate and try again.",
            StatusCodes.Status400BadRequest),
        new("token-revoked-grant", ScenarioStage.Token,
            "The grant has been revoked. The invalid_grant value and 400 status are inferred",
            "invalid_grant", "AADB2C90129: The provided grant has been revoked. Please reauthenticate and try again.",
            StatusCodes.Status400BadRequest),
        new("token-server-error", ScenarioStage.Token,
            "The token endpoint fails. The server_error value and 500 status are inferred",
            "server_error", "AADB2C90085: The service has encountered an internal error. Please reauthenticate and try again.",
            StatusCodes.Status500InternalServerError),
        new("token-service-unavailable", ScenarioStage.Token,
            "The token endpoint is temporarily unavailable. The temporarily_unavailable value and 503 status are inferred",
            "temporarily_unavailable", "AADB2C90035: The service is temporarily unavailable. Please retry after a few minutes.",
            StatusCodes.Status503ServiceUnavailable),
        new("token-timeout", ScenarioStage.Token,
            "The token endpoint doesn't answer for AzureAdB2c:TokenTimeoutMs (30 s by default), then returns 504",
            Status: StatusCodes.Status504GatewayTimeout),
        new("token-malformed-response", ScenarioStage.Token,
            "The token endpoint returns 200 with an HTML page, as a proxy or WAF in front of B2C might"),

        // A 200 from the token endpoint, with an ID token that's wrong.
        new("id-token-missing", ScenarioStage.IdToken, "The token response has no id_token"),
        new("id-token-no-sub", ScenarioStage.IdToken, "The ID token has no sub claim"),
        new("id-token-expired", ScenarioStage.IdToken, "The ID token expired an hour ago"),
        new("id-token-wrong-audience", ScenarioStage.IdToken, "The ID token was issued to another client ID"),
        new("id-token-wrong-issuer", ScenarioStage.IdToken, "The ID token's issuer is another tenant"),
        new("id-token-bad-signature", ScenarioStage.IdToken, "The ID token's signature doesn't match the JWKS")
    ];

    private static readonly Dictionary<string, B2cScenario> ByName =
        All.ToDictionary(scenario => scenario.Name, StringComparer.OrdinalIgnoreCase);

    public static B2cScenario? Find(string? name) =>
        name is not null && ByName.TryGetValue(name, out var scenario) ? scenario : null;

    /// <summary>
    /// Splits <c>tester+server-error@example.com</c> into the user's address without the tag
    /// (<c>tester@example.com</c>) and the scenario. An address with no tag, or a tag that isn't a scenario, signs
    /// in successfully as the whole address.
    /// </summary>
    public static (string Email, B2cScenario Scenario) FromEmail(string email)
    {
        var trimmed = email.Trim();
        var at = trimmed.LastIndexOf('@');
        var plus = at > 0 ? trimmed.LastIndexOf('+', at) : -1;
        if (plus > 0 && Find(trimmed[(plus + 1)..at]) is { } tagged)
        {
            return (trimmed[..plus] + trimmed[at..], tagged);
        }

        return (trimmed, Find(Success)!);
    }
}
