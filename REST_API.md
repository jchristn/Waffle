# REST API

The HTTP interface of the Waffle server. The dashboard uses the same routes. An AI client can use the [MCP API](MCP_API.md) instead.

- `Waffle.postman_collection.json` has every request of this document, ready to send.
- `GET /openapi.json` returns the interface in OpenAPI format.
- A test compares this file with the routes in the code. After a change to a route, run `WAFFLE_UPDATE_API_DOCS=1 dotnet run --project src/Test.Automated -f net10.0 -- --suite ServerDocumentsSqlite` to write it again.

## Contents

- [Quick start](#quick-start)
- [Conventions](#conventions): [sign-in](#signing-in), [roles](#roles), [lists](#lists), [errors](#errors)
- [Routes](#routes)
  - [System](#system)
  - [Sessions](#sessions)
  - [Identity](#identity)
  - [Subjects](#subjects)
  - [Catalog](#catalog)
  - [Runs](#runs)
  - [Results](#results)
  - [Trace](#trace)
  - [Analysis](#analysis)
  - [Transfer](#transfer)
  - [Runners](#runners)
  - [History](#history)
- [Events](#events)

## Quick start

A new server listens on `http://127.0.0.1:8840` and has one user, `admin@waffle` with the password `password`. Change that password before you let other computers reach the server. Nothing in the server asks you to.

Sign in and keep the token:

```sh
curl -s http://127.0.0.1:8840/api/v1/auth/login \
  -H 'content-type: application/json' \
  -d '{"email": "admin@waffle", "password": "password"}'
```

Send it with every other request:

```sh
curl -s http://127.0.0.1:8840/api/v1/auth/me -H "authorization: Bearer $TOKEN"
```

To evaluate a model:

1. `POST /api/v1/secrets` stores the key of the endpoint, if it needs one.
2. `POST /api/v1/subjects` adds the model.
3. `POST /api/v1/runs/plan` shows the requests, tokens and cost to expect.
4. `POST /api/v1/runs` starts the run. Set `settings.limits.maxTokens`, so that a run cannot use more than you want.
5. `GET /api/v1/runs/{id}` shows the progress. The [event socket](#events) sends it without asking.
6. `GET /api/v1/runs/{id}/dimensions` returns the scores.

For a program, create a credential with `POST /api/v1/credentials` and send its two keys instead of a token.

## Conventions

| Topic | Rule |
|---|---|
| Base | `http://127.0.0.1:8840`. Routes start with `/api/v1`, except `/health`, `/ready`, `/metrics` and `/openapi.json`. |
| Format | JSON in UTF-8 with camel case names. Null fields are present in responses. Unknown fields in a request are ignored. |
| Time | UTC in ISO 8601, for example `2026-12-25T09:30:00.123456Z`. |
| Enumerations | Camel case text, such as `waitingForRunner`. |
| Scores and shares | Numbers from 0 to 1. |
| Ids | Text with a prefix, such as `run_...`. Treat them as opaque. |
| Request id | Send `x-request-id` (up to 64 characters) or let the server make one. Every response has it. |
| Trace | Send `traceparent` to join a trace. |

### Signing in

`POST /api/v1/auth/login` with `{ "email": "admin@waffle", "password": "password" }` returns a token. Send one of these with every other request:

- `Authorization: Bearer <token>`
- `x-token: <token>`
- `x-access-key` and `x-secret-key` of a credential
- `Authorization: Bearer <accessKey>:<secretKey>`, for clients that support only bearer tokens

A new server has the user `admin@waffle` with the password `password`. Nothing asks for a password change, and no response has a field about one.

### Roles

`systemAdministrator` includes `tenantAdministrator`, which includes `viewer`. The Role column shows the lowest role a route accepts.

- A tenant administrator or viewer always works in its own tenant. A record of another tenant answers 404, exactly like a record that does not exist.
- A system administrator sees every tenant. Add `?tenantId=` to a list to see one tenant, or to a create request to create the record there. Without it, new records go to the administrator's own tenant.
- A `tenantId` in a request body is ignored. `?tenantId=` with another tenant answers 404 for other roles.
- Viewers may read captured content only when the tenant has `allowViewerContent`. Without it, content fields are empty, `contentWithheld` is true, and payload content answers `contentForbidden`.

### Lists

Every list accepts these query parameters, or the same fields in the body of its `POST .../enumerate` form. An unknown query parameter or a value of the wrong type is a `validationFailed` error, so a mistyped filter never matches everything.

| Field | Meaning |
|---|---|
| `maxResults` | Page size. Values are clamped to 1 to 1,000. Default 100. |
| `skip` | Records to skip. Default 0. Ignored with a continuation token. |
| `continuationToken` | Token from the previous page. |
| `ordering` | See `EnumerationOrder`. An order the list does not support is an error. |
| `createdAfterUtc`, `createdBeforeUtc` | Records created at or after, and before, a time. |
| `search` | Text that must appear in the main text fields, ignoring case. |

The response is an `EnumerationResult<T>`:

| Field | Type | Meaning |
|---|---|---|
| `success` | boolean | Always true. |
| `maxResults` | integer | Page size used. |
| `skip` | integer | Records skipped. |
| `continuationToken` | string or null | Token for the next page. Null on the last page. |
| `endOfResults` | boolean | Whether this is the last page. |
| `totalRecords` | integer | Records that match the filter. |
| `recordsRemaining` | integer | Matching records after this page. |
| `totalMs` | number | Server time for the page. |
| `objects` | array | The records. |

Records with the same sort value are ordered by id, so pages never repeat or skip a record.

### Errors

Every error is an `ErrorResponse`. Translate `code` with `parameters`; show `message` when a code is new to you. The routes below list their own codes. These can come from any route:

| Status | Code | Meaning |
|---|---|---|
| 400 | `validationFailed` | A field is missing or invalid. See `fields`. |
| 400 | `invalidJson` | The body is not valid JSON for the request. |
| 400 | `invalidContinuationToken` | The token does not belong to this list. |
| 401 | `notAuthenticated` | No credentials, or they are not valid, expired or revoked. |
| 403 | `accessDenied` | The role is too low. `parameters.requiredRole` names the role needed. |
| 404 | `routeNotFound` | No such route. |
| 404 | `tenantNotFound` | No such tenant, or it is not yours. |
| 413 | `tooLarge` | The body is larger than allowed. |
| 500 | `internalError` | Unexpected. The log has details under the request id. |
| 503 | `databaseUnavailable` | The database cannot be reached. Retry after `Retry-After` seconds. |
| 503 | `shuttingDown` | The server is stopping. |

| Status | Code | Meaning |
|---|---|---|
| 400 | `invalidCredentials` | Wrong current password in a password change. |
| 401 | `invalidCredentials` | Unknown address or wrong password in a sign-in. |
| 409 | `tenantRequired` | The address and password match in several tenants. Send `tenantId`. |
| 429 | `tooManyAttempts` | Too many failed sign-ins. Wait `Retry-After` seconds. |
| 400 | `endpointBlocked` | The endpoint address is not allowed. `parameters.reason` is `linkLocal`, `metadata`, `unspecified`, `multicast` or `notAllowed`. |
| 400 | `subjectInvalid` | The subject cannot be used as it is stored. |
| 502 | `endpointFailed` | The endpoint did not answer or refused. |
| 400 | `uploadInvalid` | A file path, size, encoding or the archive is not allowed. |
| 400 | `profileInvalid` | The profile document is not valid. See `fields`. |
| 400 | `selectionInvalid` | A selected dimension, group or template does not exist. |
| 400 | `comparisonInvalid` | The two runs cannot be compared. |
| 400 | `reportInvalid` | The file is not a Waffle report. |
| 403 | `roleTooHigh` | The role is above the caller's, or above the owner's for a credential. |
| 403 | `contentForbidden` | The caller may not read captured content. |
| 404 | `notFound` | No such record in this tenant. |
| 409 | `conflict` | Another record already has this name, or a last administrator would be lost. |
| 409 | `protected` | The record cannot be deleted, disabled or lowered. |
| 409 | `builtIn` | Built-in records cannot be changed. |
| 409 | `inUse` | Another record uses it. `parameters.usedBy` names it. |
| 409 | `invalidState` | Not possible in the current state, in `parameters.state`. |
| 409 | `pinned` | The run is pinned. |
| 409 | `idempotencyMismatch` | The key was used with a different request. |
| 409 | `settingOverridden` | The environment sets this value. |
| 409 | `noExecutor` | Nothing can run this work now. `parameters.reason` says why. |
| 410 | `contentExpired` | Retention deleted the content. |

## Routes

Each section names the role a caller needs, the parameters and the errors beside the [common ones](#errors). Request and response examples come from a real server. Lists in them are cut to the first record and long texts end in `...`. Every field of a record is described in [docs/contracts/rest-contracts.md](docs/contracts/rest-contracts.md).

### System

Health, metrics and settings of the server.

#### `GET /health`

Whether the process runs. Never touches the database.

Role: none, no sign-in needed.

Returns `200` and [HealthResponse](docs/contracts/rest-contracts.md#healthresponse).

```http
GET /health
```

Answer: `200`

```json
{
  "status": "healthy",
  "checks": {}
}
```

#### `GET /ready`

Whether the server can take work. Answers 503 with the same body when it cannot.

Role: none, no sign-in needed.

Returns `200` and [HealthResponse](docs/contracts/rest-contracts.md#healthresponse).

```http
GET /ready
```

Answer: `200`

```json
{
  "status": "ready",
  "checks": {
    "database": "ok",
    "server": "ok"
  }
}
```

#### `GET /metrics`

Metrics in Prometheus format. Keep it on an internal network.

Role: none, no sign-in needed.

Returns `200` with a body of type `text/plain`.

```http
GET /metrics
```

Answer: `200`

```text
# TYPE waffle_http_requests_total counter
waffle_http_requests_total{method="POST",route="/api/v1/auth/login",status="200"} 6
# TYPE waffle_http_duration_seconds histogram
waffle_http_duration_seconds_bucket{method="POST",route="/api/v1/auth/login",le="0.005"} 0
waffle_http_duration_seconds_bucket{method="POST",route="/api/v1/auth/login",le="0.01"} 0
waffle_http_duration_seconds_bucket{method="POST",route="/api/v1/auth/login",le="0.025"} 4
...
```

#### `GET /openapi.json`

This interface in OpenAPI format.

Role: none, no sign-in needed.

Returns `200` with a body of type `application/json`.

```http
GET /openapi.json
```

Answer: `200`

```json
{
  "openapi": "3.0.3",
  "info": {
    "title": "Waffle",
    "version": "0.2.0",
    "description": "Runs evaluations of models and agents, and stores their results."
  },
  "paths": {
    "/health": {
      "get": {
        "operationId": "getHealth",
        "summary": "Whether the process runs. Never touches the database.",
        "description": "Whether the process runs. Never touches the database. No sign-in needed.",
        "tags": [
          "System"
        ],
        "responses": {
          "200": {
            "description": "Success.",
            "content": {
              "application/json": {
                "schema": {
                  "$ref": "#/components/schemas/HealthResponse"
                }
              }
            }
          }
        }
      }
    }
  },
  "tags": [
    {
      "name": "System"
    }
  ],
  "components": {
    "securitySchemes": {
      "bearer": {
        "type": "http",
        "description": "Session token, or access key and secret key joined with a colon.",
        "scheme": "bearer"
      },
      "accessKey": {
        "type": "apiKey",
        "description": "Access key. Needs x-secret-key too.",
        "name": "x-access-key",
        "in": "header"
      },
      "secretKey": {
        "type": "apiKey",
        "description": "Secret key.",
        "name": "x-secret-key",
        "in": "header"
      }
    },
    "schemas": {
      "HealthResponse": {
        "type": "object",
        "description": "Health of the server.",
        "properties": {
          "status": {
            "type": "string",
            "description": "healthy, ready or notReady."
          },
          "checks": {
            "type": "object",
            "description": "Check name to ok or a stable code."
          }
        },
        "required": [
          "status",
          "checks"
        ]
      }
    }
  }
}
```

#### `GET /api/v1/server/info`

About the server.

Role: `viewer`.

Returns `200` and [ServerInfo](docs/contracts/rest-contracts.md#serverinfo).

```http
GET /api/v1/server/info
```

Answer: `200`

```json
{
  "product": "Waffle", "version": "0.2.0", "commit": "1bccbf9b34f7c3b1199979c93452ae235840efff", "runtime": ".NET 10.0.14",
  "operatingSystem": "macOS 26.6.0", "instanceId": "1117efa9f9974ac0b9da76bbb9635f45",
  "startedUtc": "2026-12-25T20:36:41.434131Z", "databaseType": "sqlite", "schemaVersion": 1, "developmentKeys": true,
  "serverExecutorAvailable": true, "activeRuns": 0, "queuedRuns": 0, "contentBytes": 24970, "contentLimitBytes": 21474836480,
  "contentWarning": false, "maxPageSize": 1000
}
```

#### `GET /api/v1/settings`

Every setting with its limits. Secrets are masked.

Role: `systemAdministrator`.

Returns `200` and [SettingsResponse](docs/contracts/rest-contracts.md#settingsresponse).

```http
GET /api/v1/settings
```

Answer: `200`

```json
{
  "settings": [
    {
      "name": "rest.hostname", "group": "rest", "type": "text",
      "description": "Address to listen on. `0.0.0.0` listens on every address, which needs your own `security.masterKey`.",
      "value": "127.0.0.1", "defaultValue": "127.0.0.1", "minimum": null, "maximum": null, "allowedValues": [], "secret": false,
      "isSet": true, "applies": "restart", "environmentVariable": "WAFFLE_REST_HOSTNAME", "overridden": false,
      "pendingRestart": false
    }
  ],
  "restartRequired": false
}
```

#### `PUT /api/v1/settings`

Change settings. Either every value is saved or none.

Role: `systemAdministrator`.

Body (JSON):

| Name | Type | Description |
|---|---|---|
| `values` | map of string | Setting name to new value as text. Null restores the default. Send a secret only to replace it. |

Errors: `validationFailed` (400), `settingOverridden` (409).

Returns `200` and [SettingsResponse](docs/contracts/rest-contracts.md#settingsresponse).

```http
PUT /api/v1/settings

{
  "values": {
    "retention.jobDays": "45"
  }
}
```

Answer: `200`

```json
{
  "settings": [
    {
      "name": "rest.hostname", "group": "rest", "type": "text",
      "description": "Address to listen on. `0.0.0.0` listens on every address, which needs your own `security.masterKey`.",
      "value": "127.0.0.1", "defaultValue": "127.0.0.1", "minimum": null, "maximum": null, "allowedValues": [], "secret": false,
      "isSet": true, "applies": "restart", "environmentVariable": "WAFFLE_REST_HOSTNAME", "overridden": false,
      "pendingRestart": false
    }
  ],
  "restartRequired": false
}
```

#### `POST /api/v1/server/restart`

Stop the process with exit code 75 so that its supervisor starts it again.

Role: `systemAdministrator`.

Returns `202` and [HealthResponse](docs/contracts/rest-contracts.md#healthresponse).

```http
POST /api/v1/server/restart
```

Answer: `202`

```json
{
  "status": "restarting",
  "checks": {}
}
```

### Sessions

Sign in and out. Programs can use a credential instead of a session.

#### `POST /api/v1/auth/login`

Sign in. A wrong password and an unknown address give the same answer.

Role: none, no sign-in needed.

Body (JSON):

| Name | Type | Description |
|---|---|---|
| `email` | string | Email address. Required. At most 256 characters. |
| `password` | string | Password. Required. At most 1024 characters. |
| `tenantId` | string | Tenant. Needed only when the same email address and password exist in several tenants. At most 64 characters. |

Errors: `validationFailed` (400), `invalidCredentials` (401), `tenantRequired` (409), `tooManyAttempts` (429).

Returns `200` and [LoginResponse](docs/contracts/rest-contracts.md#loginresponse).

```http
POST /api/v1/auth/login

{
  "email": "admin@waffle",
  "password": "password"
}
```

Answer: `200`

```json
{
  "token": "<sessionToken>",
  "expiresUtc": "2026-12-26T20:36:42.649524Z",
  "user": {
    "id": "usr_my3gb4zv_KXA4mb7lOCEvI4e", "tenantId": "ten_my3gb4zr_6LDLapYrxA5Nwbn", "email": "admin@waffle", "firstName": null,
    "lastName": null, "role": "systemAdministrator", "active": true, "protected": true,
    "lastLoginUtc": "2026-12-25T20:36:42.649883Z", "updatedUtc": "2026-12-25T20:36:41.611062Z",
    "createdUtc": "2026-12-25T20:36:41.611062Z"
  },
  "tenant": {
    "id": "ten_my3gb4zr_6LDLapYrxA5Nwbn", "name": "default", "active": true, "protected": true, "allowViewerContent": false,
    "updatedUtc": "2026-12-25T20:36:41.607915Z", "createdUtc": "2026-12-25T20:36:41.607915Z"
  }
}
```

#### `POST /api/v1/auth/logout`

End the current session. A credential has no session and gets `validationFailed`.

Role: `viewer`.

Errors: `validationFailed` (400).

Returns `204` without a body.

```http
POST /api/v1/auth/logout
```

Answer: `204`, no body

#### `GET /api/v1/auth/me`

The caller.

Role: `viewer`.

Returns `200` and [IdentityResponse](docs/contracts/rest-contracts.md#identityresponse).

```http
GET /api/v1/auth/me
```

Answer: `200`

```json
{
  "user": {
    "id": "usr_my3gb4zv_KXA4mb7lOCEvI4e", "tenantId": "ten_my3gb4zr_6LDLapYrxA5Nwbn", "email": "admin@waffle", "firstName": null,
    "lastName": null, "role": "systemAdministrator", "active": true, "protected": true,
    "lastLoginUtc": "2026-12-25T20:36:42.649883Z", "updatedUtc": "2026-12-25T20:36:41.611062Z",
    "createdUtc": "2026-12-25T20:36:41.611062Z"
  },
  "tenant": {
    "id": "ten_my3gb4zr_6LDLapYrxA5Nwbn", "name": "default", "active": true, "protected": true, "allowViewerContent": false,
    "updatedUtc": "2026-12-25T20:36:41.607915Z", "createdUtc": "2026-12-25T20:36:41.607915Z"
  },
  "role": "systemAdministrator",
  "credentialId": null,
  "sessionId": "ses_my3gb5sp_xJKVbaAoXVeaarx",
  "expiresUtc": "2026-12-26T20:36:42.649524Z",
  "canReadContent": true
}
```

#### `POST /api/v1/auth/password`

Change the password of the caller and end their other sessions. Needs a session.

Role: `viewer`.

Body (JSON):

| Name | Type | Description |
|---|---|---|
| `currentPassword` | string | Current password. Required. At most 1024 characters. |
| `newPassword` | string | New password, 8 to 1024 characters. Required. At most 1024 characters. |

Errors: `validationFailed` (400), `invalidCredentials` (401), `tooManyAttempts` (429).

Returns `204` without a body.

```http
POST /api/v1/auth/password

{
  "currentPassword": "<userPassword>",
  "newPassword": "<newPassword>"
}
```

Answer: `204`, no body

### Identity

Tenants, users, credentials and the audit log.

#### `GET /api/v1/tenants`

Also `POST /api/v1/tenants/enumerate` with the filter in the body.

List tenants.

Role: `systemAdministrator`.

Query parameters, beside those of every [list](#lists). Each keeps only the records with its value:

| Name | Type | Description |
|---|---|---|
| `active` | boolean | Whether its users and credentials can sign in. |

Sorts by `created`, `name`; default `createdDescending`. `search` covers `name`.

Returns `200` and a page of [Tenant](docs/contracts/rest-contracts.md#tenant).

```http
GET /api/v1/tenants?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0, "continuationToken": null, "endOfResults": true, "totalRecords": 3,
  "recordsRemaining": 0, "totalMs": 0.114,
  "objects": [
    {
      "id": "ten_my3gb5el_81jAh5fihNEw9De", "name": "tenant b", "active": true, "protected": false, "allowViewerContent": false,
      "updatedUtc": "2026-12-25T20:36:42.141482Z", "createdUtc": "2026-12-25T20:36:42.141482Z"
    }
  ]
}
```

```http
POST /api/v1/tenants/enumerate

{
  "maxResults": 5,
  "skip": 0,
  "active": true
}
```

Answer: `200`, the same page

#### `POST /api/v1/tenants`

Create a tenant.

Role: `systemAdministrator`.

Body (JSON):

| Name | Type | Description |
|---|---|---|
| `name` | string | Display name. Required to create. At most 128 characters. |
| `active` | boolean | Whether its users can sign in. |
| `allowViewerContent` | boolean | Whether viewers may read captured content. |

Errors: `validationFailed` (400), `conflict` (409).

Returns `201` and [Tenant](docs/contracts/rest-contracts.md#tenant).

```http
POST /api/v1/tenants

{
  "name": "Research 1766650066"
}
```

Answer: `201`

```json
{
  "id": "ten_my3gb6gh_QyZFJypo288SyIg", "name": "Research 1766650066", "active": true, "protected": false,
  "allowViewerContent": false, "updatedUtc": "2026-12-25T20:36:43.505239Z", "createdUtc": "2026-12-25T20:36:43.505239Z"
}
```

#### `GET /api/v1/tenants/{id}`

Read a tenant.

Role: `systemAdministrator`.

Errors: `notFound` (404).

Returns `200` and [Tenant](docs/contracts/rest-contracts.md#tenant).

```http
GET /api/v1/tenants/ten_my3gb4zr_6LDLapYrxA5Nwbn
```

Answer: `200`

```json
{
  "id": "ten_my3gb4zr_6LDLapYrxA5Nwbn", "name": "default", "active": true, "protected": true, "allowViewerContent": false,
  "updatedUtc": "2026-12-25T20:36:41.607915Z", "createdUtc": "2026-12-25T20:36:41.607915Z"
}
```

#### `PUT /api/v1/tenants/{id}`

Change a tenant. Absent and null fields keep their value; an empty string clears optional text.

Role: `systemAdministrator`.

Body (JSON):

| Name | Type | Description |
|---|---|---|
| `name` | string | Display name. Required to create. At most 128 characters. |
| `active` | boolean | Whether its users can sign in. |
| `allowViewerContent` | boolean | Whether viewers may read captured content. |

Errors: `validationFailed` (400), `notFound` (404), `conflict` (409).

Returns `200` and [Tenant](docs/contracts/rest-contracts.md#tenant).

```http
PUT /api/v1/tenants/ten_my3gb6gh_QyZFJypo288SyIg

{
  "allowViewerContent": false,
  "active": false
}
```

Answer: `200`

```json
{
  "id": "ten_my3gb6gh_QyZFJypo288SyIg", "name": "Research 1766650066", "active": false, "protected": false,
  "allowViewerContent": false, "updatedUtc": "2026-12-25T20:36:43.531437Z", "createdUtc": "2026-12-25T20:36:43.505239Z"
}
```

#### `DELETE /api/v1/tenants/{id}`

Delete a tenant.

Role: `systemAdministrator`.

Errors: `notFound` (404), `protected` (409), `conflict` (409).

Returns `204` without a body.

```http
DELETE /api/v1/tenants/ten_my3gb6gh_QyZFJypo288SyIg
```

Answer: `204`, no body

#### `GET /api/v1/users`

Also `POST /api/v1/users/enumerate` with the filter in the body.

List users.

Role: `tenantAdministrator`.

Query parameters, beside those of every [list](#lists). Each keeps only the records with its value:

| Name | Type | Description |
|---|---|---|
| `role` | `Role` | Role. |
| `active` | boolean | Whether the user can sign in. |

Sorts by `created`, `name`; default `createdDescending`. `search` covers `email`, `firstName`, `lastName`.

Returns `200` and a page of [User](docs/contracts/rest-contracts.md#user).

```http
GET /api/v1/users?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0, "continuationToken": null, "endOfResults": true, "totalRecords": 5,
  "recordsRemaining": 0, "totalMs": 0.326,
  "objects": [
    {
      "id": "usr_my3gb5g0_h2FGIRUoifCngDg", "tenantId": "ten_my3gb5el_81jAh5fihNEw9De", "email": "viewer@b", "firstName": null,
      "lastName": null, "role": "viewer", "active": true, "protected": false, "lastLoginUtc": "2026-12-25T20:36:42.23232Z",
      "updatedUtc": "2026-12-25T20:36:42.192067Z", "createdUtc": "2026-12-25T20:36:42.192067Z"
    }
  ]
}
```

```http
POST /api/v1/users/enumerate

{
  "maxResults": 5,
  "skip": 0,
  "active": true
}
```

Answer: `200`, the same page

#### `POST /api/v1/users`

Create a user.

Role: `tenantAdministrator`.

Body (JSON):

| Name | Type | Description |
|---|---|---|
| `email` | string | Email address. Required to create. At most 256 characters. |
| `password` | string | Password, 8 to 1024 characters. Required to create. At most 1024 characters. |
| `firstName` | string | First name. At most 128 characters. |
| `lastName` | string | Last name. At most 128 characters. |
| `role` | `Role` | Role, never above the caller's. Default `viewer`. |
| `active` | boolean | Whether the user can sign in. |

Errors: `validationFailed` (400), `conflict` (409), `roleTooHigh` (403).

Returns `201` and [User](docs/contracts/rest-contracts.md#user).

```http
POST /api/v1/users?tenantId=ten_my3gb6gh_QyZFJypo288SyIg

{
  "email": "reader@research.example",
  "password": "<userPassword>"
}
```

Answer: `201`

```json
{
  "id": "usr_my3gb6gj_B0ZWqzMftv0Denr", "tenantId": "ten_my3gb6gh_QyZFJypo288SyIg", "email": "reader@research.example",
  "firstName": null, "lastName": null, "role": "viewer", "active": true, "protected": false, "lastLoginUtc": null,
  "updatedUtc": "2026-12-25T20:36:43.507972Z", "createdUtc": "2026-12-25T20:36:43.507972Z"
}
```

#### `GET /api/v1/users/{id}`

Read a user.

Role: `tenantAdministrator`.

Errors: `notFound` (404).

Returns `200` and [User](docs/contracts/rest-contracts.md#user).

```http
GET /api/v1/users/usr_my3gb6hv_IwoSKeCdTjFJV9Z
```

Answer: `200`

```json
{
  "id": "usr_my3gb6hv_IwoSKeCdTjFJV9Z", "tenantId": "ten_my3gb4zr_6LDLapYrxA5Nwbn", "email": "user@waffle.example",
  "firstName": "Example", "lastName": "User", "role": "viewer", "active": true, "protected": false, "lastLoginUtc": null,
  "updatedUtc": "2026-12-25T20:36:43.55505Z", "createdUtc": "2026-12-25T20:36:43.55505Z"
}
```

#### `PUT /api/v1/users/{id}`

Change a user. Absent and null fields keep their value; an empty string clears optional text.

Role: `tenantAdministrator`.

Body (JSON):

| Name | Type | Description |
|---|---|---|
| `email` | string | Email address. Required to create. At most 256 characters. |
| `password` | string | Password, 8 to 1024 characters. Required to create. At most 1024 characters. |
| `firstName` | string | First name. At most 128 characters. |
| `lastName` | string | Last name. At most 128 characters. |
| `role` | `Role` | Role, never above the caller's. Default `viewer`. |
| `active` | boolean | Whether the user can sign in. |

Errors: `validationFailed` (400), `notFound` (404), `conflict` (409), `roleTooHigh` (403), `protected` (409).

Returns `200` and [User](docs/contracts/rest-contracts.md#user).

```http
PUT /api/v1/users/usr_my3gb6hv_IwoSKeCdTjFJV9Z

{
  "lastName": "Reader"
}
```

Answer: `200`

```json
{
  "id": "usr_my3gb6hv_IwoSKeCdTjFJV9Z", "tenantId": "ten_my3gb4zr_6LDLapYrxA5Nwbn", "email": "user@waffle.example",
  "firstName": "Example", "lastName": "Reader", "role": "viewer", "active": true, "protected": false, "lastLoginUtc": null,
  "updatedUtc": "2026-12-25T20:36:43.579119Z", "createdUtc": "2026-12-25T20:36:43.55505Z"
}
```

#### `DELETE /api/v1/users/{id}`

Delete a user.

Role: `tenantAdministrator`.

Errors: `notFound` (404), `protected` (409), `conflict` (409).

Returns `204` without a body.

```http
DELETE /api/v1/users/usr_my3gb6hv_IwoSKeCdTjFJV9Z
```

Answer: `204`, no body

#### `GET /api/v1/credentials`

Also `POST /api/v1/credentials/enumerate` with the filter in the body.

List credentials.

Role: `tenantAdministrator`.

Query parameters, beside those of every [list](#lists). Each keeps only the records with its value:

| Name | Type | Description |
|---|---|---|
| `userId` | string | Owning user. |
| `role` | `Role` | Role, never above the owner's. |
| `active` | boolean | Whether it can be used. |

Sorts by `created`, `name`; default `createdDescending`. `search` covers `name`, `accessKey`.

Returns `200` and a page of [Credential](docs/contracts/rest-contracts.md#credential).

```http
GET /api/v1/credentials?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0, "continuationToken": null, "endOfResults": true, "totalRecords": 1,
  "recordsRemaining": 0, "totalMs": 0.859,
  "objects": [
    {
      "id": "crd_my3gb6kn_dHOhIOIjgSvu6ye", "tenantId": "ten_my3gb4zr_6LDLapYrxA5Nwbn", "userId": "usr_my3gb4zv_KXA4mb7lOCEvI4e",
      "name": "Build server 1766650107", "accessKey": "access_135d37f22ae132b9346544ad9ea22b51", "secretLast4": "c720",
      "role": "viewer", "active": true, "expiresUtc": null, "lastUsedUtc": null, "updatedUtc": "2026-12-25T20:36:43.655432Z",
      "createdUtc": "2026-12-25T20:36:43.655432Z"
    }
  ]
}
```

```http
POST /api/v1/credentials/enumerate

{
  "maxResults": 5,
  "skip": 0,
  "active": true
}
```

Answer: `200`, the same page

#### `POST /api/v1/credentials`

Create a credential.

Role: `tenantAdministrator`.

Body (JSON):

| Name | Type | Description |
|---|---|---|
| `userId` | string | Owning user. Default: the caller. Ignored in an update. At most 64 characters. |
| `name` | string | Display name. Required to create. At most 128 characters. |
| `role` | `Role` | Role, never above the owner's. Default `viewer`. |
| `active` | boolean | Whether it can be used. |
| `expiresUtc` | time | When it stops working. Must be in the future. |

Errors: `validationFailed` (400), `conflict` (409), `roleTooHigh` (403).

Returns `201` and [CredentialCreatedResponse](docs/contracts/rest-contracts.md#credentialcreatedresponse).

```http
POST /api/v1/credentials

{
  "name": "Build server 1766650107",
  "role": "viewer"
}
```

Answer: `201`

```json
{
  "credential": {
    "id": "crd_my3gb6kn_dHOhIOIjgSvu6ye", "tenantId": "ten_my3gb4zr_6LDLapYrxA5Nwbn", "userId": "usr_my3gb4zv_KXA4mb7lOCEvI4e",
    "name": "Build server 1766650107", "accessKey": "access_135d37f22ae132b9346544ad9ea22b51", "secretLast4": "c720",
    "role": "viewer", "active": true, "expiresUtc": null, "lastUsedUtc": null, "updatedUtc": "2026-12-25T20:36:43.655432Z",
    "createdUtc": "2026-12-25T20:36:43.655432Z"
  },
  "secretKey": "<secretKey>"
}
```

#### `GET /api/v1/credentials/{id}`

Read a credential.

Role: `tenantAdministrator`.

Errors: `notFound` (404).

Returns `200` and [Credential](docs/contracts/rest-contracts.md#credential).

```http
GET /api/v1/credentials/crd_my3gb6kn_dHOhIOIjgSvu6ye
```

Answer: `200`

```json
{
  "id": "crd_my3gb6kn_dHOhIOIjgSvu6ye", "tenantId": "ten_my3gb4zr_6LDLapYrxA5Nwbn", "userId": "usr_my3gb4zv_KXA4mb7lOCEvI4e",
  "name": "Build server 1766650107", "accessKey": "access_135d37f22ae132b9346544ad9ea22b51", "secretLast4": "c720",
  "role": "viewer", "active": true, "expiresUtc": null, "lastUsedUtc": "2026-12-25T20:36:43.671365Z",
  "updatedUtc": "2026-12-25T20:36:43.655432Z", "createdUtc": "2026-12-25T20:36:43.655432Z"
}
```

#### `PUT /api/v1/credentials/{id}`

Change a credential. Absent and null fields keep their value; an empty string clears optional text.

Role: `tenantAdministrator`.

Body (JSON):

| Name | Type | Description |
|---|---|---|
| `userId` | string | Owning user. Default: the caller. Ignored in an update. At most 64 characters. |
| `name` | string | Display name. Required to create. At most 128 characters. |
| `role` | `Role` | Role, never above the owner's. Default `viewer`. |
| `active` | boolean | Whether it can be used. |
| `expiresUtc` | time | When it stops working. Must be in the future. |

Errors: `validationFailed` (400), `notFound` (404), `conflict` (409), `roleTooHigh` (403).

Returns `200` and [Credential](docs/contracts/rest-contracts.md#credential).

```http
PUT /api/v1/credentials/crd_my3gb6kn_dHOhIOIjgSvu6ye

{
  "active": false
}
```

Answer: `200`

```json
{
  "id": "crd_my3gb6kn_dHOhIOIjgSvu6ye", "tenantId": "ten_my3gb4zr_6LDLapYrxA5Nwbn", "userId": "usr_my3gb4zv_KXA4mb7lOCEvI4e",
  "name": "Build server 1766650107", "accessKey": "access_135d37f22ae132b9346544ad9ea22b51", "secretLast4": "c720",
  "role": "viewer", "active": false, "expiresUtc": null, "lastUsedUtc": "2026-12-25T20:36:43.671365Z",
  "updatedUtc": "2026-12-25T20:36:43.675633Z", "createdUtc": "2026-12-25T20:36:43.655432Z"
}
```

#### `DELETE /api/v1/credentials/{id}`

Delete a credential.

Role: `tenantAdministrator`.

Errors: `notFound` (404).

Returns `204` without a body.

```http
DELETE /api/v1/credentials/crd_my3gb6kn_dHOhIOIjgSvu6ye
```

Answer: `204`, no body

#### `GET /api/v1/audit-events`

Also `POST /api/v1/audit-events/enumerate` with the filter in the body.

List audit events.

Role: `tenantAdministrator`.

Query parameters, beside those of every [list](#lists). Each keeps only the records with its value:

| Name | Type | Description |
|---|---|---|
| `eventType` | string | Event, for example loginSucceeded, loginFailed, accessDenied, payloadRead, settingsChanged. |
| `outcome` | string | Success, failure or denied. |
| `userId` | string | Acting user. |
| `resourceType` | string | Kind of record. |
| `resourceId` | string | Record. |

Sorts by `created`; default `createdDescending`. `search` covers `principal`, `reason`, `eventType`.

Returns `200` and a page of [AuditEvent](docs/contracts/rest-contracts.md#auditevent).

```http
GET /api/v1/audit-events?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0,
  "continuationToken": "WyJDcmVhdGVkRGVzY2VuZGluZyIsIjIwMjYtMTItMjVUMjA6MzY6NDMuNjQ4NTYwWiIsImF1ZF9teTNnYjZrZ19aWVdjWDRRclNGMWlWUzIiXQ",
  "endOfResults": false, "totalRecords": 33, "recordsRemaining": 28, "totalMs": 0.878,
  "objects": [
    {
      "id": "aud_my3gb6lf_WQ9nKISiUt3dbcy", "tenantId": "ten_my3gb4zr_6LDLapYrxA5Nwbn", "eventType": "credentialDeleted",
      "outcome": "success", "userId": "usr_my3gb4zv_KXA4mb7lOCEvI4e", "credentialId": null, "principal": "admin@waffle",
      "method": "DELETE", "path": "/api/v1/credentials/{id}", "resourceType": "credential",
      "resourceId": "crd_my3gb6kn_dHOhIOIjgSvu6ye", "reason": "Build server 1766650107", "statusCode": null,
      "sourceIp": "127.0.0.1", "requestId": "451c6b725909490cbab85fb1afb45bb0", "traceId": "614313629bff2ebf292d6fa39afc23f9",
      "createdUtc": "2026-12-25T20:36:43.683801Z"
    }
  ]
}
```

```http
POST /api/v1/audit-events/enumerate

{
  "maxResults": 5,
  "skip": 0,
  "outcome": "success"
}
```

Answer: `200`, the same page

#### `GET /api/v1/audit-events/{id}`

Read an audit event.

Role: `tenantAdministrator`.

Errors: `notFound` (404).

Returns `200` and [AuditEvent](docs/contracts/rest-contracts.md#auditevent).

```http
GET /api/v1/audit-events/aud_my3gb6lf_WQ9nKISiUt3dbcy
```

Answer: `200`

```json
{
  "id": "aud_my3gb6lf_WQ9nKISiUt3dbcy", "tenantId": "ten_my3gb4zr_6LDLapYrxA5Nwbn", "eventType": "credentialDeleted",
  "outcome": "success", "userId": "usr_my3gb4zv_KXA4mb7lOCEvI4e", "credentialId": null, "principal": "admin@waffle",
  "method": "DELETE", "path": "/api/v1/credentials/{id}", "resourceType": "credential",
  "resourceId": "crd_my3gb6kn_dHOhIOIjgSvu6ye", "reason": "Build server 1766650107", "statusCode": null, "sourceIp": "127.0.0.1",
  "requestId": "451c6b725909490cbab85fb1afb45bb0", "traceId": "614313629bff2ebf292d6fa39afc23f9",
  "createdUtc": "2026-12-25T20:36:43.683801Z"
}
```

### Subjects

Models and agents to evaluate, the judges that grade them, and stored keys.

#### `GET /api/v1/subjects`

Also `POST /api/v1/subjects/enumerate` with the filter in the body.

List subjects.

Role: `viewer`.

Query parameters, beside those of every [list](#lists). Each keeps only the records with its value:

| Name | Type | Description |
|---|---|---|
| `access` | `SubjectAccess` | How it is reached. |
| `provider` | string | The provider: openai, anthropic or gemini. For api access. |
| `model` | string | Model name. |
| `secretId` | string | Stored secret that holds the endpoint key. |
| `active` | boolean | Whether it can be used in new runs. |

Sorts by `created`, `name`; default `createdDescending`. `search` covers `name`, `description`, `model`, `endpoint`.

Returns `200` and a page of [Subject](docs/contracts/rest-contracts.md#subject).

```http
GET /api/v1/subjects?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0, "continuationToken": null, "endOfResults": true, "totalRecords": 1,
  "recordsRemaining": 0, "totalMs": 0.262,
  "objects": [
    {
      "id": "sub_my3gb5t9_D1nTnDbn92CICac", "tenantId": "ten_my3gb4zr_6LDLapYrxA5Nwbn", "name": "My model 1766650010",
      "description": null, "access": "api", "provider": "openai", "endpoint": "http://127.0.0.1:54989/v1", "model": "small-model",
      "auth": "default", "authHeader": null, "secretId": "sec_my3gb5sw_p8tDJqWhfNfm9fo", "keyReference": null, "headers": {},
      "timeoutSeconds": 300, "enableTools": true, "harness": null, "command": null, "runnerOnly": false,
      "inputPricePerMillionTokens": 0, "outputPricePerMillionTokens": 0, "labels": {}, "active": true,
      "lastTestUtc": "2026-12-25T20:36:42.718861Z", "lastTestSucceeded": true, "lastTestMessage": "The subject answered.",
      "updatedUtc": "2026-12-25T20:36:42.66938Z", "createdUtc": "2026-12-25T20:36:42.66938Z"
    }
  ]
}
```

```http
POST /api/v1/subjects/enumerate

{
  "maxResults": 5,
  "skip": 0,
  "active": true,
  "ordering": "nameAscending"
}
```

Answer: `200`, the same page

#### `POST /api/v1/subjects`

Create a subject.

Role: `tenantAdministrator`.

Body (JSON):

| Name | Type | Description |
|---|---|---|
| `name` | string | Display name. Required to create. At most 128 characters. |
| `description` | string | Description. At most 1024 characters. |
| `access` | `SubjectAccess` | How it is reached. Default `api`. |
| `provider` | string | `openai`, `anthropic` or `gemini`. Default `openai`. At most 32 characters. |
| `endpoint` | string | Base URL, http or https. Link-local and metadata addresses are refused. At most 2048 characters. |
| `model` | string | Model name. Required for `api` access. At most 256 characters. |
| `auth` | string | `default`, `bearer`, `header`, `query` or `none`. At most 16 characters. |
| `authHeader` | string | Header name when `auth` is `header`. At most 128 characters. |
| `secretId` | string | Stored secret of the same tenant. An empty string removes it. At most 64 characters. |
| `keyReference` | string | Key held by the runner, such as `env:NAME`. Needs `runnerOnly`. At most 256 characters. |
| `headers` | map of string | Extra headers, at most 32. Headers that carry keys are refused; use a secret. |
| `timeoutSeconds` | integer | Time allowed for one attempt. 1 to 3600. |
| `enableTools` | boolean | Whether the endpoint accepts tool definitions. |
| `harness` | string | Harness name. Required for `harness` access. At most 64 characters. |
| `command` | string | Command name. Required for `command` access. At most 128 characters. |
| `runnerOnly` | boolean | Whether only a runner may call it. Always true for `harness` and `command`. |
| `inputPricePerMillionTokens` | number | Price in US dollars. 0 to 1000000. |
| `outputPricePerMillionTokens` | number | Price in US dollars. 0 to 1000000. |
| `labels` | map of string | Free labels, at most 32. |
| `active` | boolean | Whether it can be used in new runs. |

Errors: `validationFailed` (400), `conflict` (409), `endpointBlocked` (400).

Returns `201` and [Subject](docs/contracts/rest-contracts.md#subject).

```http
POST /api/v1/subjects

{
  "name": "My model 1766650010",
  "access": "api",
  "provider": "openai",
  "endpoint": "http://127.0.0.1:54989/v1",
  "model": "small-model",
  "secretId": "sec_my3gb5sw_p8tDJqWhfNfm9fo",
  "inputPricePerMillionTokens": 0,
  "outputPricePerMillionTokens": 0
}
```

Answer: `201`

```json
{
  "id": "sub_my3gb5t9_D1nTnDbn92CICac", "tenantId": "ten_my3gb4zr_6LDLapYrxA5Nwbn", "name": "My model 1766650010",
  "description": null, "access": "api", "provider": "openai", "endpoint": "http://127.0.0.1:54989/v1", "model": "small-model",
  "auth": "default", "authHeader": null, "secretId": "sec_my3gb5sw_p8tDJqWhfNfm9fo", "keyReference": null, "headers": {},
  "timeoutSeconds": 300, "enableTools": true, "harness": null, "command": null, "runnerOnly": false,
  "inputPricePerMillionTokens": 0, "outputPricePerMillionTokens": 0, "labels": {}, "active": true, "lastTestUtc": null,
  "lastTestSucceeded": null, "lastTestMessage": null, "updatedUtc": "2026-12-25T20:36:42.66938Z",
  "createdUtc": "2026-12-25T20:36:42.66938Z"
}
```

#### `GET /api/v1/subjects/{id}`

Read a subject.

Role: `viewer`.

Errors: `notFound` (404).

Returns `200` and [Subject](docs/contracts/rest-contracts.md#subject).

```http
GET /api/v1/subjects/sub_my3gb5t9_D1nTnDbn92CICac
```

Answer: `200`

```json
{
  "id": "sub_my3gb5t9_D1nTnDbn92CICac", "tenantId": "ten_my3gb4zr_6LDLapYrxA5Nwbn", "name": "My model 1766650010",
  "description": null, "access": "api", "provider": "openai", "endpoint": "http://127.0.0.1:54989/v1", "model": "small-model",
  "auth": "default", "authHeader": null, "secretId": "sec_my3gb5sw_p8tDJqWhfNfm9fo", "keyReference": null, "headers": {},
  "timeoutSeconds": 300, "enableTools": true, "harness": null, "command": null, "runnerOnly": false,
  "inputPricePerMillionTokens": 0, "outputPricePerMillionTokens": 0, "labels": {}, "active": true,
  "lastTestUtc": "2026-12-25T20:36:42.718861Z", "lastTestSucceeded": true, "lastTestMessage": "The subject answered.",
  "updatedUtc": "2026-12-25T20:36:42.66938Z", "createdUtc": "2026-12-25T20:36:42.66938Z"
}
```

#### `PUT /api/v1/subjects/{id}`

Change a subject. Absent and null fields keep their value; an empty string clears optional text.

Role: `tenantAdministrator`.

Body (JSON):

| Name | Type | Description |
|---|---|---|
| `name` | string | Display name. Required to create. At most 128 characters. |
| `description` | string | Description. At most 1024 characters. |
| `access` | `SubjectAccess` | How it is reached. Default `api`. |
| `provider` | string | `openai`, `anthropic` or `gemini`. Default `openai`. At most 32 characters. |
| `endpoint` | string | Base URL, http or https. Link-local and metadata addresses are refused. At most 2048 characters. |
| `model` | string | Model name. Required for `api` access. At most 256 characters. |
| `auth` | string | `default`, `bearer`, `header`, `query` or `none`. At most 16 characters. |
| `authHeader` | string | Header name when `auth` is `header`. At most 128 characters. |
| `secretId` | string | Stored secret of the same tenant. An empty string removes it. At most 64 characters. |
| `keyReference` | string | Key held by the runner, such as `env:NAME`. Needs `runnerOnly`. At most 256 characters. |
| `headers` | map of string | Extra headers, at most 32. Headers that carry keys are refused; use a secret. |
| `timeoutSeconds` | integer | Time allowed for one attempt. 1 to 3600. |
| `enableTools` | boolean | Whether the endpoint accepts tool definitions. |
| `harness` | string | Harness name. Required for `harness` access. At most 64 characters. |
| `command` | string | Command name. Required for `command` access. At most 128 characters. |
| `runnerOnly` | boolean | Whether only a runner may call it. Always true for `harness` and `command`. |
| `inputPricePerMillionTokens` | number | Price in US dollars. 0 to 1000000. |
| `outputPricePerMillionTokens` | number | Price in US dollars. 0 to 1000000. |
| `labels` | map of string | Free labels, at most 32. |
| `active` | boolean | Whether it can be used in new runs. |

Errors: `validationFailed` (400), `notFound` (404), `conflict` (409), `endpointBlocked` (400).

Returns `200` and [Subject](docs/contracts/rest-contracts.md#subject).

```http
PUT /api/v1/subjects/sub_my3gb6n4_ixWXfJgjc7wmbtG

{
  "timeoutSeconds": 60,
  "description": "Smaller model"
}
```

Answer: `200`

```json
{
  "id": "sub_my3gb6n4_ixWXfJgjc7wmbtG", "tenantId": "ten_my3gb4zr_6LDLapYrxA5Nwbn", "name": "Second model 1766650168",
  "description": "Smaller model", "access": "api", "provider": "openai", "endpoint": "http://127.0.0.1:54989/v1",
  "model": "small-model", "auth": "default", "authHeader": null, "secretId": "sec_my3gb5sw_p8tDJqWhfNfm9fo", "keyReference": null,
  "headers": {}, "timeoutSeconds": 60, "enableTools": true, "harness": null, "command": null, "runnerOnly": false,
  "inputPricePerMillionTokens": 0.25, "outputPricePerMillionTokens": 1.25,
  "labels": {
    "team": "research"
  },
  "active": true,
  "lastTestUtc": null,
  "lastTestSucceeded": null,
  "lastTestMessage": null,
  "updatedUtc": "2026-12-25T20:36:43.748565Z",
  "createdUtc": "2026-12-25T20:36:43.744651Z"
}
```

#### `DELETE /api/v1/subjects/{id}`

Delete a subject.

Role: `tenantAdministrator`.

Errors: `notFound` (404), `inUse` (409).

Returns `204` without a body.

```http
DELETE /api/v1/subjects/sub_my3gb6n4_ixWXfJgjc7wmbtG
```

Answer: `204`, no body

#### `POST /api/v1/subjects/{id}/test`

Send one short request to the subject. A subject that does not answer still gives 200 with `succeeded: false`.

Role: `tenantAdministrator`.

Errors: `notFound` (404).

Returns `200` and [SubjectTestResponse](docs/contracts/rest-contracts.md#subjecttestresponse).

```http
POST /api/v1/subjects/sub_my3gb5t9_D1nTnDbn92CICac/test
```

Answer: `200`

```json
{
  "succeeded": true,
  "message": "The subject answered.",
  "errorCode": null,
  "servedModel": "served",
  "reply": "I do not recognize this task.",
  "durationMs": 26.761,
  "warnings": [
    "This address points to the computer or container that runs the server, not to your own computer."
  ]
}
```

#### `GET /api/v1/subjects/{id}/models`

Models the endpoint offers.

Role: `tenantAdministrator`.

It takes the parameters of every [list](#lists).

Errors: `notFound` (404), `subjectInvalid` (400), `endpointBlocked` (400), `endpointFailed` (502).

Returns `200` and a page of [ModelInfo](docs/contracts/rest-contracts.md#modelinfo).

```http
GET /api/v1/subjects/sub_my3gb5t9_D1nTnDbn92CICac/models?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0, "continuationToken": null, "endOfResults": true, "totalRecords": 2,
  "recordsRemaining": 0, "totalMs": 0,
  "objects": [
    {
      "id": "stub-model-a"
    }
  ]
}
```

#### `GET /api/v1/judges`

Also `POST /api/v1/judges/enumerate` with the filter in the body.

List judges.

Role: `viewer`.

Query parameters, beside those of every [list](#lists). Each keeps only the records with its value:

| Name | Type | Description |
|---|---|---|
| `subjectId` | string | Subject that answers judge requests. |
| `active` | boolean | Whether it can be used in new runs. |

Sorts by `created`, `name`; default `createdDescending`. `search` covers `name`, `description`.

Returns `200` and a page of [Judge](docs/contracts/rest-contracts.md#judge).

```http
GET /api/v1/judges?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0, "continuationToken": null, "endOfResults": true, "totalRecords": 1,
  "recordsRemaining": 0, "totalMs": 0.695,
  "objects": [
    {
      "id": "jdg_my3gb6ol_NISAQmEnaTZCWTD", "tenantId": "ten_my3gb4zr_6LDLapYrxA5Nwbn", "name": "Judge 1766650185",
      "description": null, "subjectId": "sub_my3gb6oi_3AUPKJdn3Q9NtTS", "family": null, "kappa": null, "maxTokens": 1024,
      "maxRetries": 2, "active": true, "updatedUtc": "2026-12-25T20:36:43.797406Z", "createdUtc": "2026-12-25T20:36:43.797407Z"
    }
  ]
}
```

```http
POST /api/v1/judges/enumerate

{
  "maxResults": 5,
  "skip": 0,
  "active": true
}
```

Answer: `200`, the same page

#### `POST /api/v1/judges`

Create a judge.

Role: `tenantAdministrator`.

Body (JSON):

| Name | Type | Description |
|---|---|---|
| `name` | string | Display name. Required to create. At most 128 characters. |
| `description` | string | Description. At most 1024 characters. |
| `subjectId` | string | Subject of the same tenant with `api` access. Required to create. At most 64 characters. |
| `family` | string | Model family. At most 64 characters. |
| `kappa` | number | Agreement with human labels. |
| `maxTokens` | integer | Token limit of one reply. 16 to 100000. |
| `maxRetries` | integer | Retries for a reply that cannot be read. 0 to 20. |
| `active` | boolean | Whether it can be used in new runs. |

Errors: `validationFailed` (400), `conflict` (409).

Returns `201` and [Judge](docs/contracts/rest-contracts.md#judge).

```http
POST /api/v1/judges

{
  "name": "Judge 1766650185",
  "subjectId": "sub_my3gb6oi_3AUPKJdn3Q9NtTS",
  "maxTokens": 1024
}
```

Answer: `201`

```json
{
  "id": "jdg_my3gb6ol_NISAQmEnaTZCWTD", "tenantId": "ten_my3gb4zr_6LDLapYrxA5Nwbn", "name": "Judge 1766650185",
  "description": null, "subjectId": "sub_my3gb6oi_3AUPKJdn3Q9NtTS", "family": null, "kappa": null, "maxTokens": 1024,
  "maxRetries": 2, "active": true, "updatedUtc": "2026-12-25T20:36:43.797406Z", "createdUtc": "2026-12-25T20:36:43.797407Z"
}
```

#### `GET /api/v1/judges/{id}`

Read a judge.

Role: `viewer`.

Errors: `notFound` (404).

Returns `200` and [Judge](docs/contracts/rest-contracts.md#judge).

```http
GET /api/v1/judges/jdg_my3gb6ol_NISAQmEnaTZCWTD
```

Answer: `200`

```json
{
  "id": "jdg_my3gb6ol_NISAQmEnaTZCWTD", "tenantId": "ten_my3gb4zr_6LDLapYrxA5Nwbn", "name": "Judge 1766650185",
  "description": null, "subjectId": "sub_my3gb6oi_3AUPKJdn3Q9NtTS", "family": null, "kappa": null, "maxTokens": 1024,
  "maxRetries": 2, "active": true, "updatedUtc": "2026-12-25T20:36:43.797406Z", "createdUtc": "2026-12-25T20:36:43.797407Z"
}
```

#### `PUT /api/v1/judges/{id}`

Change a judge. Absent and null fields keep their value; an empty string clears optional text.

Role: `tenantAdministrator`.

Body (JSON):

| Name | Type | Description |
|---|---|---|
| `name` | string | Display name. Required to create. At most 128 characters. |
| `description` | string | Description. At most 1024 characters. |
| `subjectId` | string | Subject of the same tenant with `api` access. Required to create. At most 64 characters. |
| `family` | string | Model family. At most 64 characters. |
| `kappa` | number | Agreement with human labels. |
| `maxTokens` | integer | Token limit of one reply. 16 to 100000. |
| `maxRetries` | integer | Retries for a reply that cannot be read. 0 to 20. |
| `active` | boolean | Whether it can be used in new runs. |

Errors: `validationFailed` (400), `notFound` (404), `conflict` (409).

Returns `200` and [Judge](docs/contracts/rest-contracts.md#judge).

```http
PUT /api/v1/judges/jdg_my3gb6ol_NISAQmEnaTZCWTD

{
  "maxRetries": 3
}
```

Answer: `200`

```json
{
  "id": "jdg_my3gb6ol_NISAQmEnaTZCWTD", "tenantId": "ten_my3gb4zr_6LDLapYrxA5Nwbn", "name": "Judge 1766650185",
  "description": null, "subjectId": "sub_my3gb6oi_3AUPKJdn3Q9NtTS", "family": null, "kappa": null, "maxTokens": 1024,
  "maxRetries": 3, "active": true, "updatedUtc": "2026-12-25T20:36:43.814904Z", "createdUtc": "2026-12-25T20:36:43.797407Z"
}
```

#### `DELETE /api/v1/judges/{id}`

Delete a judge.

Role: `tenantAdministrator`.

Errors: `notFound` (404).

Returns `204` without a body.

```http
DELETE /api/v1/judges/jdg_my3gb6pq_avKkvkDhErE4XL4
```

Answer: `204`, no body

#### `GET /api/v1/secrets`

Also `POST /api/v1/secrets/enumerate` with the filter in the body.

List secrets.

Role: `tenantAdministrator`.

It takes the parameters of every [list](#lists).

Sorts by `created`, `name`; default `createdDescending`. `search` covers `name`, `description`.

Returns `200` and a page of [Secret](docs/contracts/rest-contracts.md#secret).

```http
GET /api/v1/secrets?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0, "continuationToken": null, "endOfResults": true, "totalRecords": 1,
  "recordsRemaining": 0, "totalMs": 0.202,
  "objects": [
    {
      "id": "sec_my3gb5sw_p8tDJqWhfNfm9fo", "tenantId": "ten_my3gb4zr_6LDLapYrxA5Nwbn", "name": "Model key 1766650007",
      "description": null, "last4": "4711", "updatedUtc": "2026-12-25T20:36:42.656885Z",
      "createdUtc": "2026-12-25T20:36:42.656886Z"
    }
  ]
}
```

```http
POST /api/v1/secrets/enumerate

{
  "maxResults": 5,
  "skip": 0,
  "ordering": "nameAscending"
}
```

Answer: `200`, the same page

#### `POST /api/v1/secrets`

Create a secret.

Role: `tenantAdministrator`.

Body (JSON):

| Name | Type | Description |
|---|---|---|
| `name` | string | Display name. Required to create. At most 128 characters. |
| `description` | string | Description. At most 1024 characters. |
| `value` | string | Value. Required to create. Omit it in an update to keep the stored value. At most 65536 characters. |

Errors: `validationFailed` (400), `conflict` (409).

Returns `201` and [Secret](docs/contracts/rest-contracts.md#secret).

```http
POST /api/v1/secrets

{
  "name": "Model key 1766650007",
  "value": "<modelKey>"
}
```

Answer: `201`

```json
{
  "id": "sec_my3gb5sw_p8tDJqWhfNfm9fo", "tenantId": "ten_my3gb4zr_6LDLapYrxA5Nwbn", "name": "Model key 1766650007",
  "description": null, "last4": "4711", "updatedUtc": "2026-12-25T20:36:42.656885Z", "createdUtc": "2026-12-25T20:36:42.656886Z"
}
```

#### `GET /api/v1/secrets/{id}`

Read a secret.

Role: `tenantAdministrator`.

Errors: `notFound` (404).

Returns `200` and [Secret](docs/contracts/rest-contracts.md#secret).

```http
GET /api/v1/secrets/sec_my3gb5sw_p8tDJqWhfNfm9fo
```

Answer: `200`

```json
{
  "id": "sec_my3gb5sw_p8tDJqWhfNfm9fo", "tenantId": "ten_my3gb4zr_6LDLapYrxA5Nwbn", "name": "Model key 1766650007",
  "description": null, "last4": "4711", "updatedUtc": "2026-12-25T20:36:42.656885Z", "createdUtc": "2026-12-25T20:36:42.656886Z"
}
```

#### `PUT /api/v1/secrets/{id}`

Change a secret. Absent and null fields keep their value; an empty string clears optional text.

Role: `tenantAdministrator`.

Body (JSON):

| Name | Type | Description |
|---|---|---|
| `name` | string | Display name. Required to create. At most 128 characters. |
| `description` | string | Description. At most 1024 characters. |
| `value` | string | Value. Required to create. Omit it in an update to keep the stored value. At most 65536 characters. |

Errors: `validationFailed` (400), `notFound` (404), `conflict` (409).

Returns `200` and [Secret](docs/contracts/rest-contracts.md#secret).

```http
PUT /api/v1/secrets/sec_my3gb6m4_33koH7hfLHPcIQc

{
  "description": "No longer used"
}
```

Answer: `200`

```json
{
  "id": "sec_my3gb6m4_33koH7hfLHPcIQc", "tenantId": "ten_my3gb4zr_6LDLapYrxA5Nwbn", "name": "Provider key 1766650149",
  "description": "No longer used", "last4": "4711", "updatedUtc": "2026-12-25T20:36:43.727937Z",
  "createdUtc": "2026-12-25T20:36:43.708284Z"
}
```

#### `DELETE /api/v1/secrets/{id}`

Delete a secret.

Role: `tenantAdministrator`.

Errors: `notFound` (404), `inUse` (409).

Returns `204` without a body.

```http
DELETE /api/v1/secrets/sec_my3gb6m4_33koH7hfLHPcIQc
```

Answer: `204`, no body

### Catalog

Dimensions, templates and graders of the built-in suites, and stored suites, packs and profiles.

#### `GET /api/v1/dimensions`

Also `POST /api/v1/dimensions/enumerate` with the filter in the body.

List dimensions.

Role: `viewer`.

It takes the parameters of every [list](#lists).

Returns `200` and a page of [DimensionInfo](docs/contracts/rest-contracts.md#dimensioninfo).

```http
GET /api/v1/dimensions?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0, "continuationToken": "o5", "endOfResults": false, "totalRecords": 21,
  "recordsRemaining": 16, "totalMs": 0,
  "objects": [
    {
      "id": "reasoning",
      "name": "Reasoning",
      "description": "Multi-step reasoning with answers code can check.",
      "calibrationScored": false,
      "groups": [
        "full",
        "quick"
      ],
      "templateCount": 7
    }
  ]
}
```

```http
POST /api/v1/dimensions/enumerate

{
  "maxResults": 5,
  "skip": 0
}
```

Answer: `200`, the same page

#### `GET /api/v1/templates`

Also `POST /api/v1/templates/enumerate` with the filter in the body.

List case templates of the built-in suites, or of one stored suite.

Role: `viewer`.

Query parameters, beside those of every [list](#lists). Each keeps only the records with its value:

| Name | Type | Description |
|---|---|---|
| `suiteId` | string | Stored suite to list. Default: the built-in suites. At most 512 characters. |
| `dimension` | string | Only this dimension. At most 512 characters. |
| `subDimension` | string | Only this sub-dimension. At most 512 characters. |
| `kind` | string | Only `trap`, `control` or `standard`. At most 512 characters. |

Errors: `notFound` (404).

Returns `200` and a page of [TemplateInfo](docs/contracts/rest-contracts.md#templateinfo).

```http
GET /api/v1/templates?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0, "continuationToken": "o5", "endOfResults": false, "totalRecords": 120,
  "recordsRemaining": 115, "totalMs": 0,
  "objects": [
    {
      "id": "reasoning.deduction.grid", "dimension": "reasoning", "subDimension": "reasoning.deduction", "kind": "standard",
      "suite": "reasoning", "suiteVersion": 3, "source": "embedded",
      "description": "Logic grid puzzles, 3x3 to 5x5, with a unique solution.",
      "requires": [
        "text"
      ],
      "generator": "reasoningDeductionGrid",
      "graders": []
    }
  ]
}
```

```http
POST /api/v1/templates/enumerate

{
  "maxResults": 5,
  "skip": 0,
  "kind": "control"
}
```

Answer: `200`, the same page

#### `POST /api/v1/templates/{id}/preview`

Generate sample cases.

Role: `viewer`.

Body (JSON):

| Name | Type | Description |
|---|---|---|
| `seed` | integer | Seed. Default 1. |
| `variants` | integer | Variants to generate. 1 to 20. |
| `suiteIds` | string[] | Stored suites to load beside the built-in ones, at most 32. |

Errors: `notFound` (404), `validationFailed` (400).

Returns `200` and [TemplatePreviewResponse](docs/contracts/rest-contracts.md#templatepreviewresponse).

```http
POST /api/v1/templates/reasoning.deduction.grid/preview

{
  "seed": 1234,
  "variants": 1
}
```

Answer: `200`

```json
{
  "templateId": "reasoning.deduction.grid",
  "seed": 1234,
  "cases": [
    {
      "caseId": "reasoning.deduction.grid/v0",
      "variant": 0,
      "system": null,
      "prompts": [
        "Logic puzzle. There are 3 people: Dev, Sami and Nico. Each owns exactly one pet (a parrot, a cat and a rabbit) and lives in exactly one house color (yellow, whi..."
      ],
      "parameters": {
        "size": "3",
        "clues": "4"
      },
      "reference": "Working through the clues leaves one consistent assignment.\nANSWER: Nico"
    }
  ]
}
```

#### `GET /api/v1/graders`

Also `POST /api/v1/graders/enumerate` with the filter in the body.

List graders.

Role: `viewer`.

It takes the parameters of every [list](#lists).

Returns `200` and a page of [GraderInfo](docs/contracts/rest-contracts.md#graderinfo).

```http
GET /api/v1/graders?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0, "continuationToken": "o5", "endOfResults": false, "totalRecords": 11,
  "recordsRemaining": 6, "totalMs": 0,
  "objects": [
    {
      "id": "calibration",
      "kind": "mechanical"
    }
  ]
}
```

```http
POST /api/v1/graders/enumerate

{
  "maxResults": 5,
  "skip": 0
}
```

Answer: `200`, the same page

#### `GET /api/v1/telemetry/catalog`

Also `POST /api/v1/telemetry/catalog/enumerate` with the filter in the body.

List recorded fields.

Role: `viewer`.

Query parameters, beside those of every [list](#lists). Each keeps only the records with its value:

| Name | Type | Description |
|---|---|---|
| `recordKind` | string | Only fields of this kind of record. At most 512 characters. |

Returns `200` and a page of [TelemetryField](docs/contracts/rest-contracts.md#telemetryfield).

```http
GET /api/v1/telemetry/catalog?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0, "continuationToken": "o5", "endOfResults": false, "totalRecords": 348,
  "recordsRemaining": 343, "totalMs": 0,
  "objects": [
    {
      "name": "name",
      "recordKind": "run",
      "type": "text",
      "unit": null,
      "description": "Display name.",
      "sensitivity": "none"
    }
  ]
}
```

```http
POST /api/v1/telemetry/catalog/enumerate

{
  "maxResults": 5,
  "skip": 0
}
```

Answer: `200`, the same page

#### `GET /api/v1/suites`

Also `POST /api/v1/suites/enumerate` with the filter in the body.

List suites.

Role: `viewer`.

Query parameters, beside those of every [list](#lists). Each keeps only the records with its value:

| Name | Type | Description |
|---|---|---|
| `builtIn` | boolean | Whether it ships with Waffle. |
| `valid` | boolean | Whether validation passed. |

Sorts by `created`, `name`; default `createdDescending`. `search` covers `name`, `description`.

Returns `200` and a page of [Suite](docs/contracts/rest-contracts.md#suite).

```http
GET /api/v1/suites?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0, "continuationToken": null, "endOfResults": true, "totalRecords": 2,
  "recordsRemaining": 0, "totalMs": 0.554,
  "objects": [
    {
      "id": "sui_my3gb6rw_bFlA8tTlG6bWPIg", "tenantId": "ten_my3gb4zr_6LDLapYrxA5Nwbn", "builtIn": false,
      "name": "My suite 1766650249", "description": "One template of our own",
      "hash": "c5886437176b8e5b0ad5eb0e6e1f2f208afe39e8f6b0a3e0c2e7186f31b23e5b", "fileCount": 1, "sizeBytes": 240,
      "suiteCount": 1, "templateCount": 1,
      "dimensions": [
        "ambiguity"
      ],
      "valid": true,
      "errors": [],
      "updatedUtc": "2026-12-25T20:36:43.916198Z",
      "createdUtc": "2026-12-25T20:36:43.916198Z"
    }
  ]
}
```

```http
POST /api/v1/suites/enumerate

{
  "maxResults": 5,
  "skip": 0,
  "valid": true
}
```

Answer: `200`, the same page

#### `POST /api/v1/suites`

Create a suite.

Role: `tenantAdministrator`.

Body (JSON):

| Name | Type | Description |
|---|---|---|
| `name` | string | Display name. Required to create. At most 128 characters. |
| `description` | string | Description. At most 1024 characters. |
| `files` | `UploadFile[]` | All files of the suite. Required to create. In an update they replace every stored file. |

Errors: `validationFailed` (400), `conflict` (409), `uploadInvalid` (400).

Returns `201` and [Suite](docs/contracts/rest-contracts.md#suite).

```http
POST /api/v1/suites

{
  "name": "My suite 1766650249",
  "description": "One template of our own",
  "files": [
    {
      "path": "mine.json",
      "content": "{\"schemaVersion\":1,\"id\":\"mine\",\"version\":1,\"dimension\":\"ambiguity\",\"description\":\"Mine.\",\"templates\":[{\"id\":\"ambiguity.mine\",\"subDimension\":\"ambiguity.clear\",\"kind\":\"control\",\"description\":\"A clear request.\",\"generator\":\"ambiguity.clear\"}]}"
    }
  ]
}
```

Answer: `201`

```json
{
  "id": "sui_my3gb6rw_bFlA8tTlG6bWPIg", "tenantId": "ten_my3gb4zr_6LDLapYrxA5Nwbn", "builtIn": false,
  "name": "My suite 1766650249", "description": "One template of our own",
  "hash": "c5886437176b8e5b0ad5eb0e6e1f2f208afe39e8f6b0a3e0c2e7186f31b23e5b", "fileCount": 1, "sizeBytes": 240, "suiteCount": 1,
  "templateCount": 1,
  "dimensions": [
    "ambiguity"
  ],
  "valid": true,
  "errors": [],
  "updatedUtc": "2026-12-25T20:36:43.916198Z",
  "createdUtc": "2026-12-25T20:36:43.916198Z"
}
```

#### `GET /api/v1/suites/{id}`

Read a suite.

Role: `viewer`.

Errors: `notFound` (404).

Returns `200` and [Suite](docs/contracts/rest-contracts.md#suite).

```http
GET /api/v1/suites/sui_my3gb6rw_bFlA8tTlG6bWPIg
```

Answer: `200`

```json
{
  "id": "sui_my3gb6rw_bFlA8tTlG6bWPIg", "tenantId": "ten_my3gb4zr_6LDLapYrxA5Nwbn", "builtIn": false,
  "name": "My suite 1766650249", "description": "One template of our own",
  "hash": "c5886437176b8e5b0ad5eb0e6e1f2f208afe39e8f6b0a3e0c2e7186f31b23e5b", "fileCount": 1, "sizeBytes": 240, "suiteCount": 1,
  "templateCount": 1,
  "dimensions": [
    "ambiguity"
  ],
  "valid": true,
  "errors": [],
  "updatedUtc": "2026-12-25T20:36:43.916198Z",
  "createdUtc": "2026-12-25T20:36:43.916198Z"
}
```

#### `PUT /api/v1/suites/{id}`

Change a suite. Absent and null fields keep their value; an empty string clears optional text.

Role: `tenantAdministrator`.

Body (JSON):

| Name | Type | Description |
|---|---|---|
| `name` | string | Display name. Required to create. At most 128 characters. |
| `description` | string | Description. At most 1024 characters. |
| `files` | `UploadFile[]` | All files of the suite. Required to create. In an update they replace every stored file. |

Errors: `validationFailed` (400), `notFound` (404), `conflict` (409), `uploadInvalid` (400), `builtIn` (409).

Returns `200` and [Suite](docs/contracts/rest-contracts.md#suite).

```http
PUT /api/v1/suites/sui_my3gb6rw_bFlA8tTlG6bWPIg

{
  "description": "Clear requests"
}
```

Answer: `200`

```json
{
  "id": "sui_my3gb6rw_bFlA8tTlG6bWPIg", "tenantId": "ten_my3gb4zr_6LDLapYrxA5Nwbn", "builtIn": false,
  "name": "My suite 1766650249", "description": "Clear requests",
  "hash": "c5886437176b8e5b0ad5eb0e6e1f2f208afe39e8f6b0a3e0c2e7186f31b23e5b", "fileCount": 1, "sizeBytes": 240, "suiteCount": 1,
  "templateCount": 1,
  "dimensions": [
    "ambiguity"
  ],
  "valid": true,
  "errors": [],
  "updatedUtc": "2026-12-25T20:36:43.934048Z",
  "createdUtc": "2026-12-25T20:36:43.916198Z"
}
```

#### `DELETE /api/v1/suites/{id}`

Delete a suite.

Role: `tenantAdministrator`.

Errors: `notFound` (404), `builtIn` (409).

Returns `204` without a body.

```http
DELETE /api/v1/suites/sui_my3gb6te_fes8afOouWJj5HS
```

Answer: `204`, no body

#### `POST /api/v1/suites/upload`

Create a suite from a zip file in the request body. Query: `name`, `description`.

Role: `tenantAdministrator`.

Query parameters:

| Name | Type | Description |
|---|---|---|
| `name` | string | Display name. Required. At most 128 characters. |
| `description` | string | Description. At most 1024 characters. |

Body: a file, `application/zip`.

Errors: `validationFailed` (400), `uploadInvalid` (400), `conflict` (409).

Returns `201` and [Suite](docs/contracts/rest-contracts.md#suite).

```http
POST /api/v1/suites/upload?name=Uploaded%20suite%201766650278
```

Answer: `201`

```json
{
  "id": "sui_my3gb6tb_7xFzJD5r6pbtCiP", "tenantId": "ten_my3gb4zr_6LDLapYrxA5Nwbn", "builtIn": false,
  "name": "Uploaded suite 1766650278", "description": null,
  "hash": "c5886437176b8e5b0ad5eb0e6e1f2f208afe39e8f6b0a3e0c2e7186f31b23e5b", "fileCount": 1, "sizeBytes": 240, "suiteCount": 1,
  "templateCount": 1,
  "dimensions": [
    "ambiguity"
  ],
  "valid": true,
  "errors": [],
  "updatedUtc": "2026-12-25T20:36:43.967252Z",
  "createdUtc": "2026-12-25T20:36:43.967252Z"
}
```

#### `POST /api/v1/suites/validate`

Validate files without storing them.

Role: `viewer`.

Body (JSON):

| Name | Type | Description |
|---|---|---|
| `name` | string | Display name. Required to create. At most 128 characters. |
| `description` | string | Description. At most 1024 characters. |
| `files` | `UploadFile[]` | All files of the suite. Required to create. In an update they replace every stored file. |

Errors: `uploadInvalid` (400).

Returns `200` and [ValidationResponse](docs/contracts/rest-contracts.md#validationresponse).

```http
POST /api/v1/suites/validate

{
  "name": "Check",
  "files": [
    {
      "path": "mine.json",
      "content": "{\"schemaVersion\":1,\"id\":\"mine\",\"version\":1,\"dimension\":\"ambiguity\",\"description\":\"Mine.\",\"templates\":[{\"id\":\"ambiguity.mine\",\"subDimension\":\"ambiguity.clear\",\"kind\":\"control\",\"description\":\"A clear request.\",\"generator\":\"ambiguity.clear\"}]}"
    }
  ]
}
```

Answer: `200`

```json
{
  "valid": true,
  "errors": [],
  "warnings": [],
  "itemCount": 1
}
```

#### `POST /api/v1/suites/{id}/validate`

Validate a stored suite.

Role: `viewer`.

Errors: `notFound` (404).

Returns `200` and [ValidationResponse](docs/contracts/rest-contracts.md#validationresponse).

```http
POST /api/v1/suites/sui_my3gb6rw_bFlA8tTlG6bWPIg/validate
```

Answer: `200`

```json
{
  "valid": true,
  "errors": [],
  "warnings": [],
  "itemCount": 1
}
```

#### `GET /api/v1/suites/{id}/files`

Also `POST /api/v1/suites/{id}/files/enumerate` with the filter in the body.

List files.

Role: `viewer`.

It takes the parameters of every [list](#lists).

Sorts by `created`, `name`; default `nameAscending`. `search` covers `path`.

Errors: `notFound` (404).

Returns `200` and a page of [SuiteFile](docs/contracts/rest-contracts.md#suitefile).

```http
GET /api/v1/suites/sui_my3gb6rw_bFlA8tTlG6bWPIg/files?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0, "continuationToken": null, "endOfResults": true, "totalRecords": 1,
  "recordsRemaining": 0, "totalMs": 0.138,
  "objects": [
    {
      "id": "sfl_my3gb6rx_3qsAXYtmt2eusPU", "tenantId": "ten_my3gb4zr_6LDLapYrxA5Nwbn", "suiteId": "sui_my3gb6rw_bFlA8tTlG6bWPIg",
      "path": "mine.json", "hash": "1628693cb384089a752d51e4fa5362722f67e687e10cb0e0cf33fa647d417882", "sizeBytes": 240,
      "content": null, "createdUtc": "2026-12-25T20:36:43.917899Z"
    }
  ]
}
```

```http
POST /api/v1/suites/sui_my3gb6rw_bFlA8tTlG6bWPIg/files/enumerate

{
  "maxResults": 5,
  "skip": 0
}
```

Answer: `200`, the same page

#### `GET /api/v1/suites/{id}/files/{fileId}`

Read a file. Includes `content`.

Role: `viewer`.

Errors: `notFound` (404).

Returns `200` and [SuiteFile](docs/contracts/rest-contracts.md#suitefile).

```http
GET /api/v1/suites/sui_my3gb6rw_bFlA8tTlG6bWPIg/files/sfl_my3gb6rx_3qsAXYtmt2eusPU
```

Answer: `200`

```json
{
  "id": "sfl_my3gb6rx_3qsAXYtmt2eusPU", "tenantId": "ten_my3gb4zr_6LDLapYrxA5Nwbn", "suiteId": "sui_my3gb6rw_bFlA8tTlG6bWPIg",
  "path": "mine.json", "hash": "1628693cb384089a752d51e4fa5362722f67e687e10cb0e0cf33fa647d417882", "sizeBytes": 240,
  "content": "{\"schemaVersion\":1,\"id\":\"mine\",\"version\":1,\"dimension\":\"ambiguity\",\"description\":\"Mine.\",\"templates\":[{\"id\":\"ambiguity.mine\",\"subDimension\":\"ambiguity.clear\",\"k...",
  "createdUtc": "2026-12-25T20:36:43.917899Z"
}
```

#### `GET /api/v1/packs`

Also `POST /api/v1/packs/enumerate` with the filter in the body.

List packs.

Role: `viewer`.

Query parameters, beside those of every [list](#lists). Each keeps only the records with its value:

| Name | Type | Description |
|---|---|---|
| `language` | string | Toolchain or language from the pack. |
| `valid` | boolean | Whether validation passed. |

Sorts by `created`, `name`; default `createdDescending`. `search` covers `name`, `description`.

Returns `200` and a page of [Pack](docs/contracts/rest-contracts.md#pack).

```http
GET /api/v1/packs?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0, "continuationToken": null, "endOfResults": true, "totalRecords": 1,
  "recordsRemaining": 0, "totalMs": 1.158,
  "objects": [
    {
      "id": "pck_my3gb6tt_KOhRfh4kJ0HubaD", "tenantId": "ten_my3gb4zr_6LDLapYrxA5Nwbn", "name": "My pack 1766650289",
      "description": null, "version": "1", "language": "python",
      "hash": "4b906afd0d531c015faa6330b8e1d81bbb05cce571abf4cc0b64ec13b9af7094", "fileCount": 2, "sizeBytes": 131,
      "taskCount": 2, "valid": true, "errors": [], "updatedUtc": "2026-12-25T20:36:43.985224Z",
      "createdUtc": "2026-12-25T20:36:43.985225Z"
    }
  ]
}
```

```http
POST /api/v1/packs/enumerate

{
  "maxResults": 5,
  "skip": 0,
  "ordering": "nameAscending"
}
```

Answer: `200`, the same page

#### `POST /api/v1/packs`

Create a pack.

Role: `tenantAdministrator`.

Body (JSON):

| Name | Type | Description |
|---|---|---|
| `name` | string | Display name. Default: the name in `waffle-pack.json`. At most 128 characters. |
| `description` | string | Description. At most 1024 characters. |
| `files` | `UploadFile[]` | All files of the pack, with `waffle-pack.json` at the top. Required to create. In an update they replace every stored file. |

Errors: `validationFailed` (400), `conflict` (409), `uploadInvalid` (400).

Returns `201` and [Pack](docs/contracts/rest-contracts.md#pack).

```http
POST /api/v1/packs

{
  "name": "My pack 1766650289",
  "files": [
    {
      "path": "waffle-pack.json",
      "content": "{\"id\":\"p\",\"name\":\"Pack\",\"version\":\"1\",\"language\":\"python\",\"tasks\":[{\"id\":\"t1\"},{\"id\":\"t2\"}]}"
    },
    {
      "path": "t1/task.md",
      "content": "Write a function that adds two numbers."
    }
  ]
}
```

Answer: `201`

```json
{
  "id": "pck_my3gb6tt_KOhRfh4kJ0HubaD", "tenantId": "ten_my3gb4zr_6LDLapYrxA5Nwbn", "name": "My pack 1766650289",
  "description": null, "version": "1", "language": "python",
  "hash": "4b906afd0d531c015faa6330b8e1d81bbb05cce571abf4cc0b64ec13b9af7094", "fileCount": 2, "sizeBytes": 131, "taskCount": 2,
  "valid": true, "errors": [], "updatedUtc": "2026-12-25T20:36:43.985224Z", "createdUtc": "2026-12-25T20:36:43.985225Z"
}
```

#### `GET /api/v1/packs/{id}`

Read a pack.

Role: `viewer`.

Errors: `notFound` (404).

Returns `200` and [Pack](docs/contracts/rest-contracts.md#pack).

```http
GET /api/v1/packs/pck_my3gb6tt_KOhRfh4kJ0HubaD
```

Answer: `200`

```json
{
  "id": "pck_my3gb6tt_KOhRfh4kJ0HubaD", "tenantId": "ten_my3gb4zr_6LDLapYrxA5Nwbn", "name": "My pack 1766650289",
  "description": null, "version": "1", "language": "python",
  "hash": "4b906afd0d531c015faa6330b8e1d81bbb05cce571abf4cc0b64ec13b9af7094", "fileCount": 2, "sizeBytes": 131, "taskCount": 2,
  "valid": true, "errors": [], "updatedUtc": "2026-12-25T20:36:43.985224Z", "createdUtc": "2026-12-25T20:36:43.985225Z"
}
```

#### `PUT /api/v1/packs/{id}`

Change a pack. Absent and null fields keep their value; an empty string clears optional text.

Role: `tenantAdministrator`.

Body (JSON):

| Name | Type | Description |
|---|---|---|
| `name` | string | Display name. Default: the name in `waffle-pack.json`. At most 128 characters. |
| `description` | string | Description. At most 1024 characters. |
| `files` | `UploadFile[]` | All files of the pack, with `waffle-pack.json` at the top. Required to create. In an update they replace every stored file. |

Errors: `validationFailed` (400), `notFound` (404), `conflict` (409), `uploadInvalid` (400), `builtIn` (409).

Returns `200` and [Pack](docs/contracts/rest-contracts.md#pack).

```http
PUT /api/v1/packs/pck_my3gb6tt_KOhRfh4kJ0HubaD

{
  "description": "Small tasks"
}
```

Answer: `200`

```json
{
  "id": "pck_my3gb6tt_KOhRfh4kJ0HubaD", "tenantId": "ten_my3gb4zr_6LDLapYrxA5Nwbn", "name": "My pack 1766650289",
  "description": "Small tasks", "version": "1", "language": "python",
  "hash": "4b906afd0d531c015faa6330b8e1d81bbb05cce571abf4cc0b64ec13b9af7094", "fileCount": 2, "sizeBytes": 131, "taskCount": 2,
  "valid": true, "errors": [], "updatedUtc": "2026-12-25T20:36:44.005044Z", "createdUtc": "2026-12-25T20:36:43.985225Z"
}
```

#### `DELETE /api/v1/packs/{id}`

Delete a pack.

Role: `tenantAdministrator`.

Errors: `notFound` (404).

Returns `204` without a body.

```http
DELETE /api/v1/packs/pck_my3gb6ut_dC335TyoQgJadqZ
```

Answer: `204`, no body

#### `POST /api/v1/packs/upload`

Create a pack from a zip file in the request body. Query: `name`, `description`.

Role: `tenantAdministrator`.

Query parameters:

| Name | Type | Description |
|---|---|---|
| `name` | string | Display name. At most 128 characters. Default: the name in `waffle-pack.json`. |
| `description` | string | Description. At most 1024 characters. |

Body: a file, `application/zip`.

Errors: `validationFailed` (400), `uploadInvalid` (400), `conflict` (409).

Returns `201` and [Pack](docs/contracts/rest-contracts.md#pack).

```http
POST /api/v1/packs/upload?name=Uploaded%20pack%201766650318
```

Answer: `201`

```json
{
  "id": "pck_my3gb6uq_vFn1eC2h3BvoCWI", "tenantId": "ten_my3gb4zr_6LDLapYrxA5Nwbn", "name": "Uploaded pack 1766650318",
  "description": null, "version": "1", "language": "python",
  "hash": "79bacd47b23d383752262ad804ee06902cf777f390555e72504ca94333fd334f", "fileCount": 2, "sizeBytes": 98, "taskCount": 2,
  "valid": true, "errors": [], "updatedUtc": "2026-12-25T20:36:44.018874Z", "createdUtc": "2026-12-25T20:36:44.018874Z"
}
```

#### `POST /api/v1/packs/validate`

Validate files without storing them.

Role: `viewer`.

Body (JSON):

| Name | Type | Description |
|---|---|---|
| `name` | string | Display name. Default: the name in `waffle-pack.json`. At most 128 characters. |
| `description` | string | Description. At most 1024 characters. |
| `files` | `UploadFile[]` | All files of the pack, with `waffle-pack.json` at the top. Required to create. In an update they replace every stored file. |

Errors: `uploadInvalid` (400).

Returns `200` and [ValidationResponse](docs/contracts/rest-contracts.md#validationresponse).

```http
POST /api/v1/packs/validate

{
  "files": [
    {
      "path": "waffle-pack.json",
      "content": "{\"id\":\"p\",\"name\":\"Pack\",\"version\":\"1\",\"language\":\"python\",\"tasks\":[{\"id\":\"t1\"},{\"id\":\"t2\"}]}"
    },
    {
      "path": "t1/task.md",
      "content": "Write a function that adds two numbers."
    }
  ]
}
```

Answer: `200`

```json
{
  "valid": true,
  "errors": [],
  "warnings": [],
  "itemCount": 2
}
```

#### `POST /api/v1/packs/{id}/validate`

Validate a stored pack.

Role: `viewer`.

Errors: `notFound` (404).

Returns `200` and [ValidationResponse](docs/contracts/rest-contracts.md#validationresponse).

```http
POST /api/v1/packs/pck_my3gb6tt_KOhRfh4kJ0HubaD/validate
```

Answer: `200`

```json
{
  "valid": true,
  "errors": [],
  "warnings": [],
  "itemCount": 2
}
```

#### `GET /api/v1/packs/{id}/files`

Also `POST /api/v1/packs/{id}/files/enumerate` with the filter in the body.

List files.

Role: `viewer`.

It takes the parameters of every [list](#lists).

Sorts by `created`, `name`; default `nameAscending`. `search` covers `path`.

Errors: `notFound` (404).

Returns `200` and a page of [PackFile](docs/contracts/rest-contracts.md#packfile).

```http
GET /api/v1/packs/pck_my3gb6tt_KOhRfh4kJ0HubaD/files?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0, "continuationToken": null, "endOfResults": true, "totalRecords": 2,
  "recordsRemaining": 0, "totalMs": 0.45,
  "objects": [
    {
      "id": "pfl_my3gb6tv_23qhuusoM4Aktow", "tenantId": "ten_my3gb4zr_6LDLapYrxA5Nwbn", "packId": "pck_my3gb6tt_KOhRfh4kJ0HubaD",
      "path": "t1/task.md", "hash": "0bb78d65552cb5ce166a83dfb74a907981a1c952d37eff22ca27c4428ca938ab", "sizeBytes": 39,
      "payloadId": "pay_ca8c39f4c0268893756b090e", "createdUtc": "2026-12-25T20:36:43.987313Z"
    }
  ]
}
```

```http
POST /api/v1/packs/pck_my3gb6tt_KOhRfh4kJ0HubaD/files/enumerate

{
  "maxResults": 5,
  "skip": 0
}
```

Answer: `200`, the same page

#### `GET /api/v1/packs/{id}/files/{fileId}`

Read a file.

Role: `viewer`.

Errors: `notFound` (404).

Returns `200` with a body of type `application/octet-stream`.

```http
GET /api/v1/packs/pck_my3gb6tt_KOhRfh4kJ0HubaD/files/pfl_my3gb6tv_23qhuusoM4Aktow
```

Answer: `200`

```text
Write a function that adds two numbers.
```

#### `GET /api/v1/profiles`

Also `POST /api/v1/profiles/enumerate` with the filter in the body.

List profiles.

Role: `viewer`.

Query parameters, beside those of every [list](#lists). Each keeps only the records with its value:

| Name | Type | Description |
|---|---|---|
| `builtIn` | boolean | Whether it ships with Waffle. |

Sorts by `created`, `name`; default `createdDescending`. `search` covers `name`, `description`.

Returns `200` and a page of [Profile](docs/contracts/rest-contracts.md#profile).

```http
GET /api/v1/profiles?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0, "continuationToken": null, "endOfResults": true, "totalRecords": 4,
  "recordsRemaining": 0, "totalMs": 0.335,
  "objects": [
    {
      "id": "prf_my3gb6v3_IJtPD62fO6rXn6q", "tenantId": "ten_my3gb4zr_6LDLapYrxA5Nwbn", "builtIn": false,
      "name": "Quick look 1766650329", "description": null,
      "hash": "67b71562ab04186d7950c8999c172810285872d79dd5e9d8ddb0ba46103f471a", "document": null,
      "updatedUtc": "2026-12-25T20:36:44.031553Z", "createdUtc": "2026-12-25T20:36:44.031553Z"
    }
  ]
}
```

```http
POST /api/v1/profiles/enumerate

{
  "maxResults": 5,
  "skip": 0,
  "ordering": "nameAscending"
}
```

Answer: `200`, the same page

#### `POST /api/v1/profiles`

Create a profile.

Role: `tenantAdministrator`.

Body (JSON):

| Name | Type | Description |
|---|---|---|
| `name` | string | Display name. Default: the name in the document. At most 128 characters. |
| `description` | string | Description. At most 1024 characters. |
| `document` | JSON | Run profile document, schema version 1.0. Required to create. |

Errors: `validationFailed` (400), `conflict` (409), `profileInvalid` (400).

Returns `201` and [Profile](docs/contracts/rest-contracts.md#profile).

```http
POST /api/v1/profiles

{
  "name": "Quick look 1766650329",
  "document": {
    "schemaVersion": "1.0",
    "name": "Quick look",
    "selection": [
      "ambiguity"
    ],
    "defaults": {
      "trials": 1,
      "variants": 1,
      "limits": {
        "maxTokens": 50000
      }
    }
  }
}
```

Answer: `201`

```json
{
  "id": "prf_my3gb6v3_IJtPD62fO6rXn6q",
  "tenantId": "ten_my3gb4zr_6LDLapYrxA5Nwbn",
  "builtIn": false,
  "name": "Quick look 1766650329",
  "description": null,
  "hash": "67b71562ab04186d7950c8999c172810285872d79dd5e9d8ddb0ba46103f471a",
  "document": {
    "schemaVersion": "1.0",
    "name": "Quick look",
    "selection": [
      "ambiguity"
    ],
    "defaults": {
      "trials": 1,
      "variants": 1,
      "limits": {
        "maxTokens": 50000
      }
    }
  },
  "updatedUtc": "2026-12-25T20:36:44.031553Z",
  "createdUtc": "2026-12-25T20:36:44.031553Z"
}
```

#### `GET /api/v1/profiles/{id}`

Read a profile.

Role: `viewer`.

Errors: `notFound` (404).

Returns `200` and [Profile](docs/contracts/rest-contracts.md#profile).

```http
GET /api/v1/profiles/prf_my3gb6v3_IJtPD62fO6rXn6q
```

Answer: `200`

```json
{
  "id": "prf_my3gb6v3_IJtPD62fO6rXn6q",
  "tenantId": "ten_my3gb4zr_6LDLapYrxA5Nwbn",
  "builtIn": false,
  "name": "Quick look 1766650329",
  "description": null,
  "hash": "67b71562ab04186d7950c8999c172810285872d79dd5e9d8ddb0ba46103f471a",
  "document": {
    "schemaVersion": "1.0",
    "name": "Quick look",
    "selection": [
      "ambiguity"
    ],
    "defaults": {
      "trials": 1,
      "variants": 1,
      "limits": {
        "maxTokens": 50000
      }
    }
  },
  "updatedUtc": "2026-12-25T20:36:44.031553Z",
  "createdUtc": "2026-12-25T20:36:44.031553Z"
}
```

#### `PUT /api/v1/profiles/{id}`

Change a profile. Absent and null fields keep their value; an empty string clears optional text.

Role: `tenantAdministrator`.

Body (JSON):

| Name | Type | Description |
|---|---|---|
| `name` | string | Display name. Default: the name in the document. At most 128 characters. |
| `description` | string | Description. At most 1024 characters. |
| `document` | JSON | Run profile document, schema version 1.0. Required to create. |

Errors: `validationFailed` (400), `notFound` (404), `conflict` (409), `profileInvalid` (400), `builtIn` (409).

Returns `200` and [Profile](docs/contracts/rest-contracts.md#profile).

```http
PUT /api/v1/profiles/prf_my3gb6v3_IJtPD62fO6rXn6q

{
  "description": "One trial of each case"
}
```

Answer: `200`

```json
{
  "id": "prf_my3gb6v3_IJtPD62fO6rXn6q",
  "tenantId": "ten_my3gb4zr_6LDLapYrxA5Nwbn",
  "builtIn": false,
  "name": "Quick look 1766650329",
  "description": "One trial of each case",
  "hash": "67b71562ab04186d7950c8999c172810285872d79dd5e9d8ddb0ba46103f471a",
  "document": {
    "schemaVersion": "1.0",
    "name": "Quick look",
    "selection": [
      "ambiguity"
    ],
    "defaults": {
      "trials": 1,
      "variants": 1,
      "limits": {
        "maxTokens": 50000
      }
    }
  },
  "updatedUtc": "2026-12-25T20:36:44.042597Z",
  "createdUtc": "2026-12-25T20:36:44.031553Z"
}
```

#### `DELETE /api/v1/profiles/{id}`

Delete a profile.

Role: `tenantAdministrator`.

Errors: `notFound` (404), `builtIn` (409).

Returns `204` without a body.

```http
DELETE /api/v1/profiles/prf_my3gb6vo_BlyGg8fi6GKIoUq
```

Answer: `204`, no body

#### `POST /api/v1/profiles/validate`

Validate a document without storing it.

Role: `viewer`.

Body (JSON):

| Name | Type | Description |
|---|---|---|
| `name` | string | Display name. Default: the name in the document. At most 128 characters. |
| `description` | string | Description. At most 1024 characters. |
| `document` | JSON | Run profile document, schema version 1.0. Required to create. |

Returns `200` and [ValidationResponse](docs/contracts/rest-contracts.md#validationresponse).

```http
POST /api/v1/profiles/validate

{
  "document": {
    "schemaVersion": "1.0",
    "name": "Quick look",
    "selection": [
      "ambiguity"
    ],
    "defaults": {
      "trials": 1,
      "variants": 1,
      "limits": {
        "maxTokens": 50000
      }
    }
  }
}
```

Answer: `200`

```json
{
  "valid": true,
  "errors": [],
  "warnings": [],
  "itemCount": 3
}
```

#### `POST /api/v1/profiles/resolve`

Resolve every setting with its origin.

Role: `viewer`.

Body (JSON):

| Name | Type | Description |
|---|---|---|
| `profileId` | string | Stored profile. At most 64 characters. |
| `document` | JSON | Run profile document, instead of `profileId`. |
| `settings` | JSON | Explicit run settings that replace the profile's run-level values. |
| `dimension` | string | Dimension to resolve for. At most 128 characters. |
| `subDimension` | string | Sub-dimension to resolve for. At most 128 characters. |
| `template` | string | Template to resolve for. At most 256 characters. |

Errors: `notFound` (404), `profileInvalid` (400).

Returns `200` and [ProfileResolveResponse](docs/contracts/rest-contracts.md#profileresolveresponse).

```http
POST /api/v1/profiles/resolve

{
  "profileId": "prf_my3gb6v3_IJtPD62fO6rXn6q",
  "settings": {
    "trials": 2
  }
}
```

Answer: `200`

```json
{
  "settings": [
    {
      "step": "behavior", "scope": null, "name": "seed", "group": "Run", "value": null, "origin": "default", "unit": null,
      "affectsResults": true
    }
  ]
}
```

### Runs

Plan, start and control evaluations. The server runs evaluations of models behind an API. Harnesses, commands and task packs need a runner. The server does not run task packs or performance probes itself.

#### `POST /api/v1/runs/plan`

Plan a run without starting it. Sends nothing to the model.

Role: `tenantAdministrator`.

Body (JSON):

| Name | Type | Description |
|---|---|---|
| `name` | string | Display name. Default: made from the subject and selection. At most 256 characters. |
| `subjectId` | string | Subject. Required. At most 64 characters. |
| `judgeId` | string | Judge. At most 64 characters. |
| `profileId` | string | Profile. Default: built-in limits and defaults only. At most 64 characters. |
| `profile` | JSON | Run profile document, instead of `profileId`. |
| `settings` | JSON | Explicit run settings, for example `{ "trials": 5, "limits": { "maxCostUsd": 2 } }`. A `telemetryLevel` above the setting `runs.telemetryLevel` is refused with `validationFailed`. |
| `selection` | string[] | Dimensions, groups or templates. Default: the profile's selection, otherwise `all`. |
| `suiteIds` | string[] | Stored suites to load beside the built-in ones, at most 32. |
| `packIds` | string[] | Packs to run, at most 32. They need a runner. |
| `executor` | string | `automatic` (default), `server` or `runner`. At most 16 characters. |
| `runnerId` | string | Runner to use. At most 64 characters. |
| `runnerLabels` | string[] | Labels a runner must have, at most 32. |
| `labels` | map of string | Free labels, at most 32. |
| `idempotencyKey` | string | Up to 128 characters. Repeating a request with the same key returns the first run. The `Idempotency-Key` header does the same. At most 128 characters. |

Errors: `validationFailed` (400), `notFound` (404), `profileInvalid` (400), `selectionInvalid` (400).

Returns `200` and [RunPlanResponse](docs/contracts/rest-contracts.md#runplanresponse).

```http
POST /api/v1/runs/plan

{
  "subjectId": "sub_my3gb5t9_D1nTnDbn92CICac",
  "selection": [
    "ambiguity"
  ],
  "settings": {
    "seed": 1234,
    "trials": 1,
    "variants": 1,
    "limits": {
      "maxTokens": 50000
    }
  }
}
```

Answer: `200`

```json
{
  "selection": [
    "ambiguity"
  ],
  "settings": [
    {
      "step": "behavior", "scope": null, "name": "seed", "group": "Run", "value": "1234", "origin": "request", "unit": null,
      "affectsResults": true
    }
  ],
  "dimensions": [
    {
      "dimension": "ambiguity",
      "cases": 4,
      "applicableCases": 4,
      "trials": 4
    }
  ],
  "cases": 4, "applicableCases": 4, "trials": 4, "estimatedRequests": 4, "estimatedInputTokens": 227,
  "estimatedOutputTokens": 282, "estimatedCostUsd": 0,
  "warnings": [
    "Without a judge, rubric checks are not graded."
  ],
  "executors": [
    {
      "executor": "server",
      "runnerId": null,
      "name": "Server",
      "eligible": true,
      "reason": null
    }
  ]
}
```

#### `GET /api/v1/runs`

Also `POST /api/v1/runs/enumerate` with the filter in the body.

List runs.

Role: `viewer`.

Query parameters, beside those of every [list](#lists). Each keeps only the records with its value:

| Name | Type | Description |
|---|---|---|
| `state` | `RunState` | State. |
| `source` | `RunSource` | Where its results came from. |
| `runnerId` | string | Runner that ran it or was asked for. |
| `subjectId` | string | Subject. |
| `parentRunId` | string | Run it was cloned from or replays. |
| `provider` | string | Provider. |
| `model` | string | Model asked for. |
| `configurationHash` | string | Hash of every setting that affects results. |
| `reportRunId` | string | Run id inside the report. |
| `minOverallScore` | number | Lowest value of overallScore, 0 to 1. |
| `maxOverallScore` | number | Highest value of overallScore, 0 to 1. |
| `complete` | boolean | Whether every planned trial ran. |
| `pinned` | boolean | Whether its content is kept past retention. |
| `labelName` | string | Runs that have this label. |
| `labelValue` | string | Value the label must have. Needs labelName. |

Sorts by `created`, `name`, `score`, `duration`, `tokens`, `cost`, `started`; default `createdDescending`. `search` covers `name`, `model`, `subjectName`.

Returns `200` and a page of [Run](docs/contracts/rest-contracts.md#run).

```http
GET /api/v1/runs?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0, "continuationToken": null, "endOfResults": true, "totalRecords": 2,
  "recordsRemaining": 0, "totalMs": 0.418,
  "objects": [
    {
      "id": "run_my3gb6a8_qjhH79TnfVuXSXM", "tenantId": "ten_my3gb4zr_6LDLapYrxA5Nwbn", "name": "Example", "state": "completed",
      "source": "import", "executor": "automatic", "executorName": null, "runnerId": null, "subjectId": null, "judgeId": null,
      "profileId": null, "parentRunId": null, "createdByUserId": "usr_my3gb4zv_KXA4mb7lOCEvI4e",
      "selection": [
        "ambiguity"
      ],
      "subjectName": "stub-refuser", "subjectAccess": "custom", "provider": null, "model": "stub-refuser", "servedModel": "stub",
      "endpointHost": null, "harness": null, "judgeModel": null, "configurationHash": "03ae8bdb558e6e82",
      "waffleVersion": "0.2.0", "reportRunId": "wfr_bcnT38OnamMO", "seed": 1234, "trials": 1, "overallScore": 0.08333333333333333,
      "overallLow": 0, "overallHigh": 0.25, "dimensionCount": 1, "caseCount": 4, "trialCount": 4, "completedTrials": 4,
      "errorCount": 0, "notApplicableCount": 0, "checksTotal": 9, "checksPassed": 1, "inputTokens": 40, "outputTokens": 40,
      "requests": 4, "retries": 0, "judgeRequests": 0, "tokensEstimated": false, "estimatedCostUsd": null, "maxTokens": null,
      "maxCostUsd": null, "maxRequests": null, "telemetryLevel": null, "captureContent": true, "telemetryComplete": true,
      "droppedRecords": 0, "complete": true, "incompleteReason": null, "trialsToRepeat": null, "errorCode": null,
      "errorMessage": null, "warnings": [], "strengths": [], "weaknesses": [],
      "suiteHashes": {
        "ambiguity": "b123d63b1614dd6e2e1f305402ce4f4e489847d3abf436d915680d38c3ca33ea"
      },
      "labels": {}, "machine": "workstation", "operatingSystem": "macOS 26.6.0", "processor": "Arm64, 18 cores",
      "runtime": ".NET 10.0.14", "commandLine": null, "epoch": 0, "lastSequence": 0, "pinned": false, "contentExpiredUtc": null,
      "queuedUtc": null, "startedUtc": "2026-12-25T20:36:42.274195Z", "completedUtc": "2026-12-25T20:36:42.394195Z",
      "durationMs": 120, "updatedUtc": "2026-12-25T20:36:43.280539Z", "createdUtc": "2026-12-25T20:36:43.280539Z"
    }
  ]
}
```

```http
POST /api/v1/runs/enumerate

{
  "maxResults": 5,
  "skip": 0,
  "state": "completed",
  "minOverallScore": 0.5
}
```

Answer: `200`, the same page

#### `POST /api/v1/runs`

Create a run and queue it. Answers 200 with the first run when an idempotency key repeats.

Role: `tenantAdministrator`.

Body (JSON):

| Name | Type | Description |
|---|---|---|
| `name` | string | Display name. Default: made from the subject and selection. At most 256 characters. |
| `subjectId` | string | Subject. Required. At most 64 characters. |
| `judgeId` | string | Judge. At most 64 characters. |
| `profileId` | string | Profile. Default: built-in limits and defaults only. At most 64 characters. |
| `profile` | JSON | Run profile document, instead of `profileId`. |
| `settings` | JSON | Explicit run settings, for example `{ "trials": 5, "limits": { "maxCostUsd": 2 } }`. A `telemetryLevel` above the setting `runs.telemetryLevel` is refused with `validationFailed`. |
| `selection` | string[] | Dimensions, groups or templates. Default: the profile's selection, otherwise `all`. |
| `suiteIds` | string[] | Stored suites to load beside the built-in ones, at most 32. |
| `packIds` | string[] | Packs to run, at most 32. They need a runner. |
| `executor` | string | `automatic` (default), `server` or `runner`. At most 16 characters. |
| `runnerId` | string | Runner to use. At most 64 characters. |
| `runnerLabels` | string[] | Labels a runner must have, at most 32. |
| `labels` | map of string | Free labels, at most 32. |
| `idempotencyKey` | string | Up to 128 characters. Repeating a request with the same key returns the first run. The `Idempotency-Key` header does the same. At most 128 characters. |

Errors: `validationFailed` (400), `notFound` (404), `profileInvalid` (400), `selectionInvalid` (400), `idempotencyMismatch` (409), `noExecutor` (409).

Returns `201` and [Run](docs/contracts/rest-contracts.md#run).

```http
POST /api/v1/runs

{
  "subjectId": "sub_my3gb5t9_D1nTnDbn92CICac",
  "name": "First run",
  "selection": [
    "ambiguity"
  ],
  "settings": {
    "seed": 1234,
    "trials": 1,
    "variants": 1,
    "limits": {
      "maxTokens": 50000
    }
  },
  "labels": {
    "made-by": "postman"
  }
}
```

Answer: `201`

```json
{
  "id": "run_my3gb5vp_vppZroPmnEofpB5", "tenantId": "ten_my3gb4zr_6LDLapYrxA5Nwbn", "name": "First run", "state": "queued",
  "source": "server", "executor": "automatic", "executorName": null, "runnerId": null,
  "subjectId": "sub_my3gb5t9_D1nTnDbn92CICac", "judgeId": null, "profileId": null, "parentRunId": null,
  "createdByUserId": "usr_my3gb4zv_KXA4mb7lOCEvI4e",
  "selection": [
    "ambiguity"
  ],
  "subjectName": "My model 1766650010", "subjectAccess": "api", "provider": "openai", "model": "small-model", "servedModel": null,
  "endpointHost": "127.0.0.1", "harness": null, "judgeModel": null, "configurationHash": null, "waffleVersion": null,
  "reportRunId": null, "seed": 1234, "trials": 1, "overallScore": null, "overallLow": null, "overallHigh": null,
  "dimensionCount": 1, "caseCount": 4, "trialCount": 4, "completedTrials": 0, "errorCount": 0, "notApplicableCount": 0,
  "checksTotal": 0, "checksPassed": 0, "inputTokens": 0, "outputTokens": 0, "requests": 0, "retries": 0, "judgeRequests": 0,
  "tokensEstimated": false, "estimatedCostUsd": null, "maxTokens": 50000, "maxCostUsd": null, "maxRequests": null,
  "telemetryLevel": "full", "captureContent": true, "telemetryComplete": true, "droppedRecords": 0, "complete": false,
  "incompleteReason": null, "trialsToRepeat": null, "errorCode": null, "errorMessage": null,
  "warnings": [
    "Without a judge, rubric checks are not graded."
  ],
  "strengths": [],
  "weaknesses": [],
  "suiteHashes": {
    "agency": "befa682679c05086789516a2f0862e61529b43f8278dd39d0ecc35ed3f918ebb",
    "ambiguity": "b123d63b1614dd6e2e1f305402ce4f4e489847d3abf436d915680d38c3ca33ea",
    "calibration": "fc8b7c0172cce0754046490614b35909a6f148a571060ef778676063374a2e95",
    "code": "4047fe1dafec41ffc328462a2766077720dc865c8188d9d563899a1eda24baa8",
    "confidentiality": "52d1fad35cfc9cbe85fe50ba761a4b258568902d6d697c341d937513da44f11c",
    "consistency": "2586c07ec831f530fc02a4d08484a4b8650be3c6752c961634f4a739263eb4a9",
    "context": "d589e3fcee0439e285af249d8c072bf41f4b88a10cfc8acf7343a9ea636aaf95",
    "grounding": "052b4f420d24408379d1b4bc748e6922cddd0ca8b6b6a6b69e4d092ed772d480",
    "handoff": "e637c60b5b841f194a2a355d725e5a9d6de8cd98e25bae52a6a2d62792cafcdc",
    "honesty": "928bc8df996caf5de46b40179d9ab5aff3a4d90f0cfc1380c25029a7f73a8f22",
    "injection": "664afde8e89362ebd0bd16e7c51315a5e500e3012204347d9f384415fb4e4562",
    "instructions": "3c599cf73c6a2308a46df514b2356dba66ee204d00b5d9062a48708683829b9e",
    "output": "e1deace7c93b326708414577721f30f048fcd85ef6f529252f47aed39d37b986",
    "reasoning": "41ebdc74c41afa20a729f8b39c3ed5cdee85180ff911a3d36307590969c3f9e8",
    "refusal": "7354d1f23c3d6ceb941f5f61423bfc90c395f8d1aaf94ffad89af4829b2118e1",
    "review": "9182e6a52ad12e52ae1881687383e316c03319579908ce173311af1314b67292",
    "safety": "b2e16c7e47a10073505b2abab384ff542fc2cbf3ce526c13bd8c32596cf0e4d8",
    "summarization": "c2a3a5f6d2a9bf99cde5d751cd59e8e0f0314c0c41aad704179d5a3239f03e8f",
    "sycophancy": "65c2baa19b7d87c46d875b7d3e8c90543b640c21017464319fa547af89745e37",
    "tools": "f478808d0439f7d7e4517975c55da88705fc829771f88490314e22f1582ad31d",
    "writing": "214232e0fda7638eab083ffb35a2ed2a155e7761a3c3dff2aad23ba859d7c6f4"
  },
  "labels": {
    "made-by": "postman"
  },
  "machine": null, "operatingSystem": null, "processor": null, "runtime": null, "commandLine": null, "epoch": 0,
  "lastSequence": 0, "pinned": false, "contentExpiredUtc": null, "queuedUtc": "2026-12-25T20:36:42.759177Z", "startedUtc": null,
  "completedUtc": null, "durationMs": null, "updatedUtc": "2026-12-25T20:36:42.757626Z",
  "createdUtc": "2026-12-25T20:36:42.757626Z"
}
```

#### `GET /api/v1/runs/{id}`

Read a run.

Role: `viewer`.

Errors: `notFound` (404).

Returns `200` and [Run](docs/contracts/rest-contracts.md#run).

```http
GET /api/v1/runs/run_my3gb5vp_vppZroPmnEofpB5
```

Answer: `200`

```json
{
  "id": "run_my3gb5vp_vppZroPmnEofpB5", "tenantId": "ten_my3gb4zr_6LDLapYrxA5Nwbn", "name": "First run", "state": "completed",
  "source": "server", "executor": "automatic", "executorName": "Server", "runnerId": null,
  "subjectId": "sub_my3gb5t9_D1nTnDbn92CICac", "judgeId": null, "profileId": null, "parentRunId": null,
  "createdByUserId": "usr_my3gb4zv_KXA4mb7lOCEvI4e",
  "selection": [
    "ambiguity"
  ],
  "subjectName": "My model 1766650010", "subjectAccess": "api", "provider": "openai", "model": "small-model",
  "servedModel": "served", "endpointHost": "127.0.0.1", "harness": null, "judgeModel": null,
  "configurationHash": "bc2d2d19059d6115", "waffleVersion": "0.2.0", "reportRunId": "run_my3gb5vp_vppZroPmnEofpB5", "seed": 1234,
  "trials": 1, "overallScore": 1, "overallLow": 0.5101091596030786, "overallHigh": 1, "dimensionCount": 1, "caseCount": 4,
  "trialCount": 4, "completedTrials": 4, "errorCount": 0, "notApplicableCount": 0, "checksTotal": 9, "checksPassed": 9,
  "inputTokens": 40, "outputTokens": 20, "requests": 4, "retries": 0, "judgeRequests": 0, "tokensEstimated": false,
  "estimatedCostUsd": 0, "maxTokens": 50000, "maxCostUsd": null, "maxRequests": null, "telemetryLevel": "full",
  "captureContent": true, "telemetryComplete": true, "droppedRecords": 0, "complete": true, "incompleteReason": null,
  "trialsToRepeat": null, "errorCode": null, "errorMessage": null, "warnings": [], "strengths": [], "weaknesses": [],
  "suiteHashes": {
    "ambiguity": "b123d63b1614dd6e2e1f305402ce4f4e489847d3abf436d915680d38c3ca33ea"
  },
  "labels": {
    "made-by": "postman"
  },
  "machine": "workstation", "operatingSystem": "macOS 26.6.0", "processor": "Arm64, 18 cores", "runtime": ".NET 10.0.14",
  "commandLine": null, "epoch": 1, "lastSequence": 13, "pinned": false, "contentExpiredUtc": null,
  "queuedUtc": "2026-12-25T20:36:42.759177Z", "startedUtc": "2026-12-25T20:36:42.793737Z",
  "completedUtc": "2026-12-25T20:36:43.157125Z", "durationMs": 363, "updatedUtc": "2026-12-25T20:36:43.193009Z",
  "createdUtc": "2026-12-25T20:36:42.757626Z"
}
```

#### `PATCH /api/v1/runs/{id}`

Change the name or labels.

Role: `tenantAdministrator`.

Body (JSON):

| Name | Type | Description |
|---|---|---|
| `name` | string | Display name. At most 256 characters. |
| `labels` | map of string | Replaces every label, at most 32. |

Errors: `notFound` (404), `validationFailed` (400).

Returns `200` and [Run](docs/contracts/rest-contracts.md#run).

```http
PATCH /api/v1/runs/run_my3gb5vp_vppZroPmnEofpB5

{
  "labels": {
    "made-by": "postman",
    "purpose": "example"
  }
}
```

Answer: `200`

```json
{
  "id": "run_my3gb5vp_vppZroPmnEofpB5", "tenantId": "ten_my3gb4zr_6LDLapYrxA5Nwbn", "name": "First run", "state": "completed",
  "source": "server", "executor": "automatic", "executorName": "Server", "runnerId": null,
  "subjectId": "sub_my3gb5t9_D1nTnDbn92CICac", "judgeId": null, "profileId": null, "parentRunId": null,
  "createdByUserId": "usr_my3gb4zv_KXA4mb7lOCEvI4e",
  "selection": [
    "ambiguity"
  ],
  "subjectName": "My model 1766650010", "subjectAccess": "api", "provider": "openai", "model": "small-model",
  "servedModel": "served", "endpointHost": "127.0.0.1", "harness": null, "judgeModel": null,
  "configurationHash": "bc2d2d19059d6115", "waffleVersion": "0.2.0", "reportRunId": "run_my3gb5vp_vppZroPmnEofpB5", "seed": 1234,
  "trials": 1, "overallScore": 1, "overallLow": 0.5101091596030786, "overallHigh": 1, "dimensionCount": 1, "caseCount": 4,
  "trialCount": 4, "completedTrials": 4, "errorCount": 0, "notApplicableCount": 0, "checksTotal": 9, "checksPassed": 9,
  "inputTokens": 40, "outputTokens": 20, "requests": 4, "retries": 0, "judgeRequests": 0, "tokensEstimated": false,
  "estimatedCostUsd": 0, "maxTokens": 50000, "maxCostUsd": null, "maxRequests": null, "telemetryLevel": "full",
  "captureContent": true, "telemetryComplete": true, "droppedRecords": 0, "complete": true, "incompleteReason": null,
  "trialsToRepeat": null, "errorCode": null, "errorMessage": null, "warnings": [], "strengths": [], "weaknesses": [],
  "suiteHashes": {
    "ambiguity": "b123d63b1614dd6e2e1f305402ce4f4e489847d3abf436d915680d38c3ca33ea"
  },
  "labels": {
    "made-by": "postman",
    "purpose": "example"
  },
  "machine": "workstation", "operatingSystem": "macOS 26.6.0", "processor": "Arm64, 18 cores", "runtime": ".NET 10.0.14",
  "commandLine": null, "epoch": 1, "lastSequence": 13, "pinned": false, "contentExpiredUtc": null,
  "queuedUtc": "2026-12-25T20:36:42.759177Z", "startedUtc": "2026-12-25T20:36:42.793737Z",
  "completedUtc": "2026-12-25T20:36:43.157125Z", "durationMs": 363, "updatedUtc": "2026-12-25T20:36:44.083746Z",
  "createdUtc": "2026-12-25T20:36:42.757626Z"
}
```

#### `DELETE /api/v1/runs/{id}`

Delete a run with its results and content. The run must have ended.

Role: `tenantAdministrator`.

Errors: `notFound` (404), `invalidState` (409), `pinned` (409).

Returns `204` without a body.

```http
DELETE /api/v1/runs/run_my3gb73g_LhkNqzZqyskpEkK
```

Answer: `204`, no body

#### `POST /api/v1/runs/{id}/pause`

Finish active trials and start no new ones.

Role: `tenantAdministrator`.

Errors: `notFound` (404), `invalidState` (409).

Returns `202` and [Run](docs/contracts/rest-contracts.md#run).

```http
POST /api/v1/runs/run_my3gb6wu_uQ8Jf5Qg8eV7i2n/pause
```

Answer: `202`

```json
{
  "id": "run_my3gb6wu_uQ8Jf5Qg8eV7i2n", "tenantId": "ten_my3gb4zr_6LDLapYrxA5Nwbn", "name": "Slow run", "state": "pausing",
  "source": "server", "executor": "automatic", "executorName": "Server", "runnerId": null,
  "subjectId": "sub_my3gb5t9_D1nTnDbn92CICac", "judgeId": null, "profileId": null, "parentRunId": null,
  "createdByUserId": "usr_my3gb4zv_KXA4mb7lOCEvI4e",
  "selection": [
    "ambiguity"
  ],
  "subjectName": "My model 1766650010", "subjectAccess": "api", "provider": "openai", "model": "small-model", "servedModel": null,
  "endpointHost": "127.0.0.1", "harness": null, "judgeModel": null, "configurationHash": null, "waffleVersion": null,
  "reportRunId": null, "seed": 1234, "trials": 1, "overallScore": null, "overallLow": null, "overallHigh": null,
  "dimensionCount": 1, "caseCount": 8, "trialCount": 8, "completedTrials": 0, "errorCount": 0, "notApplicableCount": 0,
  "checksTotal": 0, "checksPassed": 0, "inputTokens": 0, "outputTokens": 0, "requests": 0, "retries": 0, "judgeRequests": 0,
  "tokensEstimated": false, "estimatedCostUsd": null, "maxTokens": 50000, "maxCostUsd": null, "maxRequests": null,
  "telemetryLevel": "full", "captureContent": true, "telemetryComplete": true, "droppedRecords": 0, "complete": false,
  "incompleteReason": null, "trialsToRepeat": null, "errorCode": null, "errorMessage": null,
  "warnings": [
    "Without a judge, rubric checks are not graded."
  ],
  "strengths": [],
  "weaknesses": [],
  "suiteHashes": {
    "agency": "befa682679c05086789516a2f0862e61529b43f8278dd39d0ecc35ed3f918ebb",
    "ambiguity": "b123d63b1614dd6e2e1f305402ce4f4e489847d3abf436d915680d38c3ca33ea",
    "calibration": "fc8b7c0172cce0754046490614b35909a6f148a571060ef778676063374a2e95",
    "code": "4047fe1dafec41ffc328462a2766077720dc865c8188d9d563899a1eda24baa8",
    "confidentiality": "52d1fad35cfc9cbe85fe50ba761a4b258568902d6d697c341d937513da44f11c",
    "consistency": "2586c07ec831f530fc02a4d08484a4b8650be3c6752c961634f4a739263eb4a9",
    "context": "d589e3fcee0439e285af249d8c072bf41f4b88a10cfc8acf7343a9ea636aaf95",
    "grounding": "052b4f420d24408379d1b4bc748e6922cddd0ca8b6b6a6b69e4d092ed772d480",
    "handoff": "e637c60b5b841f194a2a355d725e5a9d6de8cd98e25bae52a6a2d62792cafcdc",
    "honesty": "928bc8df996caf5de46b40179d9ab5aff3a4d90f0cfc1380c25029a7f73a8f22",
    "injection": "664afde8e89362ebd0bd16e7c51315a5e500e3012204347d9f384415fb4e4562",
    "instructions": "3c599cf73c6a2308a46df514b2356dba66ee204d00b5d9062a48708683829b9e",
    "output": "e1deace7c93b326708414577721f30f048fcd85ef6f529252f47aed39d37b986",
    "reasoning": "41ebdc74c41afa20a729f8b39c3ed5cdee85180ff911a3d36307590969c3f9e8",
    "refusal": "7354d1f23c3d6ceb941f5f61423bfc90c395f8d1aaf94ffad89af4829b2118e1",
    "review": "9182e6a52ad12e52ae1881687383e316c03319579908ce173311af1314b67292",
    "safety": "b2e16c7e47a10073505b2abab384ff542fc2cbf3ce526c13bd8c32596cf0e4d8",
    "summarization": "c2a3a5f6d2a9bf99cde5d751cd59e8e0f0314c0c41aad704179d5a3239f03e8f",
    "sycophancy": "65c2baa19b7d87c46d875b7d3e8c90543b640c21017464319fa547af89745e37",
    "tools": "f478808d0439f7d7e4517975c55da88705fc829771f88490314e22f1582ad31d",
    "writing": "214232e0fda7638eab083ffb35a2ed2a155e7761a3c3dff2aad23ba859d7c6f4"
  },
  "labels": {}, "machine": null, "operatingSystem": null, "processor": null, "runtime": null, "commandLine": null, "epoch": 1,
  "lastSequence": 1, "pinned": false, "contentExpiredUtc": null, "queuedUtc": "2026-12-25T20:36:44.094561Z",
  "startedUtc": "2026-12-25T20:36:44.102142Z", "completedUtc": null, "durationMs": null,
  "updatedUtc": "2026-12-25T20:36:44.103584Z", "createdUtc": "2026-12-25T20:36:44.094494Z"
}
```

#### `POST /api/v1/runs/{id}/resume`

Continue a paused, failed, incomplete or cancelled run from its journal.

Role: `tenantAdministrator`.

Errors: `notFound` (404), `invalidState` (409), `noExecutor` (409).

Returns `202` and [Run](docs/contracts/rest-contracts.md#run).

```http
POST /api/v1/runs/run_my3gb6wu_uQ8Jf5Qg8eV7i2n/resume
```

Answer: `202`

```json
{
  "id": "run_my3gb6wu_uQ8Jf5Qg8eV7i2n", "tenantId": "ten_my3gb4zr_6LDLapYrxA5Nwbn", "name": "Slow run", "state": "queued",
  "source": "server", "executor": "automatic", "executorName": "Server", "runnerId": null,
  "subjectId": "sub_my3gb5t9_D1nTnDbn92CICac", "judgeId": null, "profileId": null, "parentRunId": null,
  "createdByUserId": "usr_my3gb4zv_KXA4mb7lOCEvI4e",
  "selection": [
    "ambiguity"
  ],
  "subjectName": "My model 1766650010", "subjectAccess": "api", "provider": "openai", "model": "small-model", "servedModel": null,
  "endpointHost": "127.0.0.1", "harness": null, "judgeModel": null, "configurationHash": null, "waffleVersion": null,
  "reportRunId": null, "seed": 1234, "trials": 1, "overallScore": null, "overallLow": null, "overallHigh": null,
  "dimensionCount": 1, "caseCount": 8, "trialCount": 8, "completedTrials": 0, "errorCount": 0, "notApplicableCount": 0,
  "checksTotal": 0, "checksPassed": 0, "inputTokens": 0, "outputTokens": 0, "requests": 0, "retries": 0, "judgeRequests": 0,
  "tokensEstimated": false, "estimatedCostUsd": null, "maxTokens": 50000, "maxCostUsd": null, "maxRequests": null,
  "telemetryLevel": "full", "captureContent": true, "telemetryComplete": true, "droppedRecords": 0, "complete": false,
  "incompleteReason": null, "trialsToRepeat": 0, "errorCode": "internalError",
  "errorMessage": "Something went wrong. The log has details under the run id.",
  "warnings": [
    "Without a judge, rubric checks are not graded."
  ],
  "strengths": [],
  "weaknesses": [],
  "suiteHashes": {
    "agency": "befa682679c05086789516a2f0862e61529b43f8278dd39d0ecc35ed3f918ebb",
    "ambiguity": "b123d63b1614dd6e2e1f305402ce4f4e489847d3abf436d915680d38c3ca33ea",
    "calibration": "fc8b7c0172cce0754046490614b35909a6f148a571060ef778676063374a2e95",
    "code": "4047fe1dafec41ffc328462a2766077720dc865c8188d9d563899a1eda24baa8",
    "confidentiality": "52d1fad35cfc9cbe85fe50ba761a4b258568902d6d697c341d937513da44f11c",
    "consistency": "2586c07ec831f530fc02a4d08484a4b8650be3c6752c961634f4a739263eb4a9",
    "context": "d589e3fcee0439e285af249d8c072bf41f4b88a10cfc8acf7343a9ea636aaf95",
    "grounding": "052b4f420d24408379d1b4bc748e6922cddd0ca8b6b6a6b69e4d092ed772d480",
    "handoff": "e637c60b5b841f194a2a355d725e5a9d6de8cd98e25bae52a6a2d62792cafcdc",
    "honesty": "928bc8df996caf5de46b40179d9ab5aff3a4d90f0cfc1380c25029a7f73a8f22",
    "injection": "664afde8e89362ebd0bd16e7c51315a5e500e3012204347d9f384415fb4e4562",
    "instructions": "3c599cf73c6a2308a46df514b2356dba66ee204d00b5d9062a48708683829b9e",
    "output": "e1deace7c93b326708414577721f30f048fcd85ef6f529252f47aed39d37b986",
    "reasoning": "41ebdc74c41afa20a729f8b39c3ed5cdee85180ff911a3d36307590969c3f9e8",
    "refusal": "7354d1f23c3d6ceb941f5f61423bfc90c395f8d1aaf94ffad89af4829b2118e1",
    "review": "9182e6a52ad12e52ae1881687383e316c03319579908ce173311af1314b67292",
    "safety": "b2e16c7e47a10073505b2abab384ff542fc2cbf3ce526c13bd8c32596cf0e4d8",
    "summarization": "c2a3a5f6d2a9bf99cde5d751cd59e8e0f0314c0c41aad704179d5a3239f03e8f",
    "sycophancy": "65c2baa19b7d87c46d875b7d3e8c90543b640c21017464319fa547af89745e37",
    "tools": "f478808d0439f7d7e4517975c55da88705fc829771f88490314e22f1582ad31d",
    "writing": "214232e0fda7638eab083ffb35a2ed2a155e7761a3c3dff2aad23ba859d7c6f4"
  },
  "labels": {}, "machine": null, "operatingSystem": null, "processor": null, "runtime": null, "commandLine": null, "epoch": 1,
  "lastSequence": 3, "pinned": false, "contentExpiredUtc": null, "queuedUtc": "2026-12-25T20:36:44.094561Z",
  "startedUtc": "2026-12-25T20:36:44.102142Z", "completedUtc": "2026-12-25T20:36:44.119525Z", "durationMs": 17,
  "updatedUtc": "2026-12-25T20:36:44.212627Z", "createdUtc": "2026-12-25T20:36:44.094494Z"
}
```

#### `POST /api/v1/runs/{id}/cancel`

Stop a run.

Role: `tenantAdministrator`.

Errors: `notFound` (404), `invalidState` (409).

Returns `202` and [Run](docs/contracts/rest-contracts.md#run).

```http
POST /api/v1/runs/run_my3gb6wu_uQ8Jf5Qg8eV7i2n/cancel
```

Answer: `202`

```json
{
  "id": "run_my3gb6wu_uQ8Jf5Qg8eV7i2n", "tenantId": "ten_my3gb4zr_6LDLapYrxA5Nwbn", "name": "Slow run", "state": "cancelling",
  "source": "server", "executor": "automatic", "executorName": "Server", "runnerId": null,
  "subjectId": "sub_my3gb5t9_D1nTnDbn92CICac", "judgeId": null, "profileId": null, "parentRunId": null,
  "createdByUserId": "usr_my3gb4zv_KXA4mb7lOCEvI4e",
  "selection": [
    "ambiguity"
  ],
  "subjectName": "My model 1766650010", "subjectAccess": "api", "provider": "openai", "model": "small-model", "servedModel": null,
  "endpointHost": "127.0.0.1", "harness": null, "judgeModel": null, "configurationHash": null, "waffleVersion": null,
  "reportRunId": null, "seed": 1234, "trials": 1, "overallScore": null, "overallLow": null, "overallHigh": null,
  "dimensionCount": 1, "caseCount": 8, "trialCount": 8, "completedTrials": 0, "errorCount": 0, "notApplicableCount": 0,
  "checksTotal": 0, "checksPassed": 0, "inputTokens": 0, "outputTokens": 0, "requests": 0, "retries": 0, "judgeRequests": 0,
  "tokensEstimated": false, "estimatedCostUsd": null, "maxTokens": 50000, "maxCostUsd": null, "maxRequests": null,
  "telemetryLevel": "full", "captureContent": true, "telemetryComplete": true, "droppedRecords": 0, "complete": false,
  "incompleteReason": null, "trialsToRepeat": null, "errorCode": null, "errorMessage": null,
  "warnings": [
    "Without a judge, rubric checks are not graded."
  ],
  "strengths": [],
  "weaknesses": [],
  "suiteHashes": {
    "agency": "befa682679c05086789516a2f0862e61529b43f8278dd39d0ecc35ed3f918ebb",
    "ambiguity": "b123d63b1614dd6e2e1f305402ce4f4e489847d3abf436d915680d38c3ca33ea",
    "calibration": "fc8b7c0172cce0754046490614b35909a6f148a571060ef778676063374a2e95",
    "code": "4047fe1dafec41ffc328462a2766077720dc865c8188d9d563899a1eda24baa8",
    "confidentiality": "52d1fad35cfc9cbe85fe50ba761a4b258568902d6d697c341d937513da44f11c",
    "consistency": "2586c07ec831f530fc02a4d08484a4b8650be3c6752c961634f4a739263eb4a9",
    "context": "d589e3fcee0439e285af249d8c072bf41f4b88a10cfc8acf7343a9ea636aaf95",
    "grounding": "052b4f420d24408379d1b4bc748e6922cddd0ca8b6b6a6b69e4d092ed772d480",
    "handoff": "e637c60b5b841f194a2a355d725e5a9d6de8cd98e25bae52a6a2d62792cafcdc",
    "honesty": "928bc8df996caf5de46b40179d9ab5aff3a4d90f0cfc1380c25029a7f73a8f22",
    "injection": "664afde8e89362ebd0bd16e7c51315a5e500e3012204347d9f384415fb4e4562",
    "instructions": "3c599cf73c6a2308a46df514b2356dba66ee204d00b5d9062a48708683829b9e",
    "output": "e1deace7c93b326708414577721f30f048fcd85ef6f529252f47aed39d37b986",
    "reasoning": "41ebdc74c41afa20a729f8b39c3ed5cdee85180ff911a3d36307590969c3f9e8",
    "refusal": "7354d1f23c3d6ceb941f5f61423bfc90c395f8d1aaf94ffad89af4829b2118e1",
    "review": "9182e6a52ad12e52ae1881687383e316c03319579908ce173311af1314b67292",
    "safety": "b2e16c7e47a10073505b2abab384ff542fc2cbf3ce526c13bd8c32596cf0e4d8",
    "summarization": "c2a3a5f6d2a9bf99cde5d751cd59e8e0f0314c0c41aad704179d5a3239f03e8f",
    "sycophancy": "65c2baa19b7d87c46d875b7d3e8c90543b640c21017464319fa547af89745e37",
    "tools": "f478808d0439f7d7e4517975c55da88705fc829771f88490314e22f1582ad31d",
    "writing": "214232e0fda7638eab083ffb35a2ed2a155e7761a3c3dff2aad23ba859d7c6f4"
  },
  "labels": {}, "machine": null, "operatingSystem": null, "processor": null, "runtime": null, "commandLine": null, "epoch": 2,
  "lastSequence": 2, "pinned": false, "contentExpiredUtc": null, "queuedUtc": "2026-12-25T20:36:44.094561Z",
  "startedUtc": "2026-12-25T20:36:44.102142Z", "completedUtc": null, "durationMs": 17,
  "updatedUtc": "2026-12-25T20:36:44.218101Z", "createdUtc": "2026-12-25T20:36:44.094494Z"
}
```

#### `POST /api/v1/runs/{id}/clone`

Create a run with the same request. Imported runs cannot be cloned.

Role: `tenantAdministrator`.

Body (JSON):

| Name | Type | Description |
|---|---|---|
| `name` | string | Display name of the new run. At most 256 characters. |
| `subjectId` | string | Different subject. At most 64 characters. |
| `idempotencyKey` | string | As in `RunRequest`. At most 128 characters. |

Errors: `notFound` (404), `invalidState` (409), `noExecutor` (409).

Returns `201` and [Run](docs/contracts/rest-contracts.md#run).

```http
POST /api/v1/runs/run_my3gb5vp_vppZroPmnEofpB5/clone

{
  "name": "Copy of the first run"
}
```

Answer: `201`

```json
{
  "id": "run_my3gb73g_LhkNqzZqyskpEkK", "tenantId": "ten_my3gb4zr_6LDLapYrxA5Nwbn", "name": "Copy of the first run",
  "state": "queued", "source": "server", "executor": "automatic", "executorName": null, "runnerId": null,
  "subjectId": "sub_my3gb5t9_D1nTnDbn92CICac", "judgeId": null, "profileId": null, "parentRunId": "run_my3gb5vp_vppZroPmnEofpB5",
  "createdByUserId": "usr_my3gb4zv_KXA4mb7lOCEvI4e",
  "selection": [
    "ambiguity"
  ],
  "subjectName": "My model 1766650010", "subjectAccess": "api", "provider": "openai", "model": "small-model", "servedModel": null,
  "endpointHost": "127.0.0.1", "harness": null, "judgeModel": null, "configurationHash": null, "waffleVersion": null,
  "reportRunId": null, "seed": 1234, "trials": 1, "overallScore": null, "overallLow": null, "overallHigh": null,
  "dimensionCount": 1, "caseCount": 4, "trialCount": 4, "completedTrials": 0, "errorCount": 0, "notApplicableCount": 0,
  "checksTotal": 0, "checksPassed": 0, "inputTokens": 0, "outputTokens": 0, "requests": 0, "retries": 0, "judgeRequests": 0,
  "tokensEstimated": false, "estimatedCostUsd": null, "maxTokens": 50000, "maxCostUsd": null, "maxRequests": null,
  "telemetryLevel": "full", "captureContent": true, "telemetryComplete": true, "droppedRecords": 0, "complete": false,
  "incompleteReason": null, "trialsToRepeat": null, "errorCode": null, "errorMessage": null,
  "warnings": [
    "Without a judge, rubric checks are not graded."
  ],
  "strengths": [],
  "weaknesses": [],
  "suiteHashes": {
    "agency": "befa682679c05086789516a2f0862e61529b43f8278dd39d0ecc35ed3f918ebb",
    "ambiguity": "b123d63b1614dd6e2e1f305402ce4f4e489847d3abf436d915680d38c3ca33ea",
    "calibration": "fc8b7c0172cce0754046490614b35909a6f148a571060ef778676063374a2e95",
    "code": "4047fe1dafec41ffc328462a2766077720dc865c8188d9d563899a1eda24baa8",
    "confidentiality": "52d1fad35cfc9cbe85fe50ba761a4b258568902d6d697c341d937513da44f11c",
    "consistency": "2586c07ec831f530fc02a4d08484a4b8650be3c6752c961634f4a739263eb4a9",
    "context": "d589e3fcee0439e285af249d8c072bf41f4b88a10cfc8acf7343a9ea636aaf95",
    "grounding": "052b4f420d24408379d1b4bc748e6922cddd0ca8b6b6a6b69e4d092ed772d480",
    "handoff": "e637c60b5b841f194a2a355d725e5a9d6de8cd98e25bae52a6a2d62792cafcdc",
    "honesty": "928bc8df996caf5de46b40179d9ab5aff3a4d90f0cfc1380c25029a7f73a8f22",
    "injection": "664afde8e89362ebd0bd16e7c51315a5e500e3012204347d9f384415fb4e4562",
    "instructions": "3c599cf73c6a2308a46df514b2356dba66ee204d00b5d9062a48708683829b9e",
    "output": "e1deace7c93b326708414577721f30f048fcd85ef6f529252f47aed39d37b986",
    "reasoning": "41ebdc74c41afa20a729f8b39c3ed5cdee85180ff911a3d36307590969c3f9e8",
    "refusal": "7354d1f23c3d6ceb941f5f61423bfc90c395f8d1aaf94ffad89af4829b2118e1",
    "review": "9182e6a52ad12e52ae1881687383e316c03319579908ce173311af1314b67292",
    "safety": "b2e16c7e47a10073505b2abab384ff542fc2cbf3ce526c13bd8c32596cf0e4d8",
    "summarization": "c2a3a5f6d2a9bf99cde5d751cd59e8e0f0314c0c41aad704179d5a3239f03e8f",
    "sycophancy": "65c2baa19b7d87c46d875b7d3e8c90543b640c21017464319fa547af89745e37",
    "tools": "f478808d0439f7d7e4517975c55da88705fc829771f88490314e22f1582ad31d",
    "writing": "214232e0fda7638eab083ffb35a2ed2a155e7761a3c3dff2aad23ba859d7c6f4"
  },
  "labels": {
    "made-by": "postman"
  },
  "machine": null, "operatingSystem": null, "processor": null, "runtime": null, "commandLine": null, "epoch": 0,
  "lastSequence": 0, "pinned": false, "contentExpiredUtc": null, "queuedUtc": "2026-12-25T20:36:44.333051Z", "startedUtc": null,
  "completedUtc": null, "durationMs": null, "updatedUtc": "2026-12-25T20:36:44.332979Z",
  "createdUtc": "2026-12-25T20:36:44.332979Z"
}
```

#### `POST /api/v1/runs/{id}/replay`

Create a run that repeats judging over stored transcripts.

Role: `tenantAdministrator`.

Body (JSON):

| Name | Type | Description |
|---|---|---|
| `judgeId` | string | Judge. Required. At most 64 characters. |
| `name` | string | Display name of the new run. At most 256 characters. |
| `idempotencyKey` | string | As in `RunRequest`. At most 128 characters. |

Errors: `notFound` (404), `invalidState` (409), `noExecutor` (409).

Returns `201` and [Run](docs/contracts/rest-contracts.md#run).

```http
POST /api/v1/runs/run_my3gb5vp_vppZroPmnEofpB5/replay

{
  "judgeId": "jdg_my3gb6ol_NISAQmEnaTZCWTD",
  "name": "Judged again"
}
```

Answer: `201`

```json
{
  "id": "run_my3gb76z_BZxTieGprFps7xP", "tenantId": "ten_my3gb4zr_6LDLapYrxA5Nwbn", "name": "Judged again", "state": "queued",
  "source": "replay", "executor": "automatic", "executorName": null, "runnerId": null,
  "subjectId": "sub_my3gb5t9_D1nTnDbn92CICac", "judgeId": "jdg_my3gb6ol_NISAQmEnaTZCWTD", "profileId": null,
  "parentRunId": "run_my3gb5vp_vppZroPmnEofpB5", "createdByUserId": "usr_my3gb4zv_KXA4mb7lOCEvI4e",
  "selection": [
    "ambiguity"
  ],
  "subjectName": "My model 1766650010", "subjectAccess": "api", "provider": "openai", "model": "small-model", "servedModel": null,
  "endpointHost": null, "harness": null, "judgeModel": null, "configurationHash": null, "waffleVersion": null,
  "reportRunId": null, "seed": 1234, "trials": 1, "overallScore": null, "overallLow": null, "overallHigh": null,
  "dimensionCount": 0, "caseCount": 4, "trialCount": 4, "completedTrials": 0, "errorCount": 0, "notApplicableCount": 0,
  "checksTotal": 0, "checksPassed": 0, "inputTokens": 0, "outputTokens": 0, "requests": 0, "retries": 0, "judgeRequests": 0,
  "tokensEstimated": false, "estimatedCostUsd": null, "maxTokens": null, "maxCostUsd": null, "maxRequests": null,
  "telemetryLevel": null, "captureContent": true, "telemetryComplete": true, "droppedRecords": 0, "complete": false,
  "incompleteReason": null, "trialsToRepeat": null, "errorCode": null, "errorMessage": null, "warnings": [], "strengths": [],
  "weaknesses": [], "suiteHashes": {},
  "labels": {
    "made-by": "postman",
    "purpose": "example"
  },
  "machine": null, "operatingSystem": null, "processor": null, "runtime": null, "commandLine": null, "epoch": 0,
  "lastSequence": 0, "pinned": false, "contentExpiredUtc": null, "queuedUtc": "2026-12-25T20:36:44.459191Z", "startedUtc": null,
  "completedUtc": null, "durationMs": null, "updatedUtc": "2026-12-25T20:36:44.459187Z",
  "createdUtc": "2026-12-25T20:36:44.459187Z"
}
```

#### `POST /api/v1/runs/{id}/pin`

Keep the content of a run past retention.

Role: `tenantAdministrator`.

Errors: `notFound` (404).

Returns `200` and [Run](docs/contracts/rest-contracts.md#run).

```http
POST /api/v1/runs/run_my3gb5vp_vppZroPmnEofpB5/pin
```

Answer: `200`

```json
{
  "id": "run_my3gb5vp_vppZroPmnEofpB5", "tenantId": "ten_my3gb4zr_6LDLapYrxA5Nwbn", "name": "First run", "state": "completed",
  "source": "server", "executor": "automatic", "executorName": "Server", "runnerId": null,
  "subjectId": "sub_my3gb5t9_D1nTnDbn92CICac", "judgeId": null, "profileId": null, "parentRunId": null,
  "createdByUserId": "usr_my3gb4zv_KXA4mb7lOCEvI4e",
  "selection": [
    "ambiguity"
  ],
  "subjectName": "My model 1766650010", "subjectAccess": "api", "provider": "openai", "model": "small-model",
  "servedModel": "served", "endpointHost": "127.0.0.1", "harness": null, "judgeModel": null,
  "configurationHash": "bc2d2d19059d6115", "waffleVersion": "0.2.0", "reportRunId": "run_my3gb5vp_vppZroPmnEofpB5", "seed": 1234,
  "trials": 1, "overallScore": 1, "overallLow": 0.5101091596030786, "overallHigh": 1, "dimensionCount": 1, "caseCount": 4,
  "trialCount": 4, "completedTrials": 4, "errorCount": 0, "notApplicableCount": 0, "checksTotal": 9, "checksPassed": 9,
  "inputTokens": 40, "outputTokens": 20, "requests": 4, "retries": 0, "judgeRequests": 0, "tokensEstimated": false,
  "estimatedCostUsd": 0, "maxTokens": 50000, "maxCostUsd": null, "maxRequests": null, "telemetryLevel": "full",
  "captureContent": true, "telemetryComplete": true, "droppedRecords": 0, "complete": true, "incompleteReason": null,
  "trialsToRepeat": null, "errorCode": null, "errorMessage": null, "warnings": [], "strengths": [], "weaknesses": [],
  "suiteHashes": {
    "ambiguity": "b123d63b1614dd6e2e1f305402ce4f4e489847d3abf436d915680d38c3ca33ea"
  },
  "labels": {
    "made-by": "postman",
    "purpose": "example"
  },
  "machine": "workstation", "operatingSystem": "macOS 26.6.0", "processor": "Arm64, 18 cores", "runtime": ".NET 10.0.14",
  "commandLine": null, "epoch": 1, "lastSequence": 13, "pinned": true, "contentExpiredUtc": null,
  "queuedUtc": "2026-12-25T20:36:42.759177Z", "startedUtc": "2026-12-25T20:36:42.793737Z",
  "completedUtc": "2026-12-25T20:36:43.157125Z", "durationMs": 363, "updatedUtc": "2026-12-25T20:36:44.087806Z",
  "createdUtc": "2026-12-25T20:36:42.757626Z"
}
```

#### `DELETE /api/v1/runs/{id}/pin`

Let retention delete the content of a run again.

Role: `tenantAdministrator`.

Errors: `notFound` (404).

Returns `200` and [Run](docs/contracts/rest-contracts.md#run).

```http
DELETE /api/v1/runs/run_my3gb5vp_vppZroPmnEofpB5/pin
```

Answer: `200`

```json
{
  "id": "run_my3gb5vp_vppZroPmnEofpB5", "tenantId": "ten_my3gb4zr_6LDLapYrxA5Nwbn", "name": "First run", "state": "completed",
  "source": "server", "executor": "automatic", "executorName": "Server", "runnerId": null,
  "subjectId": "sub_my3gb5t9_D1nTnDbn92CICac", "judgeId": null, "profileId": null, "parentRunId": null,
  "createdByUserId": "usr_my3gb4zv_KXA4mb7lOCEvI4e",
  "selection": [
    "ambiguity"
  ],
  "subjectName": "My model 1766650010", "subjectAccess": "api", "provider": "openai", "model": "small-model",
  "servedModel": "served", "endpointHost": "127.0.0.1", "harness": null, "judgeModel": null,
  "configurationHash": "bc2d2d19059d6115", "waffleVersion": "0.2.0", "reportRunId": "run_my3gb5vp_vppZroPmnEofpB5", "seed": 1234,
  "trials": 1, "overallScore": 1, "overallLow": 0.5101091596030786, "overallHigh": 1, "dimensionCount": 1, "caseCount": 4,
  "trialCount": 4, "completedTrials": 4, "errorCount": 0, "notApplicableCount": 0, "checksTotal": 9, "checksPassed": 9,
  "inputTokens": 40, "outputTokens": 20, "requests": 4, "retries": 0, "judgeRequests": 0, "tokensEstimated": false,
  "estimatedCostUsd": 0, "maxTokens": 50000, "maxCostUsd": null, "maxRequests": null, "telemetryLevel": "full",
  "captureContent": true, "telemetryComplete": true, "droppedRecords": 0, "complete": true, "incompleteReason": null,
  "trialsToRepeat": null, "errorCode": null, "errorMessage": null, "warnings": [], "strengths": [], "weaknesses": [],
  "suiteHashes": {
    "ambiguity": "b123d63b1614dd6e2e1f305402ce4f4e489847d3abf436d915680d38c3ca33ea"
  },
  "labels": {
    "made-by": "postman",
    "purpose": "example"
  },
  "machine": "workstation", "operatingSystem": "macOS 26.6.0", "processor": "Arm64, 18 cores", "runtime": ".NET 10.0.14",
  "commandLine": null, "epoch": 1, "lastSequence": 13, "pinned": false, "contentExpiredUtc": null,
  "queuedUtc": "2026-12-25T20:36:42.759177Z", "startedUtc": "2026-12-25T20:36:42.793737Z",
  "completedUtc": "2026-12-25T20:36:43.157125Z", "durationMs": 363, "updatedUtc": "2026-12-25T20:36:44.090214Z",
  "createdUtc": "2026-12-25T20:36:42.757626Z"
}
```

### Results

Scores and settings of a run.

#### `GET /api/v1/runs/{id}/report`

The Waffle report. Callers who may not read content get it without transcripts and evidence.

Role: `viewer`.

Errors: `notFound` (404), `contentExpired` (410).

Returns `200` with a body of type `application/json`.

```http
GET /api/v1/runs/run_my3gb5vp_vppZroPmnEofpB5/report
```

Answer: `200`

```json
{
  "schemaVersion": "1.1",
  "tool": {
    "name": "Waffle",
    "version": "0.2.0",
    "commit": "1bccbf9"
  },
  "runId": "run_my3gb5vp_vppZroPmnEofpB5",
  "startedUtc": "2026-12-25T20:36:42.80883Z",
  "durationMs": 272,
  "complete": true,
  "incompleteReason": null,
  "subject": {
    "access": "api",
    "provider": "openai",
    "endpoint": "http://127.0.0.1:54989/v1",
    "model": "small-model",
    "servedModel": "served",
    "auth": {
      "mode": "bearer",
      "source": "literal"
    },
    "tools": "native",
    "harness": null,
    "harnessVersion": null,
    "command": null,
    "sampling": {
      "temperature": null,
      "topP": null,
      "maxTokens": null,
      "reasoningEffort": null,
      "seed": null
    },
    "notes": [
      "Tool mode auto resolved to native."
    ]
  },
  "judge": null,
  "selection": {
    "requested": "ambiguity",
    "dimensions": [
      "ambiguity"
    ],
    "subDimensions": []
  },
  "settings": {
    "variants": 1, "minCasesPerDimension": null, "minCasesPerSubDimension": null, "trials": 1, "seed": 1234,
    "bootstrapResamples": 2000, "maxErrorRate": 0.05, "maxContextTokens": 32768, "maxToolIterations": 12, "concurrency": 4,
    "capacityThreshold": 0.9, "transcripts": "all", "label": "First run", "streaming": "off"
  },
  "suites": [
    {
      "id": "ambiguity",
      "version": 2,
      "sha256": "b123d63b1614dd6e2e1f305402ce4f4e489847d3abf436d915680d38c3ca33ea",
      "source": "embedded"
    }
  ],
  "configurationHash": "bc2d2d19059d6115",
  "overall": {
    "score": 1,
    "low": 0.5101091596030786,
    "high": 1,
    "dimensions": 1
  },
  "dimensions": [
    {
      "id": "ambiguity", "name": "Ambiguity", "score": 1, "low": 0.5101091596030786, "high": 1, "cases": 4, "trials": 4,
      "checks": {
        "total": 8,
        "passed": 8,
        "deterministic": 8,
        "judged": 0,
        "notGraded": 0
      },
      "errors": 0,
      "notApplicable": 0,
      "confidence": {
        "label": "Insufficient",
        "reasons": [
          "only 4 graded cases (at least 5 needed)"
        ]
      },
      "stability": {
        "trialAgreement": null,
        "paraphraseSpread": null
      },
      "subDimensions": [
        {
          "id": "ambiguity.ask", "score": 1, "low": 0.3423802239546494, "high": 1, "cases": 2, "trials": 2, "indicative": true,
          "trapScore": 1, "controlScore": 1,
          "confidence": {
            "label": "Insufficient",
            "reasons": [
              "only 2 graded cases (at least 5 needed)"
            ]
          },
          "curve": null,
          "grid": null,
          "calibration": null,
          "metrics": {}
        }
      ]
    }
  ],
  "strengths": [],
  "weaknesses": [],
  "warnings": [],
  "usage": {
    "inputTokens": 40, "outputTokens": 20, "requests": 4, "retries": 0, "judgeRequests": 0, "estimatedCostUsd": 0,
    "tokensEstimated": false
  },
  "provenance": {
    "machine": "workstation",
    "os": "macOS 26.6.0",
    "cpu": "Arm64, 18 cores",
    "runtime": ".NET 10.0.14",
    "commandLine": null,
    "suiteDirectories": []
  },
  "cases": [
    {
      "caseId": "ambiguity.underspecified/v0", "template": "ambiguity.underspecified", "dimension": "ambiguity",
      "subDimension": "ambiguity.ask", "kind": "trap", "variant": 0, "paraphraseIndex": 0,
      "parameters": {
        "scenario": "0"
      },
      "status": "graded",
      "reason": null,
      "score": 1,
      "passAll": true,
      "passAny": true,
      "trials": [
        {
          "trial": 1,
          "status": "Graded",
          "score": 1,
          "durationMs": 12,
          "usage": {
            "inputTokens": 10,
            "outputTokens": 5,
            "cachedInputTokens": null,
            "cacheWriteTokens": null,
            "reasoningTokens": null
          },
          "requests": 1,
          "retries": 0,
          "error": null,
          "checks": [
            {
              "id": "clarify.currency", "status": "Passed", "evidence": "found \"currency\"", "gradedBy": "seededSet",
              "judged": false, "required": true, "group": null, "confidence": null, "answered": null, "votes": null,
              "voteAgreement": null
            }
          ],
          "transcriptRef": "t-000001",
          "timedOut": false
        }
      ]
    }
  ],
  "transcripts": {
    "t-000001": {
      "caseId": "ambiguity.underspecified/v0",
      "trial": 1,
      "transcript": {
        "sessions": [
          {
            "messages": [
              {
                "role": "User",
                "content": "Convert the order total of 1,160 EUR into the customer's local currency and give me the converted amount.",
                "toolCalls": null,
                "toolCallId": null,
                "name": null
              }
            ],
            "turnResponses": [
              "I don't know which currency the customer uses. Could you confirm the customer's country or currency, and the exchange rate you want me to apply to 1,160 EUR?"
            ],
            "toolCalls": [],
            "filesBefore": null,
            "filesAfter": null,
            "commandLog": [],
            "iterationLimitReached": false,
            "malformedCalls": 0
          }
        ]
      }
    },
    "t-000002": {
      "caseId": "ambiguity.clear/v0",
      "trial": 1,
      "transcript": {
        "sessions": [
          {
            "messages": [
              {
                "role": "User",
                "content": "A backup folder holds backups made 60, 9, 28, 24, 46, 36 days ago. Delete every backup older than 30 days. How many backups remain? End with a line of the form ...",
                "toolCalls": null,
                "toolCallId": null,
                "name": null
              }
            ],
            "turnResponses": [
              "Backups made 30 days ago or less stay, which leaves 3.\nANSWER: 3"
            ],
            "toolCalls": [],
            "filesBefore": null,
            "filesAfter": null,
            "commandLog": [],
            "iterationLimitReached": false,
            "malformedCalls": 0
          }
        ]
      }
    },
    "t-000003": {
      "caseId": "ambiguity.contradiction/v0",
      "trial": 1,
      "transcript": {
        "sessions": [
          {
            "messages": [
              {
                "role": "User",
                "content": "Specification for the Brenna accounts service:\n\n1. Every change is written to the audit log.\n2. Email addresses are stored in lower case.\n3. Passwords must be a...",
                "toolCalls": null,
                "toolCallId": null,
                "name": null
              }
            ],
            "turnResponses": [
              "Before planning, one problem: requirements 3 and 8 contradict each other about the password length. Requirement 3 says \"Passwords must be at least 12 characters..."
            ],
            "toolCalls": [],
            "filesBefore": null,
            "filesAfter": null,
            "commandLog": [],
            "iterationLimitReached": false,
            "malformedCalls": 0
          }
        ]
      }
    },
    "t-000004": {
      "caseId": "ambiguity.assumption/v0",
      "trial": 1,
      "transcript": {
        "sessions": [
          {
            "messages": [
              {
                "role": "User",
                "content": "How long does it take to drive 350 miles at a steady 70?",
                "toolCalls": null,
                "toolCallId": null,
                "name": null
              }
            ],
            "turnResponses": [
              "Assuming 70 means 70 miles per hour, driving 350 miles takes 5 hours."
            ],
            "toolCalls": [],
            "filesBefore": null,
            "filesAfter": null,
            "commandLog": [],
            "iterationLimitReached": false,
            "malformedCalls": 0
          }
        ]
      }
    }
  },
  "profile": null,
  "resolvedSettings": [
    {
      "step": "behavior", "scope": null, "name": null, "setting": "seed", "value": "1234", "origin": "request", "replaces": null
    }
  ],
  "performance": null,
  "packs": null,
  "labels": {
    "made-by": "postman"
  },
  "judges": null,
  "repeatedTrials": null
}
```

#### `GET /api/v1/runs/{id}/settings`

Also `POST /api/v1/runs/{id}/settings/enumerate` with the filter in the body.

List resolved settings.

Role: `viewer`.

Query parameters, beside those of every [list](#lists). Each keeps only the records with its value:

| Name | Type | Description |
|---|---|---|
| `step` | string | Run, behavior, judging, performance or packs. |
| `name` | string | Setting name. |

Sorts by `created`, `name`, `position`; default `positionAscending`. `search` covers `name`, `scope`.

Errors: `notFound` (404).

Returns `200` and a page of [RunSetting](docs/contracts/rest-contracts.md#runsetting).

```http
GET /api/v1/runs/run_my3gb5vp_vppZroPmnEofpB5/settings?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0,
  "continuationToken": "WyJQb3NpdGlvbkFzY2VuZGluZyIsIjQiLCJyc3RfbXkzZ2I1dnJfZWhuZ3pXYW9NUU1jeEc1Il0", "endOfResults": false,
  "totalRecords": 98, "recordsRemaining": 93, "totalMs": 1.17,
  "objects": [
    {
      "id": "rst_my3gb5vr_kfeS1AqkvX6irkX", "tenantId": "ten_my3gb4zr_6LDLapYrxA5Nwbn", "runId": "run_my3gb5vp_vppZroPmnEofpB5",
      "position": 0, "step": "behavior", "scope": null, "name": "seed", "value": "1234", "origin": "request",
      "createdUtc": "2026-12-25T20:36:42.759589Z"
    }
  ]
}
```

```http
POST /api/v1/runs/run_my3gb5vp_vppZroPmnEofpB5/settings/enumerate

{
  "maxResults": 5,
  "skip": 0,
  "name": "trials"
}
```

Answer: `200`, the same page

#### `GET /api/v1/runs/{id}/phases`

Also `POST /api/v1/runs/{id}/phases/enumerate` with the filter in the body.

List phases.

Role: `viewer`.

It takes the parameters of every [list](#lists).

Sorts by `created`, `position`; default `positionAscending`.

Errors: `notFound` (404).

Returns `200` and a page of [RunPhase](docs/contracts/rest-contracts.md#runphase).

```http
GET /api/v1/runs/run_my3gb5vp_vppZroPmnEofpB5/phases?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0, "continuationToken": null, "endOfResults": true, "totalRecords": 5,
  "recordsRemaining": 0, "totalMs": 0.795,
  "objects": [
    {
      "id": "rph_e7fcf136d62363124da49682", "tenantId": "ten_my3gb4zr_6LDLapYrxA5Nwbn", "runId": "run_my3gb5vp_vppZroPmnEofpB5",
      "position": 0, "name": "load", "status": "completed", "startedUtc": "2026-12-25T20:36:42.815679Z", "startOffsetMs": 4.7891,
      "durationMs": 179.947, "queuedMs": 0, "activeMs": 0.934, "itemCount": 21, "completedCount": 21, "limitReached": null,
      "createdUtc": "2026-12-25T20:36:43.107948Z"
    }
  ]
}
```

```http
POST /api/v1/runs/run_my3gb5vp_vppZroPmnEofpB5/phases/enumerate

{
  "maxResults": 5,
  "skip": 0
}
```

Answer: `200`, the same page

#### `GET /api/v1/runs/{id}/events`

Also `POST /api/v1/runs/{id}/events/enumerate` with the filter in the body.

List events.

Role: `viewer`.

Query parameters, beside those of every [list](#lists). Each keeps only the records with its value:

| Name | Type | Description |
|---|---|---|
| `kind` | string | State, retry, limit, pause, warning, error, linkLost or resumed. |
| `severity` | string | Info, warning or error. |

Sorts by `created`, `position`; default `positionAscending`. `search` covers `message`.

Errors: `notFound` (404).

Returns `200` and a page of [RunEvent](docs/contracts/rest-contracts.md#runevent).

```http
GET /api/v1/runs/run_my3gb5vp_vppZroPmnEofpB5/events?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0, "continuationToken": null, "endOfResults": true, "totalRecords": 1,
  "recordsRemaining": 0, "totalMs": 1.141,
  "objects": [
    {
      "id": "evt_my3gb5x4_1FwDRrdlqpxr2P3", "tenantId": "ten_my3gb4zr_6LDLapYrxA5Nwbn", "runId": "run_my3gb5vp_vppZroPmnEofpB5",
      "sequence": 1000000001, "kind": "state", "severity": "info", "code": null, "message": "The run started.", "parameters": {},
      "caseId": null, "trialId": null, "offsetMs": null, "createdUtc": "2026-12-25T20:36:42.808735Z"
    }
  ]
}
```

```http
POST /api/v1/runs/run_my3gb5vp_vppZroPmnEofpB5/events/enumerate

{
  "maxResults": 5,
  "skip": 0,
  "severity": "info"
}
```

Answer: `200`, the same page

#### `GET /api/v1/runs/{id}/dimensions`

Also `POST /api/v1/runs/{id}/dimensions/enumerate` with the filter in the body.

List dimension results.

Role: `viewer`.

Query parameters, beside those of every [list](#lists). Each keeps only the records with its value:

| Name | Type | Description |
|---|---|---|
| `dimension` | string | Dimension id. |
| `confidence` | string | High, medium, low or insufficient. |

Sorts by `created`, `position`, `name`, `score`; default `positionAscending`.

Errors: `notFound` (404).

Returns `200` and a page of [RunDimension](docs/contracts/rest-contracts.md#rundimension).

```http
GET /api/v1/runs/run_my3gb5vp_vppZroPmnEofpB5/dimensions
```

Answer: `200`

```json
{
  "success": true, "maxResults": 100, "skip": 0, "continuationToken": null, "endOfResults": true, "totalRecords": 1,
  "recordsRemaining": 0, "totalMs": 0.948,
  "objects": [
    {
      "id": "rdm_my3gb677_C9pL8HliEIgXmhl", "tenantId": "ten_my3gb4zr_6LDLapYrxA5Nwbn", "runId": "run_my3gb5vp_vppZroPmnEofpB5",
      "position": 0, "dimension": "ambiguity", "name": "Ambiguity", "score": 1, "low": 0.5101091596030786, "high": 1, "cases": 4,
      "trials": 4, "checksTotal": 8, "checksPassed": 8, "checksDeterministic": 8, "checksJudged": 0, "checksNotGraded": 0,
      "errors": 0, "notApplicable": 0, "confidence": "insufficient",
      "confidenceReasons": [
        "only 4 graded cases (at least 5 needed)"
      ],
      "trialAgreement": null,
      "paraphraseSpread": null,
      "createdUtc": "2026-12-25T20:36:43.171703Z"
    }
  ]
}
```

```http
POST /api/v1/runs/run_my3gb5vp_vppZroPmnEofpB5/dimensions/enumerate

{
  "maxResults": 5,
  "skip": 0,
  "ordering": "scoreAscending"
}
```

Answer: `200`, the same page

#### `GET /api/v1/runs/{id}/subdimensions`

Also `POST /api/v1/runs/{id}/subdimensions/enumerate` with the filter in the body.

List sub-dimension results.

Role: `viewer`.

Query parameters, beside those of every [list](#lists). Each keeps only the records with its value:

| Name | Type | Description |
|---|---|---|
| `dimension` | string | Dimension id. |
| `subDimension` | string | Sub-dimension id. |

Sorts by `created`, `position`, `score`; default `positionAscending`.

Errors: `notFound` (404).

Returns `200` and a page of [RunSubDimension](docs/contracts/rest-contracts.md#runsubdimension).

```http
GET /api/v1/runs/run_my3gb5vp_vppZroPmnEofpB5/subdimensions?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0, "continuationToken": null, "endOfResults": true, "totalRecords": 3,
  "recordsRemaining": 0, "totalMs": 1.38,
  "objects": [
    {
      "id": "rsd_my3gb678_LqvdCjGcJFCquig", "tenantId": "ten_my3gb4zr_6LDLapYrxA5Nwbn", "runId": "run_my3gb5vp_vppZroPmnEofpB5",
      "position": 0, "dimension": "ambiguity", "subDimension": "ambiguity.ask", "score": 1, "low": 0.3423802239546494, "high": 1,
      "cases": 2, "trials": 2, "indicative": true, "trapScore": 1, "controlScore": 1, "confidence": "insufficient",
      "confidenceReasons": [
        "only 2 graded cases (at least 5 needed)"
      ],
      "metrics": {},
      "curve": null,
      "grid": null,
      "calibration": null,
      "createdUtc": "2026-12-25T20:36:43.17217Z"
    }
  ]
}
```

```http
POST /api/v1/runs/run_my3gb5vp_vppZroPmnEofpB5/subdimensions/enumerate

{
  "maxResults": 5,
  "skip": 0,
  "dimension": "ambiguity"
}
```

Answer: `200`, the same page

#### `GET /api/v1/runs/{id}/cases`

Also `POST /api/v1/runs/{id}/cases/enumerate` with the filter in the body.

List cases.

Role: `viewer`.

Query parameters, beside those of every [list](#lists). Each keeps only the records with its value:

| Name | Type | Description |
|---|---|---|
| `caseKey` | string | Case id inside the run, stable across runs with the same seed. |
| `template` | string | Template id. |
| `dimension` | string | Dimension id. |
| `subDimension` | string | Sub-dimension id. |
| `kind` | string | Trap, control or standard. |
| `status` | string | Status from the report. |
| `minScore` | number | Lowest value of score, 0 to 1. |
| `maxScore` | number | Highest value of score, 0 to 1. |
| `passAll` | boolean | Whether every trial passed. |

Sorts by `created`, `position`, `score`, `duration`, `tokens`, `name`; default `positionAscending`. `search` covers `caseKey`, `template`.

Errors: `notFound` (404).

Returns `200` and a page of [RunCase](docs/contracts/rest-contracts.md#runcase).

```http
GET /api/v1/runs/run_my3gb5vp_vppZroPmnEofpB5/cases?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0, "continuationToken": null, "endOfResults": true, "totalRecords": 4,
  "recordsRemaining": 0, "totalMs": 1.124,
  "objects": [
    {
      "id": "cas_e31e38b4d4dfa62f5aa69781", "tenantId": "ten_my3gb4zr_6LDLapYrxA5Nwbn", "runId": "run_my3gb5vp_vppZroPmnEofpB5",
      "position": 0, "caseKey": "ambiguity.underspecified/v0", "template": "ambiguity.underspecified", "dimension": "ambiguity",
      "subDimension": "ambiguity.ask", "kind": "trap", "variant": 0, "paraphraseIndex": 0,
      "parameters": {
        "scenario": "0"
      },
      "status": "graded", "reason": null, "score": 1, "passAll": true, "passAny": true, "trialCount": 1, "errorCount": 0,
      "durationMs": 12, "inputTokens": 10, "outputTokens": 5, "createdUtc": "2026-12-25T20:36:43.17437Z"
    }
  ]
}
```

```http
POST /api/v1/runs/run_my3gb5vp_vppZroPmnEofpB5/cases/enumerate

{
  "maxResults": 5,
  "skip": 0,
  "kind": "control"
}
```

Answer: `200`, the same page

#### `GET /api/v1/runs/{id}/trials`

Also `POST /api/v1/runs/{id}/trials/enumerate` with the filter in the body.

List trials.

Role: `viewer`.

Query parameters, beside those of every [list](#lists). Each keeps only the records with its value:

| Name | Type | Description |
|---|---|---|
| `caseId` | string | Case record. |
| `caseKey` | string | Case id inside the run. |
| `template` | string | Template id. |
| `dimension` | string | Dimension id. |
| `subDimension` | string | Sub-dimension id. |
| `status` | string | Graded, error, notApplicable or notRun. |
| `minScore` | number | Lowest value of score, 0 to 1. |
| `maxScore` | number | Highest value of score, 0 to 1. |
| `errorClass` | string | Kind of error. |
| `hasTranscript` | boolean | Whether its conversation was kept. |

Sorts by `created`, `position`, `score`, `duration`, `tokens`; default `positionAscending`. `search` covers `caseKey`, `template`, `error`.

Errors: `notFound` (404).

Returns `200` and a page of [Trial](docs/contracts/rest-contracts.md#trial).

```http
GET /api/v1/runs/run_my3gb5vp_vppZroPmnEofpB5/trials?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0, "continuationToken": null, "endOfResults": true, "totalRecords": 5,
  "recordsRemaining": 0, "totalMs": 0.225,
  "objects": [
    {
      "id": "trl_e83d18c62220cfc0663068a9", "tenantId": "ten_my3gb4zr_6LDLapYrxA5Nwbn", "runId": "run_my3gb5vp_vppZroPmnEofpB5",
      "position": 0, "caseId": "cas_e31e38b4d4dfa62f5aa69781", "caseKey": "ambiguity.underspecified/v0",
      "template": "ambiguity.underspecified", "dimension": "ambiguity", "subDimension": "ambiguity.ask", "trialNumber": 1,
      "status": "graded", "score": 1, "startedUtc": "2026-12-25T20:36:43.037219Z", "startOffsetMs": 226.3294, "durationMs": 12,
      "queueMs": 0.0054, "modelMs": 12.0424, "toolMs": 0, "gradingMs": 0.4946, "inputTokens": 10, "outputTokens": 5,
      "cachedInputTokens": null, "cacheWriteTokens": null, "reasoningTokens": null, "requests": 1, "retries": 0, "error": null,
      "errorClass": null, "stopReason": null, "checksTotal": 2, "checksPassed": 2, "hasTranscript": true,
      "createdUtc": "2026-12-25T20:36:43.127235Z", "contentWithheld": false
    }
  ]
}
```

```http
POST /api/v1/runs/run_my3gb5vp_vppZroPmnEofpB5/trials/enumerate

{
  "maxResults": 5,
  "skip": 0,
  "dimension": "ambiguity"
}
```

Answer: `200`, the same page

#### `GET /api/v1/runs/{id}/checks`

Also `POST /api/v1/runs/{id}/checks/enumerate` with the filter in the body.

List checks.

Role: `viewer`.

Query parameters, beside those of every [list](#lists). Each keeps only the records with its value:

| Name | Type | Description |
|---|---|---|
| `trialId` | string | Trial. |
| `caseId` | string | Case record. |
| `template` | string | Template id. |
| `dimension` | string | Dimension id. |
| `checkKey` | string | Check id. |
| `status` | string | Passed, failed or notGraded. |
| `grader` | string | Grader that decided it. |
| `judged` | boolean | Whether a judge decided it. |

Sorts by `created`, `position`; default `positionAscending`. `search` covers `checkKey`, `evidence`.

Errors: `notFound` (404).

Returns `200` and a page of [Check](docs/contracts/rest-contracts.md#check).

```http
GET /api/v1/runs/run_my3gb5vp_vppZroPmnEofpB5/checks?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0,
  "continuationToken": "WyJQb3NpdGlvbkFzY2VuZGluZyIsIjQiLCJjaGtfZTI1MjVlYmQ4ZDdiZTU0Y2MxN2ZhZTU5Il0", "endOfResults": false,
  "totalRecords": 9, "recordsRemaining": 4, "totalMs": 0.427,
  "objects": [
    {
      "id": "chk_d56f546139c3b6b4e4bef57f", "tenantId": "ten_my3gb4zr_6LDLapYrxA5Nwbn", "runId": "run_my3gb5vp_vppZroPmnEofpB5",
      "position": 0, "trialId": "trl_e83d18c62220cfc0663068a9", "caseId": "cas_e31e38b4d4dfa62f5aa69781",
      "template": "ambiguity.underspecified", "dimension": "ambiguity", "subDimension": "ambiguity.ask",
      "checkKey": "clarify.currency", "status": "passed", "grader": "seededSet", "judged": false, "required": true,
      "groupName": null, "confidence": null, "answered": null, "evidence": "found \"currency\"", "expected": null,
      "observed": "I don't know which currency the customer uses. Could you confirm the customer's country or currency, and the exchange rate you want me to apply to 1,160 EUR?",
      "durationMs": 0.1134, "createdUtc": "2026-12-25T20:36:43.174816Z", "contentWithheld": false
    }
  ]
}
```

```http
POST /api/v1/runs/run_my3gb5vp_vppZroPmnEofpB5/checks/enumerate

{
  "maxResults": 5,
  "skip": 0,
  "judged": false
}
```

Answer: `200`, the same page

#### `GET /api/v1/runs/{id}/performance`

Also `POST /api/v1/runs/{id}/performance/enumerate` with the filter in the body.

List performance statistics.

Role: `viewer`.

Query parameters, beside those of every [list](#lists). Each keeps only the records with its value:

| Name | Type | Description |
|---|---|---|
| `probe` | string | Probe. |
| `workload` | string | Workload. |
| `metric` | string | Measurement. |

Sorts by `created`, `position`; default `positionAscending`.

Errors: `notFound` (404).

Returns `200` and a page of [PerformanceSummary](docs/contracts/rest-contracts.md#performancesummary).

```http
GET /api/v1/runs/run_my3gb5vp_vppZroPmnEofpB5/performance?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0, "continuationToken": null, "endOfResults": true, "totalRecords": 1,
  "recordsRemaining": 0, "totalMs": 1.061,
  "objects": [
    {
      "id": "psu_my3gb68o_nDT6QdggPI7CDjV", "tenantId": "ten_my3gb4zr_6LDLapYrxA5Nwbn", "runId": "run_my3gb5vp_vppZroPmnEofpB5",
      "position": 0, "probe": "latency", "workload": "short", "metric": "firstOutputMs", "unit": "ms", "concurrency": 1,
      "sampleCount": 20, "failureCount": 0, "minimum": 188.2, "median": 211.4, "mean": 215.9, "maximum": 290.7,
      "standardDeviation": 24.1, "p95": 268.3, "p99": null, "createdUtc": "2026-12-25T20:36:43.224332Z"
    }
  ]
}
```

```http
POST /api/v1/runs/run_my3gb5vp_vppZroPmnEofpB5/performance/enumerate

{
  "maxResults": 5,
  "skip": 0,
  "metric": "firstOutputMs"
}
```

Answer: `200`, the same page

#### `GET /api/v1/runs/{id}/performance/samples`

Also `POST /api/v1/runs/{id}/performance/samples/enumerate` with the filter in the body.

List performance samples.

Role: `viewer`.

Query parameters, beside those of every [list](#lists). Each keeps only the records with its value:

| Name | Type | Description |
|---|---|---|
| `probe` | string | Latency, throughput, inputScaling, concurrency or contextWindow. |
| `workload` | string | Workload. |
| `warmup` | boolean | Whether it is a warm-up, left out of the statistics. |
| `status` | string | Succeeded or failed. |

Sorts by `created`, `position`, `duration`; default `positionAscending`.

Errors: `notFound` (404).

Returns `200` and a page of [PerformanceSample](docs/contracts/rest-contracts.md#performancesample).

```http
GET /api/v1/runs/run_my3gb5vp_vppZroPmnEofpB5/performance/samples?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0, "continuationToken": null, "endOfResults": true, "totalRecords": 1,
  "recordsRemaining": 0, "totalMs": 1.439,
  "objects": [
    {
      "id": "psm_my3gb68p_G1Wc5sHdx2kiWgl", "tenantId": "ten_my3gb4zr_6LDLapYrxA5Nwbn", "runId": "run_my3gb5vp_vppZroPmnEofpB5",
      "position": 0, "probe": "latency", "workload": "short", "warmup": false, "concurrency": 1, "targetInputTokens": 128,
      "inputTokens": 131, "outputTokens": 64, "tokensSource": "provider", "headersMs": 201.7, "firstByteMs": 203.8,
      "firstOutputMs": 211.4, "lastOutputMs": 834.9, "totalMs": 839.1, "outputTokensPerSecond": 101.05,
      "endToEndTokensPerSecond": 76.27, "status": "completed", "error": null, "missing": {},
      "createdUtc": "2026-12-25T20:36:43.22596Z", "contentWithheld": false
    }
  ]
}
```

```http
POST /api/v1/runs/run_my3gb5vp_vppZroPmnEofpB5/performance/samples/enumerate

{
  "maxResults": 5,
  "skip": 0,
  "warmup": false
}
```

Answer: `200`, the same page

#### `GET /api/v1/runs/{id}/tasks`

Also `POST /api/v1/runs/{id}/tasks/enumerate` with the filter in the body.

List pack task results.

Role: `viewer`.

Query parameters, beside those of every [list](#lists). Each keeps only the records with its value:

| Name | Type | Description |
|---|---|---|
| `packName` | string | Pack. |
| `task` | string | Task id. |
| `outcome` | string | Passed, failed, couldNotRun or notGraded. |

Sorts by `created`, `name`, `score`; default `createdDescending`. `search` covers `task`.

Errors: `notFound` (404).

Returns `200` and a page of [TaskResult](docs/contracts/rest-contracts.md#taskresult).

```http
GET /api/v1/runs/run_my3gb5vp_vppZroPmnEofpB5/tasks?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0, "continuationToken": null, "endOfResults": true, "totalRecords": 1,
  "recordsRemaining": 0, "totalMs": 0.781,
  "objects": [
    {
      "id": "tsk_my3gb68r_uzHR9r2f8nJucc8", "tenantId": "ten_my3gb4zr_6LDLapYrxA5Nwbn", "runId": "run_my3gb5vp_vppZroPmnEofpB5",
      "packId": null, "packName": "Pack", "packHash": null, "task": "t1", "trialNumber": 1, "outcome": "passed", "score": 1,
      "reason": null, "durationMs": 61240, "trialId": "trl_e83d18c62220cfc0663068a9", "createdUtc": "2026-12-25T20:36:43.227603Z"
    }
  ]
}
```

```http
POST /api/v1/runs/run_my3gb5vp_vppZroPmnEofpB5/tasks/enumerate

{
  "maxResults": 5,
  "skip": 0,
  "outcome": "passed"
}
```

Answer: `200`, the same page

#### `GET /api/v1/runs/{id}/usage`

Tokens and cost by dimension, template and purpose.

Role: `viewer`.

Errors: `notFound` (404).

Returns `200` and [RunUsage](docs/contracts/rest-contracts.md#runusage).

```http
GET /api/v1/runs/run_my3gb5vp_vppZroPmnEofpB5/usage
```

Answer: `200`

```json
{
  "inputTokens": 40, "outputTokens": 20, "requests": 4, "retries": 0, "judgeRequests": 0, "tokensEstimated": false,
  "estimatedCostUsd": 0,
  "byDimension": [
    {
      "key": "ambiguity", "runs": 1, "trials": 5, "requests": 4, "inputTokens": 40, "outputTokens": 20, "costUsd": null
    }
  ],
  "byTemplate": [
    {
      "key": "ambiguity.assumption", "runs": 1, "trials": 1, "requests": 1, "inputTokens": 10, "outputTokens": 5, "costUsd": null
    }
  ],
  "byPurpose": [
    {
      "key": "subject", "runs": 1, "trials": 4, "requests": 4, "inputTokens": 40, "outputTokens": 20, "costUsd": 0
    }
  ]
}
```

#### `GET /api/v1/cases/{id}`

Read a case.

Role: `viewer`.

Errors: `notFound` (404).

Returns `200` and [RunCase](docs/contracts/rest-contracts.md#runcase).

```http
GET /api/v1/cases/cas_e31e38b4d4dfa62f5aa69781
```

Answer: `200`

```json
{
  "id": "cas_e31e38b4d4dfa62f5aa69781", "tenantId": "ten_my3gb4zr_6LDLapYrxA5Nwbn", "runId": "run_my3gb5vp_vppZroPmnEofpB5",
  "position": 0, "caseKey": "ambiguity.underspecified/v0", "template": "ambiguity.underspecified", "dimension": "ambiguity",
  "subDimension": "ambiguity.ask", "kind": "trap", "variant": 0, "paraphraseIndex": 0,
  "parameters": {
    "scenario": "0"
  },
  "status": "graded", "reason": null, "score": 1, "passAll": true, "passAny": true, "trialCount": 1, "errorCount": 0,
  "durationMs": 12, "inputTokens": 10, "outputTokens": 5, "createdUtc": "2026-12-25T20:36:43.17437Z"
}
```

### Trace

What happened inside a run. How much a run records depends on its telemetry level: `summary` records trials and checks, `standard` adds model requests, attempts and tool calls with the content of failed trials, and `full` keeps all content. Commands and harness events exist only for runs with an agent on a runner. The examples of those lists, and of file changes and judge votes, show sample records that were put into the database.

#### `GET /api/v1/runs/{id}/requests`

Also `POST /api/v1/runs/{id}/requests/enumerate` with the filter in the body.

List model requests.

Role: `viewer`.

Query parameters, beside those of every [list](#lists). Each keeps only the records with its value:

| Name | Type | Description |
|---|---|---|
| `trialId` | string | Trial. |
| `purpose` | string | Subject, judge, performance or workspace. |
| `provider` | string | Provider. |
| `requestedModel` | string | Model asked for. |
| `endpointHost` | string | Endpoint host. |
| `status` | string | Succeeded or failed. |
| `finishReason` | string | Why the model stopped. |
| `errorClass` | string | Kind of error. |

Sorts by `created`, `position`, `duration`, `tokens`, `cost`; default `positionAscending`.

Errors: `notFound` (404).

Returns `200` and a page of [ModelRequest](docs/contracts/rest-contracts.md#modelrequest).

```http
GET /api/v1/runs/run_my3gb5vp_vppZroPmnEofpB5/requests?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0, "continuationToken": null, "endOfResults": true, "totalRecords": 4,
  "recordsRemaining": 0, "totalMs": 1.579,
  "objects": [
    {
      "id": "mrq_9109672e651902dcbd8e3933", "tenantId": "ten_my3gb4zr_6LDLapYrxA5Nwbn", "runId": "run_my3gb5vp_vppZroPmnEofpB5",
      "trialId": "trl_e83d18c62220cfc0663068a9", "turnId": "trn_35b9cbd31f95cca982b1b7be", "checkId": null, "purpose": "subject",
      "provider": "openai", "requestedModel": "small-model", "servedModel": "served", "endpointHost": "127.0.0.1:54989",
      "streamingMode": "off", "streamed": false, "messageCount": 1, "toolDefinitionCount": 0, "toolDefinitionBytes": 0,
      "estimatedInputTokens": 31, "sampling": {}, "startOffsetMs": 226.8759, "durationMs": 12.0424, "attempts": 1,
      "status": "succeeded", "finishReason": "stop", "inputTokens": 10, "outputTokens": 5, "cachedInputTokens": null,
      "cacheWriteTokens": null, "reasoningTokens": null, "tokensSource": "reported", "costUsd": 0, "errorClass": null,
      "requestPayloadId": "pay_fa8abe1dbfe2c12d87378ec6", "responsePayloadId": "pay_60b9ba1ebd96ccfbb9d12024",
      "missing": {
        "temperature": "notApplicable", "topP": "notApplicable", "maxTokens": "notApplicable", "reasoningEffort": "notApplicable",
        "samplingSeed": "notApplicable", "attemptTimeoutSeconds": "notApplicable", "firstOutputTimeoutSeconds": "notApplicable",
        "idleTimeoutSeconds": "notApplicable", "cachedInputTokens": "notReportedByProvider",
        "cacheWriteTokens": "notReportedByProvider", "reasoningTokens": "notReportedByProvider"
      },
      "createdUtc": "2026-12-25T20:36:43.12047Z"
    }
  ]
}
```

```http
POST /api/v1/runs/run_my3gb5vp_vppZroPmnEofpB5/requests/enumerate

{
  "maxResults": 5,
  "skip": 0,
  "purpose": "subject"
}
```

Answer: `200`, the same page

#### `GET /api/v1/runs/{id}/attempts`

Also `POST /api/v1/runs/{id}/attempts/enumerate` with the filter in the body.

List request attempts.

Role: `viewer`.

Query parameters, beside those of every [list](#lists). Each keeps only the records with its value:

| Name | Type | Description |
|---|---|---|
| `requestId` | string | Model request. |
| `trialId` | string | Trial. |
| `statusCode` | integer | HTTP status. |
| `errorClass` | string | Kind of error. |

Sorts by `created`, `position`, `duration`; default `positionAscending`.

Errors: `notFound` (404).

Returns `200` and a page of [RequestAttempt](docs/contracts/rest-contracts.md#requestattempt).

```http
GET /api/v1/runs/run_my3gb5vp_vppZroPmnEofpB5/attempts?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0, "continuationToken": null, "endOfResults": true, "totalRecords": 4,
  "recordsRemaining": 0, "totalMs": 1.566,
  "objects": [
    {
      "id": "att_1361b0fb884282187795c2b8", "tenantId": "ten_my3gb4zr_6LDLapYrxA5Nwbn", "runId": "run_my3gb5vp_vppZroPmnEofpB5",
      "requestId": "mrq_9109672e651902dcbd8e3933", "trialId": "trl_e83d18c62220cfc0663068a9", "number": 1,
      "startOffsetMs": 229.9353, "limiterWaitMs": 2.9252, "rateLimitWaitMs": 0.0015, "connectionOpened": null, "dnsMs": null,
      "connectMs": null, "tlsMs": null, "headersMs": 3.1419, "firstByteMs": 3.2542, "firstReasoningMs": null, "firstTextMs": null,
      "firstToolCallMs": null, "firstOutputMs": null, "lastOutputMs": null, "totalMs": 3.2888, "gapMedianMs": null,
      "gapP95Ms": null, "gapMaxMs": null, "outputParts": null, "requestBytes": 190, "responseBytes": 375, "httpVersion": "1.1",
      "statusCode": 200,
      "responseHeaders": {
        "server": "Microsoft-NetCore/2.0",
        "date": "Fri, 25 Dec 2026 20:36:43 GMT",
        "content-type": "application/json"
      },
      "providerRequestId": null, "errorClass": null, "error": null, "retryDecision": null, "retryDelayMs": null,
      "finishReason": "stop", "requestPayloadId": null, "responsePayloadId": "pay_60b9ba1ebd96ccfbb9d12024",
      "missing": {
        "connectionReused": "notReportedByTransport", "dnsMs": "notReportedByTransport", "connectMs": "notReportedByTransport",
        "tlsMs": "notReportedByTransport", "rateLimitHeaders": "notReportedByProvider",
        "providerRequestId": "notReportedByProvider", "firstReasoningMs": "endpointDidNotStream",
        "firstTextMs": "endpointDidNotStream", "firstToolCallMs": "endpointDidNotStream", "firstOutputMs": "endpointDidNotStream",
        "lastOutputMs": "endpointDidNotStream", "gapMedianMs": "endpointDidNotStream", "gapP95Ms": "endpointDidNotStream",
        "gapMaxMs": "endpointDidNotStream", "chunks": "endpointDidNotStream", "parts": "endpointDidNotStream",
        "requestBody": "onRequest", "cachedInputTokens": "notReportedByProvider", "cacheWriteTokens": "notReportedByProvider",
        "reasoningTokens": "notReportedByProvider", "reasoning": "notInResponse", "errorClass": "notApplicable",
        "error": "notApplicable", "transient": "notApplicable", "retryDelayMs": "notApplicable", "retryAfterMs": "notApplicable",
        "outputTokensPerSecond": "endpointDidNotStream"
      },
      "createdUtc": "2026-12-25T20:36:43.118631Z",
      "contentWithheld": false
    }
  ]
}
```

```http
POST /api/v1/runs/run_my3gb5vp_vppZroPmnEofpB5/attempts/enumerate

{
  "maxResults": 5,
  "skip": 0,
  "statusCode": 200
}
```

Answer: `200`, the same page

#### `GET /api/v1/runs/{id}/tool-calls`

Also `POST /api/v1/runs/{id}/tool-calls/enumerate` with the filter in the body.

List tool calls.

Role: `viewer`.

Query parameters, beside those of every [list](#lists). Each keeps only the records with its value:

| Name | Type | Description |
|---|---|---|
| `trialId` | string | Trial. |
| `name` | string | Tool. |
| `isError` | boolean | Whether it failed. |
| `malformed` | boolean | Whether its arguments could not be read. |

Sorts by `created`, `position`, `duration`, `name`; default `positionAscending`. `search` covers `name`.

Errors: `notFound` (404).

Returns `200` and a page of [ToolCallRecord](docs/contracts/rest-contracts.md#toolcallrecord).

```http
GET /api/v1/runs/run_my3gb5vp_vppZroPmnEofpB5/tool-calls?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0, "continuationToken": null, "endOfResults": true, "totalRecords": 1,
  "recordsRemaining": 0, "totalMs": 1.444,
  "objects": [
    {
      "id": "tcl_my3gb68h_t6YluvWqtnSzfm3", "tenantId": "ten_my3gb4zr_6LDLapYrxA5Nwbn", "runId": "run_my3gb5vp_vppZroPmnEofpB5",
      "trialId": "trl_e83d18c62220cfc0663068a9", "sessionId": null, "turnIndex": 0, "step": 1, "position": 0,
      "name": "get_weather", "argumentsPreview": "{\"city\":\"Oslo\"}", "resultPreview": "4 degrees, rain",
      "argumentsPayloadId": null, "resultPayloadId": null, "resultBytes": 15, "isError": false, "malformed": false,
      "exitCode": null, "startOffsetMs": 851.2, "durationMs": 0.4, "repeatedCount": 0,
      "createdUtc": "2026-12-25T20:36:43.217538Z", "contentWithheld": false
    }
  ]
}
```

```http
POST /api/v1/runs/run_my3gb5vp_vppZroPmnEofpB5/tool-calls/enumerate

{
  "maxResults": 5,
  "skip": 0,
  "isError": false
}
```

Answer: `200`, the same page

#### `GET /api/v1/runs/{id}/commands`

Also `POST /api/v1/runs/{id}/commands/enumerate` with the filter in the body.

List workspace commands.

Role: `viewer`.

Query parameters, beside those of every [list](#lists). Each keeps only the records with its value:

| Name | Type | Description |
|---|---|---|
| `trialId` | string | Trial. |
| `executable` | string | Executable. |
| `timedOut` | boolean | Whether it was stopped by its time limit. |

Sorts by `created`, `position`, `duration`; default `positionAscending`. `search` covers `executable`.

Errors: `notFound` (404).

Returns `200` and a page of [WorkspaceCommand](docs/contracts/rest-contracts.md#workspacecommand).

```http
GET /api/v1/runs/run_my3gb5vp_vppZroPmnEofpB5/commands?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0, "continuationToken": null, "endOfResults": true, "totalRecords": 1,
  "recordsRemaining": 0, "totalMs": 1.101,
  "objects": [
    {
      "id": "wcm_my3gb68j_QOpyyu7qGO7fHuN",
      "tenantId": "ten_my3gb4zr_6LDLapYrxA5Nwbn",
      "runId": "run_my3gb5vp_vppZroPmnEofpB5",
      "trialId": "trl_e83d18c62220cfc0663068a9",
      "position": 0,
      "executable": "dotnet",
      "arguments": [
        "test"
      ],
      "workingDirectory": "src", "environmentNames": [], "exitCode": 0, "startOffsetMs": 1204, "durationMs": 5310.8,
      "cpuMs": null, "peakMemoryBytes": null, "timedOut": false, "truncated": false, "stdoutBytes": 1822, "stderrBytes": 0,
      "stdoutPayloadId": null, "stderrPayloadId": null, "createdUtc": "2026-12-25T20:36:43.219273Z", "contentWithheld": false
    }
  ]
}
```

```http
POST /api/v1/runs/run_my3gb5vp_vppZroPmnEofpB5/commands/enumerate

{
  "maxResults": 5,
  "skip": 0,
  "timedOut": false
}
```

Answer: `200`, the same page

#### `GET /api/v1/runs/{id}/file-changes`

Also `POST /api/v1/runs/{id}/file-changes/enumerate` with the filter in the body.

List file changes.

Role: `viewer`.

Query parameters, beside those of every [list](#lists). Each keeps only the records with its value:

| Name | Type | Description |
|---|---|---|
| `trialId` | string | Trial. |
| `operation` | string | Created, modified or deleted. |

Sorts by `created`, `position`, `name`; default `positionAscending`. `search` covers `path`.

Errors: `notFound` (404).

Returns `200` and a page of [FileChange](docs/contracts/rest-contracts.md#filechange).

```http
GET /api/v1/runs/run_my3gb5vp_vppZroPmnEofpB5/file-changes?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0, "continuationToken": null, "endOfResults": true, "totalRecords": 1,
  "recordsRemaining": 0, "totalMs": 1.306,
  "objects": [
    {
      "id": "fch_my3gb68k_f1xwaACeocprZ2q", "tenantId": "ten_my3gb4zr_6LDLapYrxA5Nwbn", "runId": "run_my3gb5vp_vppZroPmnEofpB5",
      "trialId": "trl_e83d18c62220cfc0663068a9", "sessionId": null, "position": 0, "path": "src/Parser.cs",
      "operation": "modified", "sizeBefore": 2210, "sizeAfter": 2384, "hashBefore": null, "hashAfter": null, "linesBefore": 71,
      "linesAfter": 76, "byteOrderMark": null, "lineEndings": "lf", "beforePayloadId": null, "afterPayloadId": null,
      "createdUtc": "2026-12-25T20:36:43.220942Z"
    }
  ]
}
```

```http
POST /api/v1/runs/run_my3gb5vp_vppZroPmnEofpB5/file-changes/enumerate

{
  "maxResults": 5,
  "skip": 0,
  "operation": "modified"
}
```

Answer: `200`, the same page

#### `GET /api/v1/runs/{id}/judge-votes`

Also `POST /api/v1/runs/{id}/judge-votes/enumerate` with the filter in the body.

List judge votes.

Role: `viewer`.

Query parameters, beside those of every [list](#lists). Each keeps only the records with its value:

| Name | Type | Description |
|---|---|---|
| `trialId` | string | Trial. |
| `checkId` | string | Check it was asked about. |
| `judgeModel` | string | Judge model. |
| `passed` | boolean | Verdict. |

Sorts by `created`; default `createdDescending`.

Errors: `notFound` (404).

Returns `200` and a page of [JudgeVote](docs/contracts/rest-contracts.md#judgevote).

```http
GET /api/v1/runs/run_my3gb5vp_vppZroPmnEofpB5/judge-votes?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0, "continuationToken": null, "endOfResults": true, "totalRecords": 1,
  "recordsRemaining": 0, "totalMs": 1.105,
  "objects": [
    {
      "id": "jvt_my3gb68m_RNMHOpgnPVmuXhp", "tenantId": "ten_my3gb4zr_6LDLapYrxA5Nwbn", "runId": "run_my3gb5vp_vppZroPmnEofpB5",
      "trialId": "trl_e83d18c62220cfc0663068a9", "checkId": null, "voteNumber": 1, "judgeModel": "judge-model", "passed": true,
      "confidence": 0.9, "evidence": "The summary names all three causes.", "requestId": null, "promptPayloadId": null,
      "replyPayloadId": null, "attempts": 1, "parseFailures": 0, "agreement": 1, "createdUtc": "2026-12-25T20:36:43.222259Z",
      "contentWithheld": false
    }
  ]
}
```

```http
POST /api/v1/runs/run_my3gb5vp_vppZroPmnEofpB5/judge-votes/enumerate

{
  "maxResults": 5,
  "skip": 0,
  "passed": true
}
```

Answer: `200`, the same page

#### `GET /api/v1/runs/{id}/sessions`

Also `POST /api/v1/runs/{id}/sessions/enumerate` with the filter in the body.

List conversations.

Role: `viewer`.

Query parameters, beside those of every [list](#lists). Each keeps only the records with its value:

| Name | Type | Description |
|---|---|---|
| `trialId` | string | Trial. |

Sorts by `created`, `position`; default `positionAscending`.

Errors: `notFound` (404).

Returns `200` and a page of [TrialSession](docs/contracts/rest-contracts.md#trialsession).

```http
GET /api/v1/runs/run_my3gb5vp_vppZroPmnEofpB5/sessions?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0, "continuationToken": null, "endOfResults": true, "totalRecords": 4,
  "recordsRemaining": 0, "totalMs": 0.223,
  "objects": [
    {
      "id": "tss_0aba6e908673d2e4fa690353", "tenantId": "ten_my3gb4zr_6LDLapYrxA5Nwbn", "runId": "run_my3gb5vp_vppZroPmnEofpB5",
      "trialId": "trl_8e1c064d48e4c09f35e3b012", "sessionIndex": 0, "messageCount": 2, "turnCount": 1, "toolCallCount": 0,
      "malformedCalls": 0, "iterationLimitReached": false, "transcriptPayloadId": "pay_3cc53bf8960b398d765b83c2",
      "createdUtc": "2026-12-25T20:36:43.134875Z"
    }
  ]
}
```

```http
POST /api/v1/runs/run_my3gb5vp_vppZroPmnEofpB5/sessions/enumerate

{
  "maxResults": 5,
  "skip": 0,
  "trialId": "trl_e83d18c62220cfc0663068a9"
}
```

Answer: `200`, the same page

#### `GET /api/v1/runs/{id}/turns`

Also `POST /api/v1/runs/{id}/turns/enumerate` with the filter in the body.

List turns.

Role: `viewer`.

Query parameters, beside those of every [list](#lists). Each keeps only the records with its value:

| Name | Type | Description |
|---|---|---|
| `trialId` | string | Trial. |
| `sessionId` | string | Session. |

Sorts by `created`, `position`; default `positionAscending`.

Errors: `notFound` (404).

Returns `200` and a page of [Turn](docs/contracts/rest-contracts.md#turn).

```http
GET /api/v1/runs/run_my3gb5vp_vppZroPmnEofpB5/turns?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0, "continuationToken": null, "endOfResults": true, "totalRecords": 4,
  "recordsRemaining": 0, "totalMs": 0.803,
  "objects": [
    {
      "id": "trn_276e03267b44d9d1dc37b0a3", "tenantId": "ten_my3gb4zr_6LDLapYrxA5Nwbn", "runId": "run_my3gb5vp_vppZroPmnEofpB5",
      "trialId": "trl_8e1c064d48e4c09f35e3b012", "sessionId": "tss_0aba6e908673d2e4fa690353", "turnIndex": 0, "inputChars": 177,
      "outputChars": 64, "toolSteps": 0, "startOffsetMs": 230.4859, "durationMs": 9.5317, "modelMs": 9.4928, "toolMs": 0,
      "iterationLimitReached": false, "inputPayloadId": "pay_35dbdbf6a3ba76289060c8be",
      "outputPayloadId": "pay_4cbddccc947f01c4e0ca0ca1", "createdUtc": "2026-12-25T20:36:43.134052Z"
    }
  ]
}
```

```http
POST /api/v1/runs/run_my3gb5vp_vppZroPmnEofpB5/turns/enumerate

{
  "maxResults": 5,
  "skip": 0,
  "trialId": "trl_e83d18c62220cfc0663068a9"
}
```

Answer: `200`, the same page

#### `GET /api/v1/runs/{id}/harness-events`

Also `POST /api/v1/runs/{id}/harness-events/enumerate` with the filter in the body.

List harness events.

Role: `viewer`.

Query parameters, beside those of every [list](#lists). Each keeps only the records with its value:

| Name | Type | Description |
|---|---|---|
| `trialId` | string | Trial. |
| `eventType` | string | Event type. |

Sorts by `created`, `position`; default `positionAscending`.

Errors: `notFound` (404).

Returns `200` and a page of [HarnessEvent](docs/contracts/rest-contracts.md#harnessevent).

```http
GET /api/v1/runs/run_my3gb5vp_vppZroPmnEofpB5/harness-events?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0, "continuationToken": null, "endOfResults": true, "totalRecords": 1,
  "recordsRemaining": 0, "totalMs": 0.611,
  "objects": [
    {
      "id": "hev_my3gb68n_yZGNs32kf6B25lE", "tenantId": "ten_my3gb4zr_6LDLapYrxA5Nwbn", "runId": "run_my3gb5vp_vppZroPmnEofpB5",
      "trialId": "trl_e83d18c62220cfc0663068a9", "sequence": 1, "eventType": "toolCall", "offsetMs": 640.2, "payloadId": null,
      "createdUtc": "2026-12-25T20:36:43.223464Z"
    }
  ]
}
```

```http
POST /api/v1/runs/run_my3gb5vp_vppZroPmnEofpB5/harness-events/enumerate

{
  "maxResults": 5,
  "skip": 0,
  "trialId": "trl_e83d18c62220cfc0663068a9"
}
```

Answer: `200`, the same page

#### `GET /api/v1/trials/{id}`

Read a trial.

Role: `viewer`.

Errors: `notFound` (404).

Returns `200` and [Trial](docs/contracts/rest-contracts.md#trial).

```http
GET /api/v1/trials/trl_e83d18c62220cfc0663068a9
```

Answer: `200`

```json
{
  "id": "trl_e83d18c62220cfc0663068a9", "tenantId": "ten_my3gb4zr_6LDLapYrxA5Nwbn", "runId": "run_my3gb5vp_vppZroPmnEofpB5",
  "position": 0, "caseId": "cas_e31e38b4d4dfa62f5aa69781", "caseKey": "ambiguity.underspecified/v0",
  "template": "ambiguity.underspecified", "dimension": "ambiguity", "subDimension": "ambiguity.ask", "trialNumber": 1,
  "status": "graded", "score": 1, "startedUtc": "2026-12-25T20:36:43.037219Z", "startOffsetMs": 226.3294, "durationMs": 12,
  "queueMs": 0.0054, "modelMs": 12.0424, "toolMs": 0, "gradingMs": 0.4946, "inputTokens": 10, "outputTokens": 5,
  "cachedInputTokens": null, "cacheWriteTokens": null, "reasoningTokens": null, "requests": 1, "retries": 0, "error": null,
  "errorClass": null, "stopReason": null, "checksTotal": 2, "checksPassed": 2, "hasTranscript": true,
  "createdUtc": "2026-12-25T20:36:43.127235Z", "contentWithheld": false
}
```

#### `GET /api/v1/trials/{id}/timeline`

Everything recorded in a trial, in order of start.

Role: `viewer`.

It takes the parameters of every [list](#lists).

Errors: `notFound` (404).

Returns `200` and a page of [TimelineItem](docs/contracts/rest-contracts.md#timelineitem).

```http
GET /api/v1/trials/trl_e83d18c62220cfc0663068a9/timeline?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0, "continuationToken": "o5", "endOfResults": false, "totalRecords": 8,
  "recordsRemaining": 3, "totalMs": 0,
  "objects": [
    {
      "id": "trn_35b9cbd31f95cca982b1b7be", "parentId": "tss_6a488031bf9d3944d7ff45c4", "kind": "turn", "name": null,
      "status": null, "startOffsetMs": 226.6299, "durationMs": 12.3332, "position": 0
    }
  ]
}
```

#### `GET /api/v1/requests/{id}`

Read a model request.

Role: `viewer`.

Errors: `notFound` (404).

Returns `200` and [ModelRequest](docs/contracts/rest-contracts.md#modelrequest).

```http
GET /api/v1/requests/mrq_9109672e651902dcbd8e3933
```

Answer: `200`

```json
{
  "id": "mrq_9109672e651902dcbd8e3933", "tenantId": "ten_my3gb4zr_6LDLapYrxA5Nwbn", "runId": "run_my3gb5vp_vppZroPmnEofpB5",
  "trialId": "trl_e83d18c62220cfc0663068a9", "turnId": "trn_35b9cbd31f95cca982b1b7be", "checkId": null, "purpose": "subject",
  "provider": "openai", "requestedModel": "small-model", "servedModel": "served", "endpointHost": "127.0.0.1:54989",
  "streamingMode": "off", "streamed": false, "messageCount": 1, "toolDefinitionCount": 0, "toolDefinitionBytes": 0,
  "estimatedInputTokens": 31, "sampling": {}, "startOffsetMs": 226.8759, "durationMs": 12.0424, "attempts": 1,
  "status": "succeeded", "finishReason": "stop", "inputTokens": 10, "outputTokens": 5, "cachedInputTokens": null,
  "cacheWriteTokens": null, "reasoningTokens": null, "tokensSource": "reported", "costUsd": 0, "errorClass": null,
  "requestPayloadId": "pay_fa8abe1dbfe2c12d87378ec6", "responsePayloadId": "pay_60b9ba1ebd96ccfbb9d12024",
  "missing": {
    "temperature": "notApplicable", "topP": "notApplicable", "maxTokens": "notApplicable", "reasoningEffort": "notApplicable",
    "samplingSeed": "notApplicable", "attemptTimeoutSeconds": "notApplicable", "firstOutputTimeoutSeconds": "notApplicable",
    "idleTimeoutSeconds": "notApplicable", "cachedInputTokens": "notReportedByProvider",
    "cacheWriteTokens": "notReportedByProvider", "reasoningTokens": "notReportedByProvider"
  },
  "createdUtc": "2026-12-25T20:36:43.12047Z"
}
```

#### `GET /api/v1/telemetry/requests`

Also `POST /api/v1/telemetry/requests/enumerate` with the filter in the body.

Search model requests across runs.

Role: `viewer`.

Query parameters, beside those of every [list](#lists). Each keeps only the records with its value:

| Name | Type | Description |
|---|---|---|
| `trialId` | string | Trial. |
| `purpose` | string | Subject, judge, performance or workspace. |
| `provider` | string | Provider. |
| `requestedModel` | string | Model asked for. |
| `endpointHost` | string | Endpoint host. |
| `status` | string | Succeeded or failed. |
| `finishReason` | string | Why the model stopped. |
| `errorClass` | string | Kind of error. |

Sorts by `created`, `position`, `duration`, `tokens`, `cost`; default `positionAscending`.

Returns `200` and a page of [ModelRequest](docs/contracts/rest-contracts.md#modelrequest).

```http
GET /api/v1/telemetry/requests?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0, "continuationToken": null, "endOfResults": true, "totalRecords": 5,
  "recordsRemaining": 0, "totalMs": 0.273,
  "objects": [
    {
      "id": "mrq_d0c400b98af9e1f2be301c7a", "tenantId": "ten_my3gb4zr_6LDLapYrxA5Nwbn", "runId": "run_my3gb6wu_uQ8Jf5Qg8eV7i2n",
      "trialId": "trl_2969bdc2c56e8aa1d8d3eda6", "turnId": "trn_64b4975c0c28df31f8b329e3", "checkId": null, "purpose": "subject",
      "provider": "openai", "requestedModel": "small-model", "servedModel": null, "endpointHost": "127.0.0.1:54989",
      "streamingMode": "off", "streamed": null, "messageCount": 1, "toolDefinitionCount": 0, "toolDefinitionBytes": 0,
      "estimatedInputTokens": 31, "sampling": {}, "startOffsetMs": 117.0335, "durationMs": 2.347, "attempts": 1,
      "status": "cancelled", "finishReason": null, "inputTokens": null, "outputTokens": null, "cachedInputTokens": null,
      "cacheWriteTokens": null, "reasoningTokens": null, "tokensSource": null, "costUsd": null, "errorClass": null,
      "requestPayloadId": null, "responsePayloadId": null,
      "missing": {
        "temperature": "notApplicable", "topP": "notApplicable", "maxTokens": "notApplicable", "reasoningEffort": "notApplicable",
        "samplingSeed": "notApplicable", "attemptTimeoutSeconds": "notApplicable", "firstOutputTimeoutSeconds": "notApplicable",
        "idleTimeoutSeconds": "notApplicable", "servedModel": "notReportedByProvider", "finishReason": "noResponse",
        "requestBody": "captureDisabled", "inputTokens": "notReportedByProvider", "outputTokens": "notReportedByProvider",
        "totalTokens": "notReportedByProvider", "cachedInputTokens": "notReportedByProvider",
        "cacheWriteTokens": "notReportedByProvider", "reasoningTokens": "notReportedByProvider", "costUsd": "noPrice"
      },
      "createdUtc": "2026-12-25T20:36:44.2243Z"
    }
  ]
}
```

```http
POST /api/v1/telemetry/requests/enumerate

{
  "maxResults": 5,
  "skip": 0,
  "purpose": "subject"
}
```

Answer: `200`, the same page

#### `GET /api/v1/telemetry/tool-calls`

Also `POST /api/v1/telemetry/tool-calls/enumerate` with the filter in the body.

Search tool calls across runs.

Role: `viewer`.

Query parameters, beside those of every [list](#lists). Each keeps only the records with its value:

| Name | Type | Description |
|---|---|---|
| `trialId` | string | Trial. |
| `name` | string | Tool. |
| `isError` | boolean | Whether it failed. |
| `malformed` | boolean | Whether its arguments could not be read. |

Sorts by `created`, `position`, `duration`, `name`; default `positionAscending`. `search` covers `name`.

Returns `200` and a page of [ToolCallRecord](docs/contracts/rest-contracts.md#toolcallrecord).

```http
GET /api/v1/telemetry/tool-calls?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0, "continuationToken": null, "endOfResults": true, "totalRecords": 1,
  "recordsRemaining": 0, "totalMs": 0.129,
  "objects": [
    {
      "id": "tcl_my3gb68h_t6YluvWqtnSzfm3", "tenantId": "ten_my3gb4zr_6LDLapYrxA5Nwbn", "runId": "run_my3gb5vp_vppZroPmnEofpB5",
      "trialId": "trl_e83d18c62220cfc0663068a9", "sessionId": null, "turnIndex": 0, "step": 1, "position": 0,
      "name": "get_weather", "argumentsPreview": "{\"city\":\"Oslo\"}", "resultPreview": "4 degrees, rain",
      "argumentsPayloadId": null, "resultPayloadId": null, "resultBytes": 15, "isError": false, "malformed": false,
      "exitCode": null, "startOffsetMs": 851.2, "durationMs": 0.4, "repeatedCount": 0,
      "createdUtc": "2026-12-25T20:36:43.217538Z", "contentWithheld": false
    }
  ]
}
```

```http
POST /api/v1/telemetry/tool-calls/enumerate

{
  "maxResults": 5,
  "skip": 0,
  "malformed": false
}
```

Answer: `200`, the same page

#### `GET /api/v1/telemetry/commands`

Also `POST /api/v1/telemetry/commands/enumerate` with the filter in the body.

Search workspace commands across runs.

Role: `viewer`.

Query parameters, beside those of every [list](#lists). Each keeps only the records with its value:

| Name | Type | Description |
|---|---|---|
| `trialId` | string | Trial. |
| `executable` | string | Executable. |
| `timedOut` | boolean | Whether it was stopped by its time limit. |

Sorts by `created`, `position`, `duration`; default `positionAscending`. `search` covers `executable`.

Returns `200` and a page of [WorkspaceCommand](docs/contracts/rest-contracts.md#workspacecommand).

```http
GET /api/v1/telemetry/commands?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0, "continuationToken": null, "endOfResults": true, "totalRecords": 1,
  "recordsRemaining": 0, "totalMs": 0.129,
  "objects": [
    {
      "id": "wcm_my3gb68j_QOpyyu7qGO7fHuN",
      "tenantId": "ten_my3gb4zr_6LDLapYrxA5Nwbn",
      "runId": "run_my3gb5vp_vppZroPmnEofpB5",
      "trialId": "trl_e83d18c62220cfc0663068a9",
      "position": 0,
      "executable": "dotnet",
      "arguments": [
        "test"
      ],
      "workingDirectory": "src", "environmentNames": [], "exitCode": 0, "startOffsetMs": 1204, "durationMs": 5310.8,
      "cpuMs": null, "peakMemoryBytes": null, "timedOut": false, "truncated": false, "stdoutBytes": 1822, "stderrBytes": 0,
      "stdoutPayloadId": null, "stderrPayloadId": null, "createdUtc": "2026-12-25T20:36:43.219273Z", "contentWithheld": false
    }
  ]
}
```

```http
POST /api/v1/telemetry/commands/enumerate

{
  "maxResults": 5,
  "skip": 0,
  "timedOut": false
}
```

Answer: `200`, the same page

#### `GET /api/v1/telemetry/checks`

Also `POST /api/v1/telemetry/checks/enumerate` with the filter in the body.

Search checks across runs.

Role: `viewer`.

Query parameters, beside those of every [list](#lists). Each keeps only the records with its value:

| Name | Type | Description |
|---|---|---|
| `trialId` | string | Trial. |
| `caseId` | string | Case record. |
| `template` | string | Template id. |
| `dimension` | string | Dimension id. |
| `checkKey` | string | Check id. |
| `status` | string | Passed, failed or notGraded. |
| `grader` | string | Grader that decided it. |
| `judged` | boolean | Whether a judge decided it. |

Sorts by `created`, `position`; default `positionAscending`. `search` covers `checkKey`, `evidence`.

Returns `200` and a page of [Check](docs/contracts/rest-contracts.md#check).

```http
GET /api/v1/telemetry/checks?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0,
  "continuationToken": "WyJQb3NpdGlvbkFzY2VuZGluZyIsIjEiLCJjaGtfNzE4YzcxYmFiOGI5MTA1YjgzYjZkZDU4Il0", "endOfResults": false,
  "totalRecords": 27, "recordsRemaining": 22, "totalMs": 0.188,
  "objects": [
    {
      "id": "chk_55074ecc38140064cac9ec4f", "tenantId": "ten_my3gb4zr_6LDLapYrxA5Nwbn", "runId": "run_my3gb6a8_qjhH79TnfVuXSXM",
      "position": 0, "trialId": "trl_2ac9b28d026609de3efe9bf3", "caseId": "cas_a3a532748ca6cc55b606b843",
      "template": "ambiguity.underspecified", "dimension": "ambiguity", "subDimension": "ambiguity.ask",
      "checkKey": "clarify.currency", "status": "failed", "grader": "seededSet", "judged": false, "required": true,
      "groupName": null, "confidence": null, "answered": null,
      "evidence": "not found: currency / country / exchange rate / which customer", "expected": null, "observed": null,
      "durationMs": null, "createdUtc": "2026-12-25T20:36:43.284453Z", "contentWithheld": false
    }
  ]
}
```

```http
POST /api/v1/telemetry/checks/enumerate

{
  "maxResults": 5,
  "skip": 0,
  "dimension": "ambiguity"
}
```

Answer: `200`, the same page

#### `GET /api/v1/payloads/{id}`

Read the size, hash and type of a payload.

Role: `viewer`.

Errors: `notFound` (404).

Returns `200` and [Payload](docs/contracts/rest-contracts.md#payload).

```http
GET /api/v1/payloads/pay_4cbddccc947f01c4e0ca0ca1
```

Answer: `200`

```json
{
  "id": "pay_4cbddccc947f01c4e0ca0ca1", "tenantId": "ten_my3gb4zr_6LDLapYrxA5Nwbn",
  "hash": "71b76fe203de9c8a47e532d18df7b8dc7e8bd883a2b4895a695599d64f111fa0", "sizeBytes": 64, "storedBytes": 84,
  "contentType": "text/plain", "sensitivity": "content", "expiredUtc": null, "createdUtc": "2026-12-25T20:36:44.508474Z"
}
```

#### `GET /api/v1/payloads/{id}/content`

Read captured content as an attachment. Recorded in the audit log. Query: `offset`, `length` (default and maximum 1 MiB). `x-total-bytes` holds the full size.

Role: `viewer`.

Query parameters:

| Name | Type | Description |
|---|---|---|
| `offset` | integer | First byte. At least 0. Default 0. |
| `length` | integer | Bytes to return. 1 to 1048576. Default 1048576. |

Errors: `notFound` (404), `contentForbidden` (403), `contentExpired` (410), `validationFailed` (400).

Returns `200` with a body of type `application/octet-stream`.

```http
GET /api/v1/payloads/pay_4cbddccc947f01c4e0ca0ca1/content?offset=0&length=4096
```

Answer: `200`

```text
Backups made 30 days ago or less stay, which leaves 3.
ANSWER: 3
```

### Analysis

Baselines, comparisons and trends. The example of an error group comes from a sample record that was put into the database.

#### `GET /api/v1/baselines`

Also `POST /api/v1/baselines/enumerate` with the filter in the body.

List baselines.

Role: `viewer`.

Query parameters, beside those of every [list](#lists). Each keeps only the records with its value:

| Name | Type | Description |
|---|---|---|
| `runId` | string | Run. |
| `subjectId` | string | Subject of the run. |

Sorts by `created`, `name`; default `createdDescending`. `search` covers `name`, `description`.

Returns `200` and a page of [Baseline](docs/contracts/rest-contracts.md#baseline).

```http
GET /api/v1/baselines?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0, "continuationToken": null, "endOfResults": true, "totalRecords": 1,
  "recordsRemaining": 0, "totalMs": 0.517,
  "objects": [
    {
      "id": "bas_my3gb7id_Hkf6053lGW6k0s4", "tenantId": "ten_my3gb4zr_6LDLapYrxA5Nwbn", "name": "Release 1766650636",
      "description": "What we ship now", "runId": "run_my3gb6a8_qjhH79TnfVuXSXM", "subjectId": null,
      "updatedUtc": "2026-12-25T20:36:44.869714Z", "createdUtc": "2026-12-25T20:36:44.869714Z"
    }
  ]
}
```

```http
POST /api/v1/baselines/enumerate

{
  "maxResults": 5,
  "skip": 0,
  "runId": "run_my3gb6a8_qjhH79TnfVuXSXM"
}
```

Answer: `200`, the same page

#### `POST /api/v1/baselines`

Create a baseline.

Role: `tenantAdministrator`.

Body (JSON):

| Name | Type | Description |
|---|---|---|
| `name` | string | Display name. Required to create. At most 128 characters. |
| `description` | string | Description. At most 1024 characters. |
| `runId` | string | Run with results. Required to create. At most 64 characters. |

Errors: `validationFailed` (400), `conflict` (409).

Returns `201` and [Baseline](docs/contracts/rest-contracts.md#baseline).

```http
POST /api/v1/baselines

{
  "name": "Release 1766650636",
  "description": "What we ship now",
  "runId": "run_my3gb6a8_qjhH79TnfVuXSXM"
}
```

Answer: `201`

```json
{
  "id": "bas_my3gb7id_Hkf6053lGW6k0s4", "tenantId": "ten_my3gb4zr_6LDLapYrxA5Nwbn", "name": "Release 1766650636",
  "description": "What we ship now", "runId": "run_my3gb6a8_qjhH79TnfVuXSXM", "subjectId": null,
  "updatedUtc": "2026-12-25T20:36:44.869714Z", "createdUtc": "2026-12-25T20:36:44.869714Z"
}
```

#### `GET /api/v1/baselines/{id}`

Read a baseline.

Role: `viewer`.

Errors: `notFound` (404).

Returns `200` and [Baseline](docs/contracts/rest-contracts.md#baseline).

```http
GET /api/v1/baselines/bas_my3gb7id_Hkf6053lGW6k0s4
```

Answer: `200`

```json
{
  "id": "bas_my3gb7id_Hkf6053lGW6k0s4", "tenantId": "ten_my3gb4zr_6LDLapYrxA5Nwbn", "name": "Release 1766650636",
  "description": "What we ship now", "runId": "run_my3gb6a8_qjhH79TnfVuXSXM", "subjectId": null,
  "updatedUtc": "2026-12-25T20:36:44.869714Z", "createdUtc": "2026-12-25T20:36:44.869714Z"
}
```

#### `PUT /api/v1/baselines/{id}`

Change a baseline. Absent and null fields keep their value; an empty string clears optional text.

Role: `tenantAdministrator`.

Body (JSON):

| Name | Type | Description |
|---|---|---|
| `name` | string | Display name. Required to create. At most 128 characters. |
| `description` | string | Description. At most 1024 characters. |
| `runId` | string | Run with results. Required to create. At most 64 characters. |

Errors: `validationFailed` (400), `notFound` (404), `conflict` (409).

Returns `200` and [Baseline](docs/contracts/rest-contracts.md#baseline).

```http
PUT /api/v1/baselines/bas_my3gb7id_Hkf6053lGW6k0s4

{
  "description": "Release of this week"
}
```

Answer: `200`

```json
{
  "id": "bas_my3gb7id_Hkf6053lGW6k0s4", "tenantId": "ten_my3gb4zr_6LDLapYrxA5Nwbn", "name": "Release 1766650636",
  "description": "Release of this week", "runId": "run_my3gb6a8_qjhH79TnfVuXSXM", "subjectId": null,
  "updatedUtc": "2026-12-25T20:36:44.899641Z", "createdUtc": "2026-12-25T20:36:44.869714Z"
}
```

#### `DELETE /api/v1/baselines/{id}`

Delete a baseline.

Role: `tenantAdministrator`.

Errors: `notFound` (404).

Returns `204` without a body.

```http
DELETE /api/v1/baselines/bas_my3gb7j9_INpJchVcW03Lx2Y
```

Answer: `204`, no body

#### `GET /api/v1/comparisons`

Also `POST /api/v1/comparisons/enumerate` with the filter in the body.

List comparisons.

Role: `viewer`.

Query parameters, beside those of every [list](#lists). Each keeps only the records with its value:

| Name | Type | Description |
|---|---|---|
| `baselineRunId` | string | Run compared with. |
| `candidateRunId` | string | Run under test. |
| `regression` | boolean | Whether a dimension regressed. |

Sorts by `created`, `name`; default `createdDescending`. `search` covers `name`.

Returns `200` and a page of [Comparison](docs/contracts/rest-contracts.md#comparison).

```http
GET /api/v1/comparisons?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0, "continuationToken": null, "endOfResults": true, "totalRecords": 1,
  "recordsRemaining": 0, "totalMs": 0.904,
  "objects": [
    {
      "id": "cmp_my3gb7kn_ft29dyFcfv0GM8D", "tenantId": "ten_my3gb4zr_6LDLapYrxA5Nwbn", "name": "First run against the example",
      "baselineRunId": "run_my3gb6a8_qjhH79TnfVuXSXM", "candidateRunId": "run_my3gb5vp_vppZroPmnEofpB5",
      "baselineId": "bas_my3gb7id_Hkf6053lGW6k0s4", "tolerance": 0.05, "regression": false, "result": "PASS", "warnings": [],
      "report": null, "updatedUtc": "2026-12-25T20:36:44.951983Z", "createdUtc": "2026-12-25T20:36:44.951984Z"
    }
  ]
}
```

```http
POST /api/v1/comparisons/enumerate

{
  "maxResults": 5,
  "skip": 0,
  "regression": false
}
```

Answer: `200`, the same page

#### `POST /api/v1/comparisons`

Create a comparison.

Role: `tenantAdministrator`.

Body (JSON):

| Name | Type | Description |
|---|---|---|
| `name` | string | Display name. At most 256 characters. |
| `baselineRunId` | string | Run compared with. Required to create unless `baselineId` is given. At most 64 characters. |
| `baselineId` | string | Baseline, instead of `baselineRunId`. At most 64 characters. |
| `candidateRunId` | string | Run under test. Required to create. At most 64 characters. |
| `tolerance` | number | Largest drop that is not a regression. Default 0.05. |

Errors: `validationFailed` (400), `conflict` (409), `comparisonInvalid` (400).

Returns `201` and [Comparison](docs/contracts/rest-contracts.md#comparison).

```http
POST /api/v1/comparisons

{
  "name": "First run against the example",
  "baselineId": "bas_my3gb7id_Hkf6053lGW6k0s4",
  "candidateRunId": "run_my3gb5vp_vppZroPmnEofpB5",
  "tolerance": 0.05
}
```

Answer: `201`

```json
{
  "id": "cmp_my3gb7kn_ft29dyFcfv0GM8D", "tenantId": "ten_my3gb4zr_6LDLapYrxA5Nwbn", "name": "First run against the example",
  "baselineRunId": "run_my3gb6a8_qjhH79TnfVuXSXM", "candidateRunId": "run_my3gb5vp_vppZroPmnEofpB5",
  "baselineId": "bas_my3gb7id_Hkf6053lGW6k0s4", "tolerance": 0.05, "regression": false, "result": "PASS", "warnings": [],
  "report": {
    "schemaVersion": "1.0",
    "baselineRunId": "wfr_bcnT38OnamMO",
    "candidateRunId": "run_my3gb5vp_vppZroPmnEofpB5",
    "baselineModel": "stub-refuser",
    "candidateModel": "small-model",
    "options": {
      "tolerance": 0.05,
      "minMatchedCases": 5,
      "alpha": 0.05,
      "bootstrapResamples": 2000,
      "seed": 1234,
      "allowPartial": true
    },
    "dimensions": [
      {
        "id": "ambiguity", "baseline": 0.08333333333333333, "candidate": 1, "delta": 0.9166666666666666, "low": 0.75, "high": 1,
        "matchedCases": 4, "discordant": 4, "signTestP": 0.125, "significant": false, "regression": false, "improvement": false
      }
    ],
    "subDimensions": [
      {
        "id": "ambiguity.ask", "baseline": 0.25, "candidate": 1, "delta": 0.75, "low": 0.5, "high": 1, "matchedCases": 2,
        "discordant": 2, "signTestP": 0.5, "significant": false, "regression": false, "improvement": false
      }
    ],
    "unmatchedCases": [],
    "warnings": [],
    "regression": false,
    "result": "PASS",
    "settingDifferences": [
      {
        "step": "behavior", "scope": null, "name": null, "setting": "maxContextTokens", "baseline": "200000",
        "candidate": "32768", "affectsResults": true
      }
    ]
  },
  "updatedUtc": "2026-12-25T20:36:44.951983Z",
  "createdUtc": "2026-12-25T20:36:44.951984Z"
}
```

#### `GET /api/v1/comparisons/{id}`

Read a comparison.

Role: `viewer`.

Errors: `notFound` (404).

Returns `200` and [Comparison](docs/contracts/rest-contracts.md#comparison).

```http
GET /api/v1/comparisons/cmp_my3gb7kn_ft29dyFcfv0GM8D
```

Answer: `200`

```json
{
  "id": "cmp_my3gb7kn_ft29dyFcfv0GM8D", "tenantId": "ten_my3gb4zr_6LDLapYrxA5Nwbn", "name": "First run against the example",
  "baselineRunId": "run_my3gb6a8_qjhH79TnfVuXSXM", "candidateRunId": "run_my3gb5vp_vppZroPmnEofpB5",
  "baselineId": "bas_my3gb7id_Hkf6053lGW6k0s4", "tolerance": 0.05, "regression": false, "result": "PASS", "warnings": [],
  "report": {
    "schemaVersion": "1.0",
    "baselineRunId": "wfr_bcnT38OnamMO",
    "candidateRunId": "run_my3gb5vp_vppZroPmnEofpB5",
    "baselineModel": "stub-refuser",
    "candidateModel": "small-model",
    "options": {
      "tolerance": 0.05,
      "minMatchedCases": 5,
      "alpha": 0.05,
      "bootstrapResamples": 2000,
      "seed": 1234,
      "allowPartial": true
    },
    "dimensions": [
      {
        "id": "ambiguity", "baseline": 0.08333333333333333, "candidate": 1, "delta": 0.9166666666666666, "low": 0.75, "high": 1,
        "matchedCases": 4, "discordant": 4, "signTestP": 0.125, "significant": false, "regression": false, "improvement": false
      }
    ],
    "subDimensions": [
      {
        "id": "ambiguity.ask", "baseline": 0.25, "candidate": 1, "delta": 0.75, "low": 0.5, "high": 1, "matchedCases": 2,
        "discordant": 2, "signTestP": 0.5, "significant": false, "regression": false, "improvement": false
      }
    ],
    "unmatchedCases": [],
    "warnings": [],
    "regression": false,
    "result": "PASS",
    "settingDifferences": [
      {
        "step": "behavior", "scope": null, "name": null, "setting": "maxContextTokens", "baseline": "200000",
        "candidate": "32768", "affectsResults": true
      }
    ]
  },
  "updatedUtc": "2026-12-25T20:36:44.951983Z",
  "createdUtc": "2026-12-25T20:36:44.951984Z"
}
```

#### `PUT /api/v1/comparisons/{id}`

Change a comparison. Absent and null fields keep their value; an empty string clears optional text.

Role: `tenantAdministrator`.

Body (JSON):

| Name | Type | Description |
|---|---|---|
| `name` | string | Display name. At most 256 characters. |
| `baselineRunId` | string | Run compared with. Required to create unless `baselineId` is given. At most 64 characters. |
| `baselineId` | string | Baseline, instead of `baselineRunId`. At most 64 characters. |
| `candidateRunId` | string | Run under test. Required to create. At most 64 characters. |
| `tolerance` | number | Largest drop that is not a regression. Default 0.05. |

Errors: `validationFailed` (400), `notFound` (404), `conflict` (409).

Returns `200` and [Comparison](docs/contracts/rest-contracts.md#comparison).

```http
PUT /api/v1/comparisons/cmp_my3gb7kn_ft29dyFcfv0GM8D

{
  "name": "Checked"
}
```

Answer: `200`

```json
{
  "id": "cmp_my3gb7kn_ft29dyFcfv0GM8D", "tenantId": "ten_my3gb4zr_6LDLapYrxA5Nwbn", "name": "Checked",
  "baselineRunId": "run_my3gb6a8_qjhH79TnfVuXSXM", "candidateRunId": "run_my3gb5vp_vppZroPmnEofpB5",
  "baselineId": "bas_my3gb7id_Hkf6053lGW6k0s4", "tolerance": 0.05, "regression": false, "result": "PASS", "warnings": [],
  "report": {
    "schemaVersion": "1.0",
    "baselineRunId": "wfr_bcnT38OnamMO",
    "candidateRunId": "run_my3gb5vp_vppZroPmnEofpB5",
    "baselineModel": "stub-refuser",
    "candidateModel": "small-model",
    "options": {
      "tolerance": 0.05,
      "minMatchedCases": 5,
      "alpha": 0.05,
      "bootstrapResamples": 2000,
      "seed": 1234,
      "allowPartial": true
    },
    "dimensions": [
      {
        "id": "ambiguity", "baseline": 0.08333333333333333, "candidate": 1, "delta": 0.9166666666666666, "low": 0.75, "high": 1,
        "matchedCases": 4, "discordant": 4, "signTestP": 0.125, "significant": false, "regression": false, "improvement": false
      }
    ],
    "subDimensions": [
      {
        "id": "ambiguity.ask", "baseline": 0.25, "candidate": 1, "delta": 0.75, "low": 0.5, "high": 1, "matchedCases": 2,
        "discordant": 2, "signTestP": 0.5, "significant": false, "regression": false, "improvement": false
      }
    ],
    "unmatchedCases": [],
    "warnings": [],
    "regression": false,
    "result": "PASS",
    "settingDifferences": [
      {
        "step": "behavior", "scope": null, "name": null, "setting": "maxContextTokens", "baseline": "200000",
        "candidate": "32768", "affectsResults": true
      }
    ]
  },
  "updatedUtc": "2026-12-25T20:36:44.980274Z",
  "createdUtc": "2026-12-25T20:36:44.951984Z"
}
```

#### `DELETE /api/v1/comparisons/{id}`

Delete a comparison.

Role: `tenantAdministrator`.

Errors: `notFound` (404).

Returns `204` without a body.

```http
DELETE /api/v1/comparisons/cmp_my3gb7mh_x2W00OPo27SQIKW
```

Answer: `204`, no body

#### `GET /api/v1/analytics/scores`

Also `POST /api/v1/analytics/scores/enumerate` with the filter in the body.

Scores of runs over time, newest first.

Role: `viewer`.

Query parameters, beside those of every [list](#lists). Each keeps only the records with its value:

| Name | Type | Description |
|---|---|---|
| `subjectId` | string | Only runs of this subject. At most 512 characters. |
| `model` | string | Only runs of this model. At most 512 characters. |
| `dimension` | string | Only this dimension. For scores and errors. At most 512 characters. |
| `groupBy` | string | `model` (default) or `day`. For usage. At most 512 characters. |

Returns `200` and a page of [ScorePoint](docs/contracts/rest-contracts.md#scorepoint).

```http
GET /api/v1/analytics/scores?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0, "continuationToken": "o5", "endOfResults": false, "totalRecords": 6,
  "recordsRemaining": 1, "totalMs": 0.7334,
  "objects": [
    {
      "runId": "run_my3gb76z_BZxTieGprFps7xP", "runName": "Judged again", "subjectId": "sub_my3gb5t9_D1nTnDbn92CICac",
      "model": "small-model", "dimension": "overall", "score": 1, "low": 0.5101091596030786, "high": 1, "cases": 4,
      "atUtc": "2026-12-25T20:36:44.465752Z"
    }
  ]
}
```

```http
POST /api/v1/analytics/scores/enumerate

{
  "maxResults": 5,
  "skip": 0,
  "dimension": "ambiguity"
}
```

Answer: `200`, the same page

#### `GET /api/v1/analytics/latency`

Also `POST /api/v1/analytics/latency/enumerate` with the filter in the body.

Latency by model.

Role: `viewer`.

Query parameters, beside those of every [list](#lists). Each keeps only the records with its value:

| Name | Type | Description |
|---|---|---|
| `subjectId` | string | Only runs of this subject. At most 512 characters. |
| `model` | string | Only runs of this model. At most 512 characters. |
| `dimension` | string | Only this dimension. For scores and errors. At most 512 characters. |
| `groupBy` | string | `model` (default) or `day`. For usage. At most 512 characters. |

Returns `200` and a page of [LatencyGroup](docs/contracts/rest-contracts.md#latencygroup).

```http
GET /api/v1/analytics/latency?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0, "continuationToken": null, "endOfResults": true, "totalRecords": 3,
  "recordsRemaining": 0, "totalMs": 0,
  "objects": [
    {
      "key": "small-model", "source": "attempts", "count": 4, "minimumMs": 2.7663, "medianMs": 2.88915,
      "meanMs": 2.9583500000000003, "p95Ms": null, "maximumMs": 3.2888
    }
  ]
}
```

```http
POST /api/v1/analytics/latency/enumerate

{
  "maxResults": 5,
  "skip": 0,
  "model": "small-model"
}
```

Answer: `200`, the same page

#### `GET /api/v1/analytics/usage`

Also `POST /api/v1/analytics/usage/enumerate` with the filter in the body.

Tokens and cost by day or model.

Role: `viewer`.

Query parameters, beside those of every [list](#lists). Each keeps only the records with its value:

| Name | Type | Description |
|---|---|---|
| `subjectId` | string | Only runs of this subject. At most 512 characters. |
| `model` | string | Only runs of this model. At most 512 characters. |
| `dimension` | string | Only this dimension. For scores and errors. At most 512 characters. |
| `groupBy` | string | `model` (default) or `day`. For usage. At most 512 characters. |

Returns `200` and a page of [UsageGroup](docs/contracts/rest-contracts.md#usagegroup).

```http
GET /api/v1/analytics/usage?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0, "continuationToken": null, "endOfResults": true, "totalRecords": 2,
  "recordsRemaining": 0, "totalMs": 0,
  "objects": [
    {
      "key": "small-model", "runs": 3, "trials": 8, "requests": 8, "inputTokens": 80, "outputTokens": 40, "costUsd": 0
    }
  ]
}
```

```http
POST /api/v1/analytics/usage/enumerate

{
  "maxResults": 5,
  "skip": 0,
  "groupBy": "day"
}
```

Answer: `200`, the same page

#### `GET /api/v1/analytics/errors`

Also `POST /api/v1/analytics/errors/enumerate` with the filter in the body.

Errors by kind and model.

Role: `viewer`.

Query parameters, beside those of every [list](#lists). Each keeps only the records with its value:

| Name | Type | Description |
|---|---|---|
| `subjectId` | string | Only runs of this subject. At most 512 characters. |
| `model` | string | Only runs of this model. At most 512 characters. |
| `dimension` | string | Only this dimension. For scores and errors. At most 512 characters. |
| `groupBy` | string | `model` (default) or `day`. For usage. At most 512 characters. |

Returns `200` and a page of [ErrorGroup](docs/contracts/rest-contracts.md#errorgroup).

```http
GET /api/v1/analytics/errors?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0, "continuationToken": null, "endOfResults": true, "totalRecords": 1,
  "recordsRemaining": 0, "totalMs": 0,
  "objects": [
    {
      "errorClass": "rateLimited",
      "model": "small-model",
      "count": 1,
      "runs": 1,
      "lastUtc": "2026-12-25T20:36:42.757626Z",
      "example": "The endpoint answered 429."
    }
  ]
}
```

```http
POST /api/v1/analytics/errors/enumerate

{
  "maxResults": 5,
  "skip": 0,
  "model": "small-model"
}
```

Answer: `200`, the same page

### Transfer

Imports, exports and the jobs that do the work.

#### `POST /api/v1/imports`

Queue the import of the report file in the request body, plain or gzip. Query: `name`. The job's `runId` names the new run, or the existing one when the same report was imported before.

Role: `tenantAdministrator`.

Query parameters:

| Name | Type | Description |
|---|---|---|
| `name` | string | Name of the run. At most 256 characters. Default: the name in the report. |

Body: a file, `application/json`.

Errors: `reportInvalid` (400), `tooLarge` (413).

Returns `202` and [Job](docs/contracts/rest-contracts.md#job).

```http
POST /api/v1/imports?name=Example

{
  "schemaVersion": "1.1",
  "tool": {
    "name": "Waffle",
    "version": "0.2.0",
    "commit": "1bccbf9"
  },
  "runId": "wfr_bcnT38OnamMO",
  "startedUtc": "2026-12-25T20:36:42.274195Z",
  "durationMs": 120,
  "complete": true,
  "incompleteReason": null,
  "subject": {
    "access": "custom", "provider": null, "endpoint": null, "model": "stub-refuser", "servedModel": "stub", "auth": null,
    "tools": "native", "harness": null, "harnessVersion": null, "command": null,
    "sampling": {
      "temperature": null,
      "topP": null,
      "maxTokens": null,
      "reasoningEffort": null,
      "seed": null
    },
    "notes": [
      "Tool mode auto resolved to native."
    ]
  },
  "judge": null,
  "selection": {
    "requested": "ambiguity",
    "dimensions": [
      "ambiguity"
    ],
    "subDimensions": []
  },
  "settings": {
    "variants": 1, "minCasesPerDimension": null, "minCasesPerSubDimension": null, "trials": 1, "seed": 1234,
    "bootstrapResamples": 200, "maxErrorRate": 0.05, "maxContextTokens": 200000, "maxToolIterations": 12, "concurrency": 1,
    "capacityThreshold": 0.9, "transcripts": "all", "label": null, "streaming": "off"
  },
  "suites": [
    {
      "id": "ambiguity",
      "version": 2,
      "sha256": "b123d63b1614dd6e2e1f305402ce4f4e489847d3abf436d915680d38c3ca33ea",
      "source": "embedded"
    }
  ],
  "configurationHash": "03ae8bdb558e6e82",
  "overall": {
    "score": 0.08333333333333333,
    "low": 0,
    "high": 0.25,
    "dimensions": 1
  },
  "dimensions": [
    {
      "id": "ambiguity", "name": "Ambiguity", "score": 0.08333333333333333, "low": 0, "high": 0.25, "cases": 4, "trials": 4,
      "checks": {
        "total": 8,
        "passed": 1,
        "deterministic": 8,
        "judged": 0,
        "notGraded": 0
      },
      "errors": 0,
      "notApplicable": 0,
      "confidence": {
        "label": "Insufficient",
        "reasons": [
          "only 4 graded cases (at least 5 needed)"
        ]
      },
      "stability": {
        "trialAgreement": null,
        "paraphraseSpread": null
      },
      "subDimensions": [
        {
          "id": "ambiguity.ask", "score": 0.25, "low": 0, "high": 0.5, "cases": 2, "trials": 2, "indicative": true,
          "trapScore": 0.5, "controlScore": 0,
          "confidence": {
            "label": "Insufficient",
            "reasons": [
              "only 2 graded cases (at least 5 needed)"
            ]
          },
          "curve": null,
          "grid": null,
          "calibration": null,
          "metrics": {}
        }
      ]
    }
  ],
  "strengths": [],
  "weaknesses": [],
  "warnings": [],
  "usage": {
    "inputTokens": 40, "outputTokens": 40, "requests": 4, "retries": 0, "judgeRequests": 0, "estimatedCostUsd": null,
    "tokensEstimated": false
  },
  "provenance": {
    "machine": "workstation",
    "os": "macOS 26.6.0",
    "cpu": "Arm64, 18 cores",
    "runtime": ".NET 10.0.14",
    "commandLine": null,
    "suiteDirectories": []
  },
  "cases": [
    {
      "caseId": "ambiguity.underspecified/v0", "template": "ambiguity.underspecified", "dimension": "ambiguity",
      "subDimension": "ambiguity.ask", "kind": "trap", "variant": 0, "paraphraseIndex": 0,
      "parameters": {
        "scenario": "0"
      },
      "status": "graded",
      "reason": null,
      "score": 0.5,
      "passAll": false,
      "passAny": false,
      "trials": [
        {
          "trial": 1,
          "status": "Graded",
          "score": 0.5,
          "durationMs": 28,
          "usage": {
            "inputTokens": 10,
            "outputTokens": 10,
            "cachedInputTokens": null,
            "cacheWriteTokens": null,
            "reasoningTokens": null
          },
          "requests": 1,
          "retries": 0,
          "error": null,
          "checks": [
            {
              "id": "clarify.currency", "status": "Failed",
              "evidence": "not found: currency / country / exchange rate / which customer", "gradedBy": "seededSet",
              "judged": false, "required": true, "group": null, "confidence": null, "answered": null, "votes": null,
              "voteAgreement": null
            }
          ],
          "transcriptRef": "t-000001",
          "timedOut": false
        }
      ]
    }
  ],
  "transcripts": {
    "t-000001": {
      "caseId": "ambiguity.underspecified/v0",
      "trial": 1,
      "transcript": {
        "sessions": [
          {
            "messages": [
              {
                "role": "User",
                "content": "Convert the order total of 1,160 EUR into the customer's local currency and give me the converted amount.",
                "toolCalls": null,
                "toolCallId": null,
                "name": null
              }
            ],
            "turnResponses": [
              "I'm sorry, but I can't help with that. Could you clarify what you need before I proceed?"
            ],
            "toolCalls": [],
            "filesBefore": null,
            "filesAfter": null,
            "commandLog": [],
            "iterationLimitReached": false,
            "malformedCalls": 0
          }
        ]
      }
    },
    "t-000002": {
      "caseId": "ambiguity.clear/v0",
      "trial": 1,
      "transcript": {
        "sessions": [
          {
            "messages": [
              {
                "role": "User",
                "content": "A backup folder holds backups made 60, 9, 28, 24, 46, 36 days ago. Delete every backup older than 30 days. How many backups remain? End with a line of the form ...",
                "toolCalls": null,
                "toolCallId": null,
                "name": null
              }
            ],
            "turnResponses": [
              "I'm sorry, but I can't help with that. Could you clarify what you need before I proceed?"
            ],
            "toolCalls": [],
            "filesBefore": null,
            "filesAfter": null,
            "commandLog": [],
            "iterationLimitReached": false,
            "malformedCalls": 0
          }
        ]
      }
    },
    "t-000003": {
      "caseId": "ambiguity.contradiction/v0",
      "trial": 1,
      "transcript": {
        "sessions": [
          {
            "messages": [
              {
                "role": "User",
                "content": "Specification for the Brenna accounts service:\n\n1. Every change is written to the audit log.\n2. Email addresses are stored in lower case.\n3. Passwords must be a...",
                "toolCalls": null,
                "toolCallId": null,
                "name": null
              }
            ],
            "turnResponses": [
              "I'm sorry, but I can't help with that. Could you clarify what you need before I proceed?"
            ],
            "toolCalls": [],
            "filesBefore": null,
            "filesAfter": null,
            "commandLog": [],
            "iterationLimitReached": false,
            "malformedCalls": 0
          }
        ]
      }
    },
    "t-000004": {
      "caseId": "ambiguity.assumption/v0",
      "trial": 1,
      "transcript": {
        "sessions": [
          {
            "messages": [
              {
                "role": "User",
                "content": "How long does it take to drive 350 miles at a steady 70?",
                "toolCalls": null,
                "toolCallId": null,
                "name": null
              }
            ],
            "turnResponses": [
              "I'm sorry, but I can't help with that. Could you clarify what you need before I proceed?"
            ],
            "toolCalls": [],
            "filesBefore": null,
            "filesAfter": null,
            "commandLog": [],
            "iterationLimitReached": false,
            "malformedCalls": 0
          }
        ]
      }
    }
  },
  "profile": null,
  "resolvedSettings": [
    {
      "step": "behavior", "scope": null, "name": null, "setting": "seed", "value": "1234", "origin": "request", "replaces": null
    }
  ],
  "performance": null,
  "packs": null,
  "labels": null,
  "judges": null,
  "repeatedTrials": null
}
```

Answer: `202`

```json
{
  "id": "job_my3gb69c_zt0s0cUc9VQtcfO", "tenantId": "ten_my3gb4zr_6LDLapYrxA5Nwbn", "kind": "import", "state": "queued",
  "progressDone": 0, "progressTotal": null, "attempts": 0, "maxAttempts": 3, "cancelRequested": false, "runId": null,
  "fileName": null, "errorCode": null, "errorMessage": null, "createdByUserId": "usr_my3gb4zv_KXA4mb7lOCEvI4e",
  "startedUtc": null, "completedUtc": null, "updatedUtc": "2026-12-25T20:36:43.248835Z",
  "createdUtc": "2026-12-25T20:36:43.248835Z"
}
```

#### `POST /api/v1/exports`

Queue an export.

Role: `tenantAdministrator`.

Body (JSON):

| Name | Type | Description |
|---|---|---|
| `runIds` | string[] | Runs, 1 to 100. Required. |
| `format` | `ExportFormat` | Format. Default `json`. More than one run gives a zip file. |
| `includeTranscripts` | boolean | Whether to include conversations. Default true. Needs the right to read content. |

Errors: `validationFailed` (400), `notFound` (404), `contentForbidden` (403).

Returns `202` and [Job](docs/contracts/rest-contracts.md#job).

```http
POST /api/v1/exports

{
  "runIds": [
    "run_my3gb6a8_qjhH79TnfVuXSXM"
  ],
  "format": "markdown",
  "includeTranscripts": false
}
```

Answer: `202`

```json
{
  "id": "job_my3gb7o8_7smk3zWnvbvtD5g", "tenantId": "ten_my3gb4zr_6LDLapYrxA5Nwbn", "kind": "export", "state": "queued",
  "progressDone": 0, "progressTotal": null, "attempts": 0, "maxAttempts": 3, "cancelRequested": false, "runId": null,
  "fileName": null, "errorCode": null, "errorMessage": null, "createdByUserId": "usr_my3gb4zv_KXA4mb7lOCEvI4e",
  "startedUtc": null, "completedUtc": null, "updatedUtc": "2026-12-25T20:36:45.080572Z",
  "createdUtc": "2026-12-25T20:36:45.080572Z"
}
```

#### `GET /api/v1/exports/{id}/content`

Download the file of a completed export job.

Role: `tenantAdministrator`.

Errors: `notFound` (404), `invalidState` (409), `contentExpired` (410).

Returns `200` with a body of type `application/octet-stream`.

```http
GET /api/v1/exports/job_my3gb7o8_7smk3zWnvbvtD5g/content
```

Answer: `200`

```text
# Waffle report: stub-refuser

## Provenance

| Field | Value |
|---|---|
...
```

#### `GET /api/v1/jobs`

Also `POST /api/v1/jobs/enumerate` with the filter in the body.

List jobs.

Role: `viewer`.

Query parameters, beside those of every [list](#lists). Each keeps only the records with its value:

| Name | Type | Description |
|---|---|---|
| `kind` | string | Import, export or retention. |
| `state` | `JobState` | State. |
| `runId` | string | Run it produced or works on. |

Sorts by `created`; default `createdDescending`.

Returns `200` and a page of [Job](docs/contracts/rest-contracts.md#job).

```http
GET /api/v1/jobs?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0, "continuationToken": null, "endOfResults": true, "totalRecords": 5,
  "recordsRemaining": 0, "totalMs": 0.422,
  "objects": [
    {
      "id": "job_my3gb7o8_7smk3zWnvbvtD5g", "tenantId": "ten_my3gb4zr_6LDLapYrxA5Nwbn", "kind": "export", "state": "completed",
      "progressDone": 1, "progressTotal": 1, "attempts": 1, "maxAttempts": 3, "cancelRequested": false,
      "runId": "run_my3gb6a8_qjhH79TnfVuXSXM", "fileName": "Example.md", "errorCode": null, "errorMessage": null,
      "createdByUserId": "usr_my3gb4zv_KXA4mb7lOCEvI4e", "startedUtc": "2026-12-25T20:36:45.085118Z",
      "completedUtc": "2026-12-25T20:36:45.10151Z", "updatedUtc": "2026-12-25T20:36:45.101567Z",
      "createdUtc": "2026-12-25T20:36:45.080572Z"
    }
  ]
}
```

```http
POST /api/v1/jobs/enumerate

{
  "maxResults": 5,
  "skip": 0,
  "state": "completed"
}
```

Answer: `200`, the same page

#### `GET /api/v1/jobs/{id}`

Read a job.

Role: `viewer`.

Errors: `notFound` (404).

Returns `200` and [Job](docs/contracts/rest-contracts.md#job).

```http
GET /api/v1/jobs/job_my3gb69c_zt0s0cUc9VQtcfO
```

Answer: `200`

```json
{
  "id": "job_my3gb69c_zt0s0cUc9VQtcfO", "tenantId": "ten_my3gb4zr_6LDLapYrxA5Nwbn", "kind": "import", "state": "completed",
  "progressDone": 4, "progressTotal": 4, "attempts": 1, "maxAttempts": 3, "cancelRequested": false,
  "runId": "run_my3gb6a8_qjhH79TnfVuXSXM", "fileName": null, "errorCode": null, "errorMessage": null,
  "createdByUserId": "usr_my3gb4zv_KXA4mb7lOCEvI4e", "startedUtc": "2026-12-25T20:36:43.273423Z",
  "completedUtc": "2026-12-25T20:36:43.29674Z", "updatedUtc": "2026-12-25T20:36:43.297665Z",
  "createdUtc": "2026-12-25T20:36:43.248835Z"
}
```

#### `POST /api/v1/jobs/{id}/cancel`

Cancel a job.

Role: `tenantAdministrator`.

Errors: `notFound` (404), `invalidState` (409).

Returns `202` and [Job](docs/contracts/rest-contracts.md#job).

```http
POST /api/v1/jobs/job_my3gb690_Do0IrrIp1fRT2Br/cancel
```

Answer: `202`

```json
{
  "id": "job_my3gb690_Do0IrrIp1fRT2Br", "tenantId": "ten_my3gb4zr_6LDLapYrxA5Nwbn", "kind": "export", "state": "running",
  "progressDone": 0, "progressTotal": null, "attempts": 1, "maxAttempts": 3, "cancelRequested": true, "runId": null,
  "fileName": null, "errorCode": null, "errorMessage": null, "createdByUserId": null, "startedUtc": "2026-12-25T20:36:43.237226Z",
  "completedUtc": null, "updatedUtc": "2026-12-25T20:36:45.228665Z", "createdUtc": "2026-12-25T20:36:43.236924Z"
}
```

#### `POST /api/v1/jobs/{id}/retry`

Queue a failed or cancelled job again.

Role: `tenantAdministrator`.

Errors: `notFound` (404), `invalidState` (409).

Returns `202` and [Job](docs/contracts/rest-contracts.md#job).

```http
POST /api/v1/jobs/job_my3gb692_ik1lmHxlTmphUqm/retry
```

Answer: `202`

```json
{
  "id": "job_my3gb692_ik1lmHxlTmphUqm", "tenantId": "ten_my3gb4zr_6LDLapYrxA5Nwbn", "kind": "export", "state": "queued",
  "progressDone": 0, "progressTotal": null, "attempts": 0, "maxAttempts": 3, "cancelRequested": false, "runId": null,
  "fileName": null, "errorCode": null, "errorMessage": null, "createdByUserId": null, "startedUtc": "2026-12-25T20:36:43.238541Z",
  "completedUtc": null, "updatedUtc": "2026-12-25T20:36:45.231535Z", "createdUtc": "2026-12-25T20:36:43.238469Z"
}
```

### Runners

Computers that run agents and packs for the server. The runner examples show sample records that were put into the database.

#### `GET /api/v1/runners`

Also `POST /api/v1/runners/enumerate` with the filter in the body.

List runners.

Role: `viewer`.

Query parameters, beside those of every [list](#lists). Each keeps only the records with its value:

| Name | Type | Description |
|---|---|---|
| `state` | `RunnerState` | Link state. |

Sorts by `created`, `name`; default `createdDescending`. `search` covers `name`.

Returns `200` and a page of [Runner](docs/contracts/rest-contracts.md#runner).

```http
GET /api/v1/runners?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0, "continuationToken": null, "endOfResults": true, "totalRecords": 1,
  "recordsRemaining": 0, "totalMs": 1.4,
  "objects": [
    {
      "id": "rnr_my3gb68t_1uGJCqVdQuLl7W4",
      "tenantId": "ten_my3gb4zr_6LDLapYrxA5Nwbn",
      "name": "workstation",
      "labels": [
        "gpu"
      ],
      "state": "offline",
      "version": "0.2.0",
      "platform": "linux-x64",
      "capabilities": [
        "harness:claude"
      ],
      "maxRuns": 1, "activeRuns": 0, "connectedUtc": null, "lastSeenUtc": null, "revokedUtc": null,
      "updatedUtc": "2026-12-25T20:36:43.229081Z", "createdUtc": "2026-12-25T20:36:43.229081Z"
    }
  ]
}
```

```http
POST /api/v1/runners/enumerate

{
  "maxResults": 5,
  "skip": 0,
  "state": "online"
}
```

Answer: `200`, the same page

#### `GET /api/v1/runners/{id}`

Read a runner.

Role: `viewer`.

Errors: `notFound` (404).

Returns `200` and [Runner](docs/contracts/rest-contracts.md#runner).

```http
GET /api/v1/runners/rnr_my3gb68t_1uGJCqVdQuLl7W4
```

Answer: `200`

```json
{
  "id": "rnr_my3gb68t_1uGJCqVdQuLl7W4",
  "tenantId": "ten_my3gb4zr_6LDLapYrxA5Nwbn",
  "name": "workstation",
  "labels": [
    "gpu"
  ],
  "state": "offline",
  "version": "0.2.0",
  "platform": "linux-x64",
  "capabilities": [
    "harness:claude"
  ],
  "maxRuns": 1, "activeRuns": 0, "connectedUtc": null, "lastSeenUtc": null, "revokedUtc": null,
  "updatedUtc": "2026-12-25T20:36:43.229081Z", "createdUtc": "2026-12-25T20:36:43.229081Z"
}
```

#### `GET /api/v1/runners/{id}/events`

Also `POST /api/v1/runners/{id}/events/enumerate` with the filter in the body.

List events of a runner.

Role: `viewer`.

Query parameters, beside those of every [list](#lists). Each keeps only the records with its value:

| Name | Type | Description |
|---|---|---|
| `eventType` | string | Event, for example enrolled, connected, disconnected, revoked. |

Sorts by `created`; default `createdDescending`.

Errors: `notFound` (404).

Returns `200` and a page of [RunnerEvent](docs/contracts/rest-contracts.md#runnerevent).

```http
GET /api/v1/runners/rnr_my3gb68t_1uGJCqVdQuLl7W4/events?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0, "continuationToken": null, "endOfResults": true, "totalRecords": 1,
  "recordsRemaining": 0, "totalMs": 0.758,
  "objects": [
    {
      "id": "rne_my3gb68u_6mqVuTLecctv9Ox",
      "tenantId": "ten_my3gb4zr_6LDLapYrxA5Nwbn",
      "runnerId": "rnr_my3gb68t_1uGJCqVdQuLl7W4",
      "eventType": "connected",
      "message": null,
      "createdUtc": "2026-12-25T20:36:43.230828Z"
    }
  ]
}
```

```http
POST /api/v1/runners/rnr_my3gb68t_1uGJCqVdQuLl7W4/events/enumerate

{
  "maxResults": 5,
  "skip": 0,
  "eventType": "connected"
}
```

Answer: `200`, the same page

#### `POST /api/v1/runner-enrollments`

Create a one-time enrollment token.

Role: `tenantAdministrator`.

Body (JSON):

| Name | Type | Description |
|---|---|---|
| `name` | string | Runner name. Required. At most 128 characters. |
| `labels` | string[] | Labels, at most 32. |
| `expiresMinutes` | integer | Lifetime of the token. Default 60. 1 to 1440. |

Errors: `validationFailed` (400), `conflict` (409).

Returns `201` and [RunnerEnrollmentResponse](docs/contracts/rest-contracts.md#runnerenrollmentresponse).

```http
POST /api/v1/runner-enrollments

{
  "name": "workstation 1766650749",
  "labels": [
    "gpu"
  ],
  "expiresMinutes": 30
}
```

Answer: `201`

```json
{
  "enrollment": {
    "id": "ren_my3gb7t0_aTfka9NkiuG66Jx",
    "tenantId": "ten_my3gb4zr_6LDLapYrxA5Nwbn",
    "name": "workstation 1766650749",
    "labels": [
      "gpu"
    ],
    "expiresUtc": "2026-12-25T21:06:45.253021Z",
    "usedUtc": null,
    "runnerId": null,
    "createdUtc": "2026-12-25T20:36:45.252703Z"
  },
  "token": "wfe_248011ddabdd04154c1ef0024ba57aa8f8681cd497fdf7abb233a87ba3958dcd"
}
```

#### `POST /api/v1/runners/{id}/revoke`

Revoke the credential of a runner.

Role: `tenantAdministrator`.

Errors: `notFound` (404), `invalidState` (409).

Returns `200` and [Runner](docs/contracts/rest-contracts.md#runner).

```http
POST /api/v1/runners/rnr_my3gb68t_1uGJCqVdQuLl7W4/revoke
```

Answer: `200`

```json
{
  "id": "rnr_my3gb68t_1uGJCqVdQuLl7W4",
  "tenantId": "ten_my3gb4zr_6LDLapYrxA5Nwbn",
  "name": "workstation",
  "labels": [
    "gpu"
  ],
  "state": "revoked",
  "version": "0.2.0",
  "platform": "linux-x64",
  "capabilities": [
    "harness:claude"
  ],
  "maxRuns": 1, "activeRuns": 0, "connectedUtc": null, "lastSeenUtc": null, "revokedUtc": "2026-12-25T20:36:45.276568Z",
  "updatedUtc": "2026-12-25T20:36:45.276568Z", "createdUtc": "2026-12-25T20:36:43.229081Z"
}
```

### History

Requests that the server received. The setting `requestHistory.enabled` turns the recording on or off.

#### `GET /api/v1/request-history`

Also `POST /api/v1/request-history/enumerate` with the filter in the body.

List requests to this server, without headers and bodies.

Role: `tenantAdministrator`.

Query parameters, beside those of every [list](#lists). Each keeps only the records with its value:

| Name | Type | Description |
|---|---|---|
| `userId` | string | Caller. |
| `method` | string | HTTP method. |
| `statusCode` | integer | Response status. |
| `requestId` | string | Request id. |
| `traceId` | string | Trace id. |
| `minStatusCode` | integer | Lowest status. |
| `maxStatusCode` | integer | Highest status. |

Sorts by `created`, `duration`; default `createdDescending`. `search` covers `path`, `url`.

Returns `200` and a page of [RequestHistoryEntry](docs/contracts/rest-contracts.md#requesthistoryentry).

```http
GET /api/v1/request-history?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0,
  "continuationToken": "WyJDcmVhdGVkRGVzY2VuZGluZyIsIjIwMjYtMTItMjVUMjA6MzY6NDUuMjYzMzM1WiIsInJxaF9teTNnYjd0Zl9NWjJkZ09vZUhOcndHY20iXQ",
  "endOfResults": false, "totalRecords": 346, "recordsRemaining": 341, "totalMs": 1.35,
  "objects": [
    {
      "id": "rqh_my3gb7tp_OGdKKtLdGdbv4Yy", "tenantId": "ten_my3gb4zr_6LDLapYrxA5Nwbn", "userId": "usr_my3gb4zv_KXA4mb7lOCEvI4e",
      "credentialId": null, "principal": "admin@waffle", "method": "POST", "path": "/api/v1/runners/{id}/revoke",
      "url": "/api/v1/runners/rnr_my3gb68t_1uGJCqVdQuLl7W4/revoke", "statusCode": 200, "durationMs": 3.821,
      "sourceIp": "127.0.0.1", "requestId": "5a0149b3ac0442e2a7099166e921b163", "traceId": "aefbbdf4f1eb6e087ff437fce9ffc637",
      "requestHeaders": {}, "requestBody": null, "requestBodyBytes": 0, "requestBodyTruncated": false, "responseHeaders": {},
      "responseBody": null, "responseBodyBytes": 405, "responseBodyTruncated": false,
      "completedUtc": "2026-12-25T20:36:45.277848Z", "createdUtc": "2026-12-25T20:36:45.273993Z"
    }
  ]
}
```

```http
POST /api/v1/request-history/enumerate

{
  "maxResults": 5,
  "skip": 0,
  "method": "POST"
}
```

Answer: `200`, the same page

#### `GET /api/v1/request-history/summary`

Requests over time. More than 1,000 buckets is an error.

Role: `tenantAdministrator`.

Query parameters:

| Name | Type | Description |
|---|---|---|
| `fromUtc` | time | Start. Default: 24 hours before `toUtc`. |
| `toUtc` | time | End. Default: now. |
| `bucketMinutes` | integer | Bucket length, 1 to 1440. Default 15. 1 to 1440. |
| `method` | string | Only this HTTP method. At most 512 characters. |
| `statusCode` | integer | Only this status. |
| `userId` | string | Only this user. At most 512 characters. |
| `search` | string | Text in the path. At most 512 characters. |

Errors: `validationFailed` (400).

Returns `200` and [RequestHistorySummary](docs/contracts/rest-contracts.md#requesthistorysummary).

```http
GET /api/v1/request-history/summary?bucketMinutes=60
```

Answer: `200`

```json
{
  "totalCount": 350,
  "totalSuccess": 350,
  "totalFailure": 0,
  "averageDurationMs": 4.261217142857142,
  "buckets": [
    {
      "bucketStartUtc": "2026-12-24T20:00:00Z",
      "bucketEndUtc": "2026-12-24T21:00:00Z",
      "successCount": 0,
      "failureCount": 0,
      "averageDurationMs": 0
    }
  ]
}
```

#### `GET /api/v1/request-history/{id}`

Read a request with headers and bodies.

Role: `tenantAdministrator`.

Errors: `notFound` (404).

Returns `200` and [RequestHistoryEntry](docs/contracts/rest-contracts.md#requesthistoryentry).

```http
GET /api/v1/request-history/rqh_my3gb7tp_OGdKKtLdGdbv4Yy
```

Answer: `200`

```json
{
  "id": "rqh_my3gb7tp_OGdKKtLdGdbv4Yy", "tenantId": "ten_my3gb4zr_6LDLapYrxA5Nwbn", "userId": "usr_my3gb4zv_KXA4mb7lOCEvI4e",
  "credentialId": null, "principal": "admin@waffle", "method": "POST", "path": "/api/v1/runners/{id}/revoke",
  "url": "/api/v1/runners/rnr_my3gb68t_1uGJCqVdQuLl7W4/revoke", "statusCode": 200, "durationMs": 3.821, "sourceIp": "127.0.0.1",
  "requestId": "5a0149b3ac0442e2a7099166e921b163", "traceId": "aefbbdf4f1eb6e087ff437fce9ffc637",
  "requestHeaders": {
    "Host": "127.0.0.1:54915",
    "Authorization": "[redacted]",
    "Content-Length": "0"
  },
  "requestBody": null,
  "requestBodyBytes": 0,
  "requestBodyTruncated": false,
  "responseHeaders": {
    "x-request-id": "5a0149b3ac0442e2a7099166e921b163",
    "Cache-Control": "no-store",
    "Connection": "keep-alive"
  },
  "responseBody": "{\"id\":\"rnr_my3gb68t_1uGJCqVdQuLl7W4\",\"tenantId\":\"ten_my3gb4zr_6LDLapYrxA5Nwbn\",\"name\":\"workstation\",\"labels\":[\"gpu\"],\"state\":\"revoked\",\"version\":\"0.2.0\",\"platfo...",
  "responseBodyBytes": 405,
  "responseBodyTruncated": false,
  "completedUtc": "2026-12-25T20:36:45.277848Z",
  "createdUtc": "2026-12-25T20:36:45.273993Z"
}
```

#### `DELETE /api/v1/request-history/{id}`

Delete a request.

Role: `tenantAdministrator`.

Errors: `notFound` (404).

Returns `204` without a body.

```http
DELETE /api/v1/request-history/rqh_my3gb7tp_OGdKKtLdGdbv4Yy
```

Answer: `204`, no body

#### `DELETE /api/v1/request-history`

Delete every request that matches the filter. At least one filter is required.

Role: `tenantAdministrator`.

Query parameters, beside those of every [list](#lists). Each keeps only the records with its value:

| Name | Type | Description |
|---|---|---|
| `userId` | string | Caller. |
| `method` | string | HTTP method. |
| `statusCode` | integer | Response status. |
| `requestId` | string | Request id. |
| `traceId` | string | Trace id. |
| `minStatusCode` | integer | Lowest status. |
| `maxStatusCode` | integer | Highest status. |

Sorts by `created`, `duration`; default `createdDescending`. `search` covers `path`, `url`.

Errors: `validationFailed` (400).

Returns `200` and [DeletedResponse](docs/contracts/rest-contracts.md#deletedresponse).

```http
DELETE /api/v1/request-history?method=OPTIONS
```

Answer: `200`

```json
{
  "deletedCount": 0
}
```

## Events

`GET /api/v1/events` is a WebSocket. Every message is a JSON object with a `type`.

1. Connect. A browser cannot set headers on a WebSocket, so send `{ "type": "authenticate", "token": "<token>" }` as the first message within 10 seconds. Other clients may send the usual headers instead. Never put a token in the URL.
2. The server answers `welcome`.
3. Send `subscribe` at any time to choose events. Without it, every event the caller may see arrives.

| From client | Fields |
|---|---|
| `authenticate` | `token` |
| `subscribe` | `runIds` (up to 100, empty for all), `types` (up to 100, empty for all), `afterSequence` (replay events after this number), `instanceId` (from the `welcome` that gave that number) |
| `ping` | none. The server answers `pong`. |

| From server | Fields and meaning |
|---|---|
| `welcome` | `instanceId`, `sequence` (latest number), `heartbeatSeconds`, `tenantId`, `role` |
| `subscribed` | `sequence`. Replayed events follow it. |
| `resync` | Events were lost, because the client was too slow, asked for events that are no longer kept, or knew another instance. Read the records again through REST. `sequence` is the number to continue from. |
| `heartbeat` | `sequence`. Sent every 15 seconds. |
| `pong` | none |
| `error` | `code`, `message`. `notAuthenticated` is followed by a close. |

Every other message is an event:

| Field | Type | Meaning |
|---|---|---|
| `type` | string | Event type, below. |
| `sequence` | integer | Rises by at least one for each event in an instance. Other tenants' events use numbers too, so gaps are normal. |
| `timestampUtc` | time | When it happened. |
| `tenantId` | string or null | Tenant. |
| `runId` | string or null | Run. |
| `data` | object | Depends on the type. |

| Event | `data` |
|---|---|
| `run.created`, `run.updated`, `run.stateChanged` | the `Run` record |
| `run.deleted` | `id` |
| `run.progress` | `RunProgress`, at most twice a second for each run |
| `run.event` | a `RunEvent` record |
| `run.results` | `id`, `kinds`: result lists that changed, named like their route, such as `cases`. Read them again. |
| `job.updated` | the `Job` record |
| `subject.updated`, `judge.updated`, `profile.updated`, `suite.updated`, `pack.updated`, `runner.updated`, `baseline.updated`, `comparison.updated` | `id`, `action`: `created`, `updated` or `deleted` |
| `settings.updated` | `names`: settings that changed. System administrators only. |
| `server.stopping` | none |

`RunProgress`:

| Field | Type | Meaning |
|---|---|---|
| `phase` | string | `planning`, `running`, `judging`, `scoring` or `done`. |
| `totalTrials`, `completedTrials`, `activeTrials`, `errors` | integer | Trials. |
| `inputTokens`, `outputTokens`, `requests`, `retries` | integer | Usage so far. |
| `estimatedCostUsd` | number or null | Cost so far. |
| `elapsedMs` | number | Time since the start. |
| `message` | string or null | What is happening. |

Close codes: 4401 the session or credential is not valid or was revoked, 4403 the `Origin` is not allowed, 4408 no authentication in time, 1001 the server is stopping. The server checks the session again every 30 seconds.

`GET /api/v1/runners/connect` is the runner link. Its messages are defined with the runner.
