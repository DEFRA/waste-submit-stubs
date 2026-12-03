# waste-submit-reg-packaging-api: describe

`GET describe`

The shape the stub copies, and where it comes from. This sample was taken from the code, not captured from a running
service.

## Sources

| What | Repo | File | Branch and commit |
| --- | --- | --- | --- |
| Route and response | waste-submit-reg-packaging-api | `WasteSubmitRegPackagingApi/Describe/Endpoints/DescribeEndpoints.cs` | `main` at `43aa50c` |
| What the consumer reads | waste-submit-reg-packaging-fe | `src/server/services/backend-api.service.js` (`describe`), `src/server/routes/home/service-statuses.js` | `main` at `1dbfdd8` |

## Status codes

| Status | When | The stub |
| --- | --- | --- |
| `200` | The caller's API key is accepted | Always `200` |
| `401` | No API key, or one the API doesn't know | Not stubbed: no credentials are checked |

## A 200 response

```json
{
  "service": "waste-submit-reg-packaging-api"
}
```
