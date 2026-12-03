namespace WasteSubmitStubs.Stubs.RegPackagingApi.SubmissionPeriods;

/// <summary>
/// Stubs <c>GET submission-periods/packaging-tiles</c>: the packaging submission periods a submitter can see now.
/// The frontend asks it whether a data period is open before showing the "Before you start" page.
/// </summary>
/// <remarks>
/// It always returns one tile, January to June 2026 with data period <c>2026-H1</c>, and the tile is always open. The
/// real route works that out from the date and from who is asking; the stub ignores the query string and the date, so
/// a test run gives the same answer on any day.
/// <para>Copied from, not re-implemented:</para>
/// <list type="bullet">
/// <item>Route: waste-submit-reg-packaging-api,
/// <c>WasteSubmitRegPackaging.SubmissionPeriods/Endpoints/SubmissionPeriodsEndpoints.cs</c>,
/// <c>GetPackagingSubmissionPeriodTiles</c>, <c>main</c> at <c>43aa50c</c>.</item>
/// <item>Response shape: <c>WasteSubmitRegPackaging.SubmissionPeriods.Contracts/ISubmissionPeriodsApi.cs</c>
/// (<c>PackagingSubmissionPeriodTile</c>, <c>PackagingDataPeriod</c>), and
/// <c>WasteSubmitRegPackaging.SharedKernel.Infrastructure/Http/ItemsResponse.cs</c>, on the same commit.</item>
/// <item>Values: the January to June 2026 rows of <c>changelog/changes/submission-periods/0001-submission-periods.xml</c>,
/// on the same commit.</item>
/// <item>What the consumer reads: waste-submit-reg-packaging-fe, <c>src/server/services/backend-api.service.js</c> and
/// <c>src/server/routes/report-packaging-data/data-period.js</c>, <c>main</c> at <c>1dbfdd8</c>.</item>
/// <item>Sample: <c>samples/waste-submit-reg-packaging-api/packaging-submission-period-tiles.md</c>.</item>
/// </list>
/// </remarks>
public static class PackagingSubmissionPeriodTiles
{
    public const string Route = "/submission-periods/packaging-tiles";

    /// <summary>The one data period the stub says is open.</summary>
    public const string OpenDataPeriodCode = "2026-H1";

    public static RouteGroupBuilder MapPackagingSubmissionPeriodTiles(this RouteGroupBuilder group)
    {
        group.MapGet(Route, () => Results.Ok(new
        {
            items = new[]
            {
                new
                {
                    name = "January to June 2026",
                    year = 2026,
                    openingDate = "2026-04-01T00:00:00+01:00",
                    deadlineDate = "2026-10-01T23:59:00+01:00",
                    isOpen = true,
                    dataPeriods = new[]
                    {
                        new
                        {
                            code = OpenDataPeriodCode,
                            shortCode = "H1",
                            description = "January to June 2026",
                            startDate = "2026-01-01",
                            endDate = "2026-06-30",
                            producerSize = "Large"
                        }
                    }
                }
            }
        }));

        return group;
    }
}
