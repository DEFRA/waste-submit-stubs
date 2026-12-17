# waste-submit-reg-packaging-api: download a packaging file

`GET packaging/submissions/{packagingSubmissionId}/files/{fileId}/content`

The shape the stub copies, and where it comes from. This sample was taken from the code, not captured from a running
service.

## Sources

| What | Repo | File | Branch and commit |
| --- | --- | --- | --- |
| Route and response | waste-submit-reg-packaging-api | `WasteSubmitRegPackaging.Packaging/Endpoints/PackagingSubmissionEndpoints.cs` (`GetPackagingFileContent`) | branch `SUB-461-submit-packaging-data` |
| What the consumer reads | waste-submit-reg-packaging-fe | `src/server/services/backend-api.service.js` (`packagingFileContent`), `src/server/routes/report-packaging-data/controller.js` | branch `SUB-461-submit-packaging-data` |

## Status codes

| Status | When | The stub |
| --- | --- | --- |
| `200` | The file was stored and the user acts for the submission's organisation | Always `200`, for any IDs |
| `401`, `403` | No API key, or another organisation's submission | Not stubbed: nothing is checked |
| `404` | No submission with that ID, or `packaging.file_not_found`: the file was not stored (still uploading, failed or rejected) | Not stubbed: any ID is answered |

## The response

The file as it was uploaded, not JSON:

```
Content-Type: text/csv
Content-Disposition: attachment; filename=packaging-data.csv; filename*=UTF-8''packaging-data.csv

organisation_id,subsidiary_id,organisation_size,submission_period,packaging_activity,packaging_type,packaging_class,packaging_material,packaging_material_subtype,from_country,to_country,packaging_material_weight,packaging_material_units,transitional_packaging_units,ram_rag_rating
100001,,L,2026-H1,SO,HH,P1,PL,,,,2500,,,
```

The real API reads the file from S3 and names it as the user's file was named. The stub returns the same header and
one row for every file, named `packaging-data.csv`.
