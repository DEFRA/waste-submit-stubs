# waste-organisations: organisation by reference number

`GET organisations/{referenceNumber}`

**Provisional.** The real service has no lookup by reference number, so there is no route or response to copy. The
fields are the ones Submit Data has asked for; Waste Organisations decides the path and names.

## Sources

| What | Where | Version |
| --- | --- | --- |
| Fields | SUB-497 | 22 December 2026 |
| `referenceNumbers` | The Manage Account team's shape, in a comment on SUB-497 | 23 December 2026 |
| Example organisations and users | epr-local-environment `compose/epr-backend-account-microservice-migrations/seed.sql`, `mocks/B2CMock/users.json` | `main`, 23 December 2026 |
| What each field is for | "Packaging submissions in CDP: data needed from waste organisations", endpoint A, attached to SUB-497 | Draft, 18 December 2026 |
| What the real service has today | DEFRA/waste-organisations `src/Api/Endpoints/Organisations/` | `main` at `175bcae` |

The real service finds an organisation by its GUID (`GET organisations/{id}`), or searches by registration. It calls the
GUID `id`, where the stub has `organisationId`, so expect names to change.

## Status codes

| Status | When |
| --- | --- |
| `200` | The reference number is in `organisations.json` |
| `404` | Any other value, including one that isn't 6 digits. No body |

The real service will need credentials. The stub doesn't check any.

## A 200 response

An operator:

```json
{
  "organisationId": "0bb650b9-125e-4d64-b1d0-06b9e167b2d4",
  "name": "Northbridge Compliance Solutions Ltd",
  "referenceNumbers": [
    {
      "service": "rpd",
      "referenceNumber": "110000"
    }
  ],
  "nation": "England",
  "operatesComplianceSchemes": true,
  "complianceSchemes": [
    {
      "complianceSchemeId": "cac58048-62a1-4419-9bee-4b386454d776",
      "name": "Northbridge Compliance Solutions Ltd",
      "nation": "England"
    },
    {
      "complianceSchemeId": "c63457bc-5704-41b6-b804-bda273b96079",
      "name": "Synthetic Scheme Scotland",
      "nation": "Scotland"
    }
  ],
  "memberOfComplianceScheme": null
}
```

A producer has `operatesComplianceSchemes` `false` and an empty `complianceSchemes`. One that has joined a scheme also
has the scheme and its operator:

```json
{
  "memberOfComplianceScheme": {
    "complianceSchemeId": "cac58048-62a1-4419-9bee-4b386454d776",
    "name": "Northbridge Compliance Solutions Ltd",
    "operatorOrganisationId": "0bb650b9-125e-4d64-b1d0-06b9e167b2d4",
    "operatorName": "Northbridge Compliance Solutions Ltd"
  }
}
```

`referenceNumbers` has one entry, for `rpd` (Report Packaging Data), and the lookup is by that number. The case of `rpd`
may change: the real service is moving to `RPD` for subsidiaries and compliance schemes (its spec 0017). The entries in
`complianceSchemes` are expected to get a `service` too, once the Manage Account team has decided how.

`nation` is `England`, `Scotland`, `Wales` or `Northern Ireland`.
