# epr-common-data-api: approved submissions with obligations for one organisation

`GET api/submissions/v1/pom/approved-submissions/{periodYear}/organisation/{organisationId}`

One submitting organisation's part of the whole-year route, [approved-submissions-with-obligations.md](approved-submissions-with-obligations.md):
the same rows, with the same properties, values and order, for the producers it submitted for. A direct registrant gets
itself and its subsidiaries; a compliance scheme gets its members. `organisationId` is the submitter's ID: a direct
registrant's organisation ID or a compliance scheme's ID, the `submitterId` of the rows.

The real route is not on `main` yet, so this was taken from the code on its branches, not captured from a running
service. Capture a live 200 and 204 once it's deployed somewhere with synthetic data.

## Sources

| What | Repo | File | Branch and commit |
| --- | --- | --- | --- |
| Route and status codes | epr-common-data-api | `src/EPR.CommonDataService.Api/Controllers/SubmissionsController.cs` (`GetApprovedSubmissionsWithObligationsForOrganisation`) | `SUB-390-approved-submissions-for-organisation` at `6ad1d9b`, pull request 393 |
| The procedure it runs | epr-common-data-api | `src/EPR.CommonDataService.Core/Services/SubmissionsService.cs` (`GetApprovedSubmissionsMycWithObligationsForOrganisation`) | same |
| Rows, filter and order | epr-data-sqldb | `dbo/Stored Procedures/sp_GetApprovedSubmissionsMycWithObligationsBySubmitter.sql` | `7b9043d` (pull request 585) |
| What the consumer calls | waste-submit-reg-packaging-api | `WasteSubmitRegPackagingApi/Obligations/Services/CommonDataApiApprovedSubmissionsProvider.cs` | `0.18.0` and later |

## Status codes

| Status | When |
| --- | --- |
| `200` | A JSON array of the submitter's rows |
| `204` | The submitter has no approved submissions that year |
| `400` | `periodYear` isn't a number |
| `404` | `organisationId` isn't a GUID: the route's `{organisationId:guid}` constraint means no route matches |
| `500` | The database call failed; the body is the exception message |
| `504` | The database call timed out; the body is the exception message |

## A 200 response

The rows are those of the whole-year route whose `submitterId` is `organisationId`, ordered by producer ID and then
material, with the IDs compared as text. For example, the 2023 fixtures' direct registrant,
`GET .../approved-submissions/2023/organisation/<ApprovedSubmissionsFixtures.DirectRegistrantId>`, returns its three
rows, one per material, each with `submitterType` `DirectRegistrant` and its own ID as both `organisationId` and
`submitterId`. The row shape is in [approved-submissions-with-obligations.md](approved-submissions-with-obligations.md#a-200-response).
