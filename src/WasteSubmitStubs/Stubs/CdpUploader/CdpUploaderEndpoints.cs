using System.Buffers.Text;
using System.Text;
using System.Text.Json;
using WasteSubmitStubs.Admin;
using WasteSubmitStubs.Fallback;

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
/// The stub keeps no state. The real uploader remembers where to send the browser by upload ID; the stub's upload ID
/// <em>is</em> that address, encoded, so any replica can read it back.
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

    public static IServiceCollection AddCdpUploaderStub(this IServiceCollection services)
    {
        services.AddSingleton<IStubInfo, CdpUploaderInfo>();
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

        // Takes the form the browser posts, file and all, and sends the browser on to the address given at initiate.
        group.MapPost(UploadRoute, (string uploadId) =>
            Redirect(uploadId) is { } redirect
                ? Results.Redirect(redirect)
                : Results.NotFound(new { message = "UploadId not found" }));

        // What the uploader says of an upload: always that it has the file and is still scanning it.
        group.MapGet(StatusRoute, (string uploadId) =>
            Redirect(uploadId) is null
                ? Results.NotFound(new { message = "UploadId not found" })
                : Results.Ok(new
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
                }));

        group.MapNotStubbed(Service);

        return app;
    }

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
