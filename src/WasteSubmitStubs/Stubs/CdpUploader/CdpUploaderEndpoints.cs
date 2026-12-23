using System.Buffers.Text;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Net.Http.Headers;
using WasteSubmitStubs.Admin;
using WasteSubmitStubs.Fallback;
using WasteSubmitStubs.Stubs.RegPackagingApi.Packaging;

namespace WasteSubmitStubs.Stubs.CdpUploader;

/// <summary>
/// The CDP uploader stub, for the frontend's journey tests: the frontend's packaging file upload posts a file to the
/// uploader, which the Docker Compose stack on GitHub doesn't have. Every route keeps the real service's path under the
/// <c>/cdp-uploader</c> prefix, so the frontend only changes its <c>CDP_UPLOADER_URL</c>.
/// </summary>
/// <remarks>
/// The real uploader stores the file, scans it, puts a clean one in an S3 bucket and reports to a callback. The stub
/// does none of that: it takes the form, throws the file away and sends the browser on, which is all the frontend sees.
/// The waste-submit-reg-packaging-api stub plays the part of the file having been checked.
/// <para>
/// The stub keeps no state, with two exceptions. The real uploader remembers where to send the browser by upload ID; the
/// stub's upload ID <em>is</em> that address, encoded, so any replica can read it back.
/// </para>
/// <para>
/// The first: a form sent with no file. The real uploader then says the upload is ready with no file in it, which
/// is how the frontend finds out. <c>/status</c> is given only the upload ID, made before the form was sent, so the stub
/// remembers the IDs of forms that came with no file, in memory, for <see cref="NoFileRemembered"/>. That works with one
/// replica, as the journey tests' Docker Compose stack runs it. With several, a replica that didn't take the form says
/// a file was received, as the stub did before.
/// </para>
/// <para>
/// The second: a file named as one that fails validation. The submission it was uploaded for is remembered, so the
/// waste-submit-reg-packaging-api stub can say so (<see cref="FailedFiles"/>).
/// </para>
/// <para>Copied from, not re-implemented:</para>
/// <list type="bullet">
/// <item>Routes and responses: cdp-uploader, <c>src/server/initiate/controller.js</c>,
/// <c>src/server/upload-and-scan/controller.js</c> and <c>src/server/status/controller.js</c>, <c>main</c> at
/// <c>6c0960a</c>.</item>
/// <item>What the consumer reads: waste-submit-reg-packaging-fe, <c>src/server/services/cdp-uploader.service.js</c> and
/// <c>src/server/routes/report-packaging-data/controller.js</c>, branch <c>SUB-432-upload-packaging-file</c>.</item>
/// <item>Samples: <c>samples/cdp-uploader/</c>.</item>
/// </list>
/// </remarks>
public static class CdpUploaderEndpoints
{
    public const string Service = "cdp-uploader";
    public const string Prefix = "/" + Service;

    public const string InitiateRoute = "/initiate";
    public const string UploadRoute = "/upload-and-scan/{uploadId}";
    public const string StatusRoute = "/status/{uploadId}";

    /// <summary>The name of the file input in the frontend's upload form.</summary>
    public const string FileField = "file";

    /// <summary>
    /// How long the stub remembers that a form came with no file. The frontend asks as soon as the browser comes back
    /// from the upload, within a second, and stops asking once told; a minute leaves room for a slow test run.
    /// </summary>
    public static readonly TimeSpan NoFileRemembered = TimeSpan.FromMinutes(1);

    public static IServiceCollection AddCdpUploaderStub(this IServiceCollection services)
    {
        services.AddSingleton<IStubInfo, CdpUploaderInfo>();
        services.AddMemoryCache();
        return services;
    }

