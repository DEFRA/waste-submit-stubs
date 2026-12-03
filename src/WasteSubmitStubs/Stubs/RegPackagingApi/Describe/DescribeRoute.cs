namespace WasteSubmitStubs.Stubs.RegPackagingApi.Describe;

/// <summary>
/// Stubs <c>GET describe</c>, which names the service that answered. The frontend's home page calls it to show the
/// backend as Healthy.
/// </summary>
/// <remarks>
/// Copied from, not re-implemented:
/// <list type="bullet">
/// <item>Route and response: waste-submit-reg-packaging-api, <c>WasteSubmitRegPackagingApi/Describe/Endpoints/DescribeEndpoints.cs</c>,
/// <c>main</c> at <c>43aa50c</c>.</item>
/// <item>Sample: <c>samples/waste-submit-reg-packaging-api/describe.md</c>.</item>
/// </list>
/// </remarks>
public static class DescribeRoute
{
    public const string Route = "/describe";

    public static RouteGroupBuilder MapDescribe(this RouteGroupBuilder group)
    {
        group.MapGet(Route, () => Results.Ok(new { service = RegPackagingApiEndpoints.Service }));

        return group;
    }
}
