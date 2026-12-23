using Microsoft.Extensions.Caching.Memory;

namespace WasteSubmitStubs.Stubs.RegPackagingApi.Packaging;

/// <summary>A file that fails the real API's validation, as the API then describes it.</summary>
/// <param name="FileName">The name that asks the stub for it.</param>
/// <param name="RejectionCode">EPR's code when the file fails as a whole. Null when the errors are in its rows.</param>
/// <param name="ErrorCount">How many errors the API counts.</param>
public sealed record FailedFile(string FileName, string? RejectionCode, int ErrorCount);

/// <summary>
/// The files that fail, by name, and which submissions one was uploaded for. The stub never reads a file: a caller
/// asks for a failure by giving its file one of these names. A file with any other name passes.
/// </summary>
/// <remarks>
/// The cdp-uploader stub sees the file's name, and the waste-submit-reg-packaging-api stub gives the result. Nothing
/// the frontend sends in between says which file it was, so the submission's ID is remembered, in memory, for
/// <see cref="Remembered"/>. It is the second exception to keeping no state, after the cdp-uploader stub's forms with
/// no file, and has the same limit: one replica. With several, one that didn't take the form says the file is valid.
/// <para>
/// Codes copied from waste-submit-reg-packaging-api, <c>main</c> at <c>8aecc38</c>:
/// <c>WasteSubmitRegPackaging.Packaging/Application/PackagingFileValidator.cs</c> and
/// <c>Application/Validation/Rules/OrganisationIdRule.cs</c>.
/// </para>
/// </remarks>
public static class FailedFiles
{
    /// <summary>The header isn't the required columns: the file fails as a whole, with EPR's code 80.</summary>
    public static readonly FailedFile WrongColumns = new("wrong-columns.csv", "80", 1);

    /// <summary>Two rows have an organisation ID that isn't 6 digits. Errors in rows give the file no code.</summary>
    public static readonly FailedFile OrganisationIdErrors = new("organisation-id-errors.csv", null, 2);

    /// <summary>Long enough to read the page about the failure and act on it, in a slow test run.</summary>
    public static readonly TimeSpan Remembered = TimeSpan.FromMinutes(5);

    private static readonly FailedFile[] All = [WrongColumns, OrganisationIdErrors];

    /// <summary>Remembers the submission if the file uploaded for it is one that fails.</summary>
    public static void RememberFailedFile(this IMemoryCache cache, Guid submissionId, string fileName)
    {
        if (All.SingleOrDefault(file => file.FileName == fileName) is { } failed)
            cache.Set(Key(submissionId), failed, Remembered);
    }

    /// <summary>The failed file uploaded for the submission, or null when its file passes.</summary>
    public static FailedFile? FailedFileOf(this IMemoryCache cache, Guid submissionId) =>
        cache.Get<FailedFile>(Key(submissionId));

    private static string Key(Guid submissionId) => $"packaging-failed-file:{submissionId}";
}
