using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Options;

namespace WasteSubmitStubs.Stubs.AzureAdB2c.OAuth2;

/// <summary>
/// Stubs B2C's logout endpoint, <c>GET {tenant}/{policy}/oauth2/v2.0/logout</c>. The stub has no session to end, so
/// it sends the browser to <c>post_logout_redirect_uri</c>, with <c>state</c> if given.
/// </summary>
/// <remarks>
/// Copied from, not re-implemented: the parameters in Microsoft's
/// <see href="https://learn.microsoft.com/en-us/azure/active-directory-b2c/openid-connect">OpenID Connect</see> docs
/// (ms.date 2025-03-21). The consumer: waste-submit-reg-packaging-fe, <c>getSignOutUrl</c> in
/// <c>src/server/plugins/azure-ad-b2c-auth.js</c>.
/// A stub rule, not B2C's: <c>post_logout_redirect_uri</c> must be on the same origin as a registered redirect URI,
/// so the stub can't be used as an open redirect.
/// </remarks>
public static class Logout
{
    public const string Route = "/{tenant}/{policy}/oauth2/v2.0/logout";

    public static RouteGroupBuilder MapLogout(this RouteGroupBuilder group)
    {
        group.MapGet(Route, (HttpContext context, IOptions<AzureAdB2cOptions> options) =>
        {
            var target = context.Request.Query["post_logout_redirect_uri"].ToString();
            if (target.Length == 0)
            {
                return B2cPages.SignedOut();
            }

            if (!Uri.TryCreate(target, UriKind.Absolute, out var uri) || !IsRegisteredOrigin(uri, options.Value))
            {
                return B2cPages.Error($"The post_logout_redirect_uri '{target}' isn't on the origin of any registered redirect URI.");
            }

            var state = context.Request.Query["state"].ToString();
            return Results.Redirect(state.Length == 0 ? target : QueryHelpers.AddQueryString(target, "state", state));
        });

        return group;
    }

    private static bool IsRegisteredOrigin(Uri target, AzureAdB2cOptions options) =>
        options.Clients.Values.SelectMany(client => client.RedirectUris)
            .Select(registered => Uri.TryCreate(registered, UriKind.Absolute, out var uri) ? uri : null)
            .Any(uri => uri is not null && Uri.Compare(uri, target, UriComponents.SchemeAndServer, UriFormat.Unescaped,
                StringComparison.OrdinalIgnoreCase) == 0);
}
