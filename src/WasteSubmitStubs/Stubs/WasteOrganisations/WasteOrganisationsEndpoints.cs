using WasteSubmitStubs.Admin;
using WasteSubmitStubs.Fallback;
using WasteSubmitStubs.Stubs.WasteOrganisations.Organisations;

namespace WasteSubmitStubs.Stubs.WasteOrganisations;

/// <summary>
/// The waste-organisations stub: the lookup of the signed-in user's organisation, until the real service has one.
/// Thrown away when Submit Data integrates with the real service.
/// </summary>
public static class WasteOrganisationsEndpoints
{
    public const string Service = "waste-organisations";
    public const string Prefix = "/" + Service;

    public static IServiceCollection AddWasteOrganisationsStub(this IServiceCollection services)
    {
        services.AddSingleton(provider => OrganisationsCatalogue.Parse(File.ReadAllText(
            Path.Combine(provider.GetRequiredService<IHostEnvironment>().ContentRootPath, OrganisationsCatalogue.FilePath))));
        services.AddSingleton<IStubInfo, WasteOrganisationsInfo>();
        return services;
    }

    public static IEndpointRouteBuilder MapWasteOrganisationsStub(this IEndpointRouteBuilder app)
    {
        // Read the file now, so a mistake in it stops the stub at startup.
        app.ServiceProvider.GetRequiredService<OrganisationsCatalogue>();

        var group = app.MapGroup(Prefix);
        group.MapOrganisationByReferenceNumber();
        group.MapNotStubbed(Service);

        // Test data discovery for the journey and perf suites: every organisation, and who signs in to it.
        app.MapGet($"/admin/datasets/{Service}/organisations", (OrganisationsCatalogue organisations) => Results.Ok(new
        {
            service = Service,
            route = OrganisationByReferenceNumber.Route,
            organisations = organisations.All.Select(organisation => new
            {
                referenceNumber = organisation.ReferenceNumber,
                name = organisation.Name,
                testUsers = organisation.TestUsers
            })
        }));

        return app;
    }

    private sealed class WasteOrganisationsInfo(OrganisationsCatalogue organisations) : IStubInfo
    {
        public string Service => WasteOrganisationsEndpoints.Service;

        public object Describe() => new
        {
            routes = new[] { OrganisationByReferenceNumber.Route },
            organisations = organisations.All.Count
        };
    }
}
