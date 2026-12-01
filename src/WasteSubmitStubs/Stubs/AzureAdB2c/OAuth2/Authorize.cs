using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Options;

namespace WasteSubmitStubs.Stubs.AzureAdB2c.OAuth2;

/// <summary>
/// Stubs B2C's authorize endpoint, <c>GET {tenant}/{policy}/oauth2/v2.0/authorize</c>: the start of the
/// authorisation code flow. It shows a sign-in page, or signs in <c>AutoSignInEmail</c> straight away, then sends
/// the browser back to the redirect URI with a code, or with the scenario's error.
/// </summary>
/// <remarks>
/// Copied from, not re-implemented:
/// <list type="bullet">
/// <item>Parameters and the redirect's <c>code</c>, <c>error</c>, <c>error_description</c> and <c>state</c>: Microsoft's
/// <see href="https://learn.microsoft.com/en-us/azure/active-directory-b2c/authorization-code-flow">authorization code
/// flow</see> (ms.date 2025-02-17).</item>
/// <item>What the consumer sends and reads: waste-submit-reg-packaging-fe, <c>src/server/plugins/azure-ad-b2c-auth.js</c>
/// and <c>src/server/routes/auth/index.js</c>, through
/// <c>@hapi/bell</c> 13.2.0 <c>lib/oauth.js</c>.</item>
/// <item>Sample: <c>samples/azure-ad-b2c/authorization-code-flow.md</c>.</item>
/// </list>
/// </remarks>
public static class Authorize
{
    public const string Route = "/{tenant}/{policy}/oauth2/v2.0/authorize";

    public static RouteGroupBuilder MapAuthorize(this RouteGroupBuilder group)
    {
        group.MapGet(Route, (string tenant, string policy, HttpContext context, IOptions<AzureAdB2cOptions> options, B2cTokens tokens) =>
        {
            var query = context.Request.Query;
            var request = new SignInRequest(query["client_id"].ToString(), query["redirect_uri"].ToString(),
                query["scope"].ToString(), NullIfEmpty(query["state"]), NullIfEmpty(query["nonce"]));

            if (Reject(request, tenant, options.Value) is { } rejected)
            {
                return rejected;
            }

            if (query["response_type"].ToString() != "code")
            {
                return RedirectWithError(request, "unsupported_response_type",
                    $"The stub supports response_type 'code' only, not '{query["response_type"]}'.");
            }

            if (!request.Scope.Split(' ').Contains("openid"))
            {
                return RedirectWithError(request, "invalid_request", "The scope must include 'openid'.");
            }

            var auto = options.Value.AutoSignInEmail;
            if (!string.IsNullOrWhiteSpace(auto))
            {
                var (email, scenario) = B2cScenarios.FromEmail(auto);
                return Complete(request, tenant, policy, email, scenario, tokens);
            }

            return B2cPages.SignIn(request);
        });

        // The sign-in page posts here. Read the form by hand: the stub has no antiforgery, as B2C's page has none
        // the app can see.
        group.MapPost(Route, async (string tenant, string policy, HttpContext context, IOptions<AzureAdB2cOptions> options, B2cTokens tokens) =>
        {
            var form = await context.Request.ReadFormAsync(context.RequestAborted);
            var request = new SignInRequest(form["client_id"].ToString(), form["redirect_uri"].ToString(),
                form["scope"].ToString(), NullIfEmpty(form["state"]), NullIfEmpty(form["nonce"]));

            if (Reject(request, tenant, options.Value) is { } rejected)
            {
                return rejected;
            }

            switch (form["action"].ToString())
            {
                case "cancel":
                    return Complete(request, tenant, policy, "", B2cScenarios.Find("user-cancelled")!, tokens);
                case "forgot":
                    return Complete(request, tenant, policy, "", B2cScenarios.Find("forgot-password")!, tokens);
            }

            var settings = options.Value;
            var typed = form["email"].ToString().Trim();
            var password = form["password"].ToString();

            // B2C keeps these on its own page; the app never hears about them.
            if (typed.Length == 0 || !typed.Contains('@'))
            {
                return B2cPages.SignIn(request, typed, "Please enter a valid email address.");
            }

            if (password.Length == 0)
            {
                return B2cPages.SignIn(request, typed, "Please enter your password.");
            }

            var (email, fromEmail) = B2cScenarios.FromEmail(typed);
            if (string.Equals(email, settings.UnknownEmail, StringComparison.OrdinalIgnoreCase))
            {
                return B2cPages.SignIn(request, typed, "We can't seem to find your account.");
            }

            if (password == settings.WrongPassword)
            {
                return B2cPages.SignIn(request, typed, "Invalid username or password.");
            }

            var scenario = B2cScenarios.Find(NullIfEmpty(form["scenario"])) ?? fromEmail;
            return Complete(request, tenant, policy, email, scenario, tokens);
        });

        return group;
    }

    /// <summary>
    /// The checks B2C makes before it trusts the redirect URI. It can't send these errors to the app, so it shows
    /// its own page.
    /// </summary>
    private static IResult? Reject(SignInRequest request, string tenant, AzureAdB2cOptions options)
    {
        if (!options.Clients.TryGetValue(request.ClientId, out var client))
        {
            return B2cPages.Error(
                $"AADB2C90018: The client ID '{request.ClientId}' specified in the request is not registered in tenant '{tenant}'.");
        }

        if (!client.RedirectUris.Contains(request.RedirectUri, StringComparer.Ordinal))
        {
            return B2cPages.Error(
                $"AADB2C90006: The redirect URI '{request.RedirectUri}' provided in the request is not registered for the client ID '{request.ClientId}'.");
        }

        return null;
    }

    private static IResult Complete(SignInRequest request, string tenant, string policy, string email, B2cScenario scenario, B2cTokens tokens)
    {
        if (scenario is { Stage: ScenarioStage.Authorize, Error: not null })
        {
            return RedirectWithError(request, scenario.Error, scenario.Description!);
        }

        var code = tokens.Protect(new B2cGrant(B2cGrant.Code, request.ClientId, request.RedirectUri, tenant, policy, email,
            scenario.Name, request.Scope, request.Nonce, DateTimeOffset.UtcNow.ToUnixTimeSeconds()));
        var state = scenario.Name == "state-mismatch" ? "stub-state-that-the-app-did-not-send" : request.State;

        return Redirect(request.RedirectUri, new Dictionary<string, string?> { ["code"] = code, ["state"] = state });
    }

    private static IResult RedirectWithError(SignInRequest request, string error, string description) =>
        Redirect(request.RedirectUri, new Dictionary<string, string?>
        {
            ["error"] = error,
            ["error_description"] = description,
            ["state"] = request.State
        });

    private static IResult Redirect(string uri, Dictionary<string, string?> parameters) =>
        Results.Redirect(QueryHelpers.AddQueryString(uri, parameters.Where(p => p.Value is not null)!));

    private static string? NullIfEmpty(string? value) => string.IsNullOrEmpty(value) ? null : value;
}
