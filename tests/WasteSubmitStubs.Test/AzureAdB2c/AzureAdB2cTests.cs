using System.Diagnostics;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.WebUtilities;
using WasteSubmitStubs.Stubs.AzureAdB2c;

namespace WasteSubmitStubs.Test.AzureAdB2c;

public class AzureAdB2cTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    private const string ClientId = "3f6c2d1a-9b8e-4c7d-a6f5-e4d3c2b1a090";
    private const string Secret = "stub-client-secret";
    private const string RedirectUri = "http://localhost:3000/signin-oidc";
    private const string Authority = "/azure-ad-b2c/stub.onmicrosoft.com/B2C_1A_EPR_SignUpSignIn";
    private const string State = "abcdefghijklmnopqrstuv";
    private const string Nonce = "nonce-123";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private static HttpClient NoRedirects(WebApplicationFactory<Program> app) =>
        app.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

    private WebApplicationFactory<Program> With(params (string Key, string Value)[] settings) => factory.WithWebHostBuilder(builder =>
    {
        foreach (var (key, value) in settings)
        {
            builder.UseSetting(key, value);
        }
    });

    private static string AuthorizeUrl(string clientId = ClientId, string redirectUri = RedirectUri,
        string responseType = "code", string scope = "openid profile offline_access") =>
        QueryHelpers.AddQueryString(Authority + "/oauth2/v2.0/authorize", new Dictionary<string, string?>
        {
            ["client_id"] = clientId,
            ["response_type"] = responseType,
            ["redirect_uri"] = redirectUri,
            ["scope"] = scope,
            ["state"] = State,
            ["nonce"] = Nonce
        });

    private static Task<HttpResponseMessage> PostSignIn(HttpClient client, string email, string password = "any-password",
        string scenario = "", string action = "signin", string scope = "openid profile offline_access") =>
        client.PostAsync(Authority + "/oauth2/v2.0/authorize", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["client_id"] = ClientId,
            ["redirect_uri"] = RedirectUri,
            ["scope"] = scope,
            ["state"] = State,
            ["nonce"] = Nonce,
            ["email"] = email,
            ["password"] = password,
            ["scenario"] = scenario,
            ["action"] = action
        }), Token);

    private static Dictionary<string, string> RedirectQuery(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var location = response.Headers.Location!;
        Assert.StartsWith(RedirectUri + "?", location.ToString());
        return QueryHelpers.ParseQuery(location.Query).ToDictionary(pair => pair.Key, pair => pair.Value.ToString());
    }

    private static async Task<string> SignInForCode(HttpClient client, string email, string scenario = "", string scope = "openid profile offline_access")
    {
        using var response = await PostSignIn(client, email, scenario: scenario, scope: scope);
        var query = RedirectQuery(response);
        Assert.Equal(State, query["state"]);
        return query["code"];
    }

    private static Task<HttpResponseMessage> Redeem(HttpClient client, string code, string clientSecret = Secret,
        string redirectUri = RedirectUri, string authority = Authority, string grantType = "authorization_code") =>
        client.PostAsync(authority + "/oauth2/v2.0/token", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["grant_type"] = grantType,
            ["code"] = code,
            ["redirect_uri"] = redirectUri,
            ["client_id"] = ClientId,
            ["client_secret"] = clientSecret
        }), Token);

    private static async Task<JsonElement> Json(HttpResponseMessage response) =>
        JsonSerializer.Deserialize<JsonElement>(await response.Content.ReadAsStringAsync(Token));

    private static JsonElement Claims(string jwt) =>
        JsonSerializer.Deserialize<JsonElement>(WebEncoders.Base64UrlDecode(jwt.Split('.')[1]));

    private async Task<JsonElement> SignInForTokens(string email, string scenario = "")
    {
        var client = NoRedirects(factory);
        var code = await SignInForCode(client, email, scenario);
        using var response = await Redeem(client, code);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await Json(response);
    }

    private async Task<bool> SignatureIsValid(string jwt)
    {
        var keys = await Json(await factory.CreateClient().GetAsync(Authority + "/discovery/v2.0/keys", Token));
        var key = keys.GetProperty("keys")[0];
        using var rsa = RSA.Create(new RSAParameters
        {
            Modulus = WebEncoders.Base64UrlDecode(key.GetProperty("n").GetString()!),
            Exponent = WebEncoders.Base64UrlDecode(key.GetProperty("e").GetString()!)
        });
        var parts = jwt.Split('.');
        return rsa.VerifyData(Encoding.ASCII.GetBytes(parts[0] + "." + parts[1]), WebEncoders.Base64UrlDecode(parts[2]),
            HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
    }

    // The sign-in page

    [Fact]
    public async Task Authorize_ShowsASignInPageWithTheFieldsTheJourneyTestsFillIn()
    {
        using var response = await NoRedirects(factory).GetAsync(AuthorizeUrl(), Token);
        var page = await response.Content.ReadAsStringAsync(Token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("""<label for="email">Email address</label>""", page);
        Assert.Contains("""<label for="password">Password</label>""", page);
        Assert.Contains(">Sign in</button>", page);
        Assert.Contains($"""name="state" value="{State}" """.TrimEnd(), page);
        Assert.All(B2cScenarios.All, scenario => Assert.Contains($"""<option value="{scenario.Name}">""", page));
    }

    [Fact]
    public async Task Authorize_EncodesWhatItEchoesBack()
    {
        var url = AuthorizeUrl().Replace(State, Uri.EscapeDataString("\"><script>alert(1)</script>"));

        var page = await NoRedirects(factory).GetStringAsync(url, Token);

        Assert.DoesNotContain("<script>alert(1)</script>", page);
    }

    [Fact]
    public async Task Authorize_ForAnUnknownClient_ShowsB2CsErrorPage()
    {
        using var response = await NoRedirects(factory).GetAsync(AuthorizeUrl(clientId: "00000000-0000-4000-8000-000000000000"), Token);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("AADB2C90018", await response.Content.ReadAsStringAsync(Token));
    }

    [Fact]
    public async Task Authorize_ForAnUnregisteredRedirectUri_ShowsB2CsErrorPageRatherThanRedirecting()
    {
        using var response = await NoRedirects(factory).GetAsync(AuthorizeUrl(redirectUri: "https://attacker.example.com/signin-oidc"), Token);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("AADB2C90006", await response.Content.ReadAsStringAsync(Token));
    }

    [Theory]
    [InlineData("token", "openid", "unsupported_response_type")]
    [InlineData("code", "profile", "invalid_request")]
    public async Task Authorize_WithABadParameter_RedirectsWithAnError(string responseType, string scope, string error)
    {
        using var response = await NoRedirects(factory).GetAsync(AuthorizeUrl(responseType: responseType, scope: scope), Token);

        var query = RedirectQuery(response);
        Assert.Equal(error, query["error"]);
        Assert.Equal(State, query["state"]);
    }

    [Theory]
    [InlineData("", "any-password", "Please enter a valid email address.")]
    [InlineData("tester@example.com", "", "Please enter your password.")]
    [InlineData("not-registered@example.com", "any-password", "We can&#x27;t seem to find your account.")]
    [InlineData("tester@example.com", "wrong-password", "Invalid username or password.")]
    public async Task SignIn_ThatB2CRejectsOnItsOwnPage_StaysOnThePage(string email, string password, string message)
    {
        using var response = await PostSignIn(NoRedirects(factory), email, password);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains(message, await response.Content.ReadAsStringAsync(Token));
    }

    // Errors on the redirect back to the app

    public static TheoryData<string> AuthorizeErrors() =>
        new(B2cScenarios.All.Where(s => s is { Stage: ScenarioStage.Authorize, Error: not null }).Select(s => s.Name));

    [Theory]
    [MemberData(nameof(AuthorizeErrors))]
    public async Task SignIn_WithAnErrorScenarioTag_RedirectsWithB2CsErrorAndTheState(string name)
    {
        var scenario = B2cScenarios.Find(name)!;

        using var response = await PostSignIn(NoRedirects(factory), $"tester+{name}@example.com");

        var query = RedirectQuery(response);
        Assert.Equal(scenario.Error, query["error"]);
        Assert.Equal(scenario.Description, query["error_description"]);
        Assert.StartsWith("AADB2C", query["error_description"]);
        Assert.Equal(State, query["state"]);
        Assert.False(query.ContainsKey("code"));
    }

    [Fact]
    public async Task SignIn_ScenarioChosenOnThePage_OverridesTheEmailTag()
    {
        using var response = await PostSignIn(NoRedirects(factory), "tester+server-error@example.com", scenario: "user-cancelled");

        Assert.Equal("access_denied", RedirectQuery(response)["error"]);
    }

    [Theory]
    [InlineData("cancel", "AADB2C90091")]
    [InlineData("forgot", "AADB2C90118")]
    public async Task CancelAndForgotPassword_RedirectWithAccessDenied(string action, string code)
    {
        using var response = await PostSignIn(NoRedirects(factory), "", "", action: action);

        var query = RedirectQuery(response);
        Assert.Equal("access_denied", query["error"]);
        Assert.StartsWith(code, query["error_description"]);
    }

    [Fact]
    public async Task StateMismatch_ReturnsACodeWithAStateTheAppDidNotSend()
    {
        using var response = await PostSignIn(NoRedirects(factory), "tester+state-mismatch@example.com");

        var query = RedirectQuery(response);
        Assert.True(query.ContainsKey("code"));
        Assert.NotEqual(State, query["state"]);
    }

    [Fact]
    public async Task AutoSignInEmail_SkipsTheSignInPage()
    {
        using var app = With(("AzureAdB2c:AutoSignInEmail", "perf-user@example.com"));

        using var response = await NoRedirects(app).GetAsync(AuthorizeUrl(), Token);

        Assert.True(RedirectQuery(response).ContainsKey("code"));
    }

    [Fact]
    public async Task AutoSignInEmail_WithAScenarioTag_ReturnsThatScenario()
    {
        using var app = With(("AzureAdB2c:AutoSignInEmail", "perf-user+service-unavailable@example.com"));

        using var response = await NoRedirects(app).GetAsync(AuthorizeUrl(), Token);

        Assert.Equal("temporarily_unavailable", RedirectQuery(response)["error"]);
    }

    // Success

    [Fact]
    public async Task Success_ReturnsASignedIdTokenForTheUserWithoutTheTag()
    {
        var tokens = await SignInForTokens("tester@example.com");
        var tagged = await SignInForTokens("tester+success@example.com");

        var idToken = tokens.GetProperty("id_token").GetString()!;
        var claims = Claims(idToken);
        var expectedSub = B2cTokens.ObjectId("tester@example.com").ToString();

        Assert.Equal("Bearer", tokens.GetProperty("token_type").GetString());
        Assert.True(tokens.TryGetProperty("refresh_token", out _));
        Assert.False(tokens.TryGetProperty("access_token", out _));
        Assert.Equal(expectedSub, claims.GetProperty("sub").GetString());
        Assert.Equal(expectedSub, Claims(tagged.GetProperty("id_token").GetString()!).GetProperty("sub").GetString());
        Assert.Equal(ClientId, claims.GetProperty("aud").GetString());
        Assert.Equal(Nonce, claims.GetProperty("nonce").GetString());
        Assert.Equal("B2C_1A_EPR_SignUpSignIn", claims.GetProperty("tfp").GetString());
        Assert.Equal("tester@example.com", claims.GetProperty("emails")[0].GetString());
        Assert.EndsWith("/azure-ad-b2c/8a2f6b1e-3c4d-4e5f-9a6b-7c8d9e0f1a2b/v2.0/", claims.GetProperty("iss").GetString());
        Assert.True(claims.GetProperty("exp").GetInt64() > DateTimeOffset.UtcNow.ToUnixTimeSeconds());
        Assert.True(await SignatureIsValid(idToken));
    }

    [Fact]
    public async Task Success_WithTheClientIdAsAScope_AlsoReturnsAnAccessToken()
    {
        var client = NoRedirects(factory);
        var code = await SignInForCode(client, "tester@example.com", scope: $"openid offline_access {ClientId}");

        using var response = await Redeem(client, code);

        Assert.True((await Json(response)).TryGetProperty("access_token", out _));
    }

    [Fact]
    public async Task RefreshToken_IssuesNewTokensForTheSameUser()
    {
        var client = NoRedirects(factory);
        var tokens = await SignInForTokens("tester@example.com");

        using var response = await client.PostAsync(Authority + "/oauth2/v2.0/token", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["grant_type"] = "refresh_token",
            ["refresh_token"] = tokens.GetProperty("refresh_token").GetString()!,
            ["client_id"] = ClientId,
            ["client_secret"] = Secret
        }), Token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(B2cTokens.ObjectId("tester@example.com").ToString(),
            Claims((await Json(response)).GetProperty("id_token").GetString()!).GetProperty("sub").GetString());
    }

    // The organisation's reference number

    [Theory]
    [InlineData("test+directproducer@ee.com", "165282", "79d0deab-c22d-4c30-8082-508ff8dc1bd7")]
    [InlineData("test.account1+dev9+1784615966009+09640-DONT_USE@example.com", "110000", "94bfd894-8f64-4f8d-9975-259d08786c2b")]
    [InlineData("test.account1+dev9+1782714726947+48306-DONT_USE@example.com", "110002", "972111c5-42d1-4aaa-a076-bd61098a75c7")]
    [InlineData("compliancescheme+dev9+09494@ee.com", "179529", "c5fb9c4e-4fb1-407a-88ec-b40b70da3fc8")]
    [InlineData("directproducer+dev9+58976@ee.com", "179580", "40532c55-5a25-422f-896e-195669102830")]
    [InlineData("directproducer+dev9+95427@ee.com", "179581", "4262fea3-86a6-40ec-a1af-ad526988548b")]
    [InlineData("directproducer+dev9+31907@ee.com", "179582", "930e42ee-843f-4177-967d-d67dc9ccc292")]
    [InlineData("directproducer+dev9+48468@ee.com", "179583", "3285d192-9ff8-4daf-8a53-67c6f422d364")]
    [InlineData("directproducer+dev9+24945@ee.com", "179584", "63130a4d-57ca-4aba-acbe-92a7dc678e16")]
    [InlineData("directproducer+dev9+77943@ee.com", "179585", "b39cdf24-6946-4130-8183-93c9ca97009c")]
    [InlineData("directproducer+dev9+67279@ee.com", "179586", "0a8514ac-9b05-456a-b6ad-6e2b10bb15fe")]
    [InlineData("Test+DirectProducer@EE.com", "165282", "79d0deab-c22d-4c30-8082-508ff8dc1bd7")]
    [InlineData("  test+directproducer@ee.com ", "165282", "79d0deab-c22d-4c30-8082-508ff8dc1bd7")]
    [InlineData("test+directproducer+success@ee.com", "165282", "79d0deab-c22d-4c30-8082-508ff8dc1bd7")]
    public async Task ATestOrganisationsEmail_GivesATokenWithItsReferenceNumberAndUserId(string email, string referenceNumber, string userId)
    {
        var claims = Claims((await SignInForTokens(email)).GetProperty("id_token").GetString()!);

        Assert.Equal(referenceNumber, claims.GetProperty("orgIds").GetString());
        Assert.Equal(userId, claims.GetProperty("sub").GetString());
        Assert.Equal(userId, claims.GetProperty("oid").GetString());
    }

    [Theory]
    [InlineData("tester@example.com")]
    [InlineData("test+directproducer+other@ee.com")]
    [InlineData("test@ee.com")]
    [InlineData("test+success@ee.com")]
    [InlineData("test+directproducer@ee.com.example.com")]
    public async Task AnyOtherEmail_GivesATokenWithNoReferenceNumber(string email)
    {
        var claims = Claims((await SignInForTokens(email)).GetProperty("id_token").GetString()!);

        Assert.False(claims.TryGetProperty("orgIds", out _));
        Assert.NotEqual("79d0deab-c22d-4c30-8082-508ff8dc1bd7", claims.GetProperty("sub").GetString());
        Assert.Equal(claims.GetProperty("sub").GetString(), claims.GetProperty("oid").GetString());
    }

    [Fact]
    public async Task ATestOrganisationsAccessToken_HasTheReferenceNumberAndUserIdToo()
    {
        var client = NoRedirects(factory);
        var code = await SignInForCode(client, "test+directproducer@ee.com", scope: $"openid {ClientId}");

        using var response = await client.PostAsync(Authority + "/oauth2/v2.0/token", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["grant_type"] = "authorization_code",
            ["code"] = code,
            ["redirect_uri"] = RedirectUri,
            ["client_id"] = ClientId,
            ["client_secret"] = Secret
        }), Token);

        var claims = Claims((await Json(response)).GetProperty("access_token").GetString()!);
        Assert.Equal("165282", claims.GetProperty("orgIds").GetString());
        Assert.Equal("79d0deab-c22d-4c30-8082-508ff8dc1bd7", claims.GetProperty("sub").GetString());
    }

    [Fact]
    public async Task ATestOrganisationsEmail_StillGivesTheScenarioAsked()
    {
        var claims = Claims((await SignInForTokens("test+directproducer+id-token-no-sub@ee.com")).GetProperty("id_token").GetString()!);

        Assert.False(claims.TryGetProperty("sub", out _));
        Assert.Equal("165282", claims.GetProperty("orgIds").GetString());
    }

    [Fact]
    public async Task AutoSignIn_AsATestOrganisationsEmail_GivesItsReferenceNumber()
    {
        var client = NoRedirects(With(("AzureAdB2c:AutoSignInEmail", "test+directproducer@ee.com")));
        using var redirect = await client.GetAsync(AuthorizeUrl(), Token);

        using var response = await client.PostAsync(Authority + "/oauth2/v2.0/token", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["grant_type"] = "authorization_code",
            ["code"] = RedirectQuery(redirect)["code"],
            ["redirect_uri"] = RedirectUri,
            ["client_id"] = ClientId,
            ["client_secret"] = Secret
        }), Token);

        Assert.Equal("165282", Claims((await Json(response)).GetProperty("id_token").GetString()!).GetProperty("orgIds").GetString());
    }

    [Fact]
    public async Task RefreshToken_KeepsTheReferenceNumber()
    {
        var tokens = await SignInForTokens("test+directproducer@ee.com");

        using var response = await NoRedirects(factory).PostAsync(Authority + "/oauth2/v2.0/token", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["grant_type"] = "refresh_token",
            ["refresh_token"] = tokens.GetProperty("refresh_token").GetString()!,
            ["client_id"] = ClientId,
            ["client_secret"] = Secret
        }), Token);

        Assert.Equal("165282", Claims((await Json(response)).GetProperty("id_token").GetString()!).GetProperty("orgIds").GetString());
    }

    // Errors from the token endpoint

    public static TheoryData<string> TokenErrors() =>
        new(B2cScenarios.All.Where(s => s is { Stage: ScenarioStage.Token, Error: not null }).Select(s => s.Name));

    [Theory]
    [MemberData(nameof(TokenErrors))]
    public async Task TokenErrorScenario_ReturnsB2CsErrorBodyAndStatus(string name)
    {
        var scenario = B2cScenarios.Find(name)!;
        var client = NoRedirects(factory);
        var code = await SignInForCode(client, $"tester+{name}@example.com");

        using var response = await Redeem(client, code);
        var body = await Json(response);

        Assert.Equal(scenario.Status, (int)response.StatusCode);
        Assert.Equal(scenario.Error, body.GetProperty("error").GetString());
        Assert.Equal(scenario.Description, body.GetProperty("error_description").GetString());
    }

    [Fact]
    public async Task TokenTimeout_WaitsThenReturns504()
    {
        using var app = With(("AzureAdB2c:TokenTimeoutMs", "400"));
        var client = NoRedirects(app);
        var code = await SignInForCode(client, "tester+token-timeout@example.com");

        var stopwatch = Stopwatch.StartNew();
        using var response = await Redeem(client, code);

        Assert.Equal(HttpStatusCode.GatewayTimeout, response.StatusCode);
        Assert.True(stopwatch.Elapsed >= TimeSpan.FromMilliseconds(400), $"took {stopwatch.Elapsed.TotalMilliseconds} ms");
    }

    [Fact]
    public async Task TokenMalformedResponse_Returns200WithHtml()
    {
        var client = NoRedirects(factory);
        var code = await SignInForCode(client, "tester+token-malformed-response@example.com");

        using var response = await Redeem(client, code);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/html", response.Content.Headers.ContentType!.MediaType);
    }

    [Fact]
    public async Task WrongClientSecret_Returns401InvalidClient()
    {
        var client = NoRedirects(factory);
        var code = await SignInForCode(client, "tester@example.com");

        using var response = await Redeem(client, code, clientSecret: "not-the-secret");
        var body = await Json(response);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("invalid_client", body.GetProperty("error").GetString());
        Assert.StartsWith("AADB2C90081", body.GetProperty("error_description").GetString());
    }

    [Fact]
    public async Task MissingClientSecret_Returns401WithAADB2C90079()
    {
        var client = NoRedirects(factory);
        var code = await SignInForCode(client, "tester@example.com");

        using var response = await Redeem(client, code, clientSecret: "");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.StartsWith("AADB2C90079", (await Json(response)).GetProperty("error_description").GetString());
    }

    [Fact]
    public async Task MissingGrantType_Returns400WithAADB2C90083()
    {
        using var response = await Redeem(NoRedirects(factory), "anything", grantType: "");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.StartsWith("AADB2C90083", (await Json(response)).GetProperty("error_description").GetString());
    }

    [Theory]
    [InlineData("not-a-code", RedirectUri, Authority, "invalid_grant")]
    [InlineData(null, "http://localhost:3000/other", Authority, "invalid_grant")]
    [InlineData(null, RedirectUri, "/azure-ad-b2c/stub.onmicrosoft.com/B2C_1A_Other", "invalid_grant")]
    public async Task ACodeThatDoesNotMatchTheRequest_Returns400InvalidGrant(string? code, string redirectUri, string authority, string error)
    {
        var client = NoRedirects(factory);
        code ??= await SignInForCode(client, "tester@example.com");

        using var response = await Redeem(client, code, redirectUri: redirectUri, authority: authority);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(error, (await Json(response)).GetProperty("error").GetString());
    }

    [Fact]
    public async Task AnEditedCode_IsRejected()
    {
        var client = NoRedirects(factory);
        var code = await SignInForCode(client, "tester+token-server-error@example.com");
        var parts = code.Split('.');
        var payload = Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(parts[0])).Replace("token-server-error", "success");
        var edited = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(payload)) + "." + parts[1];

        using var response = await Redeem(client, edited);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task AnExpiredCode_Returns400WithAADB2C90080()
    {
        using var app = With(("AzureAdB2c:CodeLifetimeSeconds", "1"));
        var client = NoRedirects(app);
        var code = await SignInForCode(client, "tester@example.com");
        await Task.Delay(TimeSpan.FromSeconds(2.2), Token);

        using var response = await Redeem(client, code);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.StartsWith("AADB2C90080", (await Json(response)).GetProperty("error_description").GetString());
    }

    // A 200 with an ID token that's wrong

    [Fact]
    public async Task IdTokenMissing_ReturnsNoIdToken()
    {
        var tokens = await SignInForTokens("tester+id-token-missing@example.com");

        Assert.False(tokens.TryGetProperty("id_token", out _));
        Assert.True(tokens.TryGetProperty("refresh_token", out _));
    }

    [Fact]
    public async Task IdTokenNoSub_HasNoSubClaim()
    {
        var claims = Claims((await SignInForTokens("tester+id-token-no-sub@example.com")).GetProperty("id_token").GetString()!);

        Assert.False(claims.TryGetProperty("sub", out _));
    }

    [Fact]
    public async Task IdTokenExpired_HasAnExpiryInThePast()
    {
        var claims = Claims((await SignInForTokens("tester+id-token-expired@example.com")).GetProperty("id_token").GetString()!);

        Assert.True(claims.GetProperty("exp").GetInt64() < DateTimeOffset.UtcNow.ToUnixTimeSeconds());
    }

    [Theory]
    [InlineData("id-token-wrong-audience", "aud")]
    [InlineData("id-token-wrong-issuer", "iss")]
    public async Task IdTokenWrongClaim_DiffersFromASuccessfulSignIn(string scenario, string claim)
    {
        var good = Claims((await SignInForTokens("tester@example.com")).GetProperty("id_token").GetString()!);
        var bad = Claims((await SignInForTokens($"tester+{scenario}@example.com")).GetProperty("id_token").GetString()!);

        Assert.NotEqual(good.GetProperty(claim).GetString(), bad.GetProperty(claim).GetString());
    }

    [Fact]
    public async Task IdTokenBadSignature_DoesNotVerifyAgainstTheJwks()
    {
        var idToken = (await SignInForTokens("tester+id-token-bad-signature@example.com")).GetProperty("id_token").GetString()!;

        Assert.False(await SignatureIsValid(idToken));
    }

    // Logout and discovery

    [Fact]
    public async Task Logout_RedirectsToARegisteredOriginWithTheState()
    {
        using var response = await NoRedirects(factory).GetAsync(
            Authority + "/oauth2/v2.0/logout?post_logout_redirect_uri=http%3A%2F%2Flocalhost%3A3000%2F&state=s1", Token);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("http://localhost:3000/?state=s1", response.Headers.Location!.ToString());
    }

    [Fact]
    public async Task Logout_ToAnotherOrigin_IsRefused()
    {
        using var response = await NoRedirects(factory).GetAsync(
            Authority + "/oauth2/v2.0/logout?post_logout_redirect_uri=https%3A%2F%2Fattacker.example.com%2F", Token);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task OpenIdConfiguration_PointsAtTheStubsEndpoints()
    {
        var metadata = await Json(await factory.CreateClient().GetAsync(Authority + "/v2.0/.well-known/openid-configuration", Token));

        Assert.EndsWith(Authority + "/oauth2/v2.0/authorize", metadata.GetProperty("authorization_endpoint").GetString());
        Assert.EndsWith(Authority + "/oauth2/v2.0/token", metadata.GetProperty("token_endpoint").GetString());
        Assert.EndsWith(Authority + "/discovery/v2.0/keys", metadata.GetProperty("jwks_uri").GetString());
    }

    // Admin and fallback

    [Fact]
    public async Task AdminInfo_DescribesTheStubWithoutClientSecrets()
    {
        var body = await factory.CreateClient().GetStringAsync("/admin/info", Token);
        var info = JsonSerializer.Deserialize<JsonElement>(body).GetProperty("stubs").GetProperty("azure-ad-b2c");

        Assert.Equal(ClientId, info.GetProperty("clients")[0].GetProperty("clientId").GetString());
        Assert.Equal(B2cScenarios.All.Count, info.GetProperty("scenarios").GetArrayLength());
        Assert.DoesNotContain(Secret, body);
    }

    [Fact]
    public async Task AdminScenarios_ListsEveryScenarioWithAnEmailThatTriggersIt()
    {
        var body = await Json(await factory.CreateClient().GetAsync("/admin/datasets/azure-ad-b2c/scenarios", Token));
        var scenarios = body.GetProperty("scenarios").EnumerateArray().ToList();

        Assert.Equal(B2cScenarios.All.Count, scenarios.Count);
        Assert.Contains(scenarios, s => s.GetProperty("exampleEmail").GetString() == "tester+server-error@example.com");
    }

    [Fact]
    public async Task UnstubbedB2cRoute_Returns501()
    {
        using var response = await factory.CreateClient().GetAsync(Authority + "/api/SelfAsserted", Token);

        Assert.Equal(HttpStatusCode.NotImplemented, response.StatusCode);
    }
}
