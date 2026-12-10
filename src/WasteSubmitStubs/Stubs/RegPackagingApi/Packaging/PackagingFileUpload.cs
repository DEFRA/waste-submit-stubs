using WasteSubmitStubs.Datasets;

namespace WasteSubmitStubs.Stubs.RegPackagingApi.Packaging;

/// <summary>
/// Stubs the routes the frontend's packaging file upload calls: <c>POST packaging/submissions/file-uploads</c>,
/// which starts an upload; <c>GET packaging/submissions/{packagingSubmissionId}</c>, which says what the producer
/// does next; and <c>POST packaging/submissions/{packagingSubmissionId}/file-sent</c>, which the "checking" page calls
/// to say the uploader has the file, and which answers as the read does.
/// </summary>
/// <remarks>
/// A real upload is checked for a few seconds, during which the frontend shows a waiting page. The stub keeps no
/// state, so the time the upload started is carried in the submission's ID (a version 7 UUID, as the real API's IDs
/// are): for <see cref="CheckSeconds"/> seconds after it, the submission's next step is <c>AwaitFileCheck</c>, and
/// then <c>SubmitToRegulator</c> with a valid file. Any replica works that out from the ID alone. This is the one ID
/// here that isn't a <see cref="DeterministicGuid"/>, for that reason.
/// <para>
/// So every upload starts a new submission and every file passes. The real API finds the submitter's existing
/// submission, hears the result from the CDP uploader's callback, and can reject or fail a file. It also refuses to
/// start an upload while one is in progress, and fails one whose result doesn't come in time, counted from "file
/// sent": the stub does neither, and "file sent" changes nothing here. Its body, which names the file, isn't read.
/// </para>
/// <para>Copied from, not re-implemented:</para>
/// <list type="bullet">
/// <item>Routes: waste-submit-reg-packaging-api,
/// <c>WasteSubmitRegPackaging.Packaging/Endpoints/PackagingSubmissionEndpoints.cs</c> (<c>StartPackagingFileUpload</c>,
/// <c>GetPackagingSubmission</c>), branch <c>SUB-432-upload-packaging-file</c>; and <c>RecordPackagingFileSent</c>,
/// branch <c>SUB-432-packaging-upload-resilience</c>.</item>
/// <item>Response shapes: <c>WasteSubmitRegPackaging.Packaging/Endpoints/PackagingRequests.cs</c>
/// (<c>StartPackagingFileUploadResponse</c>, and <c>RecordPackagingFileSentRequest</c> for the body "file sent" takes)
/// and <c>WasteSubmitRegPackaging.Packaging/Application/PackagingSubmissionView.cs</c>, on the same branches.</item>
/// <item>What the consumer reads: waste-submit-reg-packaging-fe, <c>src/server/services/backend-api.service.js</c> and
/// <c>src/server/routes/report-packaging-data/controller.js</c>, branch <c>SUB-432-upload-packaging-file</c>; and
/// <c>recordPackagingFileSent</c> in the same two files, branch <c>SUB-432-packaging-upload-resilience</c>.</item>
/// <item>Samples: <c>samples/waste-submit-reg-packaging-api/start-packaging-file-upload.md</c>,
/// <c>packaging-submission.md</c> and <c>packaging-file-sent.md</c>.</item>
/// </list>
/// </remarks>
public static class PackagingFileUpload
{
    public const string StartRoute = "/packaging/submissions/file-uploads";
    public const string SubmissionRoute = "/packaging/submissions/{packagingSubmissionId:guid}";
    public const string FileSentRoute = "/packaging/submissions/{packagingSubmissionId:guid}/file-sent";

    /// <summary>How long a file is "being checked" for. The local CDP uploader's mock scanner takes the same.</summary>
    public const int CheckSeconds = 3;

    /// <summary>The organisation every stubbed submission is for.</summary>
    public static readonly Guid OrganisationId = DeterministicGuid.Create("waste-submit-reg-packaging-api:organisation");

    private const string SubmissionPeriod = "January to June 2026";
    private const string CallbackToken = "stub-callback-token";

    public static RouteGroupBuilder MapPackagingFileUpload(this RouteGroupBuilder group)
    {
        group.MapPost(StartRoute, (TimeProvider time) =>
        {
            var submissionId = Guid.CreateVersion7(time.GetUtcNow());
            var fileId = FileId(submissionId);

            return Results.Ok(new
            {
                packagingSubmissionId = submissionId,
                fileId,
                callbackPath = $"/packaging/file-uploads/{fileId}/scan-result/{CallbackToken}"
            });
        });

        group.MapGet(SubmissionRoute, SubmissionNow);

        // The real API records that the file was sent and returns the submission. The stub only returns it.
        group.MapPost(FileSentRoute, SubmissionNow);

        return group;
    }

    private static IResult SubmissionNow(Guid packagingSubmissionId, TimeProvider time)
    {
        var startedAt = StartedAt(packagingSubmissionId);
        var beingChecked = startedAt is not null && time.GetUtcNow() < startedAt.Value.AddSeconds(CheckSeconds);

        return Results.Ok(Submission(packagingSubmissionId, startedAt ?? time.GetUtcNow(), beingChecked));
    }

    private static Guid FileId(Guid submissionId) => DeterministicGuid.Create($"packaging-file:{submissionId}");

    /// <summary>When a version 7 UUID was made: its first 48 bits are milliseconds since 1970. Null for any other ID.</summary>
    private static DateTimeOffset? StartedAt(Guid id)
    {
        if (id.Version != 7)
            return null;

        Span<byte> bytes = stackalloc byte[16];
        id.TryWriteBytes(bytes, bigEndian: true, out _);

        long milliseconds = 0;
        for (var index = 0; index < 6; index++)
            milliseconds = (milliseconds << 8) | bytes[index];

        return DateTimeOffset.FromUnixTimeMilliseconds(milliseconds);
    }

    private static object Submission(Guid id, DateTimeOffset startedAt, bool beingChecked) => new
    {
        id,
        organisationId = OrganisationId,
        complianceSchemeId = (Guid?)null,
        submissionPeriod = SubmissionPeriod,
        packagingYear = 2026,
        registrationYear = 2027,
        status = "InProgress",
        nextStep = beingChecked ? "AwaitFileCheck" : "SubmitToRegulator",
        cycle = new
        {
            cycleNumber = 1,
            isResubmission = false,
            latestFile = new
            {
                id = FileId(id),
                status = beingChecked ? "Uploading" : "Valid",
                fileName = beingChecked ? null : "packaging-data.csv",
                errorCount = beingChecked ? (int?)null : 0,
                warningCount = beingChecked ? (int?)null : 0,
                startedAt,
                // The stub keeps no state, so the file is "sent" at the moment its upload started.
                sentAt = startedAt,
                rejectionCode = (string?)null,
                // Always null: the frontend only fails a file whose reference is set and isn't its own.
                uploadReference = (string?)null
            },
            paymentReference = (string?)null,
            submittedFileId = (Guid?)null,
            submittedAt = (DateTimeOffset?)null,
            decision = (string?)null,
            decisionComments = (string?)null,
            decidedAt = (DateTimeOffset?)null
        }
    };
}
