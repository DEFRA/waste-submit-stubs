# Azure AD B2C: authorization code flow

`GET {tenant}/{policy}/oauth2/v2.0/authorize`, `POST {tenant}/{policy}/oauth2/v2.0/token`,
`GET {tenant}/{policy}/oauth2/v2.0/logout`, `GET {tenant}/{policy}/v2.0/.well-known/openid-configuration` and
`GET {tenant}/{policy}/discovery/v2.0/keys`, under the B2C instance URL.

The shapes the stub copies, and where they come from. They're taken from Microsoft's docs and the consumer's code, not
captured from a running tenant. Where the docs don't say which OAuth `error` value or HTTP status goes with an
`AADB2Cxxxxx` code, the stub's choice is marked "inferred" in `B2cScenarios.cs`. Check those against a B2C test tenant
(`AZDCUSPOC2`, used by waste-submit-journey-tests) when one returns that error, and correct the stub.

## Sources

| What | Where | Version |
| --- | --- | --- |
| Authorize and token parameters, redirect and error shapes | [Authorization code flow](https://learn.microsoft.com/en-us/azure/active-directory-b2c/authorization-code-flow) | ms.date 2025-02-17, read 2026-11-27 |
| Logout parameters, metadata paths | [OpenID Connect](https://learn.microsoft.com/en-us/azure/active-directory-b2c/openid-connect) | ms.date 2025-03-21, read 2026-11-27 |
| ID token claims | [Tokens overview](https://learn.microsoft.com/en-us/azure/active-directory-b2c/tokens-overview) | ms.date 2025-02-17, read 2026-11-27 |
| `AADB2Cxxxxx` codes and messages | [Error codes](https://learn.microsoft.com/en-us/azure/active-directory-b2c/error-codes) | ms.date 2025-03-13, read 2026-11-27 |
| What the consumer sends and reads | waste-submit-reg-packaging-fe `src/server/plugins/azure-ad-b2c-auth.js`, `src/server/routes/auth/index.js` | `main` |
| How the consumer's OAuth client treats each response | `@hapi/bell` `lib/oauth.js` (`exports.v2`) | 13.2.0 |
| The sign-in page's labels | waste-submit-journey-tests `test/support/sign-in.js` (`signInThroughB2C`) | `main` |

## Authorize: success

The browser is sent to the redirect URI with a code and the app's state:

```
302 Location: http://localhost:3000/signin-oidc?code=eyJ0eXAiOi...&state=abcdefghijklmnopqrstuv
```

## Authorize: error

```
302 Location: http://localhost:3000/signin-oidc?error=access_denied&error_description=AADB2C90091%3A+The+user+has+cancelled+entering+self-asserted+information.&state=abcdefghijklmnopqrstuv
```

An unknown client ID (`AADB2C90018`) or a redirect URI that isn't registered (`AADB2C90006`) can't be sent back to the
app, so B2C, and the stub, show an error page with `400` instead.

## Token: success

`scope` `openid profile offline_access` returns an ID token and a refresh token, and no access token. Adding the
client ID to the scope also returns an access token.

```json
{
  "token_type": "Bearer",
  "not_before": 1795770000,
  "scope": "openid profile offline_access",
  "refresh_token": "eyJ0eXAiOi...",
  "refresh_token_expires_in": 1209600,
  "id_token": "eyJ0eXAiOiJKV1QiLCJhbGciOiJSUzI1NiIsImtpZCI6Ii4uLiJ9...",
  "id_token_expires_in": 3600
}
```

The ID token's claims, all synthetic:

```json
{
  "exp": 1795773600,
  "nbf": 1795770000,
  "ver": "1.0",
  "iss": "http://localhost:8085/azure-ad-b2c/8a2f6b1e-3c4d-4e5f-9a6b-7c8d9e0f1a2b/v2.0/",
  "sub": "<a test user's userId, or a name-based UUID of any other email address>",
  "aud": "3f6c2d1a-9b8e-4c7d-a6f5-e4d3c2b1a090",
  "iat": 1795770000,
  "auth_time": 1795769990,
  "oid": "<the same as sub>",
  "emails": ["tester@example.com"],
  "name": "tester",
  "tfp": "B2C_1A_EPR_SignUpSignIn",
  "orgIds": "<a test organisation's reference number, for its test users only>",
  "nonce": "<the nonce the app sent, if any>"
}
```

`emails`, `name` and `oid` depend on the policy's output claims; EPR's real policy may send others.

`orgIds` is in `claims_supported` in the metadata of both real policies, `B2C_1A_EPR_SignUpSignIn` (AZDCUSPOC2) and
`B2C_1A_EPR_CUI_SignUpSignIn` (DCIDM), read on 29 December 2026. It holds the 6-digit reference numbers of the user's
organisations, separated by commas, as epr-packaging-frontend reads it. Not yet seen in a real token.

## Token: error

```json
{ "error": "invalid_client", "error_description": "AADB2C90081: The specified client_secret does not match the expected value for this client. Please correct the client_secret and try again." }
```

Microsoft doesn't document the status. The stub sends `401` for client authentication failures and `400` for the
rest, as RFC 6749 section 5.2 does, and the scenario's own status for `token-server-error` (500) and
`token-service-unavailable` (503).
