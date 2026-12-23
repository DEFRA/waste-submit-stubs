using System.Text;
using Microsoft.Extensions.Caching.Memory;
using WasteSubmitStubs.Datasets;
using WasteSubmitStubs.Stubs.RegPackagingApi.SubmissionPeriods;

namespace WasteSubmitStubs.Stubs.RegPackagingApi.Packaging;

/// <summary>
/// Stubs the routes the frontend's packaging file upload calls: <c>POST packaging/submissions/file-uploads</c>,
/// which starts an upload; <c>GET packaging/submissions/{packagingSubmissionId}</c>, which says what the producer
/// does next; and <c>POST packaging/submissions/{packagingSubmissionId}/file-sent</c>, which the "checking" page calls
/// to say the uploader has the file, and which answers as the read does. And the two that follow the upload:
/// <c>GET packaging/submissions/{packagingSubmissionId}/files/{fileId}/content</c>, which downloads the file, and
/// <c>POST packaging/submissions/{packagingSubmissionId}/submit</c>, which submits it to the regulator.
/// </summary>
/// <remarks>
/// A real upload is checked for a few seconds, during which the frontend shows a waiting page. The stub keeps no
/// state for that, so the time the upload started is carried in the submission's ID (a version 7 UUID, as the real
/// API's IDs are): for <see cref="CheckSeconds"/> seconds after it, the submission's next step is <c>AwaitFileCheck</c>, and
/// then <c>SubmitToRegulator</c> with a valid file. Any replica works that out from the ID alone. This is the one ID
/// here that isn't a <see cref="DeterministicGuid"/>, for that reason.
/// <para>
/// A file passes unless its name is one of <see cref="FailedFiles"/>: then the next step is <c>FixErrors</c> with an
/// invalid file. That is remembered in memory, for a few minutes.
/// </para>
/// <para>
/// Every upload starts a new submission, a corrected file's too. The real API finds the submitter's existing
/// submission, hears the result from the CDP uploader's callback, and can reject or fail a file. It also refuses to
/// start an upload while one is in progress, and fails one whose result doesn't come in time, counted from "file
/// sent": the stub does neither, and "file sent" changes nothing here. Its body, which names the file, isn't read.
/// </para>
/// <para>
/// Submitting is stateless too. The real API returns the same submission, now <c>SubmittedToRegulator</c>. The stub
/// returns it under a new ID: the same one with its UUID version changed from 7 to 8. A read of a version 8 ID says
/// <c>SubmittedToRegulator</c>, so a caller that follows the ID in the answer sees the submitted submission. Every
/// file downloads as the same small CSV, and no rows are written anywhere.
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
/// <item><c>SubmitPackagingSubmission</c> and <c>GetPackagingFileContent</c>, and <c>submissionPeriodId</c> in place of
/// <c>submissionPeriod</c>: the same files in both repositories, branch <c>SUB-461-submit-packaging-data</c>.</item>
/// <item>Samples: <c>samples/waste-submit-reg-packaging-api/start-packaging-file-upload.md</c>,
/// <c>packaging-submission.md</c>, <c>packaging-file-sent.md</c>, <c>submit-packaging-submission.md</c> and
/// <c>packaging-file-content.md</c>.</item>
/// </list>
/// </remarks>
public static class PackagingFileUpload
{
    public const string StartRoute = "/packaging/submissions/file-uploads";
    public const string FindRoute = "/packaging/submissions";
    public const string SubmissionRoute = "/packaging/submissions/{packagingSubmissionId:guid}";
    public const string FileSentRoute = "/packaging/submissions/{packagingSubmissionId:guid}/file-sent";
    public const string FileContentRoute = "/packaging/submissions/{packagingSubmissionId:guid}/files/{fileId:guid}/content";
    public const string SubmitRoute = "/packaging/submissions/{packagingSubmissionId:guid}/submit";

    /// <summary>The name every stubbed file has.</summary>
    public const string FileName = "packaging-data.csv";

    /// <summary>What every stubbed file holds: the POM file's header and one row.</summary>
    public const string FileContent =
        "organisation_id,subsidiary_id,organisation_size,submission_period,packaging_activity,packaging_type," +
        "packaging_class,packaging_material,packaging_material_subtype,from_country,to_country," +
        "packaging_material_weight,packaging_material_units,transitional_packaging_units,ram_rag_rating\n" +
        "100001,,L,2026-H1,SO,HH,P1,PL,,,,2500,,,\n";

    /// <summary>How long a file is "being checked" for. The local CDP uploader's mock scanner takes the same.</summary>
    public const int CheckSeconds = 3;

    /// <summary>The organisation every stubbed submission is for.</summary>
    public static readonly Guid OrganisationId = DeterministicGuid.Create("waste-submit-reg-packaging-api:organisation");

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

        // The real API returns the organisation's submission for the period. The stub keeps nothing, so no period
        // has ever been started.
        group.MapGet(FindRoute, () => Results.Problem(
            statusCode: StatusCodes.Status404NotFound,
            title: "Not started",
            extensions: new Dictionary<string, object?> { ["errorCode"] = "packaging.not_started" }));

