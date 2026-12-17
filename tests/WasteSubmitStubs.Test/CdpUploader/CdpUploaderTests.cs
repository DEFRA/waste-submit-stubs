using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace WasteSubmitStubs.Test.CdpUploader;

public class CdpUploaderTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    private const string Prefix = "/cdp-uploader";
    private const string Redirect = "/report-packaging-data/checking-packaging-data-file";

    // The upload is a browser's form post, so the test must see the redirect, not follow it.
    private readonly HttpClient _client = factory.CreateClient(new() { AllowAutoRedirect = false });

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private async Task<JsonElement> Initiate(string redirect = Redirect)
    {
        using var response = await _client.PostAsJsonAsync(Prefix + "/initiate", new
        {
            redirect,
            callback = "http://api.test/packaging/file-uploads/a-file/scan-result/a-token",
            s3Bucket = "a-bucket",
            mimeTypes = new[] { "text/csv" },
            maxFileSize = 1000
        }, Token);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>(Token);
    }

    [Fact]
    public async Task Initiate_GivesAnUploadUrlOnTheFrontendsOwnHostAndAStatusUrl()
    {
        var body = await Initiate();

        var uploadId = body.GetProperty("uploadId").GetString();
        Assert.False(string.IsNullOrEmpty(uploadId));
        Assert.Equal($"/upload-and-scan/{uploadId}", body.GetProperty("uploadUrl").GetString());
        Assert.EndsWith($"{Prefix}/status/{uploadId}", body.GetProperty("statusUrl").GetString());
    }

    [Fact]
    public async Task Initiate_GivesTheSameUploadIdOnEveryReplica_BecauseItKeepsNoState()
    {
        var first = await Initiate();
        var second = await Initiate();

        Assert.Equal(first.GetProperty("uploadId").GetString(), second.GetProperty("uploadId").GetString());
    }

    [Theory]
    [InlineData("https://elsewhere.test/")]
    [InlineData("//elsewhere.test/")]
    [InlineData("/\\elsewhere.test/")]
    [InlineData("")]
    public async Task Initiate_RefusesARedirectThatIsNotAPathOnTheSameHost(string redirect)
    {
        using var response = await _client.PostAsJsonAsync(Prefix + "/initiate", new { redirect, s3Bucket = "a-bucket" }, Token);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Initiate_RefusesARequestWithNoRedirect()
    {
        using var response = await _client.PostAsJsonAsync(Prefix + "/initiate", new { s3Bucket = "a-bucket" }, Token);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Upload_TakesTheFormAndSendsTheBrowserToTheRedirectGivenAtInitiate()
    {
        var uploadUrl = (await Initiate()).GetProperty("uploadUrl").GetString();
        using var form = new MultipartFormDataContent
        {
            { new ByteArrayContent("organisation_id\n100001\n"u8.ToArray()), "file", "packaging-data.csv" }
        };

        using var response = await _client.PostAsync(Prefix + uploadUrl, form, Token);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal(Redirect, response.Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task Upload_ForAnUploadIdItDidNotMake_Is404()
    {
        using var response = await _client.PostAsync(Prefix + "/upload-and-scan/not-an-upload-id!", new MultipartFormDataContent(), Token);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Status_SaysTheFileIsReceivedAndStillBeingScanned()
    {
        var uploadId = (await Initiate()).GetProperty("uploadId").GetString();

        var body = JsonSerializer.Deserialize<JsonElement>(await _client.GetStringAsync($"{Prefix}/status/{uploadId}", Token));

        Assert.Equal("pending", body.GetProperty("uploadStatus").GetString());
        Assert.Equal("pending", body.GetProperty("form").GetProperty("file").GetProperty("fileStatus").GetString());
    }

    [Fact]
    public async Task Status_AfterAFormWithNoFileChosen_SaysTheUploadIsReadyWithNoFile()
    {
        // As a browser sends the file input when no file was chosen: an empty part with an empty file name.
        var uploadUrl = (await Initiate(Redirect + "?upload=no-file-chosen")).GetProperty("uploadUrl").GetString();
        using var form = new MultipartFormDataContent { { new ByteArrayContent([]), "file", "\"\"" } };

        using var upload = await _client.PostAsync(Prefix + uploadUrl, form, Token);
        var body = await Status(uploadUrl!);

        Assert.Equal(HttpStatusCode.Redirect, upload.StatusCode);
        Assert.Equal("ready", body.GetProperty("uploadStatus").GetString());
        Assert.False(body.GetProperty("form").TryGetProperty("file", out _));
    }

    [Fact]
    public async Task Status_AfterAFormWithNoFileInputAtAll_SaysTheUploadIsReadyWithNoFile()
    {
        var uploadUrl = (await Initiate(Redirect + "?upload=no-file-input")).GetProperty("uploadUrl").GetString();
        using var form = new MultipartFormDataContent { { new StringContent("a value"), "another-field" } };

        using var upload = await _client.PostAsync(Prefix + uploadUrl, form, Token);
        var body = await Status(uploadUrl!);

        Assert.Equal("ready", body.GetProperty("uploadStatus").GetString());
        Assert.False(body.GetProperty("form").TryGetProperty("file", out _));
    }

    [Fact]
    public async Task Status_AfterAFormWithAFile_SaysTheFileIsStillBeingScanned()
    {
        var uploadUrl = (await Initiate(Redirect + "?upload=with-a-file")).GetProperty("uploadUrl").GetString();
        using var form = new MultipartFormDataContent
        {
            { new ByteArrayContent("organisation_id\n100001\n"u8.ToArray()), "file", "packaging-data.csv" }
        };

        using var upload = await _client.PostAsync(Prefix + uploadUrl, form, Token);
        var body = await Status(uploadUrl!);

        Assert.Equal("pending", body.GetProperty("uploadStatus").GetString());
        Assert.Equal("pending", body.GetProperty("form").GetProperty("file").GetProperty("fileStatus").GetString());
    }

    [Fact]
    public async Task Status_ForAnotherUpload_IsNotChangedByAFormWithNoFile()
    {
        var noFileUrl = (await Initiate(Redirect + "?upload=first")).GetProperty("uploadUrl").GetString();
        var otherUrl = (await Initiate(Redirect + "?upload=second")).GetProperty("uploadUrl").GetString();
        using var form = new MultipartFormDataContent { { new ByteArrayContent([]), "file", "\"\"" } };

        using var upload = await _client.PostAsync(Prefix + noFileUrl, form, Token);
        var other = await Status(otherUrl!);

        Assert.Equal("pending", other.GetProperty("uploadStatus").GetString());
    }

    private async Task<JsonElement> Status(string uploadUrl)
    {
        var uploadId = uploadUrl["/upload-and-scan/".Length..];
        return JsonSerializer.Deserialize<JsonElement>(await _client.GetStringAsync($"{Prefix}/status/{uploadId}", Token));
    }

    [Fact]
    public async Task Status_ForAnUploadIdItDidNotMake_Is404()
    {
        using var response = await _client.GetAsync(Prefix + "/status/not-an-upload-id!", Token);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task UnstubbedRoute_Returns501()
    {
        using var response = await _client.GetAsync(Prefix + "/health-of-something", Token);

        Assert.Equal(HttpStatusCode.NotImplemented, response.StatusCode);
    }

    [Fact]
    public async Task AdminInfo_ListsTheStubsRoutes()
    {
        var info = JsonSerializer.Deserialize<JsonElement>(await _client.GetStringAsync("/admin/info", Token));

        var routes = info.GetProperty("stubs").GetProperty("cdp-uploader").GetProperty("routes")
            .EnumerateArray().Select(route => route.GetString());
        Assert.Equal(["POST /initiate", "POST /upload-and-scan/{uploadId}", "GET /status/{uploadId}"], routes);
    }
}
