# waste-submit-reg-packaging-api: a packaging submission

`GET packaging/submissions/{packagingSubmissionId}`

The shape the stub copies, and where it comes from. This sample was taken from the code, not captured from a running
service.

## Sources

| What | Repo | File | Branch and commit |
| --- | --- | --- | --- |
| Route and response | waste-submit-reg-packaging-api | `WasteSubmitRegPackaging.Packaging/Endpoints/PackagingSubmissionEndpoints.cs` (`GetPackagingSubmission`) | branch `SUB-432-upload-packaging-file` |
| Response properties | waste-submit-reg-packaging-api | `WasteSubmitRegPackaging.Packaging/Application/PackagingSubmissionView.cs`, `WasteSubmitRegPackaging.Packaging/Domain/PackagingTypes.cs` (the enums) | same |
| What the consumer reads | waste-submit-reg-packaging-fe | `src/server/services/backend-api.service.js` (`packagingSubmission`), `src/server/routes/report-packaging-data/controller.js` | branch `SUB-432-upload-packaging-file` |

## Status codes

| Status | When | The stub |
| --- | --- | --- |
| `200` | The submission exists and the user acts for its organisation | Always `200`, for any ID |
| `400`, `401`, `403` | A user header is missing, no API key, or another organisation's submission | Not stubbed: nothing is checked |
| `404` | No submission with that ID | Not stubbed: any ID is answered |

## What the stub returns, and when

The frontend's "checking your file" page asks this route what the producer does next, and reloads while the answer is
`AwaitFileCheck`. The real API changes its answer when the CDP uploader's callback arrives. The stub reads the time the upload started from the ID:

| The ID | `nextStep` | `latestFile.status` |
| --- | --- | --- |
| Made by the stub in the last 3 seconds | `AwaitFileCheck` | `Uploading` |
| The same, more than 3 seconds ago, and its file was named as [one that fails](../../README.md#files-that-fail-validation) | `FixErrors` | `Invalid` |
| Made by the stub more than 3 seconds ago, or any other ID | `SubmitToRegulator` | `Valid` |

An `Invalid` file has its `errorCount`, and a `rejectionCode` when it failed as a whole (`80`, wrong columns). A file
with errors in its rows has none.

It never returns `UploadFile` (a rejected file) or `PayResubmissionFee`.

Until the frontend's SUB-461 pull request has merged, the stub also sends the period's name as
`submissionPeriod`, which the real API no longer does.

## A 200 response, once the file has been checked

```json
{
  "id": "019ae6a0-7c2f-7a11-9c4e-2b7d8f1e5c30",
  "organisationId": "0c9b7a54-3e2d-5f1a-8b6c-7d4e3f2a1b09",
  "complianceSchemeId": null,
  "submissionPeriodId": 7,
  "packagingYear": 2026,
  "registrationYear": 2027,
  "status": "InProgress",
  "nextStep": "SubmitToRegulator",
  "cycle": {
    "cycleNumber": 1,
    "isResubmission": false,
    "latestFile": {
      "id": "5d2b1c0e-8a3f-5e7d-b6c4-91a0f2e3d4c5",
      "status": "Valid",
      "fileName": "packaging-data.csv",
      "errorCount": 0,
      "warningCount": 0,
      "startedAt": "2026-12-07T11:28:56.705+00:00",
      "sentAt": "2026-12-07T11:28:56.705+00:00",
      "rejectionCode": null,
      "uploadReference": null
    },
    "paymentReference": null,
    "submittedFileId": null,
    "submittedAt": null,
    "decision": null,
    "decisionComments": null,
    "decidedAt": null
  }
}
```

While the file is being checked, `nextStep` is `AwaitFileCheck`, `latestFile.status` is `Uploading`, and `fileName`,
`errorCount` and `warningCount` are null. Enums are their names.

`latestFile.uploadReference` is always null in the stub. The real API returns the reference the frontend gave the CDP
uploader for the upload whose result was kept (`SubmissionFileView` in `PackagingSubmissionView.cs`, on branch
`SUB-432-packaging-upload-resilience`), and the frontend fails a file whose reference is set and isn't its own. With
null, every file passes.