        // The real API records that the file was sent and returns the submission. The stub only returns it.
        group.MapPost(FileSentRoute, SubmissionNow);

        group.MapGet(FileContentRoute, () => Results.File(Encoding.UTF8.GetBytes(FileContent), "text/csv", FileName));

        // The real API checks the file is the one checked and that submitting is the next step. The stub submits anything.
        group.MapPost(SubmitRoute, (Guid packagingSubmissionId, TimeProvider time) =>
            Results.Ok(Submission(
                WithVersion(packagingSubmissionId, 8), StartedAt(packagingSubmissionId) ?? time.GetUtcNow(),
                beingChecked: false, submittedAt: time.GetUtcNow())));

        return group;
    }

    private static IResult SubmissionNow(Guid packagingSubmissionId, TimeProvider time, IMemoryCache cache)
    {
        var startedAt = StartedAt(packagingSubmissionId);

        // An ID that submitting gave out: the submission is with the regulator.
        if (packagingSubmissionId.Version == 8)
        {
            return Results.Ok(Submission(
                packagingSubmissionId, startedAt ?? time.GetUtcNow(), beingChecked: false, submittedAt: time.GetUtcNow()));
        }

        var beingChecked = startedAt is not null && time.GetUtcNow() < startedAt.Value.AddSeconds(CheckSeconds);

        return Results.Ok(Submission(packagingSubmissionId, startedAt ?? time.GetUtcNow(), beingChecked,
            failed: beingChecked ? null : cache.FailedFileOf(packagingSubmissionId)));
    }

    /// <summary>A submission's one file. A submitted submission has the file it had before it was submitted.</summary>
    private static Guid FileId(Guid submissionId) =>
        DeterministicGuid.Create($"packaging-file:{(submissionId.Version == 8 ? WithVersion(submissionId, 7) : submissionId)}");

    /// <summary>The same UUID with another version number: 7 as the stub makes them, 8 once submitted.</summary>
    private static Guid WithVersion(Guid id, int version)
    {
        Span<byte> bytes = stackalloc byte[16];
        id.TryWriteBytes(bytes, bigEndian: true, out _);
        bytes[6] = (byte)((bytes[6] & 0x0F) | (version << 4));
        return new Guid(bytes, bigEndian: true);
    }

    /// <summary>
    /// When a UUID the stub made was made: its first 48 bits are milliseconds since 1970, in version 7 and in the
    /// version 8 the stub turns it into. Null for any other ID.
    /// </summary>
    private static DateTimeOffset? StartedAt(Guid id)
    {
        if (id.Version is not (7 or 8))
            return null;

        Span<byte> bytes = stackalloc byte[16];
        id.TryWriteBytes(bytes, bigEndian: true, out _);

        long milliseconds = 0;
        for (var index = 0; index < 6; index++)
            milliseconds = (milliseconds << 8) | bytes[index];

        return DateTimeOffset.FromUnixTimeMilliseconds(milliseconds);
    }

    private static object Submission(
        Guid id, DateTimeOffset startedAt, bool beingChecked, DateTimeOffset? submittedAt = null,
        FailedFile? failed = null) => new
    {
        id,
        organisationId = OrganisationId,
        complianceSchemeId = (Guid?)null,
        submissionPeriodId = PackagingSubmissionPeriodTiles.OpenSubmissionPeriodId,
        // The period's name, which the real API no longer sends. The frontend reads it until its SUB-461 pull request
        // (#56) has merged. Remove it with the tiles' dataPeriods.
        submissionPeriod = "January to June 2026",
        packagingYear = 2026,
        registrationYear = 2027,
        status = submittedAt is null ? "InProgress" : "SubmittedToRegulator",
        nextStep = submittedAt is not null ? null
            : beingChecked ? "AwaitFileCheck"
            : failed is not null ? "FixErrors"
            : "SubmitToRegulator",
        cycle = new
        {
            cycleNumber = 1,
            isResubmission = false,
            latestFile = new
            {
                id = FileId(id),
                status = beingChecked ? "Uploading" : failed is not null ? "Invalid" : "Valid",
                fileName = beingChecked ? null : failed?.FileName ?? FileName,
                errorCount = beingChecked ? (int?)null : failed?.ErrorCount ?? 0,
                warningCount = beingChecked ? (int?)null : 0,
                startedAt,
                // The stub keeps no state, so the file is "sent" at the moment its upload started.
                sentAt = startedAt,
                rejectionCode = failed?.RejectionCode,
                // Always null: the frontend only fails a file whose reference is set and isn't its own.
                uploadReference = (string?)null
            },
            paymentReference = (string?)null,
            submittedFileId = submittedAt is null ? (Guid?)null : FileId(id),
            submittedAt,
            decision = (string?)null,
            decisionComments = (string?)null,
            decidedAt = (DateTimeOffset?)null
        }
    };
}
