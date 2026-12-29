using Microsoft.Extensions.Options;
using WasteSubmitStubs.Stubs.WasteOrganisations.Organisations;

namespace WasteSubmitStubs.Stubs.AzureAdB2c.OAuth2;

/// <summary>
/// Stubs B2C's token endpoint, <c>POST {tenant}/{policy}/oauth2/v2.0/token</c>, for the <c>authorization_code</c> and
/// <c>refresh_token</c> grants. The app's server calls it, not the browser.
/// </summary>
/// <remarks>
/// Copied from, not re-implemented:
/// <list type="bullet">
/// <item>Request, success fields and the <c>error</c> and <c>error_description</c> body: Microsoft's
/// <see href="https://learn.microsoft.com/en-us/azure/active-directory-b2c/authorization-code-flow">authorization code
/// flow</see> (ms.date 2025-02-17). It doesn't give the HTTP status of an error; the stub uses <c>401</c> for client
/// authentication failures and <c>400</c> for the rest, as RFC 6749 section 5.2 does.</item>
/// <item>ID token claims: Microsoft's <see href="https://learn.microsoft.com/en-us/azure/active-directory-b2c/tokens-overview">tokens
/// overview</see> (ms.date 2025-02-17). <c>emails</c>, <c>name</c> and <c>oid</c> depend on the policy's claims.</item>
/// <item>What the consumer sends and reads: waste-submit-reg-packaging-fe, <c>src/server/plugins/azure-ad-b2c-auth.js</c>,
/// the client secret in the form body
/// (<c>useParamsAuth</c>), and the profile from the ID token's claims.</item>
/// <item>Sample: <c>samples/azure-ad-b2c/authorization-code-flow.md</c>.</item>
/// </list>
/// </remarks>
public static class Token
{
    public const string Route = "/{tenant}/{policy}/oauth2/v2.0/token";

    /// <summary>
    /// The claim with the 6-digit reference numbers of the user's organisations, separated by commas. The name is the one
    /// in the real policies' metadata (<c>claims_supported</c>). Every test user here has one organisation.
    /// </summary>
    public const string OrganisationReferenceNumbersClaim = "orgIds";

    private const int RefreshTokenLifetimeSeconds = 1209600; // 14 days, B2C's default.

    public static RouteGroupBuilder MapToken(this RouteGroupBuilder group)
    {
        group.MapPost(Route, async (string tenant, string policy, HttpContext context, IOptions<AzureAdB2cOptions> options, B2cTokens tokens,
            OrganisationsCatalogue organisations) =>
        {
            var settings = options.Value;
            if (!context.Request.HasFormContentType)
            {
                return Error(StatusCodes.Status400BadRequest, "invalid_request", "AADB2C90083: The request is missing required parameter: grant_type.");
            }

            var form = await context.Request.ReadFormAsync(context.RequestAborted);
            var grantType = form["grant_type"].ToString();
            var clientId = form["client_id"].ToString();
            var clientSecret = form["client_secret"].ToString();

            if (grantType.Length == 0)
            {
                return Error(StatusCodes.Status400BadRequest, "invalid_request", "AADB2C90083: The request is missing required parameter: grant_type.");
            }

            if (!settings.Clients.TryGetValue(clientId, out var client))
            {
                return Error(StatusCodes.Status401Unauthorized, "invalid_client",
                    $"AADB2C90018: The client ID '{clientId}' specified in the request is not registered in tenant '{tenant}'.");
            }

            if (clientSecret.Length == 0)
            {
                return Error(StatusCodes.Status401Unauthorized, "invalid_client",
                    "AADB2C90079: Clients must send a client_secret when redeeming a confidential grant.");
            }

            if (clientSecret != client.Secret)
            {
                return Error(StatusCodes.Status401Unauthorized, "invalid_client",
                    "AADB2C90081: The specified client_secret does not match the expected value for this client. Please correct the client_secret and try again.");
            }

            B2cGrant? grant;
            switch (grantType)
            {
                case "authorization_code":
                    grant = tokens.Unprotect(form["code"]);
                    if (grant?.Type != B2cGrant.Code)
                    {
                        return Error(StatusCodes.Status400BadRequest, "invalid_grant", "The provided authorization code is not one the stub issued.");
                    }

                    if (grant.RedirectUri != form["redirect_uri"].ToString())
                    {
                        return Error(StatusCodes.Status400BadRequest, "invalid_grant",
                            "The redirect_uri doesn't match the one the authorization code was issued for.");
                    }

                    if (DateTimeOffset.UtcNow.ToUnixTimeSeconds() - grant.IssuedAt > settings.CodeLifetimeSeconds)
                    {
                        return Error(StatusCodes.Status400BadRequest, "invalid_grant",
                            "AADB2C90080: The provided grant has expired. Please re-authenticate and try again.");
                    }

                    break;
                case "refresh_token":
                    grant = tokens.Unprotect(form["refresh_token"]);
                    if (grant?.Type != B2cGrant.Refresh)
                    {
                        return Error(StatusCodes.Status400BadRequest, "invalid_grant", "The provided refresh token is not one the stub issued.");
                    }

                    break;
                default:
                    return Error(StatusCodes.Status400BadRequest, "unsupported_grant_type",
                        $"The stub supports authorization_code and refresh_token, not '{grantType}'.");
            }

            if (!string.Equals(grant.ClientId, clientId, StringComparison.OrdinalIgnoreCase))
            {
                return Error(StatusCodes.Status400BadRequest, "invalid_grant", "The provided grant was issued to another client ID.");
            }

            if (!string.Equals(grant.Policy, policy, StringComparison.OrdinalIgnoreCase))
            {
                return Error(StatusCodes.Status400BadRequest, "invalid_grant",
                    $"AADB2C90088: The provided grant has not been issued for this endpoint. Actual Value : {policy} and Expected Value : {grant.Policy}");
            }

            var scenario = B2cScenarios.Find(grant.Scenario) ?? B2cScenarios.Find(B2cScenarios.Success)!;
            switch (scenario.Name)
            {
                case "token-timeout":
                    await Latency.SimulatedLatency.Wait(settings.TokenTimeoutMs, 0, context.RequestAborted);
                    return Results.Json(new { error = "gateway_timeout", error_description = "The upstream server didn't respond in time." },
                        statusCode: StatusCodes.Status504GatewayTimeout);
                case "token-malformed-response":
                    return Results.Content(B2cPages.MalformedTokenResponse, "text/html; charset=utf-8");
            }

            if (scenario is { Stage: ScenarioStage.Token, Error: not null })
            {
                return Error(scenario.Status, scenario.Error, scenario.Description!);
            }

            return Results.Json(Issue(grant, scenario, AzureAdB2cEndpoints.Issuer(context, settings.TenantId), settings, tokens,
                organisations.FindUser(grant.Email)));
        });

        return group;
    }

