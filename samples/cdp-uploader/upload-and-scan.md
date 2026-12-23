# cdp-uploader: upload a file

`POST upload-and-scan/{uploadId}`

Posted by the browser, as `multipart/form-data`, from the frontend's upload form.

The shape the stub copies, and where it comes from. This sample was taken from the code, not captured from a running
service.

## Sources

| What | Repo | File | Branch and commit |
| --- | --- | --- | --- |
| Route and response | cdp-uploader | `src/server/upload-and-scan/controller.js` | `main` at `6c0960a` |
| What the consumer sends | waste-submit-reg-packaging-fe | `src/server/routes/report-packaging-data/packaging-report-upload.njk` (a file input named `file`) | branch `SUB-432-upload-packaging-file` |

## Status codes

| Status | When | The stub |
| --- | --- | --- |
| `302` | The form was received. The browser is sent to the `redirect` given at initiate, while the file is scanned | `302` to that address. The form and its file are thrown away. A form whose `file` input has no file name (none chosen) is remembered, so `status` says no file was sent. So is the submission a [file that fails](../../README.md#files-that-fail-validation) is for |
| `404` | No upload with that ID | `404` for an ID the stub didn't make |
| `422` | The upload ID has already been used | Not stubbed: an ID can be used any number of times |

The real uploader then scans the file, puts a clean one in the S3 bucket and reports to the callback. The stub does
none of that. The waste-submit-reg-packaging-api stub plays the part of the file having been checked.
