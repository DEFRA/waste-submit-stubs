# waste-submit-stubs

Stubs of the services Submit Data's CDP services call, for performance testing in CDP `perf-test`, for the local
stack, and for the frontend's journey tests on GitHub. Owned by the Submit Data team.

Each stubbed service has its own route group, prefixed with the real service's repo name, and keeps the real path
under it. A consuming service only changes its base URL.

## Stubbed services

### epr-common-data-api

Base URL for a consumer: `http://<stub host>:8085/epr-common-data-api`.

| Route | Status |
| --- | --- |
| `GET /api/submissions/v1/pom/approved-submissions/{periodYear}` | Stubbed |
| `GET /api/submissions/v1/pom/approved-submissions/{periodYear}/organisation/{organisationId}` | Stubbed: one submitter's rows from the same year, as below |
| Anything else under `/epr-common-data-api` | `501`, with the method and path logged |

What each period year returns is set under `CommonDataApi:ApprovedSubmissions:Years` in `appsettings.json`. The
single-organisation route returns the rows of that year whose submitter is `organisationId`, in the same order: a direct
registrant gets itself and its subsidiaries, a compliance scheme its members. A submitter with no rows that year gets
`204`, and an `organisationId` that isn't a GUID gets `404`, as no route matches it in the real service.

| Year | Profile | Returns |
| --- | --- | --- |
| 2021 | `ServerError` | `500` |
| 2022 | `GatewayTimeout` | `504` |
| 2023 | `Fixtures` | The small synthetic dataset, for exact-value checks |
| 2024 | `Generated`, sizes `Prd2024` | About 32,000 rows and 11 MB, sized from PRD's 2024 counts |
| 2025 to 2027 | `Generated`, sizes `Prd2025` | About 32,000 rows and 11 MB, sized from PRD's 2025 counts |
| Any other year | | `204`, as the real route does for a year with no data |

Generated years are built when the stub starts (about 2 seconds) and serve the same bytes every time. The IDs are
name-based UUIDs and the values come from a generator seeded by the year, so every replica and every restart give the
same data. The sizes, under `CommonDataApi:ApprovedSubmissions:Sizes`, are production counts only, measured in PRD
Synapse on 2026-11-19 and recorded on SUB-445. To add a year, add it under `Years` with an existing or new `Sizes`
entry.

#### Simulated upstream latency

Every approved-submissions response that would reach the database (200, 204, 500 and 504) waits first, on both routes.
A `400` for a non-numeric year, or a `404` for an `organisationId` that isn't a GUID, doesn't. Both settings default to
0.

| Environment variable | Effect |
| --- | --- |
| `CommonDataApi__ApprovedSubmissions__LatencyMs` | A fixed delay before each response |
| `CommonDataApi__ApprovedSubmissions__LatencyJitterMs` | An even random 0 to N ms on top |

Presets from PRD's `batch_log` (`sp_GetApprovedSubmissionsMyc`, 90 runs over 90 days). They're database time only, so
the real call will be slower:

| Preset | `LatencyMs` | `LatencyJitterMs` | Gives |
| --- | --- | --- | --- |
| None | 0 | 0 | The consumer's own cost |
| Typical | 7443 | 6754 | 7.4 to 14.2 s, averaging 10.8 s |
| Worst | 35020 | 0 | Every call as slow as PRD's slowest |

The response shape, and where it was copied from, is in
[samples/epr-common-data-api](samples/epr-common-data-api/approved-submissions-with-obligations.md), and for the
single-organisation route in
[its own sample](samples/epr-common-data-api/approved-submissions-with-obligations-for-organisation.md).

All data is synthetic.

### Azure AD B2C

Signs users in to a frontend without a B2C tenant, and returns the success and error responses B2C can, so the
frontend's handling of each can be tested. B2C isn't a repo, so the prefix is `/azure-ad-b2c`; under it, every route
keeps B2C's own path. A consumer sets only its B2C instance URL. For waste-submit-reg-packaging-fe:

| Environment variable | Value |
| --- | --- |
| `AZURE_AD_B2C_INSTANCE` | `http://localhost:8085/azure-ad-b2c` |
| `AZURE_AD_B2C_DOMAIN` | Any, e.g. `stub.onmicrosoft.com` |
| `AZURE_AD_B2C_USER_FLOW` | Any, e.g. `B2C_1A_EPR_SignUpSignIn` |
| `AZURE_AD_B2C_CLIENT_ID` | `3f6c2d1a-9b8e-4c7d-a6f5-e4d3c2b1a090` |
| `AZURE_AD_B2C_CLIENT_SECRET` | `stub-client-secret` (synthetic) |

