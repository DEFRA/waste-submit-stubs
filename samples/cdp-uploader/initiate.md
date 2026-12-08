# cdp-uploader: initiate an upload

`POST initiate`

The shape the stub copies, and where it comes from. This sample was taken from the code, not captured from a running
service.

## Sources

| What | Repo | File | Branch and commit |
| --- | --- | --- | --- |
| Route and response | cdp-uploader | `src/server/initiate/controller.js` | `main` at `6c0960a` |
| Request rules | cdp-uploader | `src/server/initiate/helpers/initiate-validation.js` | same |
| What the consumer reads | waste-submit-reg-packaging-fe | `src/server/services/cdp-uploader.service.js` (`initiate`), `src/server/routes/report-packaging-data/controller.js` | branch `SUB-432-upload-packaging-file` |

## Request

```json
{
  "redirect": "/report-packaging-data/checking-packaging-data-file",
  "callback": "http://waste-submit-stubs:8085/waste-submit-reg-packaging-api/packaging/file-uploads/5d2b1c0e-8a3f-5e7d-b6c4-91a0f2e3d4c5/scan-result/stub-callback-token",
  "s3Bucket": "waste-submit-packaging-files",
  "mimeTypes": ["text/csv", "application/vnd.ms-excel"],
  "maxFileSize": 268435456
}
```

The stub reads only `redirect`.

## Status codes

| Status | When | The stub |
| --- | --- | --- |
| `201` | The upload was started | `201` |
| `400` | A field is invalid: in production `redirect` must be a relative address, and `s3Bucket` one the uploader may write to | `400` when `redirect` is missing or isn't a path on the same host. Nothing else is checked |

## A 201 response

```json
{
  "uploadId": "L3JlcG9ydC1wYWNrYWdpbmctZGF0YS9jaGVja2luZy1wYWNrYWdpbmctZGF0YS1maWxl",
  "uploadUrl": "/upload-and-scan/L3JlcG9ydC1wYWNrYWdpbmctZGF0YS9jaGVja2luZy1wYWNrYWdpbmctZGF0YS1maWxl",
  "statusUrl": "http://waste-submit-stubs:8085/cdp-uploader/status/L3JlcG9ydC1wYWNrYWdpbmctZGF0YS9jaGVja2luZy1wYWNrYWdpbmctZGF0YS1maWxl"
}
```

- `uploadUrl` is a path on the frontend's own host, as in a CDP environment, where the platform routes
  `/upload-and-scan` to the uploader. Whatever runs the frontend against the stub must route it the same way, to
  `/cdp-uploader/upload-and-scan/...` on the stub.
- The real `uploadId` is a random UUID, and the uploader remembers the upload by it. The stub keeps no state, so its
  `uploadId` is the `redirect`, encoded: any replica can read back where to send the browser.
