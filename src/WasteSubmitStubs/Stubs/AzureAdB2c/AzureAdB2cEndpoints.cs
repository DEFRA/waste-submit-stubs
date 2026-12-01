using Microsoft.Extensions.Options;
using WasteSubmitStubs.Admin;
using WasteSubmitStubs.Fallback;
using WasteSubmitStubs.Stubs.AzureAdB2c.OAuth2;

namespace WasteSubmitStubs.Stubs.AzureAdB2c;

/// <summary>
/// The Azure AD B2C stub: the authorisation code flow a frontend signs users in with, and the success and error
/// responses B2C can return, so a frontend's handling of each can be tested without a B2C tenant. B2C isn't a
/// repo, so its prefix is <c>/azure-ad-b2c</c>; under it, every route keeps B2C's own path, so a consumer sets its
/// B2C instance to <c>{stub}/azure-ad-b2c</c> and changes nothing else.
/// </summary>
public static class AzureAdB2cEndpoints
{
    public const string Service = "azure-ad-b2c";
    public const string Prefix = "/" + Service;

    public static IServiceCollection AddAzureAdB2cStub(this IServiceCollection services)
    {
        services.AddOptions<AzureAdB2cOptions>()
            .BindConfiguration(AzureAdB2cOptions.SectionName)
            .Validate(options => options.TenantId != Guid.Empty, "AzureAdB2c:TenantId must be set.")
            .Validate(options => options.Clients.Count > 0 && options.Clients.Values.All(client =>
                    client.Secret.Length > 0 && client.RedirectUris.Count > 0 &&
                    client.RedirectUris.All(uri => Uri.IsWellFormedUriString(uri, UriKind.Absolute))),
                "AzureAdB2c:Clients must list at least one client, each with a Secret and absolute RedirectUris.")
            .Validate(options => options.CodeLifetimeSeconds > 0 && options.IdTokenLifetimeSeconds > 0 && options.TokenTimeoutMs >= 0,
                "AzureAdB2c:CodeLifetimeSeconds and IdTokenLifetimeSeconds must be more than 0, and TokenTimeoutMs 0 or more.")
            .ValidateOnStart();
        services.AddSingleton<B2cTokens>();
        services.AddSingleton<IStubInfo, AzureAdB2cInfo>();
        return services;
    }

    public static IEndpointRouteBuilder MapAzureAdB2cStub(this IEndpointRouteBuilder app)
    {
        // Make the signing key now, so a bad SigningKeyPem stops the stub at startup.
        app.ServiceProvider.GetRequiredService<B2cTokens>();

        var group = app.MapGroup(Prefix);
        group.MapAuthorize();
        group.MapToken();
        group.MapLogout();
        group.MapDiscovery();
        group.MapNotStubbed(Service);

        // Test data discovery for the journey and perf suites: every scenario, and the address that triggers it.
        app.MapGet($"/admin/datasets/{Service}/scenarios", (IOptions<AzureAdB2cOptions> options) => Results.Ok(new
        {
            service = Service,
            emailPattern = "<anything>+<scenario>@<domain>",
            unknownEmail = options.Value.UnknownEmail,
            wrongPassword = options.Value.WrongPassword,
            scenarios = B2cScenarios.All.Select(scenario => new
            {
                name = scenario.Name,
                stage = scenario.Stage.ToString(),
                summary = scenario.Summary,
                error = scenario.Error,
                errorDescription = scenario.Description,
                status = scenario.Stage == ScenarioStage.Authorize ? StatusCodes.Status302Found : scenario.Status,
                exampleEmail = scenario.Name == B2cScenarios.Success ? "tester@example.com" : $"tester+{scenario.Name}@example.com"
            })
        }));

        return app;
    }

    /// <summary>The stub's B2C instance URL, as a consumer sets it: <c>{scheme}://{host}/azure-ad-b2c</c>.</summary>
    public static string BaseUrl(HttpContext context) =>
        $"{context.Request.Scheme}://{context.Request.Host}{context.Request.PathBase}{Prefix}";

    /// <summary>The ID token's issuer, in B2C's form: <c>{instance}/{tenant ID}/v2.0/</c>.</summary>
    public static string Issuer(HttpContext context, Guid tenantId) => $"{BaseUrl(context)}/{tenantId}/v2.0/";

    private sealed class AzureAdB2cInfo(IOptions<AzureAdB2cOptions> options, B2cTokens tokens) : IStubInfo
    {
        public string Service => AzureAdB2cEndpoints.Service;

        public object Describe()
        {
            var settings = options.Value;
            return new
            {
                routes = new[] { Authorize.Route, Token.Route, Logout.Route, Discovery.MetadataRoute, Discovery.KeysRoute },
                tenantId = settings.TenantId,
                // Client IDs and redirect URIs only: the secrets are synthetic, but have no place in run evidence.
                clients = settings.Clients.Select(client => new
                {
                    clientId = client.Key,
                    name = client.Value.Name,
                    redirectUris = client.Value.RedirectUris
                }),
                autoSignInEmail = string.IsNullOrWhiteSpace(settings.AutoSignInEmail) ? null : settings.AutoSignInEmail,
                codeLifetimeSeconds = settings.CodeLifetimeSeconds,
                idTokenLifetimeSeconds = settings.IdTokenLifetimeSeconds,
                tokenTimeoutMs = settings.TokenTimeoutMs,
                signingKey = new { kid = tokens.KeyId, source = tokens.KeyIsConfigured ? "SigningKeyPem" : "Generated at startup" },
                scenarios = B2cScenarios.All.Select(scenario => scenario.Name)
            };
        }
    }
}
