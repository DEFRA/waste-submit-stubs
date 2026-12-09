# waste-submit-reg-packaging-api: a packaging file was sent

`POST packaging/submissions/{packagingSubmissionId}/file-sent`

The shape the stub copies, and where it comes from. This sample was taken from the code, not captured from a running
service.

## Sources

| What | Repo | File | Branch and commit |
| --- | --- | --- | --- |
| Route and response | waste-submit-reg-packaging-api | `WasteSubmitRegPackaging.Packaging/Endpoints/PackagingSubmissionEndpoints.cs` (`RecordPackagingFileSent`) | branch `SUB-432-packaging-upload-resilience` |
| Request body | waste-submit-reg-packaging-api | `WasteSubmitRegPackaging.Packaging/Endpoints/PackagingRequests.cs` (`RecordPackagingFileSentRequest`) | same |
| Response properties | waste-submit-reg-packaging-api | `WasteSubmitRegPackaging.Packaging/Application/PackagingSubmissionView.cs`, `WasteSubmitRegPackaging.Packaging/Domain/PackagingTypes.cs` (the enums) | same |
| What the consumer sends and reads | waste-submit-reg-packaging-fe | `src/server/services/backend-api.service.js` (`recordPackagingFileSent`), `src/server/routes/report-packaging-data/controller.js` | branch `SUB-432-packaging-upload-resilience` |

## The request

The frontend's "checking your file" page calls this when the CDP uploader sends the browser back to it, and each time
it asks for the result after that. The body names the file the upload was started with (`fileId` from
[start-packaging-file-upload.md](start-packaging-file-upload.md)):

```json
{
  "fileId": "5d0c3b7e-9a41-5c2f-8e6d-1f2a3b4c5d6e"
}
```

## Status codes

| Status | When | The stub |
| --- | --- | --- |
| `200` | The submission exists and the user acts for its organisation, whichever file is named | Always `200`, for any ID and any body |
| `400` | No `fileId` in the body, or a user header is missing | Not stubbed: the body isn't read |
| `401`, `403` | No API key, or another organisation's submission | Not stubbed: nothing is checked |
| `404` | No submission with that ID | Not stubbed: any ID is answered |
| `409` | `packaging.upload_not_allowed`: the submission has gone to the regulator since the upload was started | Not stubbed |

## What the real route does, and the stub doesn't

The first call for the newest upload records that its file was sent. From then no other upload can start for the
submission (starting one answers `409 packaging.upload_in_progress`), and the uploader has a time limit to report the
file's result, after which the file is `Failed` and `nextStep` is `UploadFile`. A call that names any other file
records nothing.

The stub records nothing at all, never refuses to start an upload, and never fails a file.

## The response

The submission, exactly as `GET packaging/submissions/{packagingSubmissionId}` returns it: see
[packaging-submission.md](packaging-submission.md) for the shape, an example, and how the stub decides between
`AwaitFileCheck` and `SubmitToRegulator` from the time in the submission's ID.
