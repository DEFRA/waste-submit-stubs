using Microsoft.Extensions.Options;
using WasteSubmitStubs.Latency;

namespace WasteSubmitStubs.Stubs.CommonDataApi.Submissions;

/// <summary>
/// Stubs <c>GET api/submissions/v1/pom/approved-submissions/{periodYear}/organisation/{organisationId}</c>: one submitting
/// organisation's part of <see cref="ApprovedSubmissionsWithObligations"/>. A direct registrant gets itself and its
/// subsidiaries, a compliance scheme its members.
/// </summary>
/// <remarks>
/// Copied from, not re-implemented:
/// <list type="bullet">
/// <item>Route and status codes: epr-common-data-api, <c>src/EPR.CommonDataService.Api/Controllers/SubmissionsController.cs</c>,
/// <c>GetApprovedSubmissionsWithObligationsForOrganisation</c>, branch <c>SUB-390-approved-submissions-for-organisation</c> at
/// <c>6ad1d9b</c> (pull request 393, not merged yet).</item>
/// <item>Rows, filter and order: epr-data-sqldb <c>dbo/Stored Procedures/sp_GetApprovedSubmissionsMycWithObligationsBySubmitter.sql</c>
/// at <c>7b9043d</c>. The same columns and order as the whole-year procedure, for the rows whose submitter is
/// <c>organisationId</c>.</item>
/// </list>
/// </remarks>
public static class ApprovedSubmissionsWithObligationsForOrganisation
{
    public const string Route = ApprovedSubmissionsWithObligations.Route + "/organisation/{organisationId}";

    public static RouteGroupBuilder MapApprovedSubmissionsWithObligationsForOrganisation(this RouteGroupBuilder group)
    {
        group.MapGet(Route, async (string periodYear, string organisationId, ApprovedSubmissionsCatalogue catalogue,
            IOptions<CommonDataApiOptions> options, HttpContext context) =>
        {
            // The real route constrains organisationId to a GUID, so anything else matches no route there: a 404.
            if (!Guid.TryParse(organisationId, out var submitterId))
            {
                return Results.NotFound();
            }

            // The real route binds an int; model binding rejects anything else before the database is called.
            if (!int.TryParse(periodYear, out var year))
            {
                return Results.ValidationProblem(new Dictionary<string, string[]>
                {
                    ["periodYear"] = [$"The value '{periodYear}' is not valid."]
                });
            }

            // The same latency settings as the whole-year route: every outcome that reaches the database waits.
            var settings = options.Value.ApprovedSubmissions;
            await SimulatedLatency.Wait(settings.LatencyMs, settings.LatencyJitterMs, context.RequestAborted);

            var response = catalogue.ForYear(year);
            return response.Profile switch
            {
                DatasetProfile.ServerError => Results.Json(
                    "An error occurred while accessing the database.", statusCode: StatusCodes.Status500InternalServerError),
                DatasetProfile.GatewayTimeout => Results.Json(
                    "The operation has timed out.", statusCode: StatusCodes.Status504GatewayTimeout),
                // A submitter with no approved submissions that year, or none at all: the real route's 204.
                _ => response.BodyBySubmitter.TryGetValue(submitterId, out var body)
                    ? Results.Bytes(body, "application/json; charset=utf-8")
                    : Results.NoContent()
            };
        });

        return group;
    }
}