    private static Dictionary<string, object> Issue(B2cGrant grant, B2cScenario scenario, string issuer, AzureAdB2cOptions settings, B2cTokens tokens,
        SignedInUser? testUser)
    {
        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var refresh = tokens.Protect(grant with { Type = B2cGrant.Refresh, IssuedAt = now });
        var response = new Dictionary<string, object>
        {
            ["token_type"] = "Bearer",
            ["not_before"] = now,
            ["scope"] = grant.Scope,
            ["refresh_token"] = refresh,
            ["refresh_token_expires_in"] = RefreshTokenLifetimeSeconds
        };

        if (scenario.Name != "id-token-missing")
        {
            response["id_token"] = tokens.Sign(IdTokenClaims(grant, scenario, issuer, now, settings, testUser), scenario.Name == "id-token-bad-signature");
            response["id_token_expires_in"] = settings.IdTokenLifetimeSeconds;
        }

        // B2C returns an access token only when the scope asks for one, by naming the client ID or an API's scope.
        if (grant.Scope.Split(' ').Contains(grant.ClientId, StringComparer.OrdinalIgnoreCase))
        {
            var claims = IdTokenClaims(grant, B2cScenarios.Find(B2cScenarios.Success)!, issuer, now, settings, testUser);
            claims["scp"] = "user_impersonation";
            response["access_token"] = tokens.Sign(claims);
            response["expires_in"] = settings.IdTokenLifetimeSeconds;
        }

        return response;
    }

    private static Dictionary<string, object?> IdTokenClaims(B2cGrant grant, B2cScenario scenario, string issuer, long now, AzureAdB2cOptions settings,
        SignedInUser? testUser)
    {
        var objectId = (testUser?.UserId ?? B2cTokens.ObjectId(grant.Email)).ToString();
        var expires = scenario.Name == "id-token-expired" ? now - 3600 : now + settings.IdTokenLifetimeSeconds;
        var claims = new Dictionary<string, object?>
        {
            ["exp"] = expires,
            ["nbf"] = scenario.Name == "id-token-expired" ? expires - settings.IdTokenLifetimeSeconds : now,
            ["ver"] = "1.0",
            ["iss"] = scenario.Name == "id-token-wrong-issuer"
                ? issuer.Replace(settings.TenantId.ToString(), Datasets.DeterministicGuid.Create("azure-ad-b2c/other-tenant").ToString())
                : issuer,
            ["sub"] = objectId,
            ["aud"] = scenario.Name == "id-token-wrong-audience"
                ? Datasets.DeterministicGuid.Create("azure-ad-b2c/other-client").ToString()
                : grant.ClientId,
            ["iat"] = now,
            ["auth_time"] = grant.IssuedAt,
            ["oid"] = objectId,
            ["emails"] = new[] { grant.Email },
            ["name"] = grant.Email.Split('@')[0],
            ["tfp"] = grant.Policy
        };

        if (grant.Nonce is not null)
        {
            claims["nonce"] = grant.Nonce;
        }

        if (testUser is not null)
        {
            claims[OrganisationReferenceNumbersClaim] = testUser.OrganisationReferenceNumber;
        }

        if (scenario.Name == "id-token-no-sub")
        {
            claims.Remove("sub");
        }

        return claims;
    }

    private static IResult Error(int status, string error, string description) =>
        Results.Json(new { error, error_description = description }, statusCode: status);
}
