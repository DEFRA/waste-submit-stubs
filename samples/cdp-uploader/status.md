# cdp-uploader: the status of an upload

`GET status/{uploadId}`

The shape the stub copies, and where it comes from. This sample was taken from the code, not captured from a running
service.

## Sources

| What | Repo | File | Branch and commit |
| --- | --- | --- | --- |
| Route and response | cdp-uploader | `src/server/status/controller.js` | `main` at `6c0960a` |
| Response properties | cdp-uploader | `src/server/common/helpers/scan-result-response.js` | same |
| What the consumer reads | waste-submit-reg-packaging-fe | `src/server/services/cdp-uploader.service.js` (`wasSentWithoutAFile`), `src/server/routes/report-packaging-data/controller.js` | branch `SUB-432-upload-packaging-file` |

## Status codes

| Status | When | The stub |
| --- | --- | --- |
| `200` | The upload exists | Always the response below |
| `404` | No upload with that ID | `404` for an ID the stub didn't make |

## What the stub returns

The frontend asks this while it waits, to find a form that was sent with no file: the real uploader then says
`"uploadStatus": "ready"` with no `file` in `form`. The stub always says a file was received and is still being
scanned, so the frontend keeps waiting until the waste-submit-reg-packaging-api stub says the file has been checked.

```json
{
  "uploadStatus": "pending",
  "metadata": {},
  "form": {
    "file": {
      "fileId": "7a6b5c4d-3e2f-5a1b-9c8d-0e1f2a3b4c5d",
      "filename": "packaging-data.csv",
      "contentType": "text/csv",
      "fileStatus": "pending"
    }
  }
}
```

The real route's `uploadStatus` is `initiated`, `pending` or `ready`, and a file's `fileStatus` is `pending`,
`complete` or `rejected`, with `errorCode` and `errorMessage` when rejected.
