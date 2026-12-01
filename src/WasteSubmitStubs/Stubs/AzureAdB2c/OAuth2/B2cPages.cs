using System.Text;
using System.Text.Encodings.Web;

namespace WasteSubmitStubs.Stubs.AzureAdB2c.OAuth2;

/// <summary>What the sign-in page posts back, kept in hidden fields so the stub needs no session.</summary>
public sealed record SignInRequest(string ClientId, string RedirectUri, string Scope, string? State, string? Nonce);

/// <summary>
/// The stub's own pages: its sign-in page, and the error page B2C shows when it can't send the user back to the
/// app. The sign-in page's labels match what waste-submit-journey-tests fills in on B2C's
/// (<c>test/support/sign-in.js</c>: a field labelled Email, one labelled Password, and a Sign in button), so the
/// journey tests sign in through the stub unchanged.
/// </summary>
public static class B2cPages
{
    private static readonly HtmlEncoder Html = HtmlEncoder.Default;

    public static IResult SignIn(SignInRequest request, string? email = null, string? error = null, int status = StatusCodes.Status200OK)
    {
        var page = new StringBuilder();
        page.Append($"""
            <h1>Sign in</h1>
            <p class="stub">Azure AD B2C stub. Any email address and password sign in. Synthetic data only.</p>
            """);
        if (error is not null)
        {
            page.Append($"""<div class="error" role="alert" id="error-summary">{Html.Encode(error)}</div>""");
        }

        page.Append($"""
            <form method="post" id="localAccountForm" novalidate>
              <input type="hidden" name="client_id" value="{Html.Encode(request.ClientId)}">
              <input type="hidden" name="redirect_uri" value="{Html.Encode(request.RedirectUri)}">
              <input type="hidden" name="scope" value="{Html.Encode(request.Scope)}">
              <input type="hidden" name="state" value="{Html.Encode(request.State ?? "")}">
              <input type="hidden" name="nonce" value="{Html.Encode(request.Nonce ?? "")}">
              <label for="email">Email address</label>
              <input type="email" id="email" name="email" autocomplete="off" value="{Html.Encode(email ?? "")}">
              <label for="password">Password</label>
              <input type="password" id="password" name="password" autocomplete="off">
              <label for="scenario">Response to simulate</label>
              <select id="scenario" name="scenario">
                <option value="">From the email address's +tag, or success</option>
            """);
        foreach (var group in B2cScenarios.All.GroupBy(scenario => scenario.Stage))
        {
            page.Append($"""<optgroup label="{Html.Encode(StageLabel(group.Key))}">""");
            foreach (var scenario in group)
            {
                page.Append($"""<option value="{Html.Encode(scenario.Name)}">{Html.Encode(scenario.Name)}: {Html.Encode(scenario.Summary)}</option>""");
            }

            page.Append("</optgroup>");
        }

        page.Append("""
              </select>
              <button type="submit" id="next" name="action" value="signin">Sign in</button>
              <button type="submit" id="cancel" name="action" value="cancel" class="secondary">Cancel</button>
              <button type="submit" id="forgotPassword" name="action" value="forgot" class="link">Forgot your password?</button>
            </form>
            """);

        return Page("Sign in", page.ToString(), status);
    }

    /// <summary>B2C's own error page, for a request it can't safely send back to the app.</summary>
    public static IResult Error(string description) => Page(
        "Sorry, but we're having trouble signing you in",
        $"""
         <h1>Sorry, but we're having trouble signing you in.</h1>
         <p id="error-description">{Html.Encode(description)}</p>
         """,
        StatusCodes.Status400BadRequest);

    public static IResult SignedOut() => Page(
        "Signed out",
        """<h1>You've signed out</h1><p class="stub">Azure AD B2C stub. No post_logout_redirect_uri was given.</p>""",
        StatusCodes.Status200OK);

    /// <summary>The token endpoint's page for <c>token-malformed-response</c>.</summary>
    public static string MalformedTokenResponse => "<html><body><h1>Request blocked</h1></body></html>";

    private static string StageLabel(ScenarioStage stage) => stage switch
    {
        ScenarioStage.Authorize => "On the redirect back to the app",
        ScenarioStage.Token => "From the token endpoint",
        _ => "In the ID token"
    };

    private static IResult Page(string title, string body, int status) => Results.Content($$"""
        <!DOCTYPE html>
        <html lang="en">
        <head>
          <meta charset="utf-8">
          <meta name="viewport" content="width=device-width, initial-scale=1">
          <title>{{Html.Encode(title)}} - Azure AD B2C stub</title>
          <style>
            body { font-family: Arial, sans-serif; max-width: 40rem; margin: 2rem auto; padding: 0 1rem; color: #0b0c0c; }
            label { display: block; font-weight: bold; margin-top: 1rem; }
            input, select { display: block; width: 100%; padding: .5rem; margin-top: .25rem; box-sizing: border-box; }
            button { margin-top: 1.5rem; margin-right: .5rem; padding: .5rem 1rem; }
            .stub { color: #505a5f; }
            .error { border: 3px solid #d4351c; padding: 1rem; margin-top: 1rem; }
            .link { background: none; border: none; color: #1d70b8; text-decoration: underline; cursor: pointer; }
          </style>
        </head>
        <body>
        <main>
        {{body}}
        </main>
        </body>
        </html>
        """, "text/html; charset=utf-8", Encoding.UTF8, status);
}
