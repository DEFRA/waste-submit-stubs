using WasteSubmitStubs.Admin;
using WasteSubmitStubs.Fallback;
using Microsoft.Extensions.DependencyInjection.Extensions;
using WasteSubmitStubs.Stubs.RegPackagingApi.Describe;
using WasteSubmitStubs.Stubs.RegPackagingApi.Packaging;
using WasteSubmitStubs.Stubs.RegPackagingApi.SubmissionPeriods;

namespace WasteSubmitStubs.Stubs.RegPackagingApi;

/// <summary>
/// The waste-submit-reg-packaging-api stub, for the frontend's journey tests: they run the frontend in Docker Compose
/// on GitHub, where there is no API. Every route keeps the real service's path under the
/// <c>/waste-submit-reg-packaging-api</c> prefix, so the frontend only changes its base URL.
/// </summary>
/// <remarks>
/// The real API checks an API key sent as HTTP Basic credentials. The stub doesn't: it answers with or without one.
/// </remarks>
public static class RegPackagingApiEndpoints
{
    public const string Service = "waste-submit-reg-packaging-api";
    public const string Prefix = "/" + Service;

    public static IServiceCollection AddRegPackagingApiStub(this IServiceCollection services)
    {
        services.AddSingleton<IStubInfo, RegPackagingApiInfo>();
        services.TryAddSingleton(TimeProvider.System);
        return services;
    }

    public static IEndpointRouteBuilder MapRegPackagingApiStub(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup(Prefix);
        group.MapDescribe();
        group.MapPackagingSubmissionPeriodTiles();
        group.MapPackagingFileUpload();
        group.MapNotStubbed(Service);

        return app;
    }

    private sealed class RegPackagingApiInfo : IStubInfo
    {
        public string Service => RegPackagingApiEndpoints.Service;

        public object Describe() => new
        {
            routes = new[]
            {
                DescribeRoute.Route,
                PackagingSubmissionPeriodTiles.Route,
                PackagingFileUpload.StartRoute,
                PackagingFileUpload.FindRoute,
                PackagingFileUpload.SubmissionRoute,
                PackagingFileUpload.FileSentRoute,
                PackagingFileUpload.FileContentRoute,
                PackagingFileUpload.SubmitRoute
            },
            fileCheckSeconds = PackagingFileUpload.CheckSeconds,
            openDataPeriods = new[] { PackagingSubmissionPeriodTiles.OpenDataPeriodCode },
            closedDataPeriods = new[] { PackagingSubmissionPeriodTiles.ClosedDataPeriodCode }
        };
    }
}
