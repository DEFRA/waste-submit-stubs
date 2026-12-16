namespace WasteSubmitStubs.Stubs.RegPackagingApi.SubmissionPeriods;

/// <summary>
/// Stubs <c>GET submission-periods/packaging-tiles</c>: the packaging submission periods a submitter can see now.
/// The frontend asks it whether a data period is open before showing the "Before you start" page.
/// </summary>
/// <remarks>
/// It always returns two tiles, newest year first: January to June 2026 (id 7, as in the real API) with data
/// collection period <c>2026-H1</c>, always open, and January to June 2022 (id 0, which the real API never uses) with
/// data collection period <c>2022-H1</c>, always closed, for the "period not open" path. The real
/// route works that out from the date and from who is asking; the stub ignores the query string and the date, so a
/// test run gives the same answer on any day.
/// <para>Copied from, not re-implemented:</para>
/// <list type="bullet">
/// <item>Route: waste-submit-reg-packaging-api,
/// <c>WasteSubmitRegPackaging.SubmissionPeriods/Endpoints/SubmissionPeriodsEndpoints.cs</c>,
/// <c>GetPackagingSubmissionPeriodTiles</c>, <c>main</c> at <c>43aa50c</c>.</item>
/// <item>Response shape: <c>WasteSubmitRegPackaging.SubmissionPeriods.Contracts/ISubmissionPeriodsApi.cs</c>
/// (<c>PackagingSubmissionPeriodTile</c>, <c>PackagingDataCollectionPeriod</c>), branch
/// <c>SUB-461-submit-packaging-data</c>, which added <c>id</c> and renamed <c>dataPeriods</c>; and
/// <c>WasteSubmitRegPackaging.SharedKernel.Infrastructure/Http/ItemsResponse.cs</c>.</item>
/// <item>Values: the January to June 2026 rows of <c>changelog/changes/submission-periods/0001-submission-periods.xml</c>,
/// and the ids of <c>0002-packaging-period-ids.xml</c>. The real API has no 2022 rows: the January to June 2022 tile follows the same pattern, with
/// synthetic dates.</item>
/// <item>What the consumer reads: waste-submit-reg-packaging-fe, <c>src/server/services/backend-api.service.js</c> and
/// <c>src/server/routes/report-packaging-data/data-period.js</c>, <c>main</c> at <c>1dbfdd8</c>.</item>
/// <item>Sample: <c>samples/waste-submit-reg-packaging-api/packaging-submission-period-tiles.md</c>.</item>
/// </list>
/// </remarks>
public static class PackagingSubmissionPeriodTiles
{
    public const string Route = "/submission-periods/packaging-tiles";

    /// <summary>The data period the stub says is open.</summary>
    public const string OpenDataPeriodCode = "2026-H1";

    /// <summary>The data period the stub says is closed.</summary>
    public const string ClosedDataPeriodCode = "2022-H1";

    /// <summary>The id of January to June 2026, as in the real API.</summary>
    public const int OpenSubmissionPeriodId = 7;

    public static RouteGroupBuilder MapPackagingSubmissionPeriodTiles(this RouteGroupBuilder group)
    {
        group.MapGet(Route, () => Results.Ok(new
        {
            items = new[]
            {
                Tile(OpenSubmissionPeriodId, 2026, OpenDataPeriodCode, isOpen: true),
                Tile(0, 2022, ClosedDataPeriodCode, isOpen: false)
            }
        }));

        return group;
    }

    /// <summary>A January to June tile for a large producer: opens 1 April, deadline 1 October, UK summer time.</summary>
    private static object Tile(int id, int year, string code, bool isOpen)
    {
        var dataCollectionPeriods = new[]
        {
            new
            {
                code,
                shortCode = "H1",
                description = $"January to June {year}",
                startDate = $"{year}-01-01",
                endDate = $"{year}-06-30",
                producerSize = "Large"
            }
        };

        return new
        {
            id,
            name = $"January to June {year}",
            year,
            openingDate = $"{year}-04-01T00:00:00+01:00",
            deadlineDate = $"{year}-10-01T23:59:00+01:00",
            isOpen,
            dataCollectionPeriods,
            // The old name, which the real API no longer sends. The frontend reads it until its SUB-461 pull request
            // (#56) has merged. Remove it once open branches have caught up.
            dataPeriods = dataCollectionPeriods
        };
    }
}
