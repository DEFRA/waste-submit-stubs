using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using WasteSubmitStubs.Datasets;

namespace WasteSubmitStubs.Test.CommonDataApi;

public class ApprovedSubmissionsWithObligationsForOrganisationTests : IClassFixture<WebApplicationFactory<Program>>
{
    private const string Route = "/epr-common-data-api/api/submissions/v1/pom/approved-submissions/";

    private readonly HttpClient _client;

    public ApprovedSubmissionsWithObligationsForOrganisationTests(WebApplicationFactory<Program> factory) =>
        _client = factory.CreateClient();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private static string ForOrganisation(object year, object organisationId) => $"{Route}{year}/organisation/{organisationId}";

    private async Task<JsonElement[]> GetRows(string path)
    {
        using var response = await _client.GetAsync(path, Token);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        var json = await response.Content.ReadAsStringAsync(Token);
        return JsonSerializer.Deserialize<JsonElement>(json).EnumerateArray().ToArray();
    }

    // The single-organisation route's rows are the whole year's rows for that submitter, in the same order.
    private async Task AssertMatchesTheWholeYear(int year, Guid submitterId)
    {
        var wholeYear = await GetRows(Route + year);
        var expected = wholeYear
            .Where(row => row.GetProperty("submitterId").GetGuid() == submitterId)
            .Select(row => row.GetRawText())
            .ToList();

        var rows = await GetRows(ForOrganisation(year, submitterId));

        Assert.NotEmpty(expected);
        Assert.Equal(expected, rows.Select(row => row.GetRawText()));
    }

    [Fact]
    public async Task FixturesYear_DirectRegistrant_ReturnsItsOwnRows()
    {
        var rows = await GetRows(ForOrganisation(2023, ApprovedSubmissionsFixtures.DirectRegistrantId));

        Assert.Equal(3, rows.Length);
        Assert.All(rows, row =>
        {
            Assert.Equal(ApprovedSubmissionsFixtures.DirectRegistrantId, row.GetProperty("submitterId").GetGuid());
            Assert.Equal("DirectRegistrant", row.GetProperty("submitterType").GetString());
        });
        await AssertMatchesTheWholeYear(2023, ApprovedSubmissionsFixtures.DirectRegistrantId);
    }

    [Fact]
    public async Task FixturesYear_ComplianceScheme_ReturnsEveryMembersRows()
    {
        var rows = await GetRows(ForOrganisation(2023, ApprovedSubmissionsFixtures.ComplianceSchemeId));

        Assert.Equal(12, rows.Length);
        Assert.Equal(4, rows.Select(row => row.GetProperty("organisationId").GetGuid()).Distinct().Count());
        await AssertMatchesTheWholeYear(2023, ApprovedSubmissionsFixtures.ComplianceSchemeId);
    }

    [Fact]
    public async Task GeneratedYear_EverySubmitterMatchesTheWholeYear()
    {
        var wholeYear = await GetRows(Route + 2025);
        var bySubmitter = wholeYear
            .GroupBy(row => row.GetProperty("submitterId").GetGuid())
            .ToDictionary(group => group.Key, group => group.Select(row => row.GetRawText()).ToList());

        foreach (var (submitterId, expected) in bySubmitter)
        {
            var rows = await GetRows(ForOrganisation(2025, submitterId));
            Assert.Equal(expected, rows.Select(row => row.GetRawText()));
        }
    }

    [Fact]
    public async Task SubmitterWithNoSubmissions_Returns204()
    {
        using var known = await _client.GetAsync(ForOrganisation(2023, ApprovedSubmissionsFixtures.NoSubmissionsId), Token);
        using var unknown = await _client.GetAsync(ForOrganisation(2023, Guid.NewGuid()), Token);

        Assert.Equal(HttpStatusCode.NoContent, known.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, unknown.StatusCode);
    }

    [Theory]
    [InlineData(2019)]
    [InlineData(2030)]
    public async Task UnconfiguredYear_Returns204(int year)
    {
        using var response = await _client.GetAsync(ForOrganisation(year, ApprovedSubmissionsFixtures.DirectRegistrantId), Token);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Theory]
    [InlineData(2021, HttpStatusCode.InternalServerError)]
    [InlineData(2022, HttpStatusCode.GatewayTimeout)]
    public async Task FaultYear_ReturnsItsReservedStatus(int year, HttpStatusCode expected)
    {
        using var response = await _client.GetAsync(ForOrganisation(year, ApprovedSubmissionsFixtures.DirectRegistrantId), Token);

        Assert.Equal(expected, response.StatusCode);
    }

    [Fact]
    public async Task NonNumericYear_Returns400()
    {
        using var response = await _client.GetAsync(ForOrganisation("twenty", ApprovedSubmissionsFixtures.DirectRegistrantId), Token);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task OrganisationIdThatIsNotAGuid_Returns404AsNoRouteMatches()
    {
        using var response = await _client.GetAsync(ForOrganisation(2023, "not-a-guid"), Token);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
