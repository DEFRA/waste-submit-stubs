# waste-submit-reg-packaging-api: packaging submission period tiles

`GET submission-periods/packaging-tiles?submitterType=DirectProducer&producerSize=Large`

The shape the stub copies, and where it comes from. This sample was taken from the code, not captured from a running
service.

## Sources

| What | Repo | File | Branch and commit |
| --- | --- | --- | --- |
| Route and query parameters | waste-submit-reg-packaging-api | `WasteSubmitRegPackaging.SubmissionPeriods/Endpoints/SubmissionPeriodsEndpoints.cs` (`GetPackagingSubmissionPeriodTiles`) | `main` at `43aa50c` |
| Tile and data period properties | waste-submit-reg-packaging-api | `WasteSubmitRegPackaging.SubmissionPeriods.Contracts/ISubmissionPeriodsApi.cs` (`PackagingSubmissionPeriodTile`, `PackagingDataCollectionPeriod`) | branch `SUB-461-submit-packaging-data`, which added `id` and renamed `dataPeriods` to `dataCollectionPeriods` |
| The `items` wrapper | waste-submit-reg-packaging-api | `WasteSubmitRegPackaging.SharedKernel.Infrastructure/Http/ItemsResponse.cs` | same |
| Values | waste-submit-reg-packaging-api | `changelog/changes/submission-periods/0001-submission-periods.xml` (the January to June 2026 rows; the API has no 2022 rows, so the closed 2022 tile follows the same pattern with synthetic dates) | same |
| What the consumer reads | waste-submit-reg-packaging-fe | `src/server/services/backend-api.service.js` (`packagingSubmissionPeriodTiles`), `src/server/routes/report-packaging-data/data-period.js` | `main` at `1dbfdd8` |

## Status codes

| Status | When | The stub |
| --- | --- | --- |
| `200` | Always, with the periods the submitter can see now; `items` is empty when there are none | Always `200`, with the two tiles below |
| `400` | `submitterType` is missing, or a query value isn't one of the enum's names | Not stubbed: the query string is ignored |
| `401` | No API key, or one the API doesn't know | Not stubbed: no credentials are checked |

## A 200 response

Every list is `{ "items": [...] }`. Tiles are newest year first. Times are UK time with the UK offset for that date;
`startDate` and `endDate` are dates and inclusive. Enums are their names.

```json
{
  "items": [
    {
      "id": 7,
      "name": "January to June 2026",
      "year": 2026,
      "openingDate": "2026-04-01T00:00:00+01:00",
      "deadlineDate": "2026-10-01T23:59:00+01:00",
      "isOpen": true,
      "dataCollectionPeriods": [
        {
          "code": "2026-H1",
          "shortCode": "H1",
          "description": "January to June 2026",
          "startDate": "2026-01-01",
          "endDate": "2026-06-30",
          "producerSize": "Large"
        }
      ]
    },
    {
      "id": 0,
      "name": "January to June 2022",
      "year": 2022,
      "openingDate": "2022-04-01T00:00:00+01:00",
      "deadlineDate": "2022-10-01T23:59:00+01:00",
      "isOpen": false,
      "dataCollectionPeriods": [
        {
          "code": "2022-H1",
          "shortCode": "H1",
          "description": "January to June 2022",
          "startDate": "2022-01-01",
          "endDate": "2022-06-30",
          "producerSize": "Large"
        }
      ]
    }
  ]
}
```

## What the stub leaves out

The real route decides which periods are visible and open from the date, and which data periods a submitter gets from
`submitterType` and `producerSize`. The stub does neither: it returns these two tiles for every request, 2026-H1 open
and 2022-H1 closed, so a test run gives the same answer on any day.

Until the frontend's SUB-461 pull request has merged, the stub also sends each tile's data
collection periods under their old name, `dataPeriods`, which the real API no longer does.
