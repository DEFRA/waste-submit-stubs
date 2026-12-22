using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace WasteSubmitStubs.Test.RegPackagingApi;

// The cdp-uploader stub sees the file and the waste-submit-reg-packaging-api stub gives its result, so each test uses both.
public class FailedFilesTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    private const string Submissions = "/waste-submit-reg-packaging-api/packaging/submissions";

    private readonly HttpClient _client = factory.CreateClient(new() { AllowAutoRedirect = false });

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    // An upload that started a minute ago, so its check is over.
    private static Guid CheckedSubmission() => Guid.CreateVersion7(DateTimeOffset.UtcNow.AddMinutes(-1));

    private async Task Upload(Guid submissionId, string fileName)
    {
        var redirect = $"/report-packaging-data/checking-packaging-data-file?submission={submissionId}" +
            $"&file={Guid.NewGuid()}&upload={Guid.NewGuid()}&lang=cy";
        using var initiated = await _client.PostAsJsonAsync("/cdp-uploader/initiate", new { redirect }, Token);
        var uploadUrl = (await initiated.Content.ReadFromJsonAsync<JsonElement>(Token)).GetProperty("uploadUrl").GetString();
        using var form = new MultipartFormDataContent { { new ByteArrayContent("not read"u8.ToArray()), "file", fileName } };

        using var response = await _client.PostAsync("/cdp-uploader" + uploadUrl, form, Token);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal(redirect, response.Headers.Location?.OriginalString);
    }

    private async Task<JsonElement> Submission(Guid id) =>
        JsonSerializer.Deserialize<JsonElement>(await _client.GetStringAsync($"{Submissions}/{id}", Token));

    [Theory]
    [InlineData("wrong-columns.csv", "80", 1)]
    [InlineData("organisation-id-errors.csv", null, 2)]
    public async Task AFileNamedAsOneThatFails_HasErrorsToFix(string fileName, string? rejectionCode, int errorCount)
    {
        var id = CheckedSubmission();

        await Upload(id, fileName);

        var body = await Submission(id);
        Assert.Equal("InProgress", body.GetProperty("status").GetString());
        Assert.Equal("FixErrors", body.GetProperty("nextStep").GetString());
        var file = body.GetProperty("cycle").GetProperty("latestFile");
        Assert.Equal("Invalid", file.GetProperty("status").GetString());
        Assert.Equal(fileName, file.GetProperty("fileName").GetString());
        Assert.Equal(rejectionCode, file.GetProperty("rejectionCode").GetString());
        Assert.Equal(errorCount, file.GetProperty("errorCount").GetInt32());

        // The frontend asks through "file sent", which answers the same.
        using var sent = await _client.PostAsync($"{Submissions}/{id}/file-sent", null, Token);
        Assert.Equal("FixErrors", (await sent.Content.ReadFromJsonAsync<JsonElement>(Token)).GetProperty("nextStep").GetString());
    }

    [Fact]
    public async Task AFileThatFails_IsWaitedForFirst()
    {
        var id = Guid.CreateVersion7(DateTimeOffset.UtcNow);

        await Upload(id, "wrong-columns.csv");

        var body = await Submission(id);
        Assert.Equal("AwaitFileCheck", body.GetProperty("nextStep").GetString());
        var file = body.GetProperty("cycle").GetProperty("latestFile");
        Assert.Equal("Uploading", file.GetProperty("status").GetString());
        Assert.Equal(JsonValueKind.Null, file.GetProperty("rejectionCode").ValueKind);
    }

    [Theory]
    [InlineData("packaging-data.csv")]
    [InlineData("my-wrong-columns.csv")]
    public async Task AFileWithAnyOtherName_Passes_WhateverFailedForAnotherSubmission(string fileName)
    {
        var id = CheckedSubmission();
        await Upload(CheckedSubmission(), "wrong-columns.csv");

        await Upload(id, fileName);

        var body = await Submission(id);
        Assert.Equal("SubmitToRegulator", body.GetProperty("nextStep").GetString());
        Assert.Equal("Valid", body.GetProperty("cycle").GetProperty("latestFile").GetProperty("status").GetString());
    }
}