    public static IEndpointRouteBuilder MapCdpUploaderStub(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup(Prefix);

        // Starts an upload. The frontend's form then posts the file to uploadUrl, a path on the frontend's own host
        // that the platform (and the journey tests' proxy) routes to the uploader.
        group.MapPost(InitiateRoute, (JsonElement body, HttpRequest request) =>
        {
            var redirect = body.ValueKind == JsonValueKind.Object
                && body.TryGetProperty("redirect", out var value) && value.ValueKind == JsonValueKind.String
                    ? value.GetString()
                    : null;

            // As the real uploader in production: a relative address only. It also means the stub can't be used to
            // send a browser to another site.
            if (!IsLocalPath(redirect))
                return Results.BadRequest(new { message = "\"redirect\" must be a valid relative uri" });

            var uploadId = Base64Url.EncodeToString(Encoding.UTF8.GetBytes(redirect!));

            return Results.Json(
                new
                {
                    uploadId,
                    uploadUrl = $"/upload-and-scan/{uploadId}",
                    statusUrl = $"{request.Scheme}://{request.Host}{Prefix}/status/{uploadId}"
                },
                statusCode: StatusCodes.Status201Created);
        });

        // Takes the form the browser posts and sends the browser on to the address given at initiate. The file is thrown
        // away; a form with no file is remembered, so /status can say so, and so is a file whose name says it fails.
        group.MapPost(UploadRoute, async (string uploadId, HttpRequest request, IMemoryCache cache) =>
        {
            if (Redirect(uploadId) is not { } redirect)
                return Results.NotFound(new { message = "UploadId not found" });

            if (await FileNameOf(request) is not { } fileName)
                cache.Set(NoFileKey(uploadId), true, NoFileRemembered);
            else if (SubmissionIn(redirect) is { } submissionId)
                cache.RememberFailedFile(submissionId, fileName);

            return Results.Redirect(redirect);
        });

        // What the uploader says of an upload. Sent with no file: ready, with no file in the form, as the real uploader
        // goes straight to "ready" when no file was sent. Otherwise: it has the file and is still scanning it.
        group.MapGet(StatusRoute, (string uploadId, IMemoryCache noFile) =>
        {
            if (Redirect(uploadId) is null)
                return Results.NotFound(new { message = "UploadId not found" });

            if (noFile.TryGetValue(NoFileKey(uploadId), out _))
                return Results.Ok(new { uploadStatus = "ready", metadata = new { }, form = new { }, numberOfRejectedFiles = 0 });

            return Results.Ok(new
            {
                uploadStatus = "pending",
                metadata = new { },
                form = new
                {
                    file = new
                    {
                        fileId = Datasets.DeterministicGuid.Create($"cdp-uploader-file:{uploadId}"),
                        filename = "packaging-data.csv",
                        contentType = "text/csv",
                        fileStatus = "pending"
                    }
                }
            });
        });

        group.MapNotStubbed(Service);

        return app;
    }

    /// <summary>
    /// The name of the file in the form's file input, or null when it has none. A browser sends the input even when
    /// no file was chosen, with an empty file name. Reads the parts' headers only, up to the file input, so a large file
    /// isn't read.
    /// </summary>
    private static async Task<string?> FileNameOf(HttpRequest request)
    {
        if (!MediaTypeHeaderValue.TryParse(request.ContentType, out var contentType)
            || HeaderUtilities.RemoveQuotes(contentType.Boundary).Value is not { Length: > 0 } boundary)
            return null;

        var reader = new MultipartReader(boundary, request.Body);
        while (await reader.ReadNextSectionAsync(request.HttpContext.RequestAborted) is { } section)
        {
            if (!ContentDispositionHeaderValue.TryParse(section.ContentDisposition, out var disposition)
                || HeaderUtilities.RemoveQuotes(disposition.Name).Value != FileField)
                continue;

            var fileName = HeaderUtilities.RemoveQuotes(disposition.FileName).Value;
            return string.IsNullOrEmpty(fileName) ? null : fileName;
        }

        return null;
    }

    /// <summary>The submission the frontend's "checking" page is about, which its address names, or null.</summary>
    private static Guid? SubmissionIn(string redirect)
    {
        var queryStart = redirect.IndexOf('?');
        return queryStart >= 0
            && Guid.TryParse(QueryHelpers.ParseQuery(redirect[queryStart..])["submission"], out var id)
                ? id
                : null;
    }

    private static string NoFileKey(string uploadId) => $"{Service}:no-file:{uploadId}";

    /// <summary>The address an upload ID carries, or null if it isn't one the stub made.</summary>
    private static string? Redirect(string uploadId)
    {
        try
        {
            var redirect = Encoding.UTF8.GetString(Base64Url.DecodeFromChars(uploadId));
            return IsLocalPath(redirect) ? redirect : null;
        }
        catch (FormatException)
        {
            return null;
        }
    }

    /// <summary>A path on the same host: starts with one slash, and has nothing a browser reads as another host.</summary>
    private static bool IsLocalPath(string? value) =>
        !string.IsNullOrEmpty(value)
        && value[0] == '/'
        && (value.Length == 1 || (value[1] != '/' && value[1] != '\\'))
        && !value.Any(char.IsControl);

    private sealed class CdpUploaderInfo : IStubInfo
    {
        public string Service => CdpUploaderEndpoints.Service;

        public object Describe() => new
        {
            routes = new[] { $"POST {InitiateRoute}", $"POST {UploadRoute}", $"GET {StatusRoute}" }
        };
    }
}
