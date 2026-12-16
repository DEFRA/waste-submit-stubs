using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace WasteSubmitStubs.Test.RegPackagingApi;

public class RegPackagingApiTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    private const string Prefix = "/waste-submit-reg-packaging-api";

    private readonly HttpClient _client = factory.CreateClient();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private async Task<JsonElement> GetJson(string path) =>
        JsonSerializer.Deserialize<JsonElement>(await _client.GetStringAsync(path, Token));

    [Fact]
    public async Task Describe_NamesTheService()
    {
        var body = await GetJson(Prefix + "/describe");

        Assert.Equal("waste-submit-reg-packaging-api", body.GetProperty("service").GetString());
    }

    [Theory]
    [InlineData("?submitterType=DirectProducer&producerSize=Large")]
    [InlineData("")]
    public async Task PackagingTiles_Returns2026H1OpenAnd2022H1Closed_WhateverTheQuery(string query)
    {
        var body = await GetJson(Prefix + "/submission-periods/packaging-tiles" + query);

        var tiles = body.GetProperty("items").EnumerateArray().ToList();
        Assert.Equal(2, tiles.Count);
        AssertJanuaryToJuneTile(tiles[0], 2026, "2026-H1", isOpen: true);
        AssertJanuaryToJuneTile(tiles[1], 2022, "2022-H1", isOpen: false);
        // The id the frontend sends to start an upload: 7 is January to June 2026 in the real API.
        Assert.Equal([7, 0], tiles.Select(tile => tile.GetProperty("id").GetInt32()));
    }

    private static void AssertJanuaryToJuneTile(JsonElement tile, int year, string code, bool isOpen)
    {
        Assert.Equal($"January to June {year}", tile.GetProperty("name").GetString());
        Assert.Equal(year, tile.GetProperty("year").GetInt32());
        Assert.Equal($"{year}-04-01T00:00:00+01:00", tile.GetProperty("openingDate").GetString());
        Assert.Equal($"{year}-10-01T23:59:00+01:00", tile.GetProperty("deadlineDate").GetString());
        Assert.Equal(isOpen, tile.GetProperty("isOpen").GetBoolean());

        var dataPeriod = Assert.Single(tile.GetProperty("dataCollectionPeriods").EnumerateArray());
        Assert.Equal(code, dataPeriod.GetProperty("code").GetString());
        Assert.Equal("H1", dataPeriod.GetProperty("shortCode").GetString());
        Assert.Equal($"January to June {year}", dataPeriod.GetProperty("description").GetString());
        Assert.Equal($"{year}-01-01", dataPeriod.GetProperty("startDate").GetString());
        Assert.Equal($"{year}-06-30", dataPeriod.GetProperty("endDate").GetString());
        Assert.Equal("Large", dataPeriod.GetProperty("producerSize").GetString());

        // The old name, for frontends from before SUB-461.
        Assert.Equal(
            tile.GetProperty("dataCollectionPeriods").GetRawText(), tile.GetProperty("dataPeriods").GetRawText());
    }

    private async Task<JsonElement> StartUpload()
    {
        using var response = await _client.PostAsJsonAsync(Prefix + "/packaging/submissions/file-uploads",
            new { organisationId = Guid.NewGuid(), submissionPeriodId = 7 }, Token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>(Token);
    }

    [Fact]
    public async Task StartFileUpload_GivesTheSubmissionTheFileAndTheCallbackPath()
    {
        var body = await StartUpload();

        Assert.Equal(7, body.GetProperty("packagingSubmissionId").GetGuid().Version);
        var fileId = body.GetProperty("fileId").GetGuid();
        Assert.Equal($"/packaging/file-uploads/{fileId}/scan-result/stub-callback-token", body.GetProperty("callbackPath").GetString());
    }

    [Fact]
    public async Task Submission_JustAfterTheUploadStarted_IsWaitingForTheFileCheck()
    {
        var started = await StartUpload();
        var id = started.GetProperty("packagingSubmissionId").GetGuid();

        var body = await GetJson($"{Prefix}/packaging/submissions/{id}");

        Assert.Equal(id, body.GetProperty("id").GetGuid());
        Assert.Equal("InProgress", body.GetProperty("status").GetString());
        Assert.Equal("AwaitFileCheck", body.GetProperty("nextStep").GetString());
        var file = body.GetProperty("cycle").GetProperty("latestFile");
        Assert.Equal(started.GetProperty("fileId").GetGuid(), file.GetProperty("id").GetGuid());
        Assert.Equal("Uploading", file.GetProperty("status").GetString());
        Assert.Equal(JsonValueKind.Null, file.GetProperty("rejectionCode").ValueKind);
        Assert.Equal(JsonValueKind.Null, file.GetProperty("uploadReference").ValueKind);
    }

    [Fact]
    public async Task Submission_OnceTheCheckIsOver_HasAValidFileToSubmit()
    {
        // An upload that started a minute ago: the time is in the ID, so no state is needed to know it.
        var id = Guid.CreateVersion7(DateTimeOffset.UtcNow.AddMinutes(-1));

        var body = await GetJson($"{Prefix}/packaging/submissions/{id}");

        Assert.Equal("SubmitToRegulator", body.GetProperty("nextStep").GetString());
        var cycle = body.GetProperty("cycle");
        Assert.Equal(1, cycle.GetProperty("cycleNumber").GetInt32());
        Assert.False(cycle.GetProperty("isResubmission").GetBoolean());
        var file = cycle.GetProperty("latestFile");
        Assert.Equal("Valid", file.GetProperty("status").GetString());
        Assert.Equal("packaging-data.csv", file.GetProperty("fileName").GetString());
        Assert.Equal(0, file.GetProperty("errorCount").GetInt32());
        Assert.Equal(0, file.GetProperty("warningCount").GetInt32());
        Assert.Equal(file.GetProperty("startedAt").GetDateTimeOffset(), file.GetProperty("sentAt").GetDateTimeOffset());
        // January to June 2026, by the id the tiles give it, and by its name for frontends from before SUB-461.
        Assert.Equal(7, body.GetProperty("submissionPeriodId").GetInt32());
        Assert.Equal("January to June 2026", body.GetProperty("submissionPeriod").GetString());
    }

    [Fact]
    public async Task Submit_GivesASubmissionThatReadsAsSubmittedToTheRegulator()
    {
        var id = Guid.CreateVersion7(DateTimeOffset.UtcNow.AddMinutes(-1));
        var fileId = (await GetJson($"{Prefix}/packaging/submissions/{id}"))
            .GetProperty("cycle").GetProperty("latestFile").GetProperty("id").GetGuid();

        using var response = await _client.PostAsJsonAsync($"{Prefix}/packaging/submissions/{id}/submit", new { fileId }, Token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var submitted = await response.Content.ReadFromJsonAsync<JsonElement>(Token);
        Assert.Equal("SubmittedToRegulator", submitted.GetProperty("status").GetString());
        Assert.Equal(JsonValueKind.Null, submitted.GetProperty("nextStep").ValueKind);
        Assert.Equal(fileId, submitted.GetProperty("cycle").GetProperty("submittedFileId").GetGuid());

        // The stub keeps no state: the ID in the answer is what says it was submitted, on any replica.
        var submittedId = submitted.GetProperty("id").GetGuid();
        Assert.NotEqual(id, submittedId);
        var read = await GetJson($"{Prefix}/packaging/submissions/{submittedId}");
        Assert.Equal("SubmittedToRegulator", read.GetProperty("status").GetString());
        Assert.Equal(JsonValueKind.Null, read.GetProperty("nextStep").ValueKind);
        Assert.Equal(fileId, read.GetProperty("cycle").GetProperty("latestFile").GetProperty("id").GetGuid());

        // The submission it was made from still reads as ready to submit.
        Assert.Equal("SubmitToRegulator", (await GetJson($"{Prefix}/packaging/submissions/{id}")).GetProperty("nextStep").GetString());
    }

    [Fact]
    public async Task FileContent_DownloadsACsvFile()
    {
        using var response = await _client.GetAsync(
            $"{Prefix}/packaging/submissions/{Guid.NewGuid()}/files/{Guid.NewGuid()}/content", Token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/csv", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal("attachment", response.Content.Headers.ContentDisposition?.DispositionType);
        Assert.Equal("packaging-data.csv", response.Content.Headers.ContentDisposition?.FileNameStar);
        Assert.StartsWith("organisation_id,subsidiary_id,", await response.Content.ReadAsStringAsync(Token));
    }

    [Fact]
    public async Task FindSubmission_SaysNoPeriodHasBeenStarted()
    {
        using var response = await _client.GetAsync(
            $"{Prefix}/packaging/submissions?organisationId={Guid.NewGuid()}&submissionPeriodId=7", Token);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Token));
        Assert.Equal("packaging.not_started", body.RootElement.GetProperty("errorCode").GetString());
    }

    [Fact]
    public async Task Submission_WithAnIdTheStubDidNotMake_HasAValidFileToSubmit()
    {
        var body = await GetJson($"{Prefix}/packaging/submissions/{Guid.NewGuid()}");

        Assert.Equal("SubmitToRegulator", body.GetProperty("nextStep").GetString());
    }

    [Fact]
    public async Task FileSent_AnswersAsTheSubmissionReadDoes()
    {
        var started = await StartUpload();
        var id = started.GetProperty("packagingSubmissionId").GetGuid();

        using var response = await _client.PostAsync($"{Prefix}/packaging/submissions/{id}/file-sent", null, Token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>(Token);
        Assert.Equal(id, body.GetProperty("id").GetGuid());
        Assert.Equal("AwaitFileCheck", body.GetProperty("nextStep").GetString());
    }

    [Fact]
    public async Task UnstubbedRoute_Returns501()
    {
        using var response = await _client.GetAsync(Prefix + "/submission-periods/packaging", Token);

        Assert.Equal(HttpStatusCode.NotImplemented, response.StatusCode);
    }

    [Fact]
    public async Task AdminInfo_ListsTheStubsRoutes()
    {
        var info = await GetJson("/admin/info");

        var routes = info.GetProperty("stubs").GetProperty("waste-submit-reg-packaging-api").GetProperty("routes")
            .EnumerateArray().Select(route => route.GetString());
        Assert.Equal(
            [
                "/describe",
                "/submission-periods/packaging-tiles",
                "/packaging/submissions/file-uploads",
                "/packaging/submissions",
                "/packaging/submissions/{packagingSubmissionId:guid}",
                "/packaging/submissions/{packagingSubmissionId:guid}/file-sent",
                "/packaging/submissions/{packagingSubmissionId:guid}/files/{fileId:guid}/content",
                "/packaging/submissions/{packagingSubmissionId:guid}/submit"
            ],
            routes);
    }

    [Fact]
    public async Task AdminInfo_ListsTheOpenAndClosedDataPeriods()
    {
        var stub = (await GetJson("/admin/info")).GetProperty("stubs").GetProperty("waste-submit-reg-packaging-api");

        Assert.Equal(["2026-H1"], stub.GetProperty("openDataPeriods").EnumerateArray().Select(code => code.GetString()));
        Assert.Equal(["2022-H1"], stub.GetProperty("closedDataPeriods").EnumerateArray().Select(code => code.GetString()));
    }
}