The browser and the frontend's server both call the instance URL, so it must resolve from both: in Docker, run the
frontend on the host (`npm run dev`) or give the stub a hostname both can reach.

| Route | Status |
| --- | --- |
| `GET /{tenant}/{policy}/oauth2/v2.0/authorize` | Stubbed: a sign-in page, then a redirect with a code or an error |
| `POST /{tenant}/{policy}/oauth2/v2.0/token` | Stubbed: `authorization_code` and `refresh_token` grants |
| `GET /{tenant}/{policy}/oauth2/v2.0/logout` | Stubbed: redirects to `post_logout_redirect_uri` |
| `GET /{tenant}/{policy}/v2.0/.well-known/openid-configuration` | Stubbed |
| `GET /{tenant}/{policy}/discovery/v2.0/keys` | Stubbed: the key the ID tokens are signed with |
| Anything else under `/azure-ad-b2c` | `501`, with the method and path logged |

#### Picking a response

The sign-in page has an **Email address** field, a **Password** field and a **Sign in** button, the labels
waste-submit-journey-tests fills in on B2C's page, so the journey tests sign in through the stub unchanged. Any email
address and password sign in. The user's `sub` is a name-based UUID of the address, so the same address is the same
user on every replica. A [test organisation's user](#the-users-organisation) has a fixed `sub` instead.

To get an error, tag the email address with the scenario: `tester+server-error@example.com`. The tag is left out of
the user's address. A manual tester can pick the scenario from the page's list instead, which wins over the tag.
**Cancel** and **Forgot your password?** return B2C's `access_denied` errors. `GET /admin/datasets/azure-ad-b2c/scenarios`
lists every scenario with an address that triggers it.

| Scenario | B2C returns |
| --- | --- |
| `success` (or no tag) | A code, then a signed ID token |
| `user-cancelled` | Redirect `error=access_denied`, `AADB2C90091` |
| `forgot-password` | Redirect `error=access_denied`, `AADB2C90118` |
| `server-error` | Redirect `error=server_error`, `AADB2C90037` |
| `service-unavailable` | Redirect `error=temporarily_unavailable`, `AADB2C90035` |
| `identity-provider-error` | Redirect `error=server_error`, `AADB2C90289` |
| `user-not-found` | Redirect `error=server_error`, `AADB2C99002` |
| `state-mismatch` | Redirect with a code and a `state` the app didn't send |
| `token-expired-grant` | Token `400 invalid_grant`, `AADB2C90080` |
| `token-revoked-grant` | Token `400 invalid_grant`, `AADB2C90129` |
| `token-server-error` | Token `500 server_error`, `AADB2C90085` |
| `token-service-unavailable` | Token `503 temporarily_unavailable`, `AADB2C90035` |
| `token-timeout` | Token waits `AzureAdB2c:TokenTimeoutMs` (30 s), then `504` |
| `token-malformed-response` | Token `200` with an HTML page |
| `id-token-missing` | Token `200` with no `id_token` |
| `id-token-no-sub` | An ID token with no `sub` |
| `id-token-expired` | An ID token that expired an hour ago |
| `id-token-wrong-audience` | An ID token for another client ID |
| `id-token-wrong-issuer` | An ID token from another tenant |
| `id-token-bad-signature` | An ID token whose signature doesn't match the JWKS |

The stub also checks what B2C checks, whatever the scenario:

| Request | B2C returns |
| --- | --- |
| Unknown client ID | Error page `400`, `AADB2C90018` |
| Redirect URI not registered for the client | Error page `400`, `AADB2C90006`, with no redirect |
| `response_type` not `code`, or no `openid` scope | Redirect `unsupported_response_type` or `invalid_request` |
| Email `not-registered@example.com` | Stays on the page: "We can't seem to find your account." |
| Password `wrong-password` | Stays on the page: "Invalid username or password." |
| Token: no `grant_type` | `400 invalid_request`, `AADB2C90083` |
| Token: unknown client, no secret, wrong secret | `401 invalid_client`, `AADB2C90018`, `AADB2C90079`, `AADB2C90081` |
| Token: a code older than `CodeLifetimeSeconds` (600) | `400 invalid_grant`, `AADB2C90080` |
| Token: a code for another redirect URI, client or policy, or edited | `400 invalid_grant` (`AADB2C90088` for the policy) |

The codes and messages are from Microsoft's B2C error codes page. Where Microsoft doesn't say which `error` value or
HTTP status goes with a code, the stub's choice is inferred; see
[samples/azure-ad-b2c](samples/azure-ad-b2c/authorization-code-flow.md).

#### The user's organisation

An email address listed under `testUsers` in the [waste-organisations stub](#waste-organisations)'s file gets a token
with an `orgIds` claim, its organisation's 6-digit reference number, and that user's `userId` as `sub` and `oid`. Case and
a scenario tag make no difference. Any other address gets no `orgIds`. The real policies list the claim in
their metadata, and it can hold several numbers, separated by commas; every test user here has one.

#### Settings

| Setting | Effect |
| --- | --- |
| `AzureAdB2c__Clients__<client id>__RedirectUris__<n>` | Registers another redirect URI, e.g. a CDP environment's `/signin-oidc` |
| `AzureAdB2c__AutoSignInEmail` | Signs this address in with no sign-in page, for perf runs. Its `+tag` picks the scenario |
| `AzureAdB2c__TokenTimeoutMs` | How long `token-timeout` waits. Default 30000 |
| `AzureAdB2c__CodeLifetimeSeconds` | How long a code can be redeemed for. Default 600 |
| `AzureAdB2c__SigningKeyPem` | An RSA key to sign tokens with. Without it, each replica makes its own at startup, so set one where there's more than one replica and a consumer validates signatures |

The stub keeps no state: a code and a refresh token carry what the token endpoint needs, signed so they can't be
edited, so any replica can redeem them. It can't tell that a code has already been redeemed.

### waste-submit-reg-packaging-api

Base URL for a consumer: `http://<stub host>:8085/waste-submit-reg-packaging-api`.

For waste-submit-journey-tests, which run waste-submit-reg-packaging-fe in Docker Compose on GitHub, where there is no
API. To use it, set the frontend's `WASTE_SUBMIT_REG_PACKAGING_API_BASE_URL` to the base URL above, and its
`WASTE_SUBMIT_REG_PACKAGING_API_CLIENT_ID` and `WASTE_SUBMIT_REG_PACKAGING_API_CLIENT_SECRET` to any values: the stub
doesn't check the API key.

| Route | Status |
| --- | --- |
| `GET /describe` | Stubbed: names the service, so the frontend's home page shows the backend as Healthy |
| `GET /submission-periods/packaging-tiles` | Stubbed: two tiles, January to June 2026 with data period `2026-H1`, always open, and January to June 2022 with data period `2022-H1`, always closed |
| `POST /packaging/submissions/file-uploads` | Stubbed: starts a packaging file upload, with a new submission every time |
| `GET /packaging/submissions?organisationId=&submissionPeriodId=` | Stubbed: always 404 `packaging.not_started`. The stub keeps nothing, so a list of periods shows every period as not started, even after submitting |
| `GET /packaging/submissions/{packagingSubmissionId}` | Stubbed: the next step is `AwaitFileCheck` for 3 seconds after the upload started, then `SubmitToRegulator` with a valid file, or `FixErrors` with an invalid one for a [file that fails](#files-that-fail-validation) |
| `POST /packaging/submissions/{packagingSubmissionId}/file-sent` | Stubbed: answers as the read above does. The real API also records that the file was sent, which starts its time limit for the result |
| `GET /packaging/submissions/{packagingSubmissionId}/files/{fileId}/content` | Stubbed: every file downloads as the same small CSV, `packaging-data.csv` |
| `POST /packaging/submissions/{packagingSubmissionId}/submit` | Stubbed: answers with the submission as `SubmittedToRegulator`, under a new ID that reads as submitted from then on. The real API keeps the ID, and writes the file's rows to its database afterwards |
| Anything else under `/waste-submit-reg-packaging-api` | `501`, with the method and path logged |

The tiles route ignores the query string and the date. The real route works out which periods are visible and open
from the date, and which data periods a submitter gets; the stub returns the same two tiles every time, so a test run
gives the same answer on any day. Checks of the real rules belong in the API's own tests and in the journey tests' `api`
profile, which runs against a deployed API.

The two packaging submission routes are what the frontend's packaging file upload calls. The time an
upload started is carried in the submission's ID (a version 7 UUID): the submission is "being checked" for 3 seconds
after it, which is long enough for the frontend's waiting page to be seen and tested.

#### Files that fail validation

A file passes unless it has one of these names, exactly. The stub never reads the file, so give it the content its name
says: the same test then works against the real API.

| File name | What the submission says |
| --- | --- |
| `wrong-columns.csv` | `FixErrors`, an `Invalid` file with `rejectionCode` `80` and 1 error |
| `organisation-id-errors.csv` | `FixErrors`, an `Invalid` file with no `rejectionCode` and 2 errors |

The upload has to go through the cdp-uploader stub, which sees the name. A corrected file starts a new submission, as
every upload here does; the real API keeps the same one. A file the uploader rejects, such as one with a virus, is not
stubbed.

### cdp-uploader

Base URL for a consumer: `http://<stub host>:8085/cdp-uploader`.

For waste-submit-journey-tests, whose Docker Compose stack has no CDP uploader. To use it, set the frontend's
`CDP_UPLOADER_URL` to the base URL above and `CDP_UPLOADER_S3_BUCKET` to any value, and route `/upload-and-scan/*` on
the frontend's own host to `/cdp-uploader/upload-and-scan/*` on the stub, as the CDP platform routes it to the real
uploader.

| Route | Status |
| --- | --- |
| `POST /initiate` | Stubbed: gives the upload URL and status URL. `400` unless `redirect` is a path on the same host |
| `POST /upload-and-scan/{uploadId}` | Stubbed: takes the form, throws the file away and sends the browser to the `redirect` given at initiate |
| `GET /status/{uploadId}` | Stubbed: a file received and still being scanned; or, for a form sent with no file, ready with no file |
| Anything else under `/cdp-uploader` | `501`, with the method and path logged |

Nothing is stored, scanned or put in S3, and no callback is made: the waste-submit-reg-packaging-api stub plays the
part of the file having been checked. An upload ID is the `redirect`, encoded, and can be used any number of times.

The stub keeps two pieces of state, in memory, as exceptions to the rule:

- the IDs of uploads whose form came with no file, for a minute, so `status` can say no file was sent, as the real
  uploader does;
- the IDs of submissions whose file is [one that fails](#files-that-fail-validation), for five minutes, so the
  waste-submit-reg-packaging-api stub can say so.

That works with one replica, as the journey tests' Docker Compose stack runs it. With several, a replica that didn't
take the form says a file was received, and that it is valid.

### waste-organisations

Base URL for a consumer: `http://<stub host>:8085/waste-organisations`.

Gives the organisation the signed-in user acts for, until the real waste-organisations can be asked by reference
number. **The route and the field names are provisional**, and the stub is thrown away when
Submit Data integrates with the real service. No credentials are checked.

An organisation's `referenceNumbers` say which service each number applies to. Every one here has a single number, for
`rpd` (Report Packaging Data), and the lookup is by that number.

| Route | Status |
| --- | --- |
| `GET /organisations/{referenceNumber}` | Stubbed: the organisation, with the compliance schemes it operates or the one it has joined. `404` for any reference number not in the file |
| Anything else under `/waste-organisations` | `501`, with the method and path logged |

**To sign in through the [Azure AD B2C stub](#azure-ad-b2c)**, use one of these email addresses and any password.

- **POP QUEST LTD (`165282`) is for automated testing only.** The journey tests sign in as it and delete its packaging
  submissions, so don't use it by hand: you could lose your work, or make the tests fail.
- **Every other account is for team members to use.**

| Reference number | Email address | Organisation | For |
| --- | --- | --- | --- |
| `165282` | `test+directproducer@ee.com` | **POP QUEST LTD**, a direct producer, not in a scheme | **Automated tests only** |
| `110000` | `test.account1+dev9+1784615966009+09640-DONT_USE@example.com` | Northbridge Compliance Solutions Ltd, an operator with schemes in England and Scotland | Team members |
| `110002` | `test.account1+dev9+1782714726947+48306-DONT_USE@example.com` | SILVERDALE FOODS LTD, a member of Northbridge's England scheme | Team members |
| `179529` | `compliancescheme+dev9+09494@ee.com` | GREAT WOOD ESTATES LTD, an operator with a scheme in England | Team members |
| `179580` | `directproducer+dev9+58976@ee.com` | HARCOURT EXECUTIVE TRAVEL LIMITED, a direct producer, not in a scheme | Team members |
| `179581` | `directproducer+dev9+95427@ee.com` | MULLIGANS TCG LTD, a direct producer, not in a scheme | Team members |
| `179582` | `directproducer+dev9+31907@ee.com` | CLOUDIIBEAUTY LIMITED, a direct producer, not in a scheme | Team members |
| `179583` | `directproducer+dev9+48468@ee.com` | TOTAL CPD LIMITED, a direct producer, not in a scheme | Team members |
| `179584` | `directproducer+dev9+24945@ee.com` | SACRED11 LIMITED, a direct producer, not in a scheme | Team members |
| `179585` | `directproducer+dev9+77943@ee.com` | MYSIGNATURE LIMITED, a direct producer, not in a scheme | Team members |
| `179586` | `directproducer+dev9+67279@ee.com` | AURELIA LOGISTICS LIMITED, a direct producer, not in a scheme | Team members: UCD, BA, Product and Delivery |

The ids, reference numbers and users of `165282`, `110000` and `110002` are the ones epr-local-environment seeds, so they
match its accounts database and mock B2C. Northbridge's Scotland scheme is made up, to have an operator with schemes in
two nations: epr-local-environment doesn't have it. The others are DEV9 accounts, which epr-local-environment doesn't have.

**For a real B2C tenant**, once it sends the reference number, these are test organisations in the Azure accounts
databases. The ids, reference numbers and nations are theirs, and the names are made up. They have no `testUsers`, so
the B2C stub can't sign in to them.

| Azure environment | Direct producer | Scheme operator | Scheme member |
| --- | --- | --- | --- |
| DEV9 | `147521` | `149991` | `149992` |
| TST1 | `346546` | `317348` | `317349` |

To add one, edit
[organisations.json](src/WasteSubmitStubs/Stubs/WasteOrganisations/organisations.json) and restart the stub. A mistake,
such as a reference number used twice, stops the stub with a message saying what to fix. In Docker, mount your own copy
over `/app/Stubs/WasteOrganisations/organisations.json`. Two things to check first:

- **The reference number isn't another organisation's in DEV9, TST1 or epr-local-environment.** Each accounts database
  gives out its own numbers, and every environment shares this file, so a clash would sign a user in to the wrong
  organisation. The numbers above were checked on 23 December 2026, except the team's own (`179529` and `179580` to
  `179586`), which are DEV9's and haven't been checked against TST1. That's why the member isn't Northbridge's first,
  `110001`, which is a different organisation in TST1.
- **It has nothing private in it.** This repo is public: no passwords, no real person's email address, and a made-up name
  for an organisation from an Azure environment.

The response is in [samples/waste-organisations](samples/waste-organisations/organisation-by-reference-number.md).

## Admin routes

Read-only, with synthetic data and settings only.

| Route | Returns |
| --- | --- |
| `GET /admin/info` | The stub's version (`SERVICE_VERSION`), and each stub's routes, years, dataset profiles, sizes and latency settings, for a perf run's evidence |
| `GET /admin/datasets/epr-common-data-api/approved-submissions/{year}` | That year's profile, row count, response size in bytes, `submitterIds`, and each submitter's type, producer count and row count, so the perf suite can discover its test data |
| `GET /admin/datasets/azure-ad-b2c/scenarios` | Every B2C scenario, its response and an email address that triggers it |
| `GET /health` | The CDP health check |

## Run it

```bash
dotnet run --project src/WasteSubmitStubs
```

It listens on `http://localhost:8085`. `GET /health` is the CDP health check.

Or in Docker, which also runs the tests while building the image:

```bash
COMMON_DATA_API_LATENCY_MS=7443 COMMON_DATA_API_LATENCY_JITTER_MS=6754 docker compose up --build
```

Leave out the two variables for no latency.

## Extend it

- A new route on a service that's already stubbed: [docs/adding-a-route.md](docs/adding-a-route.md).
- A new stubbed service: [docs/adding-a-stubbed-service.md](docs/adding-a-stubbed-service.md).

## Test it

```bash
dotnet build tests/WasteSubmitStubs.Test --warnaserror
dotnet test --test-modules tests/WasteSubmitStubs.Test/bin/Debug/net10.0/WasteSubmitStubs.Test.dll --no-build
```

## Licence

THIS INFORMATION IS LICENSED UNDER THE CONDITIONS OF THE OPEN GOVERNMENT LICENCE found at:

<http://www.nationalarchives.gov.uk/doc/open-government-licence/version/3>
