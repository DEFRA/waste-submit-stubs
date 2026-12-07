# waste-submit-reg-packaging-api: start a packaging file upload

`POST packaging/submissions/file-uploads`

The shape the stub copies, and where it comes from. This sample was taken from the code, not captured from a running
service.

## Sources

| What | Repo | File | Branch and commit |
| --- | --- | --- | --- |
| Route and response | waste-submit-reg-packaging-api | `WasteSubmitRegPackaging.Packaging/Endpoints/PackagingSubmissionEndpoints.cs` (`StartPackagingFileUpload`) | branch `SUB-432-upload-packaging-file` |
| Response properties | waste-submit-reg-packaging-api | `WasteSubmitRegPackaging.Packaging/Endpoints/PackagingRequests.cs` (`StartPackagingFileUploadRequest`, `StartPackagingFileUploadResponse`) | same |
| What the consumer reads | waste-submit-reg-packaging-fe | `src/server/services/backend-api.service.js` (`startPackagingFileUpload`), `src/server/routes/report-packaging-data/controller.js` | branch `SUB-432-upload-packaging-file` |

## Request

```json
{
  "organisationId": "11111111-1111-4111-8111-111111111111",
  "submissionPeriod": "January to June 2026"
}
```

With the headers `X-User-Id`, `X-User-Type: Producer` and `X-Organisation-Id`. The stub reads none of it.

## Status codes

| Status | When | The stub |
| --- | --- | --- |
| `200` | The upload was started. The first for an organisation and period creates the packaging submission | Always `200`, with a new submission every time |
| `400` | A field or user header is missing, or the submission period isn't known | Not stubbed: the request isn't read |
| `401`, `403` | No API key, one without the `write` scope, or a user who doesn't act for the organisation | Not stubbed: nothing is checked |
| `409` | A file can't be uploaded while the regulator is deciding | Not stubbed |

## A 200 response

```json
{
  "packagingSubmissionId": "019ae6a0-7c2f-7a11-9c4e-2b7d8f1e5c30",
  "fileId": "5d2b1c0e-8a3f-5e7d-b6c4-91a0f2e3d4c5",
  "callbackPath": "/packaging/file-uploads/5d2b1c0e-8a3f-5e7d-b6c4-91a0f2e3d4c5/scan-result/stub-callback-token"
}
```

- `packagingSubmissionId` is a version 7 UUID, as the real API's are: it carries the time it was made. The stub uses
  that time in place of state (see `packaging-submission.md`).
- `callbackPath` is what the frontend gives the CDP uploader, after the API's URL. In the real API its last part is a
  random secret; the stub's is fixed, and nothing ever calls it.
