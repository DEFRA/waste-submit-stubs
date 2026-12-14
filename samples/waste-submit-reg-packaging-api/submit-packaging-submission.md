# waste-submit-reg-packaging-api: submit a packaging submission

`POST packaging/submissions/{packagingSubmissionId}/submit`

The shape the stub copies, and where it comes from. This sample was taken from the code, not captured from a running
service.

## Sources

| What | Repo | File | Branch and commit |
| --- | --- | --- | --- |
| Route and response | waste-submit-reg-packaging-api | `WasteSubmitRegPackaging.Packaging/Endpoints/PackagingSubmissionEndpoints.cs` (`SubmitPackagingSubmission`) | branch `SUB-461-submit-packaging-data` |
| Request body | waste-submit-reg-packaging-api | `WasteSubmitRegPackaging.Packaging/Endpoints/PackagingRequests.cs` (`SubmitPackagingSubmissionRequest`) | same |
| Response properties | waste-submit-reg-packaging-api | `WasteSubmitRegPackaging.Packaging/Application/PackagingSubmissionView.cs` | same |
| What the consumer sends and reads | waste-submit-reg-packaging-fe | `src/server/services/backend-api.service.js` (`submitPackagingSubmission`), `src/server/routes/report-packaging-data/controller.js` | branch `SUB-461-submit-packaging-data` |

## The request

The frontend's "Check your upload" page calls this when the user confirms and presses "Submit packaging data". The
body names the file the user was shown. `submittedBy`, the name on the declaration, is optional and the frontend
doesn't send it yet.

```json
{
  "fileId": "5d0c3b7e-9a41-5c2f-8e6d-1f2a3b4c5d6e"
}
```

## Status codes

| Status | When | The stub |
| --- | --- | --- |
| `200` | The file is the latest one and submitting is the next step | Always `200`, for any ID and any body |
| `400` | No `fileId` in the body, or a user header is missing | Not stubbed: the body isn't read |
| `401`, `403` | No API key, or another organisation's submission | Not stubbed: nothing is checked |
| `404` | No submission with that ID | Not stubbed: any ID is answered |
| `409` | `packaging.file_not_current`: a newer file has been uploaded. `packaging.step_not_available`: submitting isn't the next step | Not stubbed |

## The response

The submission, in the shape of [packaging-submission.md](packaging-submission.md), with `status`
`SubmittedToRegulator`, `nextStep` `null`, and `cycle.submittedFileId` and `cycle.submittedAt` set.

## What the real route does, and the stub doesn't

The real API records the submission on the same row, so the ID in the answer is the one that was sent, and a
background worker then writes the file's rows to its database.

The stub keeps no state, so it can't remember that a submission was submitted. Instead the answer's `id` is the ID
that was sent with its UUID version changed from 7 to 8, and `GET packaging/submissions/{id}` for a version 8 ID
answers `SubmittedToRegulator`. A caller that follows the `id` in the answer, as the frontend does, sees the submitted
submission on any replica. The ID that was sent still reads as ready to submit. No rows are written anywhere.
