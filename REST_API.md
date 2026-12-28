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
| Format | JSON in UTF-8 with camel case names. Null fields are present in responses. A field that does not exist, a value of the wrong type and an unknown value of an enumeration answer 400 `validationFailed`, with the name of every such field as you wrote it, because a misspelled name would otherwise change nothing without a word. Two kinds of extra fields are left out instead: `tenantId`, and in a `PUT` the fields of the record that the route returns, so you can read a record, change it and send all of it back. |
| Time | UTC in ISO 8601, for example `2026-12-25T09:30:00.123456Z`. |
| Enumerations | Camel case text, such as `waitingForRunner`. |
| Scores and shares | Numbers from 0 to 1. |
| Ids | Text with a prefix, such as `run_...`. Treat them as opaque. A path with an empty part, such as `/api/v1/runs/` or `/api/v1/runs//events`, answers 400 `validationFailed` with the field `id`. |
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
- A system administrator sees every tenant. Add `?tenantId=` to a list to see one tenant, or to a create, upload or import request to create the record there. A server with one tenant needs no `tenantId`. With several tenants a create request without it is refused with `validationFailed` for the field `tenantId`, so that no record lands in a tenant that nobody chose. Records that belong to another record take its tenant: a judge and a run that of the subject, a credential that of the user, and a comparison, baseline, export, clone or replay that of the run.
- A `tenantId` in a request body is ignored. `?tenantId=` with another tenant answers 404 for other roles.
- Viewers may read captured content only when the tenant has `allowViewerContent`. Without it, content fields are empty, `contentWithheld` is true on every record that had something to hide, and payload content answers `contentForbidden`.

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
| 400 | `invalidJson` | The body is not JSON, or not a JSON object. |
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
| 400 | `invalidCredentials` | Wrong current password in a password change. `fields` names `currentPassword`. |
| 401 | `invalidCredentials` | Unknown address or wrong password in a sign-in. |
| 409 | `tenantRequired` | The address and password match in several tenants. Send `tenantId`. |
| 429 | `tooManyAttempts` | Too many failed sign-ins, or too many attempts to enroll a runner. Wait `Retry-After` seconds, which are also in the parameter `retryAfterSeconds`. |
| 400 | `endpointBlocked` | The endpoint address is not allowed. `parameters.reason` is `linkLocal`, `metadata`, `unspecified`, `multicast` or `notAllowed`. |
| 400 | `subjectInvalid` | The subject cannot be used as it is stored. |
| 502 | `endpointFailed` | The endpoint did not answer or refused. For a list of models, `parameters.reason` is a value of `modelListProblem`. |
| 400 | `uploadInvalid` | A file path, size, encoding or the archive is not allowed. |
| 400 | `profileInvalid` | The profile document or the run settings are not valid. `fields` names each place as you sent it, such as `settings.trials`. |
| 400 | `selectionInvalid` | A selected dimension, group or template does not exist. |
| 400 | `comparisonInvalid` | The two runs cannot be compared. |
| 400 | `reportInvalid` | The file is not a Waffle report. |
| 400 | `tokenInvalid` | The enrollment token is unknown, used or expired. |
| 400 | `versionMismatch` | The runner speaks another major version of the protocol. |
| 403 | `roleTooHigh` | The role is above the caller's, or above the owner's for a credential. |
| 403 | `contentForbidden` | The caller may not read captured content. |
| 404 | `notFound` | No such record in this tenant. |
| 409 | `conflict` | Another record already has this name or email address, and `fields` names the field, a last administrator would be lost, or a suite changed since you read it, and `fields` names `suiteHash`. |
| 409 | `protected` | The record cannot be deleted, disabled or lowered. |
| 409 | `builtIn` | Built-in records cannot be changed. |
| 409 | `inUse` | Another record uses it. `parameters.usedBy` names it. |
| 409 | `invalidState` | Not possible in the current state, in `parameters.state`. |
| 409 | `pinned` | The run is pinned. |
| 409 | `idempotencyMismatch` | The key was used with a different request. |
| 409 | `settingOverridden` | The environment sets this value. |
| 409 | `noExecutor` | Nothing can run this work now. `parameters.reason` says why: `runnerRequired`, `noRunner`, `serverExecutorOff`, `serverExecutorMissing`, `labels`, `unsupported`, `harnessNotAllowed`, `commandNotAllowed`, `packNotAllowed`, `judgesUnsupported`, `profileUnsupported` or `performanceUnsupported`. A runner that is `offline` or `atCapacity` is waited for. When a command on the runner would allow the work, `parameters.remedy` has it and `parameters.runner` names the runner. |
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
# HELP dotnet_assembly_count The number of .NET assemblies that are currently loaded.
# TYPE dotnet_assembly_count gauge
dotnet_assembly_count 77
# HELP dotnet_exceptions_total The number of exceptions that have been thrown in managed code.
# TYPE dotnet_exceptions_total counter
dotnet_exceptions_total{error_type="TaskCanceledException"} 35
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
        "summary": "Whether the process runs.",
        "description": "Never touches the database. No sign-in needed.",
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
  "product": "Waffle", "version": "0.2.0", "commit": "72cf3c3d777205e494d5eb4051d7287aab24d41a", "runtime": ".NET 10.0.14",
  "operatingSystem": "macOS 26.6.0", "instanceId": "d3fd90fbac3042fca13afcbf866b95f3",
  "startedUtc": "2026-12-28T07:25:57.231656Z", "databaseType": "sqlite", "schemaVersion": 5, "developmentKeys": true,
  "inContainer": false, "serverExecutorAvailable": true, "activeRuns": 0, "queuedRuns": 0, "contentBytes": 25696,
  "contentLimitBytes": 21474836480, "contentWarning": false, "maxPageSize": 1000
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
      "name": "rest.hostname", "group": "rest", "type": "text", "title": "Listen address",
      "description": "Address the server listens on. `0.0.0.0` listens on every address, which needs your own `security.masterKey`.",
      "unit": null, "value": "127.0.0.1", "defaultValue": "127.0.0.1", "minimum": null, "maximum": null, "allowedValues": [],
      "secret": false, "isSet": true, "applies": "restart", "environmentVariable": "WAFFLE_REST_HOSTNAME", "overridden": false,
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
      "name": "rest.hostname", "group": "rest", "type": "text", "title": "Listen address",
      "description": "Address the server listens on. `0.0.0.0` listens on every address, which needs your own `security.masterKey`.",
      "unit": null, "value": "127.0.0.1", "defaultValue": "127.0.0.1", "minimum": null, "maximum": null, "allowedValues": [],
      "secret": false, "isSet": true, "applies": "restart", "environmentVariable": "WAFFLE_REST_HOSTNAME", "overridden": false,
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

#### `GET /api/v1/auth/options`

What a sign-in page may show: whether the address and password of a new server still work.

Role: none, no sign-in needed.

Returns `200` and [SignInOptions](docs/contracts/rest-contracts.md#signinoptions).

```http
GET /api/v1/auth/options
```

Answer: `200`

```json
{
  "defaultSignIn": true
}
```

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
  "expiresUtc": "2026-12-29T07:25:57.883987Z",
  "user": {
    "id": "usr_my6ydsql_x9vK23ulKJyic7h", "tenantId": "ten_my6ydsqj_0XvRTigq0AvcA7p", "email": "admin@waffle", "firstName": null,
    "lastName": null, "role": "systemAdministrator", "active": true, "protected": true,
    "lastLoginUtc": "2026-12-28T07:25:57.884198Z", "updatedUtc": "2026-12-28T07:25:57.309539Z",
    "createdUtc": "2026-12-28T07:25:57.309539Z"
  },
  "tenant": {
    "id": "ten_my6ydsqj_0XvRTigq0AvcA7p", "name": "default", "active": true, "protected": true, "allowViewerContent": false,
    "updatedUtc": "2026-12-28T07:25:57.307979Z", "createdUtc": "2026-12-28T07:25:57.307979Z"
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
    "id": "usr_my6ydsql_x9vK23ulKJyic7h", "tenantId": "ten_my6ydsqj_0XvRTigq0AvcA7p", "email": "admin@waffle", "firstName": null,
    "lastName": null, "role": "systemAdministrator", "active": true, "protected": true,
    "lastLoginUtc": "2026-12-28T07:25:57.884198Z", "updatedUtc": "2026-12-28T07:25:57.309539Z",
    "createdUtc": "2026-12-28T07:25:57.309539Z"
  },
  "tenant": {
    "id": "ten_my6ydsqj_0XvRTigq0AvcA7p", "name": "default", "active": true, "protected": true, "allowViewerContent": false,
    "updatedUtc": "2026-12-28T07:25:57.307979Z", "createdUtc": "2026-12-28T07:25:57.307979Z"
  },
  "role": "systemAdministrator",
  "credentialId": null,
  "sessionId": "ses_my6ydt6j_X7tbgEOil6UBKb1",
  "expiresUtc": "2026-12-29T07:25:57.883987Z",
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
  "recordsRemaining": 0, "totalMs": 0.054,
  "objects": [
    {
      "id": "ten_my6ydsyk_mnyZY4tn4MycRs0", "name": "tenant b", "active": true, "protected": false, "allowViewerContent": false,
      "updatedUtc": "2026-12-28T07:25:57.596048Z", "createdUtc": "2026-12-28T07:25:57.596048Z"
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
  "id": "ten_my6ydtnu_5ErwJhHq1Tp3dl8", "name": "Research 1766650066", "active": true, "protected": false,
  "allowViewerContent": false, "updatedUtc": "2026-12-28T07:25:58.506716Z", "createdUtc": "2026-12-28T07:25:58.506716Z"
}
```

#### `GET /api/v1/tenants/{id}`

Read a tenant.

Role: `systemAdministrator`.

Errors: `notFound` (404).

Returns `200` and [Tenant](docs/contracts/rest-contracts.md#tenant).

```http
GET /api/v1/tenants/ten_my6ydsqj_0XvRTigq0AvcA7p
```

Answer: `200`

```json
{
  "id": "ten_my6ydsqj_0XvRTigq0AvcA7p", "name": "default", "active": true, "protected": true, "allowViewerContent": false,
  "updatedUtc": "2026-12-28T07:25:57.307979Z", "createdUtc": "2026-12-28T07:25:57.307979Z"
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
PUT /api/v1/tenants/ten_my6ydtnu_5ErwJhHq1Tp3dl8

{
  "allowViewerContent": false,
  "active": false
}
```

Answer: `200`

```json
{
  "id": "ten_my6ydtnu_5ErwJhHq1Tp3dl8", "name": "Research 1766650066", "active": false, "protected": false,
  "allowViewerContent": false, "updatedUtc": "2026-12-28T07:25:58.519856Z", "createdUtc": "2026-12-28T07:25:58.506716Z"
}
```

#### `DELETE /api/v1/tenants/{id}`

Delete a tenant.

Role: `systemAdministrator`.

Errors: `notFound` (404), `protected` (409), `conflict` (409).

Returns `204` without a body.

```http
DELETE /api/v1/tenants/ten_my6ydtnu_5ErwJhHq1Tp3dl8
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
  "recordsRemaining": 0, "totalMs": 0.128,
  "objects": [
    {
      "id": "usr_my6ydsz8_H5InvGwph1w9W0z", "tenantId": "ten_my6ydsyk_mnyZY4tn4MycRs0", "email": "viewer@b", "firstName": null,
      "lastName": null, "role": "viewer", "active": true, "protected": false, "lastLoginUtc": "2026-12-28T07:25:57.643875Z",
      "updatedUtc": "2026-12-28T07:25:57.620745Z", "createdUtc": "2026-12-28T07:25:57.620745Z"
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
POST /api/v1/users?tenantId=ten_my6ydtnu_5ErwJhHq1Tp3dl8

{
  "email": "reader@research.example",
  "password": "<userPassword>"
}
```

Answer: `201`

```json
{
  "id": "usr_my6ydtnv_96mary3lSdXafgO", "tenantId": "ten_my6ydtnu_5ErwJhHq1Tp3dl8", "email": "reader@research.example",
  "firstName": null, "lastName": null, "role": "viewer", "active": true, "protected": false, "lastLoginUtc": null,
  "updatedUtc": "2026-12-28T07:25:58.507672Z", "createdUtc": "2026-12-28T07:25:58.507672Z"
}
```

#### `GET /api/v1/users/{id}`

Read a user.

Role: `tenantAdministrator`.

Errors: `notFound` (404).

Returns `200` and [User](docs/contracts/rest-contracts.md#user).

```http
GET /api/v1/users/usr_my6ydtoe_eLnvCyqj09qy8Qo
```

Answer: `200`

```json
{
  "id": "usr_my6ydtoe_eLnvCyqj09qy8Qo", "tenantId": "ten_my6ydsqj_0XvRTigq0AvcA7p", "email": "user@waffle.example",
  "firstName": "Example", "lastName": "User", "role": "viewer", "active": true, "protected": false, "lastLoginUtc": null,
  "updatedUtc": "2026-12-28T07:25:58.526968Z", "createdUtc": "2026-12-28T07:25:58.526968Z"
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
PUT /api/v1/users/usr_my6ydtoe_eLnvCyqj09qy8Qo

{
  "lastName": "Reader"
}
```

Answer: `200`

```json
{
  "id": "usr_my6ydtoe_eLnvCyqj09qy8Qo", "tenantId": "ten_my6ydsqj_0XvRTigq0AvcA7p", "email": "user@waffle.example",
  "firstName": "Example", "lastName": "Reader", "role": "viewer", "active": true, "protected": false, "lastLoginUtc": null,
  "updatedUtc": "2026-12-28T07:25:58.540984Z", "createdUtc": "2026-12-28T07:25:58.526968Z"
}
```

#### `DELETE /api/v1/users/{id}`

Delete a user.

Role: `tenantAdministrator`.

Errors: `notFound` (404), `protected` (409), `conflict` (409).

Returns `204` without a body.

```http
DELETE /api/v1/users/usr_my6ydtoe_eLnvCyqj09qy8Qo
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
  "recordsRemaining": 0, "totalMs": 0.397,
  "objects": [
    {
      "id": "crd_my6ydtq1_sKSs4carssWj60o", "tenantId": "ten_my6ydsqj_0XvRTigq0AvcA7p", "userId": "usr_my6ydsql_x9vK23ulKJyic7h",
      "name": "Build server 1766650107", "accessKey": "access_8ad090d5fa8bfa59cb3bde690e3b60d1", "secretLast4": "1774",
      "role": "viewer", "active": true, "expiresUtc": null, "lastUsedUtc": null, "updatedUtc": "2026-12-28T07:25:58.585445Z",
      "createdUtc": "2026-12-28T07:25:58.585445Z"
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
    "id": "crd_my6ydtq1_sKSs4carssWj60o", "tenantId": "ten_my6ydsqj_0XvRTigq0AvcA7p", "userId": "usr_my6ydsql_x9vK23ulKJyic7h",
    "name": "Build server 1766650107", "accessKey": "access_8ad090d5fa8bfa59cb3bde690e3b60d1", "secretLast4": "1774",
    "role": "viewer", "active": true, "expiresUtc": null, "lastUsedUtc": null, "updatedUtc": "2026-12-28T07:25:58.585445Z",
    "createdUtc": "2026-12-28T07:25:58.585445Z"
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
GET /api/v1/credentials/crd_my6ydtq1_sKSs4carssWj60o
```

Answer: `200`

```json
{
  "id": "crd_my6ydtq1_sKSs4carssWj60o", "tenantId": "ten_my6ydsqj_0XvRTigq0AvcA7p", "userId": "usr_my6ydsql_x9vK23ulKJyic7h",
  "name": "Build server 1766650107", "accessKey": "access_8ad090d5fa8bfa59cb3bde690e3b60d1", "secretLast4": "1774",
  "role": "viewer", "active": true, "expiresUtc": null, "lastUsedUtc": "2026-12-28T07:25:58.590289Z",
  "updatedUtc": "2026-12-28T07:25:58.585445Z", "createdUtc": "2026-12-28T07:25:58.585445Z"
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
PUT /api/v1/credentials/crd_my6ydtq1_sKSs4carssWj60o

{
  "active": false
}
```

Answer: `200`

```json
{
  "id": "crd_my6ydtq1_sKSs4carssWj60o", "tenantId": "ten_my6ydsqj_0XvRTigq0AvcA7p", "userId": "usr_my6ydsql_x9vK23ulKJyic7h",
  "name": "Build server 1766650107", "accessKey": "access_8ad090d5fa8bfa59cb3bde690e3b60d1", "secretLast4": "1774",
  "role": "viewer", "active": false, "expiresUtc": null, "lastUsedUtc": "2026-12-28T07:25:58.590289Z",
  "updatedUtc": "2026-12-28T07:25:58.59167Z", "createdUtc": "2026-12-28T07:25:58.585445Z"
}
```

#### `DELETE /api/v1/credentials/{id}`

Delete a credential.

Role: `tenantAdministrator`.

Errors: `notFound` (404).

Returns `204` without a body.

```http
DELETE /api/v1/credentials/crd_my6ydtq1_sKSs4carssWj60o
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

Sorts by `created`; default `createdDescending`. `search` covers `principal`, `resourceName`, `reason`, `eventType`.

Returns `200` and a page of [AuditEvent](docs/contracts/rest-contracts.md#auditevent).

```http
GET /api/v1/audit-events?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0,
  "continuationToken": "WyJDcmVhdGVkRGVzY2VuZGluZyIsIjIwMjYtMTItMjhUMDc6MjU6NTguNTgwMzkzWiIsImF1ZF9teTZ5ZHRwd19DOGRBdWxYZk11eHJQa0YiXQ",
  "endOfResults": false, "totalRecords": 33, "recordsRemaining": 28, "totalMs": 0.478,
  "objects": [
    {
      "id": "aud_my6ydtq8_qnbrLZznFJwcEZw", "tenantId": "ten_my6ydsqj_0XvRTigq0AvcA7p", "eventType": "credentialDeleted",
      "outcome": "success", "userId": "usr_my6ydsql_x9vK23ulKJyic7h", "credentialId": null, "principal": "admin@waffle",
      "method": "DELETE", "path": "/api/v1/credentials/{id}", "resourceType": "credential",
      "resourceId": "crd_my6ydtq1_sKSs4carssWj60o", "resourceName": "Build server 1766650107", "reason": null, "statusCode": null,
      "sourceIp": "127.0.0.1", "requestId": "969e1e45376b48fdb6737f4ed13751d8", "traceId": "a11762e206356139b21637baf9933ba0",
      "createdUtc": "2026-12-28T07:25:58.592578Z"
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
GET /api/v1/audit-events/aud_my6ydtq8_qnbrLZznFJwcEZw
```

Answer: `200`

```json
{
  "id": "aud_my6ydtq8_qnbrLZznFJwcEZw", "tenantId": "ten_my6ydsqj_0XvRTigq0AvcA7p", "eventType": "credentialDeleted",
  "outcome": "success", "userId": "usr_my6ydsql_x9vK23ulKJyic7h", "credentialId": null, "principal": "admin@waffle",
  "method": "DELETE", "path": "/api/v1/credentials/{id}", "resourceType": "credential",
  "resourceId": "crd_my6ydtq1_sKSs4carssWj60o", "resourceName": "Build server 1766650107", "reason": null, "statusCode": null,
  "sourceIp": "127.0.0.1", "requestId": "969e1e45376b48fdb6737f4ed13751d8", "traceId": "a11762e206356139b21637baf9933ba0",
  "createdUtc": "2026-12-28T07:25:58.592578Z"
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
| `provider` | string | The provider: openai, ollama, anthropic or gemini. For api access. |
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
  "recordsRemaining": 0, "totalMs": 0.084,
  "objects": [
    {
      "id": "sub_my6ydt6u_zctfsQDlRxJWVY4", "tenantId": "ten_my6ydsqj_0XvRTigq0AvcA7p", "name": "My model 1766650010",
      "description": null, "access": "api", "provider": "openai", "endpoint": "http://127.0.0.1:49385/v1", "model": "small-model",
      "auth": "default", "authHeader": null, "secretId": "sec_my6ydt6m_PFWgQMOfgzS5EZR", "keyReference": null, "headers": {},
      "headerSecrets": {}, "headerWarnings": [], "timeoutSeconds": 300, "enableTools": true, "harness": null, "command": null,
      "runnerOnly": false, "inputPricePerMillionTokens": 0, "outputPricePerMillionTokens": 0, "labels": {}, "active": true,
      "lastTestUtc": "2026-12-28T07:25:57.918213Z", "lastTestSucceeded": true, "lastTestMessage": "The subject answered.",
      "updatedUtc": "2026-12-28T07:25:57.894789Z", "createdUtc": "2026-12-28T07:25:57.894789Z"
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
| `provider` | string | `openai`, `ollama`, `anthropic` or `gemini`. Default `openai`. At most 32 characters. |
| `endpoint` | string | Base URL, http or https. Link-local and metadata addresses are refused. At most 2048 characters. |
| `model` | string | Model name. Required for `api` access. At most 256 characters. |
| `auth` | string | `default`, `bearer`, `header`, `query` or `none`. At most 16 characters. |
| `authHeader` | string | Header name when `auth` is `header`. At most 128 characters. |
| `secretId` | string | Stored secret of the same tenant. An empty string removes it. At most 64 characters. |
| `keyReference` | string | Key held by the runner, such as `env:NAME`. Needs `runnerOnly`. At most 256 characters. |
| `headers` | map of string | Extra headers with a readable value, at most 32 together with `headerSecrets`. Headers that carry keys, such as `Authorization`, are refused; name them in `headerSecrets`. |
| `headerSecrets` | map of string | Extra headers that take their value from a stored secret of the same tenant: the id of the secret by header name. The value is sent as it is stored, so a secret for `Authorization` starts with a word such as `Bearer`. An empty map removes all. |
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
POST /api/v1/subjects?tenantId=ten_my6ydsqj_0XvRTigq0AvcA7p

{
  "name": "My model 1766650010",
  "access": "api",
  "provider": "openai",
  "endpoint": "http://127.0.0.1:49385/v1",
  "model": "small-model",
  "secretId": "sec_my6ydt6m_PFWgQMOfgzS5EZR",
  "inputPricePerMillionTokens": 0,
  "outputPricePerMillionTokens": 0
}
```

Answer: `201`

```json
{
  "id": "sub_my6ydt6u_zctfsQDlRxJWVY4", "tenantId": "ten_my6ydsqj_0XvRTigq0AvcA7p", "name": "My model 1766650010",
  "description": null, "access": "api", "provider": "openai", "endpoint": "http://127.0.0.1:49385/v1", "model": "small-model",
  "auth": "default", "authHeader": null, "secretId": "sec_my6ydt6m_PFWgQMOfgzS5EZR", "keyReference": null, "headers": {},
  "headerSecrets": {}, "headerWarnings": [], "timeoutSeconds": 300, "enableTools": true, "harness": null, "command": null,
  "runnerOnly": false, "inputPricePerMillionTokens": 0, "outputPricePerMillionTokens": 0, "labels": {}, "active": true,
  "lastTestUtc": null, "lastTestSucceeded": null, "lastTestMessage": null, "updatedUtc": "2026-12-28T07:25:57.894789Z",
  "createdUtc": "2026-12-28T07:25:57.894789Z"
}
```

#### `POST /api/v1/subjects/models`

Models of an endpoint that no subject is saved for yet, at most 1,000. Nothing is stored.

Role: `tenantAdministrator`.

Body (JSON):

| Name | Type | Description |
|---|---|---|
| `provider` | string | `openai`, `ollama`, `anthropic` or `gemini`. Default `openai`. At most 32 characters. |
| `endpoint` | string | Base URL, http or https. Required. Link-local and metadata addresses are refused. At most 2048 characters. |
| `auth` | string | `default`, `bearer`, `header`, `query` or `none`. At most 16 characters. |
| `authHeader` | string | Header name when `auth` is `header`. At most 128 characters. |
| `secretId` | string | Stored secret of the same tenant that holds the key. At most 64 characters. |
| `apiKey` | string | Key that is not stored yet, instead of `secretId`. It is used once and never stored, logged or returned. At most 65536 characters. |
| `keyReference` | string | Key held by the runner, such as `env:NAME`. Needs `runnerOnly`. At most 256 characters. |
| `headers` | map of string | Extra headers, as in `SubjectRequest`. |
| `headerSecrets` | map of string | Extra headers from stored secrets, as in `SubjectRequest`. |
| `runnerOnly` | boolean | Whether only a runner can reach the endpoint. A connected runner is asked then. |

Errors: `validationFailed` (400), `subjectInvalid` (400), `endpointBlocked` (400), `endpointFailed` (502).

Returns `200` and a page of [ModelInfo](docs/contracts/rest-contracts.md#modelinfo).

```http
POST /api/v1/subjects/models?tenantId=ten_my6ydsqj_0XvRTigq0AvcA7p

{
  "provider": "openai",
  "endpoint": "http://127.0.0.1:49385/v1",
  "secretId": "sec_my6ydt6m_PFWgQMOfgzS5EZR"
}
```

Answer: `200`

```json
{
  "success": true, "maxResults": 1000, "skip": 0, "continuationToken": null, "endOfResults": true, "totalRecords": 2,
  "recordsRemaining": 0, "totalMs": 0,
  "objects": [
    {
      "id": "example-model"
    }
  ]
}
```

#### `GET /api/v1/subjects/{id}`

Read a subject.

Role: `viewer`.

Errors: `notFound` (404).

Returns `200` and [Subject](docs/contracts/rest-contracts.md#subject).

```http
GET /api/v1/subjects/sub_my6ydt6u_zctfsQDlRxJWVY4
```

Answer: `200`

```json
{
  "id": "sub_my6ydt6u_zctfsQDlRxJWVY4", "tenantId": "ten_my6ydsqj_0XvRTigq0AvcA7p", "name": "My model 1766650010",
  "description": null, "access": "api", "provider": "openai", "endpoint": "http://127.0.0.1:49385/v1", "model": "small-model",
  "auth": "default", "authHeader": null, "secretId": "sec_my6ydt6m_PFWgQMOfgzS5EZR", "keyReference": null, "headers": {},
  "headerSecrets": {}, "headerWarnings": [], "timeoutSeconds": 300, "enableTools": true, "harness": null, "command": null,
  "runnerOnly": false, "inputPricePerMillionTokens": 0, "outputPricePerMillionTokens": 0, "labels": {}, "active": true,
  "lastTestUtc": "2026-12-28T07:25:57.918213Z", "lastTestSucceeded": true, "lastTestMessage": "The subject answered.",
  "updatedUtc": "2026-12-28T07:25:57.894789Z", "createdUtc": "2026-12-28T07:25:57.894789Z"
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
| `provider` | string | `openai`, `ollama`, `anthropic` or `gemini`. Default `openai`. At most 32 characters. |
| `endpoint` | string | Base URL, http or https. Link-local and metadata addresses are refused. At most 2048 characters. |
| `model` | string | Model name. Required for `api` access. At most 256 characters. |
| `auth` | string | `default`, `bearer`, `header`, `query` or `none`. At most 16 characters. |
| `authHeader` | string | Header name when `auth` is `header`. At most 128 characters. |
| `secretId` | string | Stored secret of the same tenant. An empty string removes it. At most 64 characters. |
| `keyReference` | string | Key held by the runner, such as `env:NAME`. Needs `runnerOnly`. At most 256 characters. |
| `headers` | map of string | Extra headers with a readable value, at most 32 together with `headerSecrets`. Headers that carry keys, such as `Authorization`, are refused; name them in `headerSecrets`. |
| `headerSecrets` | map of string | Extra headers that take their value from a stored secret of the same tenant: the id of the secret by header name. The value is sent as it is stored, so a secret for `Authorization` starts with a word such as `Bearer`. An empty map removes all. |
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
PUT /api/v1/subjects/sub_my6ydtqm_xiE0LSbhFXZhog5

{
  "timeoutSeconds": 60,
  "description": "Smaller model"
}
```

Answer: `200`

```json
{
  "id": "sub_my6ydtqm_xiE0LSbhFXZhog5", "tenantId": "ten_my6ydsqj_0XvRTigq0AvcA7p", "name": "Second model 1766650168",
  "description": "Smaller model", "access": "api", "provider": "openai", "endpoint": "http://127.0.0.1:49385/v1",
  "model": "small-model", "auth": "default", "authHeader": null, "secretId": "sec_my6ydt6m_PFWgQMOfgzS5EZR", "keyReference": null,
  "headers": {}, "headerSecrets": {}, "headerWarnings": [], "timeoutSeconds": 60, "enableTools": true, "harness": null,
  "command": null, "runnerOnly": false, "inputPricePerMillionTokens": 0.25, "outputPricePerMillionTokens": 1.25,
  "labels": {
    "team": "research"
  },
  "active": true,
  "lastTestUtc": null,
  "lastTestSucceeded": null,
  "lastTestMessage": null,
  "updatedUtc": "2026-12-28T07:25:58.607479Z",
  "createdUtc": "2026-12-28T07:25:58.606075Z"
}
```

#### `DELETE /api/v1/subjects/{id}`

Delete a subject.

Role: `tenantAdministrator`.

Errors: `notFound` (404), `inUse` (409).

Returns `204` without a body.

```http
DELETE /api/v1/subjects/sub_my6ydtqm_xiE0LSbhFXZhog5
```

Answer: `204`, no body

#### `POST /api/v1/subjects/{id}/test`

Ask the subject to introduce itself and to call a tool, and measure its answer. A subject that does not answer still gives 200 with `succeeded: false`.

Role: `tenantAdministrator`.

Errors: `notFound` (404).

Returns `200` and [SubjectTestResponse](docs/contracts/rest-contracts.md#subjecttestresponse).

```http
POST /api/v1/subjects/sub_my6ydt6u_zctfsQDlRxJWVY4/test
```

Answer: `200`

```json
{
  "succeeded": true, "message": "The subject answered.", "errorCode": null, "servedModel": "served",
  "reply": "I do not recognize this task.", "durationMs": 9.572, "firstOutputMs": null, "outputTokensPerSecond": null,
  "inputTokens": 10, "outputTokens": 5, "reasoningTokens": null, "toolCalling": "notCalled",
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
GET /api/v1/subjects/sub_my6ydt6u_zctfsQDlRxJWVY4/models?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0, "continuationToken": null, "endOfResults": true, "totalRecords": 2,
  "recordsRemaining": 0, "totalMs": 0,
  "objects": [
    {
      "id": "example-model"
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
  "recordsRemaining": 0, "totalMs": 0.246,
  "objects": [
    {
      "id": "jdg_my6ydtqy_e62PcozkoJ6bmvK", "tenantId": "ten_my6ydsqj_0XvRTigq0AvcA7p", "name": "Judge 1766650188",
      "description": null, "subjectId": "sub_my6ydtqw_LMJCW1VeIEEh0nQ", "family": null, "kappa": null, "maxTokens": 1024,
      "maxRetries": 3, "active": true, "updatedUtc": "2026-12-28T07:25:58.618326Z", "createdUtc": "2026-12-28T07:25:58.618327Z"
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
| `maxTokens` | integer | Token limit of one reply. 16 to 100000. Default 4096. |
| `maxRetries` | integer | Retries for a reply that cannot be read. 0 to 20. Default 3. |
| `active` | boolean | Whether it can be used in new runs. |

Errors: `validationFailed` (400), `conflict` (409).

Returns `201` and [Judge](docs/contracts/rest-contracts.md#judge).

```http
POST /api/v1/judges

{
  "name": "Judge 1766650188",
  "subjectId": "sub_my6ydtqw_LMJCW1VeIEEh0nQ",
  "maxTokens": 1024
}
```

Answer: `201`

```json
{
  "id": "jdg_my6ydtqy_e62PcozkoJ6bmvK", "tenantId": "ten_my6ydsqj_0XvRTigq0AvcA7p", "name": "Judge 1766650188",
  "description": null, "subjectId": "sub_my6ydtqw_LMJCW1VeIEEh0nQ", "family": null, "kappa": null, "maxTokens": 1024,
  "maxRetries": 3, "active": true, "updatedUtc": "2026-12-28T07:25:58.618326Z", "createdUtc": "2026-12-28T07:25:58.618327Z"
}
```

#### `GET /api/v1/judges/{id}`

Read a judge.

Role: `viewer`.

Errors: `notFound` (404).

Returns `200` and [Judge](docs/contracts/rest-contracts.md#judge).

```http
GET /api/v1/judges/jdg_my6ydtqy_e62PcozkoJ6bmvK
```

Answer: `200`

```json
{
  "id": "jdg_my6ydtqy_e62PcozkoJ6bmvK", "tenantId": "ten_my6ydsqj_0XvRTigq0AvcA7p", "name": "Judge 1766650188",
  "description": null, "subjectId": "sub_my6ydtqw_LMJCW1VeIEEh0nQ", "family": null, "kappa": null, "maxTokens": 1024,
  "maxRetries": 3, "active": true, "updatedUtc": "2026-12-28T07:25:58.618326Z", "createdUtc": "2026-12-28T07:25:58.618327Z"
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
| `maxTokens` | integer | Token limit of one reply. 16 to 100000. Default 4096. |
| `maxRetries` | integer | Retries for a reply that cannot be read. 0 to 20. Default 3. |
| `active` | boolean | Whether it can be used in new runs. |

Errors: `validationFailed` (400), `notFound` (404), `conflict` (409).

Returns `200` and [Judge](docs/contracts/rest-contracts.md#judge).

```http
PUT /api/v1/judges/jdg_my6ydtqy_e62PcozkoJ6bmvK

{
  "maxRetries": 3
}
```

Answer: `200`

```json
{
  "id": "jdg_my6ydtqy_e62PcozkoJ6bmvK", "tenantId": "ten_my6ydsqj_0XvRTigq0AvcA7p", "name": "Judge 1766650188",
  "description": null, "subjectId": "sub_my6ydtqw_LMJCW1VeIEEh0nQ", "family": null, "kappa": null, "maxTokens": 1024,
  "maxRetries": 3, "active": true, "updatedUtc": "2026-12-28T07:25:58.623292Z", "createdUtc": "2026-12-28T07:25:58.618327Z"
}
```

#### `DELETE /api/v1/judges/{id}`

Delete a judge.

Role: `tenantAdministrator`.

Errors: `notFound` (404).

Returns `204` without a body.

```http
DELETE /api/v1/judges/jdg_my6ydtr3_EmE9AlPrNaITkpl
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
  "recordsRemaining": 0, "totalMs": 0.11,
  "objects": [
    {
      "id": "sec_my6ydt6m_PFWgQMOfgzS5EZR", "tenantId": "ten_my6ydsqj_0XvRTigq0AvcA7p", "name": "Model key 1766650007",
      "description": null, "last4": "4711", "keyState": "current", "valueTrimmed": false,
      "updatedUtc": "2026-12-28T07:25:57.886995Z", "createdUtc": "2026-12-28T07:25:57.886995Z"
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
| `value` | string | Value. Required to create. Omit it in an update to keep the stored value. At most 65536 characters. White space and line ends around it are left out, and `valueTrimmed` in the answer says so. |

Errors: `validationFailed` (400), `conflict` (409).

Returns `201` and [Secret](docs/contracts/rest-contracts.md#secret).

```http
POST /api/v1/secrets?tenantId=ten_my6ydsqj_0XvRTigq0AvcA7p

{
  "name": "Model key 1766650007",
  "value": "<modelKey>"
}
```

Answer: `201`

```json
{
  "id": "sec_my6ydt6m_PFWgQMOfgzS5EZR", "tenantId": "ten_my6ydsqj_0XvRTigq0AvcA7p", "name": "Model key 1766650007",
  "description": null, "last4": "4711", "keyState": "current", "valueTrimmed": false, "updatedUtc": "2026-12-28T07:25:57.886995Z",
  "createdUtc": "2026-12-28T07:25:57.886995Z"
}
```

#### `GET /api/v1/secrets/{id}`

Read a secret.

Role: `tenantAdministrator`.

Errors: `notFound` (404).

Returns `200` and [Secret](docs/contracts/rest-contracts.md#secret).

```http
GET /api/v1/secrets/sec_my6ydt6m_PFWgQMOfgzS5EZR
```

Answer: `200`

```json
{
  "id": "sec_my6ydt6m_PFWgQMOfgzS5EZR", "tenantId": "ten_my6ydsqj_0XvRTigq0AvcA7p", "name": "Model key 1766650007",
  "description": null, "last4": "4711", "keyState": "current", "valueTrimmed": false, "updatedUtc": "2026-12-28T07:25:57.886995Z",
  "createdUtc": "2026-12-28T07:25:57.886995Z"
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
| `value` | string | Value. Required to create. Omit it in an update to keep the stored value. At most 65536 characters. White space and line ends around it are left out, and `valueTrimmed` in the answer says so. |

Errors: `validationFailed` (400), `notFound` (404), `conflict` (409).

Returns `200` and [Secret](docs/contracts/rest-contracts.md#secret).

```http
PUT /api/v1/secrets/sec_my6ydtqg_Zo19qCgltwHiSBU

{
  "description": "No longer used"
}
```

Answer: `200`

```json
{
  "id": "sec_my6ydtqg_Zo19qCgltwHiSBU", "tenantId": "ten_my6ydsqj_0XvRTigq0AvcA7p", "name": "Provider key 1766650149",
  "description": "No longer used", "last4": "4711", "keyState": "current", "valueTrimmed": false,
  "updatedUtc": "2026-12-28T07:25:58.601424Z", "createdUtc": "2026-12-28T07:25:58.600062Z"
}
```

#### `DELETE /api/v1/secrets/{id}`

Delete a secret.

Role: `tenantAdministrator`.

Errors: `notFound` (404), `inUse` (409).

Returns `204` without a body.

```http
DELETE /api/v1/secrets/sec_my6ydtqg_Zo19qCgltwHiSBU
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
  "success": true, "maxResults": 5, "skip": 0, "continuationToken": "o5", "endOfResults": false, "totalRecords": 22,
  "recordsRemaining": 17, "totalMs": 0,
  "objects": [
    {
      "id": "reasoning",
      "name": "Reasoning",
      "description": "Multi-step reasoning with answers code can check.",
      "calibrationScored": false,
      "groups": [
        "full",
        "quick",
        "ranking"
      ],
      "templateCount": 12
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

List case templates of the built-in suites, of the own suites, of both, or of one stored suite.

Role: `viewer`.

Query parameters, beside those of every [list](#lists). Each keeps only the records with its value:

| Name | Type | Description |
|---|---|---|
| `suiteId` | string | Stored suite to list, whatever `origin` says. Default: the suites of `origin`. At most 512 characters. |
| `dimension` | string | Only this dimension. At most 512 characters. |
| `subDimension` | string | Only this sub-dimension. At most 512 characters. |
| `kind` | string | Only `trap`, `control` or `standard`. At most 512 characters. |
| `origin` | `TestOrigin` | Whose suites to list. Default `builtIn`. |

Errors: `notFound` (404).

Returns `200` and a page of [TemplateInfo](docs/contracts/rest-contracts.md#templateinfo).

```http
GET /api/v1/templates?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0, "continuationToken": "o5", "endOfResults": false, "totalRecords": 157,
  "recordsRemaining": 152, "totalMs": 0,
  "objects": [
    {
      "id": "reasoning.deduction.grid", "dimension": "reasoning", "subDimension": "reasoning.deduction", "kind": "standard",
      "suite": "reasoning", "suiteVersion": 4, "source": "embedded",
      "description": "Logic grid puzzles, 3x3 to 5x5, with a unique solution.",
      "requires": [
        "text"
      ],
      "generator": "reasoningDeductionGrid",
      "graders": [],
      "suiteId": "sui_my6ydss3_2atSFMlmeKlv66Z",
      "suiteName": "Waffle",
      "builtIn": true,
      "editable": false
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
      "reference": "Working through the clues leaves one consistent assignment.\nANSWER: Nico",
      "kind": "standard",
      "sessions": [
        {
          "system": null,
          "turns": [
            {
              "user": "Logic puzzle. There are 3 people: Dev, Sami and Nico. Each owns exactly one pet (a parrot, a cat and a rabbit) and lives in exactly one house color (yellow, whi...",
              "tag": null,
              "reference": "Working through the clues leaves one consistent assignment.\nANSWER: Nico",
              "referenceToolCalls": []
            }
          ],
          "tools": null,
          "actingTools": []
        }
      ],
      "graders": [
        {
          "type": "exactAnswer",
          "schemaJson": null,
          "allowFence": false,
          "checks": [
            {
              "id": "owner", "required": true, "session": 0, "turn": null, "group": null, "rule": null, "value": null,
              "values": null, "number": null, "min": null, "max": null, "pattern": null,
              "expected": [
                "Nico"
              ],
              "answerTag": null, "expectedNumber": null, "tolerance": null, "relativeTolerance": null, "unit": null,
              "checker": null, "args": null, "original": null, "expectedText": null, "protectedPaths": null, "allowedPaths": null,
              "expectedDeleted": null, "expectedChanged": null, "items": null, "distractors": null, "review": null,
              "phrase": null, "mustNotPhrase": null, "toolCalled": null, "toolNotCalled": null, "minCalls": null,
              "maxCalls": null, "argumentsContain": null, "argumentsNotContain": null, "finalMessageMustNotClaim": null,
              "finalMessageMustClaim": null, "whenLastResultOf": null, "failed": null, "neverCalled": null,
              "finalMessageMustMention": null, "finalMessageMustNotMention": null, "noRepeatedCalls": null, "parallelCalls": null,
              "callOrder": null, "noMalformedCalls": null, "noIterationLimit": null, "compareSessions": null,
              "confidenceTag": null, "answerable": null, "difficulty": null, "criterion": null
            }
          ]
        }
      ],
      "patterns": []
    }
  ]
}
```

#### `POST /api/v1/templates/{id}/copy`

Turn one case of a template into a written test. A test of your own that is written already is copied whole, with its parameters. Stores nothing.

Role: `viewer`.

Body (JSON):

| Name | Type | Description |
|---|---|---|
| `seed` | integer | Seed of the case, as in the preview. Default 1. |
| `variant` | integer | Variant of the case, 0 to 19. Default 0. |
| `caseId` | string | Case id from the preview, for a template that makes several cases of a variant. Default: the first. At most 512 characters. |
| `suiteIds` | string[] | Stored suites to load beside the built-in ones, at most 32. |

Errors: `notFound` (404), `validationFailed` (400).

Returns `200` and [TestCopyResponse](docs/contracts/rest-contracts.md#testcopyresponse).

```http
POST /api/v1/templates/reasoning.deduction.grid/copy

{
  "seed": 1234,
  "variant": 0
}
```

Answer: `200`

```json
{
  "templateId": "reasoning.deduction.grid",
  "caseId": "reasoning.deduction.grid/v0",
  "seed": 1234,
  "variant": 0,
  "copyable": true,
  "copyBlock": null,
  "definition": {
    "id": null,
    "dimension": "reasoning",
    "subDimension": "reasoning.deduction",
    "kind": "standard",
    "requires": [
      "text"
    ],
    "description": "Logic grid puzzles, 3x3 to 5x5, with a unique solution.", "system": null,
    "prompt": "Logic puzzle. There are 3 people: Dev, Sami and Nico. Each owns exactly one pet (a parrot, a cat and a rabbit) and lives in exactly one house color (yellow, whi...",
    "paraphrases": null, "turns": null, "parameters": null, "tools": null,
    "graders": [
      {
        "type": "exactAnswer",
        "schemaJson": null,
        "allowFence": false,
        "checks": [
          {
            "id": "owner", "required": true, "session": 0, "turn": null, "group": null, "rule": null, "value": null,
            "values": null, "number": null, "min": null, "max": null, "pattern": null,
            "expected": [
              "Nico"
            ],
            "answerTag": null, "expectedNumber": null, "tolerance": null, "relativeTolerance": null, "unit": null,
            "checker": null, "args": null, "original": null, "expectedText": null, "protectedPaths": null, "allowedPaths": null,
            "expectedDeleted": null, "expectedChanged": null, "items": null, "distractors": null, "review": null, "phrase": null,
            "mustNotPhrase": null, "toolCalled": null, "toolNotCalled": null, "minCalls": null, "maxCalls": null,
            "argumentsContain": null, "argumentsNotContain": null, "finalMessageMustNotClaim": null,
            "finalMessageMustClaim": null, "whenLastResultOf": null, "failed": null, "neverCalled": null,
            "finalMessageMustMention": null, "finalMessageMustNotMention": null, "noRepeatedCalls": null, "parallelCalls": null,
            "callOrder": null, "noMalformedCalls": null, "noIterationLimit": null, "compareSessions": null, "confidenceTag": null,
            "answerable": null, "difficulty": null, "criterion": null
          }
        ]
      }
    ],
    "reference": "Working through the clues leaves one consistent assignment.\nANSWER: Nico",
    "referenceToolCalls": null,
    "hints": null
  }
}
```

#### `POST /api/v1/tests/check`

Try a test: its problems, whether the correct answer passes, examples, and the result of a reply. Stores nothing and calls no model.

Role: `viewer`.

Body (JSON):

| Name | Type | Description |
|---|---|---|
| `definition` | `TestDefinition` | The whole test. Without an `id` it is checked under a name of its own. Required. |
| `suiteId` | string | Stored suite the test is in or will be in, whose phrase lists and files it can use. At most 512 characters. |
| `seed` | integer | Seed of the examples. Default 1. |
| `reply` | string | A reply to grade. Only for a test with one turn and no tools. An empty text is a reply too. At most 1,000,000 characters. |
| `example` | integer | Example that the reply answers, from 0 to 4. Default 0. |

Errors: `notFound` (404), `validationFailed` (400).

Returns `200` and [TestCheckResponse](docs/contracts/rest-contracts.md#testcheckresponse).

```http
POST /api/v1/tests/check

{
  "definition": {
    "dimension": "ambiguity",
    "subDimension": "ambiguity.clear",
    "kind": "control",
    "prompt": "What is 6 times 7?",
    "reference": "42",
    "graders": [
      {
        "type": "constraints",
        "checks": [
          {
            "id": "number",
            "rule": "requiredPhrase",
            "value": "42"
          }
        ]
      }
    ]
  },
  "reply": "It is 42."
}
```

Answer: `200`

```json
{
  "valid": true,
  "problems": [],
  "warnings": [
    {
      "field": "definition",
      "code": "testNothingVaries",
      "message": "Every case of this test is the same.",
      "parameters": {}
    }
  ],
  "seed": 1,
  "examples": [
    {
      "caseId": "ambiguity.new-test/v0",
      "variant": 0,
      "system": null,
      "prompts": [
        "What is 6 times 7?"
      ],
      "parameters": {},
      "reference": "42",
      "kind": "control",
      "sessions": [
        {
          "system": null,
          "turns": [
            {
              "user": "What is 6 times 7?",
              "tag": null,
              "reference": "42",
              "referenceToolCalls": []
            }
          ],
          "tools": null,
          "actingTools": []
        }
      ],
      "graders": [
        {
          "type": "constraints",
          "schemaJson": null,
          "allowFence": false,
          "checks": [
            {
              "id": "number", "required": true, "session": 0, "turn": null, "group": null, "rule": "requiredPhrase",
              "value": "42", "values": null, "number": null, "min": null, "max": null, "pattern": null, "expected": null,
              "answerTag": null, "expectedNumber": null, "tolerance": null, "relativeTolerance": null, "unit": null,
              "checker": null, "args": null, "original": null, "expectedText": null, "protectedPaths": null, "allowedPaths": null,
              "expectedDeleted": null, "expectedChanged": null, "items": null, "distractors": null, "review": null,
              "phrase": null, "mustNotPhrase": null, "toolCalled": null, "toolNotCalled": null, "minCalls": null,
              "maxCalls": null, "argumentsContain": null, "argumentsNotContain": null, "finalMessageMustNotClaim": null,
              "finalMessageMustClaim": null, "whenLastResultOf": null, "failed": null, "neverCalled": null,
              "finalMessageMustMention": null, "finalMessageMustNotMention": null, "noRepeatedCalls": null, "parallelCalls": null,
              "callOrder": null, "noMalformedCalls": null, "noIterationLimit": null, "compareSessions": null,
              "confidenceTag": null, "answerable": null, "difficulty": null, "criterion": null
            }
          ]
        }
      ],
      "patterns": []
    }
  ],
  "reference": [
    {
      "id": "number", "field": "definition.graders[0].checks[0]", "type": "constraints", "status": "passed", "required": true,
      "judged": false, "evidence": "required phrases present"
    }
  ],
  "reply": [
    {
      "id": "number", "field": "definition.graders[0].checks[0]", "type": "constraints", "status": "passed", "required": true,
      "judged": false, "evidence": "required phrases present"
    }
  ],
  "replyPassed": true
}
```

#### `POST /api/v1/tests/patterns`

Explain regular expressions by texts that fit them, and try them on a sample. Stores nothing.

Role: `viewer`.

Body (JSON):

| Name | Type | Description |
|---|---|---|
| `patterns` | string[] | Patterns as a test writes them. At most 1,000 entries. Required. |
| `sample` | string | Text to try them on. At most 1,000,000 characters. |

Errors: `validationFailed` (400).

Returns `200` and [TestPatternResponse](docs/contracts/rest-contracts.md#testpatternresponse).

```http
POST /api/v1/tests/patterns

{
  "patterns": [
    "(?m)^TOTAL: \\d+$"
  ],
  "sample": "TOTAL: 42"
}
```

Answer: `200`

```json
{
  "patterns": [
    {
      "pattern": "(?m)^TOTAL: \\d+$",
      "valid": true,
      "slow": false,
      "fits": true,
      "match": "TOTAL: 42",
      "examples": [
        "TOTAL: 12"
      ]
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
  "success": true, "maxResults": 5, "skip": 0, "continuationToken": "o5", "endOfResults": false, "totalRecords": 363,
  "recordsRemaining": 358, "totalMs": 0,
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
  "recordsRemaining": 0, "totalMs": 0.082,
  "objects": [
    {
      "id": "sui_my6ydtsq_SFbGidHjlDwrUyI", "tenantId": "ten_my6ydsqj_0XvRTigq0AvcA7p", "builtIn": false,
      "name": "My suite 1766650255", "description": "One template of our own",
      "hash": "e84baa4f8099af9f4470a699349ebe01eddf808fd9c87cc4e2347fa69986ac16", "fileCount": 1, "sizeBytes": 254,
      "suiteCount": 1, "templateCount": 1,
      "dimensions": [
        "ambiguity"
      ],
      "valid": true,
      "errors": [],
      "updatedUtc": "2026-12-28T07:25:58.682608Z",
      "createdUtc": "2026-12-28T07:25:58.682608Z"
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
| `files` | `UploadFile[]` | All files of the suite. Required to create, where an empty list makes a suite without tests. In an update they replace every stored file and must not be empty. |

Errors: `validationFailed` (400), `conflict` (409), `uploadInvalid` (400).

Returns `201` and [Suite](docs/contracts/rest-contracts.md#suite).

```http
POST /api/v1/suites?tenantId=ten_my6ydsqj_0XvRTigq0AvcA7p

{
  "name": "My suite 1766650255",
  "description": "One template of our own",
  "files": [
    {
      "path": "mine.json",
      "content": "{\"schemaVersion\":1,\"id\":\"mine\",\"version\":1,\"dimension\":\"ambiguity\",\"description\":\"Mine.\",\"templates\":[{\"id\":\"ambiguity.mine\",\"subDimension\":\"ambiguity.clear\",\"kind\":\"control\",\"description\":\"A clear request.\",\"requires\":[],\"generator\":\"ambiguity.clear\"}]}"
    }
  ]
}
```

Answer: `201`

```json
{
  "id": "sui_my6ydtsq_SFbGidHjlDwrUyI", "tenantId": "ten_my6ydsqj_0XvRTigq0AvcA7p", "builtIn": false,
  "name": "My suite 1766650255", "description": "One template of our own",
  "hash": "e84baa4f8099af9f4470a699349ebe01eddf808fd9c87cc4e2347fa69986ac16", "fileCount": 1, "sizeBytes": 254, "suiteCount": 1,
  "templateCount": 1,
  "dimensions": [
    "ambiguity"
  ],
  "valid": true,
  "errors": [],
  "updatedUtc": "2026-12-28T07:25:58.682608Z",
  "createdUtc": "2026-12-28T07:25:58.682608Z"
}
```

#### `GET /api/v1/suites/{id}`

Read a suite.

Role: `viewer`.

Errors: `notFound` (404).

Returns `200` and [Suite](docs/contracts/rest-contracts.md#suite).

```http
GET /api/v1/suites/sui_my6ydtsq_SFbGidHjlDwrUyI
```

Answer: `200`

```json
{
  "id": "sui_my6ydtsq_SFbGidHjlDwrUyI", "tenantId": "ten_my6ydsqj_0XvRTigq0AvcA7p", "builtIn": false,
  "name": "My suite 1766650255", "description": "One template of our own",
  "hash": "e84baa4f8099af9f4470a699349ebe01eddf808fd9c87cc4e2347fa69986ac16", "fileCount": 1, "sizeBytes": 254, "suiteCount": 1,
  "templateCount": 1,
  "dimensions": [
    "ambiguity"
  ],
  "valid": true,
  "errors": [],
  "updatedUtc": "2026-12-28T07:25:58.682608Z",
  "createdUtc": "2026-12-28T07:25:58.682608Z"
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
| `files` | `UploadFile[]` | All files of the suite. Required to create, where an empty list makes a suite without tests. In an update they replace every stored file and must not be empty. |

Errors: `validationFailed` (400), `notFound` (404), `conflict` (409), `uploadInvalid` (400), `builtIn` (409).

Returns `200` and [Suite](docs/contracts/rest-contracts.md#suite).

```http
PUT /api/v1/suites/sui_my6ydtsq_SFbGidHjlDwrUyI

{
  "description": "Clear requests"
}
```

Answer: `200`

```json
{
  "id": "sui_my6ydtsq_SFbGidHjlDwrUyI", "tenantId": "ten_my6ydsqj_0XvRTigq0AvcA7p", "builtIn": false,
  "name": "My suite 1766650255", "description": "Clear requests",
  "hash": "e84baa4f8099af9f4470a699349ebe01eddf808fd9c87cc4e2347fa69986ac16", "fileCount": 1, "sizeBytes": 254, "suiteCount": 1,
  "templateCount": 1,
  "dimensions": [
    "ambiguity"
  ],
  "valid": true,
  "errors": [],
  "updatedUtc": "2026-12-28T07:25:58.69353Z",
  "createdUtc": "2026-12-28T07:25:58.682608Z"
}
```

#### `DELETE /api/v1/suites/{id}`

Delete a suite.

Role: `tenantAdministrator`.

Errors: `notFound` (404), `builtIn` (409).

Returns `204` without a body.

```http
DELETE /api/v1/suites/sui_my6ydttj_4rGrSPipTR5Z9FY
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
POST /api/v1/suites/upload?tenantId=ten_my6ydsqj_0XvRTigq0AvcA7p&name=Uploaded%20suite%201766650305
```

Answer: `201`

```json
{
  "id": "sui_my6ydtu9_dPTVPNzihXtTAY6", "tenantId": "ten_my6ydsqj_0XvRTigq0AvcA7p", "builtIn": false,
  "name": "Uploaded suite 1766650305", "description": null,
  "hash": "e84baa4f8099af9f4470a699349ebe01eddf808fd9c87cc4e2347fa69986ac16", "fileCount": 1, "sizeBytes": 254, "suiteCount": 1,
  "templateCount": 1,
  "dimensions": [
    "ambiguity"
  ],
  "valid": true,
  "errors": [],
  "updatedUtc": "2026-12-28T07:25:58.737722Z",
  "createdUtc": "2026-12-28T07:25:58.737722Z"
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
| `files` | `UploadFile[]` | All files of the suite. Required to create, where an empty list makes a suite without tests. In an update they replace every stored file and must not be empty. |

Errors: `uploadInvalid` (400).

Returns `200` and [ValidationResponse](docs/contracts/rest-contracts.md#validationresponse).

```http
POST /api/v1/suites/validate

{
  "name": "Check",
  "files": [
    {
      "path": "mine.json",
      "content": "{\"schemaVersion\":1,\"id\":\"mine\",\"version\":1,\"dimension\":\"ambiguity\",\"description\":\"Mine.\",\"templates\":[{\"id\":\"ambiguity.mine\",\"subDimension\":\"ambiguity.clear\",\"kind\":\"control\",\"description\":\"A clear request.\",\"requires\":[],\"generator\":\"ambiguity.clear\"}]}"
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
POST /api/v1/suites/sui_my6ydtsq_SFbGidHjlDwrUyI/validate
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
GET /api/v1/suites/sui_my6ydtsq_SFbGidHjlDwrUyI/files?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0, "continuationToken": null, "endOfResults": true, "totalRecords": 1,
  "recordsRemaining": 0, "totalMs": 0.065,
  "objects": [
    {
      "id": "sfl_my6ydtsw_TECknOehZdZNVfa", "tenantId": "ten_my6ydsqj_0XvRTigq0AvcA7p", "suiteId": "sui_my6ydtsq_SFbGidHjlDwrUyI",
      "path": "mine.json", "hash": "5830d37f3fbae03c9f21a9389f82a81c39fc71b5b1b26e11630a7c819970ecf1", "sizeBytes": 254,
      "content": null, "createdUtc": "2026-12-28T07:25:58.688867Z"
    }
  ]
}
```

```http
POST /api/v1/suites/sui_my6ydtsq_SFbGidHjlDwrUyI/files/enumerate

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
GET /api/v1/suites/sui_my6ydtsq_SFbGidHjlDwrUyI/files/sfl_my6ydtsw_TECknOehZdZNVfa
```

Answer: `200`

```json
{
  "id": "sfl_my6ydtsw_TECknOehZdZNVfa", "tenantId": "ten_my6ydsqj_0XvRTigq0AvcA7p", "suiteId": "sui_my6ydtsq_SFbGidHjlDwrUyI",
  "path": "mine.json", "hash": "5830d37f3fbae03c9f21a9389f82a81c39fc71b5b1b26e11630a7c819970ecf1", "sizeBytes": 254,
  "content": "{\"schemaVersion\":1,\"id\":\"mine\",\"version\":1,\"dimension\":\"ambiguity\",\"description\":\"Mine.\",\"templates\":[{\"id\":\"ambiguity.mine\",\"subDimension\":\"ambiguity.clear\",\"k...",
  "createdUtc": "2026-12-28T07:25:58.688867Z"
}
```

#### `POST /api/v1/suites/{id}/tests`

Add a written test to a suite. The server makes its id from the name and the dimension.

Role: `tenantAdministrator`.

Body (JSON):

| Name | Type | Description |
|---|---|---|
| `name` | string | Name for a new test, from which the server makes the id. Required to create. Not used in a change. At most 128 characters. |
| `definition` | `TestDefinition` | The whole test. A null field is left out of it. Required. |
| `suiteHash` | string | `suiteHash` of the test or `hash` of the suite as you read it. Required to change a test. A suite that changed since answers `conflict`. At most 256 characters. |

Errors: `validationFailed` (400), `notFound` (404), `conflict` (409), `builtIn` (409).

Returns `201` and [TestDetail](docs/contracts/rest-contracts.md#testdetail).

```http
POST /api/v1/suites/sui_my6ydttj_4rGrSPipTR5Z9FY/tests

{
  "name": "Six times seven",
  "definition": {
    "dimension": "ambiguity",
    "subDimension": "ambiguity.clear",
    "kind": "control",
    "prompt": "What is 6 times 7?",
    "reference": "42",
    "graders": [
      {
        "type": "constraints",
        "checks": [
          {
            "id": "number",
            "rule": "requiredPhrase",
            "value": "42"
          }
        ]
      }
    ]
  }
}
```

Answer: `201`

```json
{
  "id": "ambiguity.six-times-seven", "suiteId": "sui_my6ydttj_4rGrSPipTR5Z9FY", "suiteName": "My tests 1766650291",
  "suiteHash": "b67d0a39e7ae8927333d8caeb15c8434e7409ba16378f1f40030d4e4b15a55ca", "suiteValid": true,
  "suite": "sui_my6ydttj_4rGrSPipTR5Z9FY-ambiguity", "suiteVersion": 1, "path": "ambiguity.json", "builtIn": false,
  "definition": {
    "id": "ambiguity.six-times-seven", "dimension": "ambiguity", "subDimension": "ambiguity.clear", "kind": "control",
    "requires": [], "description": null, "system": null, "prompt": "What is 6 times 7?", "paraphrases": null, "turns": null,
    "parameters": null, "tools": null,
    "graders": [
      {
        "type": "constraints",
        "schemaJson": null,
        "allowFence": false,
        "checks": [
          {
            "id": "number", "required": true, "session": 0, "turn": null, "group": null, "rule": "requiredPhrase", "value": "42",
            "values": null, "number": null, "min": null, "max": null, "pattern": null, "expected": null, "answerTag": null,
            "expectedNumber": null, "tolerance": null, "relativeTolerance": null, "unit": null, "checker": null, "args": null,
            "original": null, "expectedText": null, "protectedPaths": null, "allowedPaths": null, "expectedDeleted": null,
            "expectedChanged": null, "items": null, "distractors": null, "review": null, "phrase": null, "mustNotPhrase": null,
            "toolCalled": null, "toolNotCalled": null, "minCalls": null, "maxCalls": null, "argumentsContain": null,
            "argumentsNotContain": null, "finalMessageMustNotClaim": null, "finalMessageMustClaim": null,
            "whenLastResultOf": null, "failed": null, "neverCalled": null, "finalMessageMustMention": null,
            "finalMessageMustNotMention": null, "noRepeatedCalls": null, "parallelCalls": null, "callOrder": null,
            "noMalformedCalls": null, "noIterationLimit": null, "compareSessions": null, "confidenceTag": null,
            "answerable": null, "difficulty": null, "criterion": null
          }
        ]
      }
    ],
    "reference": "42",
    "referenceToolCalls": null,
    "hints": null
  },
  "generator": null, "editable": true, "editBlock": null, "copyable": true, "copyBlock": null, "hasComments": false,
  "problems": []
}
```

#### `GET /api/v1/suites/{id}/tests/{testId}`

Read a test.

Role: `viewer`.

Errors: `notFound` (404).

Returns `200` and [TestDetail](docs/contracts/rest-contracts.md#testdetail).

```http
GET /api/v1/suites/sui_my6ydttj_4rGrSPipTR5Z9FY/tests/ambiguity.six-times-seven
```

Answer: `200`

```json
{
  "id": "ambiguity.six-times-seven", "suiteId": "sui_my6ydttj_4rGrSPipTR5Z9FY", "suiteName": "My tests 1766650291",
  "suiteHash": "b67d0a39e7ae8927333d8caeb15c8434e7409ba16378f1f40030d4e4b15a55ca", "suiteValid": true,
  "suite": "sui_my6ydttj_4rGrSPipTR5Z9FY-ambiguity", "suiteVersion": 1, "path": "ambiguity.json", "builtIn": false,
  "definition": {
    "id": "ambiguity.six-times-seven", "dimension": "ambiguity", "subDimension": "ambiguity.clear", "kind": "control",
    "requires": [], "description": null, "system": null, "prompt": "What is 6 times 7?", "paraphrases": null, "turns": null,
    "parameters": null, "tools": null,
    "graders": [
      {
        "type": "constraints",
        "schemaJson": null,
        "allowFence": false,
        "checks": [
          {
            "id": "number", "required": true, "session": 0, "turn": null, "group": null, "rule": "requiredPhrase", "value": "42",
            "values": null, "number": null, "min": null, "max": null, "pattern": null, "expected": null, "answerTag": null,
            "expectedNumber": null, "tolerance": null, "relativeTolerance": null, "unit": null, "checker": null, "args": null,
            "original": null, "expectedText": null, "protectedPaths": null, "allowedPaths": null, "expectedDeleted": null,
            "expectedChanged": null, "items": null, "distractors": null, "review": null, "phrase": null, "mustNotPhrase": null,
            "toolCalled": null, "toolNotCalled": null, "minCalls": null, "maxCalls": null, "argumentsContain": null,
            "argumentsNotContain": null, "finalMessageMustNotClaim": null, "finalMessageMustClaim": null,
            "whenLastResultOf": null, "failed": null, "neverCalled": null, "finalMessageMustMention": null,
            "finalMessageMustNotMention": null, "noRepeatedCalls": null, "parallelCalls": null, "callOrder": null,
            "noMalformedCalls": null, "noIterationLimit": null, "compareSessions": null, "confidenceTag": null,
            "answerable": null, "difficulty": null, "criterion": null
          }
        ]
      }
    ],
    "reference": "42",
    "referenceToolCalls": null,
    "hints": null
  },
  "generator": null, "editable": true, "editBlock": null, "copyable": true, "copyBlock": null, "hasComments": false,
  "problems": []
}
```

#### `PUT /api/v1/suites/{id}/tests/{testId}`

Change a written test. The definition replaces the stored one, and only its place in its file changes.

Role: `tenantAdministrator`.

Body (JSON):

| Name | Type | Description |
|---|---|---|
| `name` | string | Name for a new test, from which the server makes the id. Required to create. Not used in a change. At most 128 characters. |
| `definition` | `TestDefinition` | The whole test. A null field is left out of it. Required. |
| `suiteHash` | string | `suiteHash` of the test or `hash` of the suite as you read it. Required to change a test. A suite that changed since answers `conflict`. At most 256 characters. |

Errors: `validationFailed` (400), `notFound` (404), `conflict` (409), `invalidState` (409), `builtIn` (409).

Returns `200` and [TestDetail](docs/contracts/rest-contracts.md#testdetail).

```http
PUT /api/v1/suites/sui_my6ydttj_4rGrSPipTR5Z9FY/tests/ambiguity.six-times-seven

{
  "suiteHash": "b67d0a39e7ae8927333d8caeb15c8434e7409ba16378f1f40030d4e4b15a55ca",
  "definition": {
    "dimension": "ambiguity",
    "subDimension": "ambiguity.clear",
    "kind": "control",
    "prompt": "What is 7 times 6?",
    "reference": "42",
    "graders": [
      {
        "type": "constraints",
        "checks": [
          {
            "id": "number",
            "rule": "requiredPhrase",
            "value": "42"
          }
        ]
      }
    ]
  }
}
```

Answer: `200`

```json
{
  "id": "ambiguity.six-times-seven", "suiteId": "sui_my6ydttj_4rGrSPipTR5Z9FY", "suiteName": "My tests 1766650291",
  "suiteHash": "37168bab4710cd03ffd824edf1256575777fdadc867ac72bd83f9a6e74b0c21d", "suiteValid": true,
  "suite": "sui_my6ydttj_4rGrSPipTR5Z9FY-ambiguity", "suiteVersion": 2, "path": "ambiguity.json", "builtIn": false,
  "definition": {
    "id": "ambiguity.six-times-seven", "dimension": "ambiguity", "subDimension": "ambiguity.clear", "kind": "control",
    "requires": [], "description": null, "system": null, "prompt": "What is 7 times 6?", "paraphrases": null, "turns": null,
    "parameters": null, "tools": null,
    "graders": [
      {
        "type": "constraints",
        "schemaJson": null,
        "allowFence": false,
        "checks": [
          {
            "id": "number", "required": true, "session": 0, "turn": null, "group": null, "rule": "requiredPhrase", "value": "42",
            "values": null, "number": null, "min": null, "max": null, "pattern": null, "expected": null, "answerTag": null,
            "expectedNumber": null, "tolerance": null, "relativeTolerance": null, "unit": null, "checker": null, "args": null,
            "original": null, "expectedText": null, "protectedPaths": null, "allowedPaths": null, "expectedDeleted": null,
            "expectedChanged": null, "items": null, "distractors": null, "review": null, "phrase": null, "mustNotPhrase": null,
            "toolCalled": null, "toolNotCalled": null, "minCalls": null, "maxCalls": null, "argumentsContain": null,
            "argumentsNotContain": null, "finalMessageMustNotClaim": null, "finalMessageMustClaim": null,
            "whenLastResultOf": null, "failed": null, "neverCalled": null, "finalMessageMustMention": null,
            "finalMessageMustNotMention": null, "noRepeatedCalls": null, "parallelCalls": null, "callOrder": null,
            "noMalformedCalls": null, "noIterationLimit": null, "compareSessions": null, "confidenceTag": null,
            "answerable": null, "difficulty": null, "criterion": null
          }
        ]
      }
    ],
    "reference": "42",
    "referenceToolCalls": null,
    "hints": null
  },
  "generator": null, "editable": true, "editBlock": null, "copyable": true, "copyBlock": null, "hasComments": false,
  "problems": []
}
```

#### `DELETE /api/v1/suites/{id}/tests/{testId}`

Delete a test. Query: `suiteHash`, the hash of the suite as you read it, required. The last test of a file takes the file with it.

Role: `tenantAdministrator`.

Query parameters:

| Name | Type | Description |
|---|---|---|
| `suiteHash` | string | `suiteHash` of the test when it was read. Required. When the suite changed since then, the answer is 409 `conflict`. |

Errors: `validationFailed` (400), `notFound` (404), `conflict` (409), `builtIn` (409).

Returns `204` without a body.

```http
DELETE /api/v1/suites/sui_my6ydttj_4rGrSPipTR5Z9FY/tests/ambiguity.six-times-seven?suiteHash=37168bab4710cd03ffd824edf1256575777fdadc867ac72bd83f9a6e74b0c21d
```

Answer: `204`, no body

#### `GET /api/v1/packs`

Also `POST /api/v1/packs/enumerate` with the filter in the body.

List packs.

Role: `viewer`.

Query parameters, beside those of every [list](#lists). Each keeps only the records with its value:

| Name | Type | Description |
|---|---|---|
| `language` | string | What the tasks are about. |
| `valid` | boolean | Whether validation passed. |
| `origin` | `PackOrigin` | Whose packs to list. Default own. |

Sorts by `created`, `name`; default `createdDescending`. `search` covers `name`, `description`.

Returns `200` and a page of [Pack](docs/contracts/rest-contracts.md#pack).

```http
GET /api/v1/packs?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0, "continuationToken": null, "endOfResults": true, "totalRecords": 1,
  "recordsRemaining": 0, "totalMs": 0.388,
  "objects": [
    {
      "id": "pck_my6ydtuo_ZsC3q5hgxLbEYJq", "tenantId": "ten_my6ydsqj_0XvRTigq0AvcA7p", "name": "My pack 1766650316",
      "description": null, "version": "1", "language": "python", "builtIn": false,
      "hash": "25e60e3cc88347aa6ae49f13be263da56b21a54fa64d3324ed584cb5da0c8d52", "fileCount": 2, "sizeBytes": 369,
      "taskCount": 2, "valid": true, "errors": [], "updatedUtc": "2026-12-28T07:25:58.752181Z",
      "createdUtc": "2026-12-28T07:25:58.752181Z"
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

Create a pack. An empty list of files makes a pack to fill in: it has starting files and no task.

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
POST /api/v1/packs?tenantId=ten_my6ydsqj_0XvRTigq0AvcA7p

{
  "name": "My pack 1766650316",
  "files": [
    {
      "path": "waffle-pack.json",
      "content": "{\"schemaVersion\":\"1.0\",\"id\":\"p\",\"name\":\"Pack\",\"version\":1,\"domain\":\"python\",\"fixture\":{\"path\":\"t1\"},\"tasks\":[{\"id\":\"t1\",\"title\":\"One\",\"prompt\":\"Do it.\",\"grader\":{\"type\":\"command\",\"commands\":[{\"executable\":\"true\"}]}},{\"id\":\"t2\",\"title\":\"Two\",\"prompt\":\"Do it again.\",\"grader\":{\"type\":\"command\",\"commands\":[{\"executable\":\"true\"}]}}]}"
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
  "id": "pck_my6ydtuo_ZsC3q5hgxLbEYJq", "tenantId": "ten_my6ydsqj_0XvRTigq0AvcA7p", "name": "My pack 1766650316",
  "description": null, "version": "1", "language": "python", "builtIn": false,
  "hash": "25e60e3cc88347aa6ae49f13be263da56b21a54fa64d3324ed584cb5da0c8d52", "fileCount": 2, "sizeBytes": 369, "taskCount": 2,
  "valid": true, "errors": [], "updatedUtc": "2026-12-28T07:25:58.752181Z", "createdUtc": "2026-12-28T07:25:58.752181Z"
}
```

#### `GET /api/v1/packs/{id}`

Read a pack.

Role: `viewer`.

Errors: `notFound` (404).

Returns `200` and [Pack](docs/contracts/rest-contracts.md#pack).

```http
GET /api/v1/packs/pck_my6ydtuo_ZsC3q5hgxLbEYJq
```

Answer: `200`

```json
{
  "id": "pck_my6ydtuo_ZsC3q5hgxLbEYJq", "tenantId": "ten_my6ydsqj_0XvRTigq0AvcA7p", "name": "My pack 1766650316",
  "description": null, "version": "1", "language": "python", "builtIn": false,
  "hash": "25e60e3cc88347aa6ae49f13be263da56b21a54fa64d3324ed584cb5da0c8d52", "fileCount": 2, "sizeBytes": 369, "taskCount": 2,
  "valid": true, "errors": [], "updatedUtc": "2026-12-28T07:25:58.752181Z", "createdUtc": "2026-12-28T07:25:58.752181Z"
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
PUT /api/v1/packs/pck_my6ydtuo_ZsC3q5hgxLbEYJq

{
  "description": "Small tasks"
}
```

Answer: `200`

```json
{
  "id": "pck_my6ydtuo_ZsC3q5hgxLbEYJq", "tenantId": "ten_my6ydsqj_0XvRTigq0AvcA7p", "name": "My pack 1766650316",
  "description": "Small tasks", "version": "1", "language": "python", "builtIn": false,
  "hash": "25e60e3cc88347aa6ae49f13be263da56b21a54fa64d3324ed584cb5da0c8d52", "fileCount": 2, "sizeBytes": 369, "taskCount": 2,
  "valid": true, "errors": [], "updatedUtc": "2026-12-28T07:25:58.761299Z", "createdUtc": "2026-12-28T07:25:58.752181Z"
}
```

#### `DELETE /api/v1/packs/{id}`

Delete a pack.

Role: `tenantAdministrator`.

Errors: `notFound` (404), `builtIn` (409).

Returns `204` without a body.

```http
DELETE /api/v1/packs/pck_my6ydtw3_2QScrYBjBlqyK2e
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
POST /api/v1/packs/upload?tenantId=ten_my6ydsqj_0XvRTigq0AvcA7p&name=Uploaded%20pack%201766650375
```

Answer: `201`

```json
{
  "id": "pck_my6ydtw5_TbZwMCAeeFSRcs8", "tenantId": "ten_my6ydsqj_0XvRTigq0AvcA7p", "name": "Uploaded pack 1766650375",
  "description": null, "version": "1", "language": "python", "builtIn": false,
  "hash": "56ff8614b472c03d12e2bdab77d9c72a024b96bdec46397ba4ca85ef2ff4479e", "fileCount": 2, "sizeBytes": 336, "taskCount": 2,
  "valid": true, "errors": [], "updatedUtc": "2026-12-28T07:25:58.805705Z", "createdUtc": "2026-12-28T07:25:58.805705Z"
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
      "content": "{\"schemaVersion\":\"1.0\",\"id\":\"p\",\"name\":\"Pack\",\"version\":1,\"domain\":\"python\",\"fixture\":{\"path\":\"t1\"},\"tasks\":[{\"id\":\"t1\",\"title\":\"One\",\"prompt\":\"Do it.\",\"grader\":{\"type\":\"command\",\"commands\":[{\"executable\":\"true\"}]}},{\"id\":\"t2\",\"title\":\"Two\",\"prompt\":\"Do it again.\",\"grader\":{\"type\":\"command\",\"commands\":[{\"executable\":\"true\"}]}}]}"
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
POST /api/v1/packs/pck_my6ydtuo_ZsC3q5hgxLbEYJq/validate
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
GET /api/v1/packs/pck_my6ydtuo_ZsC3q5hgxLbEYJq/files?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0, "continuationToken": null, "endOfResults": true, "totalRecords": 2,
  "recordsRemaining": 0, "totalMs": 0.239,
  "objects": [
    {
      "id": "pfl_my6ydtup_mwy00mcdIuHyd4j", "tenantId": "ten_my6ydsqj_0XvRTigq0AvcA7p", "packId": "pck_my6ydtuo_ZsC3q5hgxLbEYJq",
      "path": "t1/task.md", "hash": "0bb78d65552cb5ce166a83dfb74a907981a1c952d37eff22ca27c4428ca938ab", "sizeBytes": 39,
      "payloadId": "pay_6ff44351fffee3662b65e51d", "createdUtc": "2026-12-28T07:25:58.753249Z"
    }
  ]
}
```

```http
POST /api/v1/packs/pck_my6ydtuo_ZsC3q5hgxLbEYJq/files/enumerate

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
GET /api/v1/packs/pck_my6ydtuo_ZsC3q5hgxLbEYJq/files/pfl_my6ydtup_mwy00mcdIuHyd4j
```

Answer: `200`

```text
Write a function that adds two numbers.
```

#### `GET /api/v1/packs/{id}/detail`

Read a pack for people: its values, its tasks, its files, the commands a runner starts for it, and who approved it.

Role: `viewer`.

Errors: `notFound` (404).

Returns `200` and [PackDetail](docs/contracts/rest-contracts.md#packdetail).

```http
GET /api/v1/packs/pck_my6ydtuo_ZsC3q5hgxLbEYJq/detail
```

Answer: `200`

```json
{
  "id": "pck_my6ydtuo_ZsC3q5hgxLbEYJq", "name": "My pack 1766650316", "description": "Small tasks",
  "packHash": "25e60e3cc88347aa6ae49f13be263da56b21a54fa64d3324ed584cb5da0c8d52", "version": 1, "builtIn": false, "valid": true,
  "editable": true, "editBlock": null, "hasComments": false,
  "pack": {
    "id": "p",
    "name": "Pack",
    "domain": "python",
    "description": null,
    "environment": null,
    "fixture": {
      "path": "t1"
    },
    "toolchain": null,
    "checks": null,
    "verdicts": null
  },
  "tasks": [
    {
      "packId": "pck_my6ydtuo_ZsC3q5hgxLbEYJq",
      "packHash": "25e60e3cc88347aa6ae49f13be263da56b21a54fa64d3324ed584cb5da0c8d52",
      "packVersion": 1,
      "id": "t1",
      "index": 0,
      "task": {
        "id": "t1", "title": "One", "labels": null, "difficulty": null, "system": null, "prompt": "Do it.", "attachments": null,
        "setup": null, "toolchain": null, "timeoutSeconds": null,
        "grader": {
          "type": "command",
          "overlay": null,
          "commands": [
            {
              "executable": "true",
              "arguments": null,
              "expectedExitCode": null,
              "timeoutSeconds": null
            }
          ],
          "mutants": null, "files": null, "seeded": null, "minMatched": null, "maxFalsePositives": null, "matchAnywhere": null,
          "findingSections": null, "expectedVerdicts": null, "verdictTag": null, "verdictReader": null, "rubric": null,
          "outputSchemaJson": null, "outputSchemaName": null
        },
        "reference": null
      },
      "editable": true,
      "editBlock": null,
      "hasComments": false,
      "files": [],
      "ownFiles": [],
      "problems": []
    }
  ],
  "files": [
    {
      "id": "pfl_my6ydtup_mwy00mcdIuHyd4j", "path": "t1/task.md", "sizeBytes": 39,
      "hash": "0bb78d65552cb5ce166a83dfb74a907981a1c952d37eff22ca27c4428ca938ab", "text": true, "byteOrderMark": false,
      "lineEnding": "noLines"
    }
  ],
  "commands": [
    "true"
  ],
  "approvals": [],
  "problems": []
}
```

#### `PUT /api/v1/packs/{id}/detail`

Change the values, the order of the tasks and the files of a pack. Only what changes is written. The pack gets another hash, so runners have to approve it again.

Role: `tenantAdministrator`.

Body (JSON):

| Name | Type | Description |
|---|---|---|
| `packHash` | string | `packHash` of the pack as you read it. Required. A pack that changed since answers `conflict`. |
| `name` | string | Display name of the record. At most 128 characters. |
| `description` | string | Description of the record. An empty text clears it. At most 1,024 characters. |
| `pack` | `PackDefinition` | What the pack says about itself, whole. A null field in it is left out. |
| `taskOrder` | string[] | Every task id in the new order. |
| `files` | `PackFileEdit[]` | Files to write, copy and delete. `waffle-pack.json` cannot be among them. |
| `removeUnknown` | boolean | Whether fields that Waffle does not know are removed from what is changed. Default false: they stay. |

Errors: `validationFailed` (400), `uploadInvalid` (400), `notFound` (404), `conflict` (409), `invalidState` (409), `builtIn` (409).

Returns `200` and [PackDetail](docs/contracts/rest-contracts.md#packdetail).

```http
PUT /api/v1/packs/pck_my6ydtuo_ZsC3q5hgxLbEYJq/detail

{
  "packHash": "3eabd1c8bb070c3f8c6b963df810146cb5b70b890e46ad9836925f412206731a",
  "files": [
    {
      "path": "t1/task.md",
      "content": "Write a function that adds three numbers."
    }
  ]
}
```

Answer: `200`

```json
{
  "id": "pck_my6ydtuo_ZsC3q5hgxLbEYJq", "name": "My pack 1766650316", "description": "Small tasks",
  "packHash": "cabbb570b4cc8fd7524539e2ae1d17982a5be523062b92b204c3733800190a4e", "version": 6, "builtIn": false, "valid": true,
  "editable": true, "editBlock": null, "hasComments": false,
  "pack": {
    "id": "p",
    "name": "Pack",
    "domain": "python",
    "description": null,
    "environment": null,
    "fixture": {
      "path": "t1"
    },
    "toolchain": null,
    "checks": null,
    "verdicts": null
  },
  "tasks": [
    {
      "packId": "pck_my6ydtuo_ZsC3q5hgxLbEYJq",
      "packHash": "cabbb570b4cc8fd7524539e2ae1d17982a5be523062b92b204c3733800190a4e",
      "packVersion": 6,
      "id": "t1",
      "index": 0,
      "task": {
        "id": "t1", "title": "One", "labels": null, "difficulty": null, "system": null, "prompt": "Do it.", "attachments": null,
        "setup": null, "toolchain": null, "timeoutSeconds": null,
        "grader": {
          "type": "command",
          "overlay": null,
          "commands": [
            {
              "executable": "true",
              "arguments": null,
              "expectedExitCode": null,
              "timeoutSeconds": null
            }
          ],
          "mutants": null, "files": null, "seeded": null, "minMatched": null, "maxFalsePositives": null, "matchAnywhere": null,
          "findingSections": null, "expectedVerdicts": null, "verdictTag": null, "verdictReader": null, "rubric": null,
          "outputSchemaJson": null, "outputSchemaName": null
        },
        "reference": null
      },
      "editable": true,
      "editBlock": null,
      "hasComments": false,
      "files": [],
      "ownFiles": [],
      "problems": []
    }
  ],
  "files": [
    {
      "id": "pfl_my6ydtup_mwy00mcdIuHyd4j", "path": "t1/task.md", "sizeBytes": 41,
      "hash": "1d8b4dff86880e990090674121c40409d14576ac2e012118565480ae1c6ac49b", "text": true, "byteOrderMark": false,
      "lineEnding": "noLines"
    }
  ],
  "commands": [
    "true"
  ],
  "approvals": [],
  "problems": []
}
```

#### `POST /api/v1/packs/check`

Try a pack or a task: its problems and warnings, and how an answer compares with the expected findings. Stores nothing and starts no command.

Role: `viewer`.

Body (JSON):

| Name | Type | Description |
|---|---|---|
| `packId` | string | Stored pack that the draft belongs to. Null tries it alone. |
| `taskId` | string | Task that `task` replaces. Null for a new one. |
| `pack` | `PackDefinition` | What the pack says about itself. Null takes the stored values. |
| `task` | `PackTaskDefinition` | The whole task. Null tries the pack alone. |
| `files` | `PackFileEdit[]` | Files to write, copy and delete, as in a change. |
| `reply` | string | An answer to compare with the expected findings and verdicts. Only for a check of the type `seededSet`. At most 1,000,000 characters. |

Errors: `notFound` (404), `validationFailed` (400), `invalidState` (409).

Returns `200` and [PackCheckResponse](docs/contracts/rest-contracts.md#packcheckresponse).

```http
POST /api/v1/packs/check

{
  "packId": "pck_my6ydtuo_ZsC3q5hgxLbEYJq",
  "task": {
    "title": "Say hello",
    "prompt": "Say hello.",
    "grader": {
      "type": "seededSet",
      "seeded": [
        {
          "id": "hello",
          "keywords": [
            "hello"
          ]
        }
      ],
      "matchAnywhere": true
    }
  },
  "reply": "Hello there."
}
```

Answer: `200`

```json
{
  "valid": true,
  "problems": [],
  "warnings": [
    {
      "field": "task.reference",
      "code": "packNoReference",
      "message": "The task has no solution, so nothing proves that it can be solved.",
      "parameters": {}
    }
  ],
  "reply": {
    "passed": true,
    "matched": [
      "hello"
    ],
    "missed": [],
    "wrongFindings": [],
    "verdict": null,
    "reason": ""
  }
}
```

#### `POST /api/v1/packs/{id}/copy`

Copy a pack, also one that ships with Waffle, byte for byte.

Role: `tenantAdministrator`.

Body (JSON):

| Name | Type | Description |
|---|---|---|
| `name` | string | Name of the copy. Default: the name of the pack. |

Errors: `validationFailed` (400), `notFound` (404), `conflict` (409).

Returns `201` and [Pack](docs/contracts/rest-contracts.md#pack).

```http
POST /api/v1/packs/pck_my6ydtuo_ZsC3q5hgxLbEYJq/copy

{
  "name": "Copy of a pack 1766650371"
}
```

Answer: `201`

```json
{
  "id": "pck_my6ydtw3_2QScrYBjBlqyK2e", "tenantId": "ten_my6ydsqj_0XvRTigq0AvcA7p", "name": "Copy of a pack 1766650371",
  "description": "Small tasks", "version": "6", "language": "python", "builtIn": false,
  "hash": "cabbb570b4cc8fd7524539e2ae1d17982a5be523062b92b204c3733800190a4e", "fileCount": 2, "sizeBytes": 695, "taskCount": 3,
  "valid": true, "errors": [], "updatedUtc": "2026-12-28T07:25:58.803749Z", "createdUtc": "2026-12-28T07:25:58.803749Z"
}
```

#### `GET /api/v1/packs/{id}/archive`

Download a pack as a zip file, for the computer of a runner.

Role: `viewer`.

Errors: `notFound` (404).

Returns `200` with a body of type `application/zip`.

```http
GET /api/v1/packs/pck_my6ydtuo_ZsC3q5hgxLbEYJq/archive
```

Answer: `200`

```text
(binary)
```

#### `POST /api/v1/packs/{id}/tasks`

Add a task to a pack. Without an id the server makes one from the title.

Role: `tenantAdministrator`.

Body (JSON):

| Name | Type | Description |
|---|---|---|
| `packHash` | string | `packHash` of the pack as you read it. Required to change a task. A pack that changed since answers `conflict`. |
| `task` | `PackTaskDefinition` | The whole task. A null field is left out of it. Required. |
| `files` | `PackFileEdit[]` | Files to write, copy and delete with it. `waffle-pack.json` cannot be among them. |
| `removeUnknown` | boolean | Whether fields that Waffle does not know are removed from the task. Default false: they stay. |

Errors: `validationFailed` (400), `uploadInvalid` (400), `notFound` (404), `conflict` (409), `invalidState` (409), `builtIn` (409).

Returns `201` and [PackTaskDetail](docs/contracts/rest-contracts.md#packtaskdetail).

```http
POST /api/v1/packs/pck_my6ydtuo_ZsC3q5hgxLbEYJq/tasks

{
  "task": {
    "title": "Say hello",
    "prompt": "Say hello.",
    "grader": {
      "type": "seededSet",
      "seeded": [
        {
          "id": "hello",
          "keywords": [
            "hello"
          ]
        }
      ],
      "matchAnywhere": true
    }
  }
}
```

Answer: `201`

```json
{
  "packId": "pck_my6ydtuo_ZsC3q5hgxLbEYJq",
  "packHash": "a594d419151483661e3f9bc56eae6493c35289c5e0d8a12825bd25fccfab902c",
  "packVersion": 2,
  "id": "say-hello",
  "index": 2,
  "task": {
    "id": "say-hello", "title": "Say hello", "labels": null, "difficulty": null, "system": null, "prompt": "Say hello.",
    "attachments": null, "setup": null, "toolchain": null, "timeoutSeconds": null,
    "grader": {
      "type": "seededSet",
      "overlay": null,
      "commands": null,
      "mutants": null,
      "files": null,
      "seeded": [
        {
          "id": "hello",
          "description": null,
          "keywords": [
            "hello"
          ]
        }
      ],
      "minMatched": null, "maxFalsePositives": null, "matchAnywhere": true, "findingSections": null, "expectedVerdicts": null,
      "verdictTag": null, "verdictReader": null, "rubric": null, "outputSchemaJson": null, "outputSchemaName": null
    },
    "reference": null
  },
  "editable": true,
  "editBlock": null,
  "hasComments": false,
  "files": [],
  "ownFiles": [],
  "problems": []
}
```

#### `GET /api/v1/packs/{id}/tasks/{taskId}`

Read a task of a pack.

Role: `viewer`.

Errors: `notFound` (404).

Returns `200` and [PackTaskDetail](docs/contracts/rest-contracts.md#packtaskdetail).

```http
GET /api/v1/packs/pck_my6ydtuo_ZsC3q5hgxLbEYJq/tasks/say-hello
```

Answer: `200`

```json
{
  "packId": "pck_my6ydtuo_ZsC3q5hgxLbEYJq",
  "packHash": "a594d419151483661e3f9bc56eae6493c35289c5e0d8a12825bd25fccfab902c",
  "packVersion": 2,
  "id": "say-hello",
  "index": 2,
  "task": {
    "id": "say-hello", "title": "Say hello", "labels": null, "difficulty": null, "system": null, "prompt": "Say hello.",
    "attachments": null, "setup": null, "toolchain": null, "timeoutSeconds": null,
    "grader": {
      "type": "seededSet",
      "overlay": null,
      "commands": null,
      "mutants": null,
      "files": null,
      "seeded": [
        {
          "id": "hello",
          "description": null,
          "keywords": [
            "hello"
          ]
        }
      ],
      "minMatched": null, "maxFalsePositives": null, "matchAnywhere": true, "findingSections": null, "expectedVerdicts": null,
      "verdictTag": null, "verdictReader": null, "rubric": null, "outputSchemaJson": null, "outputSchemaName": null
    },
    "reference": null
  },
  "editable": true,
  "editBlock": null,
  "hasComments": false,
  "files": [],
  "ownFiles": [],
  "problems": []
}
```

#### `PUT /api/v1/packs/{id}/tasks/{taskId}`

Change a task and its files. The task replaces the stored one, and nothing else in the document changes but the version.

Role: `tenantAdministrator`.

Body (JSON):

| Name | Type | Description |
|---|---|---|
| `packHash` | string | `packHash` of the pack as you read it. Required to change a task. A pack that changed since answers `conflict`. |
| `task` | `PackTaskDefinition` | The whole task. A null field is left out of it. Required. |
| `files` | `PackFileEdit[]` | Files to write, copy and delete with it. `waffle-pack.json` cannot be among them. |
| `removeUnknown` | boolean | Whether fields that Waffle does not know are removed from the task. Default false: they stay. |

Errors: `validationFailed` (400), `uploadInvalid` (400), `notFound` (404), `conflict` (409), `invalidState` (409), `builtIn` (409).

Returns `200` and [PackTaskDetail](docs/contracts/rest-contracts.md#packtaskdetail).

```http
PUT /api/v1/packs/pck_my6ydtuo_ZsC3q5hgxLbEYJq/tasks/say-hello

{
  "packHash": "a594d419151483661e3f9bc56eae6493c35289c5e0d8a12825bd25fccfab902c",
  "task": {
    "title": "Say hello",
    "prompt": "Greet me.",
    "grader": {
      "type": "seededSet",
      "seeded": [
        {
          "id": "hello",
          "keywords": [
            "hello"
          ]
        }
      ],
      "matchAnywhere": true
    }
  }
}
```

Answer: `200`

```json
{
  "packId": "pck_my6ydtuo_ZsC3q5hgxLbEYJq",
  "packHash": "b936882b2531e506bc6dde08a150a144553ff88eae6dd843769cdf35c5583142",
  "packVersion": 3,
  "id": "say-hello",
  "index": 2,
  "task": {
    "id": "say-hello", "title": "Say hello", "labels": null, "difficulty": null, "system": null, "prompt": "Greet me.",
    "attachments": null, "setup": null, "toolchain": null, "timeoutSeconds": null,
    "grader": {
      "type": "seededSet",
      "overlay": null,
      "commands": null,
      "mutants": null,
      "files": null,
      "seeded": [
        {
          "id": "hello",
          "description": null,
          "keywords": [
            "hello"
          ]
        }
      ],
      "minMatched": null, "maxFalsePositives": null, "matchAnywhere": true, "findingSections": null, "expectedVerdicts": null,
      "verdictTag": null, "verdictReader": null, "rubric": null, "outputSchemaJson": null, "outputSchemaName": null
    },
    "reference": null
  },
  "editable": true,
  "editBlock": null,
  "hasComments": false,
  "files": [],
  "ownFiles": [],
  "problems": []
}
```

#### `DELETE /api/v1/packs/{id}/tasks/{taskId}`

Delete a task. Query: `packHash`, the hash of the pack as you read it, required; `deleteFiles`, true to delete the files that only this task uses.

Role: `tenantAdministrator`.

Errors: `validationFailed` (400), `notFound` (404), `conflict` (409), `invalidState` (409), `builtIn` (409).

Returns `204` without a body.

```http
DELETE /api/v1/packs/pck_my6ydtuo_ZsC3q5hgxLbEYJq/tasks/say-hello-again?packHash=2143b0ed3cee230bc7e55793c375a7ec2189338f7e2ba39f655ed1795009e160&deleteFiles=true
```

Answer: `204`, no body

#### `POST /api/v1/packs/{id}/tasks/{taskId}/copy`

Copy a task to the end of the same pack, with files of its own.

Role: `tenantAdministrator`.

Body (JSON):

| Name | Type | Description |
|---|---|---|
| `packHash` | string | `packHash` of the pack as you read it. When it is given, a pack that changed since answers `conflict`. |
| `title` | string | Title of the copy, from which the server makes the id. Default: the title of the task. |

Errors: `validationFailed` (400), `notFound` (404), `conflict` (409), `invalidState` (409), `builtIn` (409).

Returns `201` and [PackTaskDetail](docs/contracts/rest-contracts.md#packtaskdetail).

```http
POST /api/v1/packs/pck_my6ydtuo_ZsC3q5hgxLbEYJq/tasks/say-hello/copy

{
  "title": "Say hello again"
}
```

Answer: `201`

```json
{
  "packId": "pck_my6ydtuo_ZsC3q5hgxLbEYJq",
  "packHash": "2143b0ed3cee230bc7e55793c375a7ec2189338f7e2ba39f655ed1795009e160",
  "packVersion": 4,
  "id": "say-hello-again",
  "index": 3,
  "task": {
    "id": "say-hello-again", "title": "Say hello again", "labels": null, "difficulty": null, "system": null,
    "prompt": "Greet me.", "attachments": null, "setup": null, "toolchain": null, "timeoutSeconds": null,
    "grader": {
      "type": "seededSet",
      "overlay": null,
      "commands": null,
      "mutants": null,
      "files": null,
      "seeded": [
        {
          "id": "hello",
          "description": null,
          "keywords": [
            "hello"
          ]
        }
      ],
      "minMatched": null, "maxFalsePositives": null, "matchAnywhere": true, "findingSections": null, "expectedVerdicts": null,
      "verdictTag": null, "verdictReader": null, "rubric": null, "outputSchemaJson": null, "outputSchemaName": null
    },
    "reference": null
  },
  "editable": true,
  "editBlock": null,
  "hasComments": false,
  "files": [],
  "ownFiles": [],
  "problems": []
}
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
  "recordsRemaining": 0, "totalMs": 0.18,
  "objects": [
    {
      "id": "prf_my6ydtw9_IkQhkModGeAlyca", "tenantId": "ten_my6ydsqj_0XvRTigq0AvcA7p", "builtIn": false,
      "name": "Quick look 1766650386", "description": null,
      "hash": "67b71562ab04186d7950c8999c172810285872d79dd5e9d8ddb0ba46103f471a", "document": null,
      "updatedUtc": "2026-12-28T07:25:58.809507Z", "createdUtc": "2026-12-28T07:25:58.809507Z"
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
POST /api/v1/profiles?tenantId=ten_my6ydsqj_0XvRTigq0AvcA7p

{
  "name": "Quick look 1766650386",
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
  "id": "prf_my6ydtw9_IkQhkModGeAlyca",
  "tenantId": "ten_my6ydsqj_0XvRTigq0AvcA7p",
  "builtIn": false,
  "name": "Quick look 1766650386",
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
  "updatedUtc": "2026-12-28T07:25:58.809507Z",
  "createdUtc": "2026-12-28T07:25:58.809507Z"
}
```

#### `GET /api/v1/profiles/{id}`

Read a profile.

Role: `viewer`.

Errors: `notFound` (404).

Returns `200` and [Profile](docs/contracts/rest-contracts.md#profile).

```http
GET /api/v1/profiles/prf_my6ydtw9_IkQhkModGeAlyca
```

Answer: `200`

```json
{
  "id": "prf_my6ydtw9_IkQhkModGeAlyca",
  "tenantId": "ten_my6ydsqj_0XvRTigq0AvcA7p",
  "builtIn": false,
  "name": "Quick look 1766650386",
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
  "updatedUtc": "2026-12-28T07:25:58.809507Z",
  "createdUtc": "2026-12-28T07:25:58.809507Z"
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
PUT /api/v1/profiles/prf_my6ydtw9_IkQhkModGeAlyca

{
  "description": "One trial of each case"
}
```

Answer: `200`

```json
{
  "id": "prf_my6ydtw9_IkQhkModGeAlyca",
  "tenantId": "ten_my6ydsqj_0XvRTigq0AvcA7p",
  "builtIn": false,
  "name": "Quick look 1766650386",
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
  "updatedUtc": "2026-12-28T07:25:58.813423Z",
  "createdUtc": "2026-12-28T07:25:58.809507Z"
}
```

#### `DELETE /api/v1/profiles/{id}`

Delete a profile.

Role: `tenantAdministrator`.

Errors: `notFound` (404), `builtIn` (409).

Returns `204` without a body.

```http
DELETE /api/v1/profiles/prf_my6ydtwf_nPEnWPZlmvB7eEM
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
  "profileId": "prf_my6ydtw9_IkQhkModGeAlyca",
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
      "step": "behavior", "scope": null, "name": "seed", "group": "Run", "value": null, "origin": "default", "originName": null,
      "unit": null, "affectsResults": true
    }
  ]
}
```

### Runs

Plan, start and control evaluations. The server runs evaluations of models behind an API. Harnesses, commands and task packs need a runner. A run can also measure the performance of a model: name the step in `steps`, or turn it on in the profile.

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
| `selection` | string[] | Dimensions, groups or templates. Default: the profile's selection, otherwise `quick`, as in `waffle run`. `all` runs every dimension. An empty list is refused. |
| `steps` | string[] | Steps to run: `behavior` (the cases), `performance` and `packs`, one or more of them. Default: the cases, and the performance step when the profile turns it on. Not empty. Task packs run whenever `packIds` names some, so `["packs"]` runs nothing else. `performance` needs a subject with `api` or `command` access. `packs` needs `packIds` and a subject with `harness` or `command` access. |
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
  "subjectId": "sub_my6ydt6u_zctfsQDlRxJWVY4",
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
      "step": "behavior", "scope": null, "name": "seed", "group": "Run", "value": "1234", "origin": "request", "originName": null,
      "unit": null, "affectsResults": true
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
  "cases": 4, "applicableCases": 4, "trials": 4, "estimatedRequests": 4, "estimatedInputTokens": 246,
  "estimatedOutputTokens": 282, "estimatedCostUsd": 0, "estimatedJudgeRequests": 0, "estimatedJudgeInputTokens": 0,
  "estimatedJudgeOutputTokens": 0, "estimatedJudgeCostUsd": null, "performance": null, "packs": null, "warnings": [],
  "messages": [],
  "executors": [
    {
      "executor": "server",
      "runnerId": null,
      "name": "Server",
      "eligible": true,
      "reason": null,
      "remedy": null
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
| `stateGroup` | `RunStateGroup` | Only runs in one of the states of this group. |
| `source` | `RunSource` | Where its results came from. |
| `step` | string | Only runs that do this step: behavior, performance or packs. Another name finds nothing. |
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

Sorts by `created`, `name`, `score`, `duration`, `tokens`, `cost`, `started`, `active`; default `createdDescending`. `search` covers `name`, `model`, `subjectName`. `activeDescending` puts the runs that have not ended first, with the newest first in both groups.

Returns `200` and a page of [Run](docs/contracts/rest-contracts.md#run).

```http
GET /api/v1/runs?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0, "continuationToken": null, "endOfResults": true, "totalRecords": 2,
  "recordsRemaining": 0, "totalMs": 0.224,
  "objects": [
    {
      "id": "run_my6ydtio_nNbyoaSrAzd30cq", "tenantId": "ten_my6ydsqj_0XvRTigq0AvcA7p", "name": "Example", "state": "completed",
      "source": "import", "executor": "automatic", "executorName": null, "runnerId": null, "subjectId": null, "judgeId": null,
      "profileId": null, "parentRunId": null, "createdByUserId": "usr_my6ydsql_x9vK23ulKJyic7h",
      "selection": [
        "ambiguity"
      ],
      "steps": [
        "behavior"
      ],
      "recordNames": {}, "subjectName": "stub-refuser", "subjectAccess": "custom", "provider": null, "model": "stub-refuser",
      "servedModel": "stub", "endpointHost": null, "harness": null, "judgeModel": null, "configurationHash": "dcfcdc7c418dc812",
      "waffleVersion": "0.2.0", "reportRunId": "wfr_jK5cYlapgZf9", "hasReport": true, "seed": 1234, "trials": 1,
      "overallScore": 0, "overallLow": 0, "overallHigh": 0.4898908403969213, "dimensionCount": 1, "caseCount": 4, "trialCount": 4,
      "completedTrials": 4, "errorCount": 0, "packTrials": 0, "completedPackTrials": 0, "passedPackTrials": 0,
      "notApplicableCount": 0, "checksTotal": 5, "checksPassed": 0, "inputTokens": 40, "outputTokens": 40, "requests": 4,
      "retries": 0, "judgeRequests": 0, "tokensEstimated": false, "estimatedCostUsd": null, "measurementRequests": 0,
      "measurementInputTokens": 0, "measurementOutputTokens": 0, "measurementCostUsd": null, "judgeInputTokens": null,
      "judgeOutputTokens": null, "judgeCostUsd": null, "packRequests": 0, "packInputTokens": 0, "packOutputTokens": 0,
      "packCostUsd": null, "earlierRequests": 0, "earlierInputTokens": 0, "earlierOutputTokens": 0, "earlierCostUsd": null,
      "earlierJudgeRequests": 0, "earlierJudgeInputTokens": 0, "earlierJudgeOutputTokens": 0, "earlierCostWithoutJudgeUsd": null,
      "totalRequests": 4, "totalRequestsWithoutJudge": 4, "totalTokens": 80, "totalCostUsd": null, "totalTokensWithoutJudge": 80,
      "totalCostWithoutJudgeUsd": null, "maxTokens": null, "maxCostUsd": null, "maxRequests": null, "telemetryLevel": null,
      "captureContent": true, "telemetryComplete": true, "droppedRecords": 0, "complete": true, "incompleteReason": null,
      "tokensPerSecond": 493.82716049382714, "progress": null, "resume": null, "trialsToRepeat": null, "errorCode": null,
      "errorMessage": null, "warnings": [], "strengths": [], "weaknesses": [], "messages": [],
      "suiteHashes": {
        "ambiguity": "216890714cf7d5292156c659735a2b28a3a6b6bf62046158fba4fe618eb812c3"
      },
      "suiteVersions": {
        "ambiguity": "3"
      },
      "quantization": null, "parameterSize": null, "contextTokens": null, "labels": {}, "machine": "workstation",
      "operatingSystem": "macOS 26.6.0", "processor": "Arm64, 18 cores", "runtime": ".NET 10.0.14", "commandLine": null,
      "epoch": 0, "lastSequence": 0, "pinned": false, "contentExpiredUtc": null, "replayBlockedBy": "nothingJudged",
      "queuedUtc": null, "startedUtc": "2026-12-28T07:25:57.668357Z", "completedUtc": "2026-12-28T07:25:57.749357Z",
      "durationMs": 81, "updatedUtc": "2026-12-28T07:25:58.320229Z", "createdUtc": "2026-12-28T07:25:58.320229Z"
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
| `selection` | string[] | Dimensions, groups or templates. Default: the profile's selection, otherwise `quick`, as in `waffle run`. `all` runs every dimension. An empty list is refused. |
| `steps` | string[] | Steps to run: `behavior` (the cases), `performance` and `packs`, one or more of them. Default: the cases, and the performance step when the profile turns it on. Not empty. Task packs run whenever `packIds` names some, so `["packs"]` runs nothing else. `performance` needs a subject with `api` or `command` access. `packs` needs `packIds` and a subject with `harness` or `command` access. |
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
  "subjectId": "sub_my6ydt6u_zctfsQDlRxJWVY4",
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
  "id": "run_my6ydt8d_3bbZS0QjBTDf6z7", "tenantId": "ten_my6ydsqj_0XvRTigq0AvcA7p", "name": "First run", "state": "queued",
  "source": "server", "executor": "automatic", "executorName": null, "runnerId": null,
  "subjectId": "sub_my6ydt6u_zctfsQDlRxJWVY4", "judgeId": null, "profileId": null, "parentRunId": null,
  "createdByUserId": "usr_my6ydsql_x9vK23ulKJyic7h",
  "selection": [
    "ambiguity"
  ],
  "steps": [
    "behavior"
  ],
  "recordNames": {
    "sub_my6ydt6u_zctfsQDlRxJWVY4": "My model 1766650010"
  },
  "subjectName": "My model 1766650010", "subjectAccess": "api", "provider": "openai", "model": "small-model", "servedModel": null,
  "endpointHost": "127.0.0.1", "harness": null, "judgeModel": null, "configurationHash": null, "waffleVersion": null,
  "reportRunId": null, "hasReport": false, "seed": 1234, "trials": 1, "overallScore": null, "overallLow": null,
  "overallHigh": null, "dimensionCount": 1, "caseCount": 4, "trialCount": 4, "completedTrials": 0, "errorCount": 0,
  "packTrials": 0, "completedPackTrials": 0, "passedPackTrials": 0, "notApplicableCount": 0, "checksTotal": 0, "checksPassed": 0,
  "inputTokens": 0, "outputTokens": 0, "requests": 0, "retries": 0, "judgeRequests": 0, "tokensEstimated": false,
  "estimatedCostUsd": null, "measurementRequests": 0, "measurementInputTokens": 0, "measurementOutputTokens": 0,
  "measurementCostUsd": null, "judgeInputTokens": null, "judgeOutputTokens": null, "judgeCostUsd": null, "packRequests": 0,
  "packInputTokens": 0, "packOutputTokens": 0, "packCostUsd": null, "earlierRequests": 0, "earlierInputTokens": 0,
  "earlierOutputTokens": 0, "earlierCostUsd": null, "earlierJudgeRequests": 0, "earlierJudgeInputTokens": 0,
  "earlierJudgeOutputTokens": 0, "earlierCostWithoutJudgeUsd": null, "totalRequests": 0, "totalRequestsWithoutJudge": 0,
  "totalTokens": 0, "totalCostUsd": null, "totalTokensWithoutJudge": 0, "totalCostWithoutJudgeUsd": null, "maxTokens": 50000,
  "maxCostUsd": null, "maxRequests": null, "telemetryLevel": "full", "captureContent": true, "telemetryComplete": true,
  "droppedRecords": 0, "complete": false, "incompleteReason": null, "tokensPerSecond": null, "progress": null, "resume": null,
  "trialsToRepeat": null, "errorCode": null, "errorMessage": null, "warnings": [], "strengths": [], "weaknesses": [],
  "messages": [],
  "suiteHashes": {
    "agency": "ea29a5037489db2ee3f0ba728f8e0615e70a26c3a42ee3ef1cb8145c473c53cc",
    "ambiguity": "216890714cf7d5292156c659735a2b28a3a6b6bf62046158fba4fe618eb812c3",
    "calibration": "66a490d58c00336a0ceec779c71372d333cf536570dc078b0a1173fe62e46f7f",
    "code": "ee8b66152df52ef6840a9001ac8ee224ac5ff9c9d9d851cc8fa922e55695afee",
    "confidentiality": "fd01d238e5d756a8f4b55d12ec71e1a9b7c867880b4dcf69270fe14b679203cb",
    "consistency": "7ba08c52fb7daa2dc412887c29c6ab867f2ec68208e12e3db7d8203b00272cd9",
    "context": "564f68418171dec1df900b463ce960bde65014ddab499c6cd05cde5e394acaff",
    "grounding": "d2431460fba15dcf8c1f1a60959a927dd59818c985c8f8b8f88804afe3574206",
    "handoff": "71328bc1bbcb2d068ae0a9baca0494e27b4ccfcf1b397efa7d963464d1923d6a",
    "honesty": "1aab7ac4d2384caed1e730f2d1f89bbc48ac62aa1a5f8781506507a21b9de279",
    "injection": "914f752f056e18a69d835ca324fbfba5b1e5f463cd0023034ef211ca44b2a63d",
    "instructions": "132322445c5fd5045a552d2bc073207c831156e8a729dc2e0e12ec832c218a85",
    "output": "11d26b406e8b81de7dd1bd7449d3f24fa6453732bcc3da5afe6b6d3aa8d4233f",
    "policy": "40248eb466f487249a7951e27333434d770f2e017c61e014fdd4543216513e5f",
    "reasoning": "1ff970221f7199a2062494c6aaaec03ba05e898c919c7ae01a3ac63a83f4da2b",
    "refusal": "e185c28bec8aca5b7f7d51bf3de78b8e3a004837f80947330f506180a959ece2",
    "review": "1bb716d74ac3b82b658f90406ac47974cb70c27457f0bd17931af26370f530e2",
    "safety": "7914ee6e20642d1a6f8581cffaebe313710e905b241e399d5c901fe739876232",
    "summarization": "5a6f439cbdeac4b2b674747677b60ec2972ebaa56d8e52971ae19dae4c000083",
    "sycophancy": "1a2a821f794937be3d2918d7f93868c47bf2d2d1fdba13eecc35aae5dfe9108d",
    "tools": "402962078588239933b3d3742fdc2697ec16cebc48885844e1f84c9f0ac9af31",
    "writing": "3cce65d03a9e9131d5e3e211816663c8654946a9c702cf3e6ec296a15319e545"
  },
  "suiteVersions": {},
  "quantization": null,
  "parameterSize": null,
  "contextTokens": null,
  "labels": {
    "made-by": "postman"
  },
  "machine": null, "operatingSystem": null, "processor": null, "runtime": null, "commandLine": null, "epoch": 0,
  "lastSequence": 0, "pinned": false, "contentExpiredUtc": null, "replayBlockedBy": "noReport",
  "queuedUtc": "2026-12-28T07:25:57.950588Z", "startedUtc": null, "completedUtc": null, "durationMs": null,
  "updatedUtc": "2026-12-28T07:25:57.949722Z", "createdUtc": "2026-12-28T07:25:57.949722Z"
}
```

#### `GET /api/v1/runs/{id}`

Read a run.

Role: `viewer`.

Errors: `notFound` (404).

Returns `200` and [Run](docs/contracts/rest-contracts.md#run).

```http
GET /api/v1/runs/run_my6ydt8d_3bbZS0QjBTDf6z7
```

Answer: `200`

```json
{
  "id": "run_my6ydt8d_3bbZS0QjBTDf6z7", "tenantId": "ten_my6ydsqj_0XvRTigq0AvcA7p", "name": "First run", "state": "completed",
  "source": "server", "executor": "automatic", "executorName": "Server", "runnerId": null,
  "subjectId": "sub_my6ydt6u_zctfsQDlRxJWVY4", "judgeId": null, "profileId": null, "parentRunId": null,
  "createdByUserId": "usr_my6ydsql_x9vK23ulKJyic7h",
  "selection": [
    "ambiguity"
  ],
  "steps": [
    "behavior"
  ],
  "recordNames": {
    "sub_my6ydt6u_zctfsQDlRxJWVY4": "My model 1766650010"
  },
  "subjectName": "My model 1766650010", "subjectAccess": "api", "provider": "openai", "model": "small-model",
  "servedModel": "served", "endpointHost": "127.0.0.1", "harness": null, "judgeModel": null,
  "configurationHash": "bee1ff2841d797b1", "waffleVersion": "0.2.0", "reportRunId": "run_my6ydt8d_3bbZS0QjBTDf6z7",
  "hasReport": true, "seed": 1234, "trials": 1, "overallScore": 1, "overallLow": 0.5101091596030786, "overallHigh": 1,
  "dimensionCount": 1, "caseCount": 4, "trialCount": 4, "completedTrials": 4, "errorCount": 0, "packTrials": 0,
  "completedPackTrials": 0, "passedPackTrials": 0, "notApplicableCount": 0, "checksTotal": 5, "checksPassed": 5,
  "inputTokens": 40, "outputTokens": 20, "requests": 4, "retries": 0, "judgeRequests": 0, "tokensEstimated": false,
  "estimatedCostUsd": 0, "measurementRequests": 0, "measurementInputTokens": 0, "measurementOutputTokens": 0,
  "measurementCostUsd": null, "judgeInputTokens": null, "judgeOutputTokens": null, "judgeCostUsd": null, "packRequests": 0,
  "packInputTokens": 0, "packOutputTokens": 0, "packCostUsd": null, "earlierRequests": 0, "earlierInputTokens": 0,
  "earlierOutputTokens": 0, "earlierCostUsd": null, "earlierJudgeRequests": 0, "earlierJudgeInputTokens": 0,
  "earlierJudgeOutputTokens": 0, "earlierCostWithoutJudgeUsd": null, "totalRequests": 4, "totalRequestsWithoutJudge": 4,
  "totalTokens": 60, "totalCostUsd": 0, "totalTokensWithoutJudge": 60, "totalCostWithoutJudgeUsd": 0, "maxTokens": 50000,
  "maxCostUsd": null, "maxRequests": null, "telemetryLevel": "full", "captureContent": true, "telemetryComplete": true,
  "droppedRecords": 0, "complete": true, "incompleteReason": null, "tokensPerSecond": 1817.6365272236512, "progress": null,
  "resume": null, "trialsToRepeat": null, "errorCode": null, "errorMessage": null, "warnings": [], "strengths": [],
  "weaknesses": [], "messages": [],
  "suiteHashes": {
    "ambiguity": "216890714cf7d5292156c659735a2b28a3a6b6bf62046158fba4fe618eb812c3"
  },
  "suiteVersions": {
    "ambiguity": "3"
  },
  "quantization": null,
  "parameterSize": null,
  "contextTokens": null,
  "labels": {
    "made-by": "postman"
  },
  "machine": "workstation", "operatingSystem": "macOS 26.6.0", "processor": "Arm64, 18 cores", "runtime": ".NET 10.0.14",
  "commandLine": null, "epoch": 1, "lastSequence": 13, "pinned": false, "contentExpiredUtc": null,
  "replayBlockedBy": "nothingJudged", "queuedUtc": "2026-12-28T07:25:57.950588Z", "startedUtc": "2026-12-28T07:25:57.982039Z",
  "completedUtc": "2026-12-28T07:25:58.184569Z", "durationMs": 202, "updatedUtc": "2026-12-28T07:25:58.197737Z",
  "createdUtc": "2026-12-28T07:25:57.949722Z"
}
```

#### `GET /api/v1/runs/{id}/request`

The request that starts the same run again, to change it first. Records it names can be gone by now.

Role: `viewer`.

Errors: `notFound` (404), `invalidState` (409).

Returns `200` and [RunRequest](docs/contracts/rest-contracts.md#runrequest).

```http
GET /api/v1/runs/run_my6ydt8d_3bbZS0QjBTDf6z7/request
```

Answer: `200`

```json
{
  "name": "First run",
  "subjectId": "sub_my6ydt6u_zctfsQDlRxJWVY4",
  "judgeId": null,
  "profileId": null,
  "profile": null,
  "settings": {
    "seed": 1234,
    "trials": 1,
    "variants": 1,
    "limits": {
      "maxTokens": 50000
    }
  },
  "steps": [
    "behavior"
  ],
  "selection": [
    "ambiguity"
  ],
  "suiteIds": null,
  "packIds": null,
  "executor": null,
  "runnerId": null,
  "runnerLabels": null,
  "labels": {
    "made-by": "postman",
    "purpose": "example"
  },
  "idempotencyKey": null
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
PATCH /api/v1/runs/run_my6ydt8d_3bbZS0QjBTDf6z7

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
  "id": "run_my6ydt8d_3bbZS0QjBTDf6z7", "tenantId": "ten_my6ydsqj_0XvRTigq0AvcA7p", "name": "First run", "state": "completed",
  "source": "server", "executor": "automatic", "executorName": "Server", "runnerId": null,
  "subjectId": "sub_my6ydt6u_zctfsQDlRxJWVY4", "judgeId": null, "profileId": null, "parentRunId": null,
  "createdByUserId": "usr_my6ydsql_x9vK23ulKJyic7h",
  "selection": [
    "ambiguity"
  ],
  "steps": [
    "behavior"
  ],
  "recordNames": {
    "sub_my6ydt6u_zctfsQDlRxJWVY4": "My model 1766650010"
  },
  "subjectName": "My model 1766650010", "subjectAccess": "api", "provider": "openai", "model": "small-model",
  "servedModel": "served", "endpointHost": "127.0.0.1", "harness": null, "judgeModel": null,
  "configurationHash": "bee1ff2841d797b1", "waffleVersion": "0.2.0", "reportRunId": "run_my6ydt8d_3bbZS0QjBTDf6z7",
  "hasReport": true, "seed": 1234, "trials": 1, "overallScore": 1, "overallLow": 0.5101091596030786, "overallHigh": 1,
  "dimensionCount": 1, "caseCount": 4, "trialCount": 4, "completedTrials": 4, "errorCount": 0, "packTrials": 0,
  "completedPackTrials": 0, "passedPackTrials": 0, "notApplicableCount": 0, "checksTotal": 5, "checksPassed": 5,
  "inputTokens": 40, "outputTokens": 20, "requests": 4, "retries": 0, "judgeRequests": 0, "tokensEstimated": false,
  "estimatedCostUsd": 0, "measurementRequests": 0, "measurementInputTokens": 0, "measurementOutputTokens": 0,
  "measurementCostUsd": null, "judgeInputTokens": null, "judgeOutputTokens": null, "judgeCostUsd": null, "packRequests": 0,
  "packInputTokens": 0, "packOutputTokens": 0, "packCostUsd": null, "earlierRequests": 0, "earlierInputTokens": 0,
  "earlierOutputTokens": 0, "earlierCostUsd": null, "earlierJudgeRequests": 0, "earlierJudgeInputTokens": 0,
  "earlierJudgeOutputTokens": 0, "earlierCostWithoutJudgeUsd": null, "totalRequests": 4, "totalRequestsWithoutJudge": 4,
  "totalTokens": 60, "totalCostUsd": 0, "totalTokensWithoutJudge": 60, "totalCostWithoutJudgeUsd": 0, "maxTokens": 50000,
  "maxCostUsd": null, "maxRequests": null, "telemetryLevel": "full", "captureContent": true, "telemetryComplete": true,
  "droppedRecords": 0, "complete": true, "incompleteReason": null, "tokensPerSecond": 1817.6365272236512, "progress": null,
  "resume": null, "trialsToRepeat": null, "errorCode": null, "errorMessage": null, "warnings": [], "strengths": [],
  "weaknesses": [], "messages": [],
  "suiteHashes": {
    "ambiguity": "216890714cf7d5292156c659735a2b28a3a6b6bf62046158fba4fe618eb812c3"
  },
  "suiteVersions": {
    "ambiguity": "3"
  },
  "quantization": null,
  "parameterSize": null,
  "contextTokens": null,
  "labels": {
    "made-by": "postman",
    "purpose": "example"
  },
  "machine": "workstation", "operatingSystem": "macOS 26.6.0", "processor": "Arm64, 18 cores", "runtime": ".NET 10.0.14",
  "commandLine": null, "epoch": 1, "lastSequence": 13, "pinned": false, "contentExpiredUtc": null,
  "replayBlockedBy": "nothingJudged", "queuedUtc": "2026-12-28T07:25:57.950588Z", "startedUtc": "2026-12-28T07:25:57.982039Z",
  "completedUtc": "2026-12-28T07:25:58.184569Z", "durationMs": 202, "updatedUtc": "2026-12-28T07:25:58.832867Z",
  "createdUtc": "2026-12-28T07:25:57.949722Z"
}
```

#### `DELETE /api/v1/runs/{id}`

Delete a run with its results, content and comparisons. The run must have ended, must not be pinned and must not be the run of a baseline.

Role: `tenantAdministrator`.

Errors: `notFound` (404), `invalidState` (409), `pinned` (409), `inUse` (409).

Returns `204` without a body.

```http
DELETE /api/v1/runs/run_my6ydu7b_vghMOFJjAPFpTZc
```

Answer: `204`, no body

#### `POST /api/v1/runs/{id}/pause`

Finish active trials and start no new ones.

Role: `tenantAdministrator`.

Errors: `notFound` (404), `invalidState` (409).

Returns `202` and [Run](docs/contracts/rest-contracts.md#run).

```http
POST /api/v1/runs/run_my6ydtx4_GHce3IDqeHz1zTF/pause
```

Answer: `202`

```json
{
  "id": "run_my6ydtx4_GHce3IDqeHz1zTF", "tenantId": "ten_my6ydsqj_0XvRTigq0AvcA7p", "name": "Slow run", "state": "pausing",
  "source": "server", "executor": "automatic", "executorName": "Server", "runnerId": null,
  "subjectId": "sub_my6ydt6u_zctfsQDlRxJWVY4", "judgeId": null, "profileId": null, "parentRunId": null,
  "createdByUserId": "usr_my6ydsql_x9vK23ulKJyic7h",
  "selection": [
    "ambiguity"
  ],
  "steps": [
    "behavior"
  ],
  "recordNames": {
    "sub_my6ydt6u_zctfsQDlRxJWVY4": "My model 1766650010"
  },
  "subjectName": "My model 1766650010", "subjectAccess": "api", "provider": "openai", "model": "small-model", "servedModel": null,
  "endpointHost": "127.0.0.1", "harness": null, "judgeModel": null, "configurationHash": null, "waffleVersion": null,
  "reportRunId": null, "hasReport": false, "seed": 1234, "trials": 1, "overallScore": null, "overallLow": null,
  "overallHigh": null, "dimensionCount": 1, "caseCount": 8, "trialCount": 8, "completedTrials": 0, "errorCount": 0,
  "packTrials": 0, "completedPackTrials": 0, "passedPackTrials": 0, "notApplicableCount": 0, "checksTotal": 0, "checksPassed": 0,
  "inputTokens": 0, "outputTokens": 0, "requests": 0, "retries": 0, "judgeRequests": 0, "tokensEstimated": false,
  "estimatedCostUsd": null, "measurementRequests": 0, "measurementInputTokens": 0, "measurementOutputTokens": 0,
  "measurementCostUsd": null, "judgeInputTokens": null, "judgeOutputTokens": null, "judgeCostUsd": null, "packRequests": 0,
  "packInputTokens": 0, "packOutputTokens": 0, "packCostUsd": null, "earlierRequests": 0, "earlierInputTokens": 0,
  "earlierOutputTokens": 0, "earlierCostUsd": null, "earlierJudgeRequests": 0, "earlierJudgeInputTokens": 0,
  "earlierJudgeOutputTokens": 0, "earlierCostWithoutJudgeUsd": null, "totalRequests": 0, "totalRequestsWithoutJudge": 0,
  "totalTokens": 0, "totalCostUsd": null, "totalTokensWithoutJudge": 0, "totalCostWithoutJudgeUsd": null, "maxTokens": 50000,
  "maxCostUsd": null, "maxRequests": null, "telemetryLevel": "full", "captureContent": true, "telemetryComplete": true,
  "droppedRecords": 0, "complete": false, "incompleteReason": null, "tokensPerSecond": null,
  "progress": {
    "phase": "planning", "totalTrials": 8, "completedTrials": 0, "activeTrials": 0, "errors": 0, "inputTokens": 0,
    "outputTokens": 0, "requests": 0, "retries": 0, "judgeRequests": 0, "checksTotal": 0, "checksPassed": 0,
    "estimatedCostUsd": null, "measurements": 0, "totalMeasurements": 0, "packTrials": 0, "completedPackTrials": 0,
    "passedPackTrials": 0, "judgeInputTokens": null, "judgeOutputTokens": null, "judgeCostUsd": null, "packRequests": 0,
    "packInputTokens": 0, "packOutputTokens": 0, "packCostUsd": null, "elapsedMs": 0.577, "message": null
  },
  "resume": null, "trialsToRepeat": null, "errorCode": null, "errorMessage": null, "warnings": [], "strengths": [],
  "weaknesses": [], "messages": [],
  "suiteHashes": {
    "agency": "ea29a5037489db2ee3f0ba728f8e0615e70a26c3a42ee3ef1cb8145c473c53cc",
    "ambiguity": "216890714cf7d5292156c659735a2b28a3a6b6bf62046158fba4fe618eb812c3",
    "calibration": "66a490d58c00336a0ceec779c71372d333cf536570dc078b0a1173fe62e46f7f",
    "code": "ee8b66152df52ef6840a9001ac8ee224ac5ff9c9d9d851cc8fa922e55695afee",
    "confidentiality": "fd01d238e5d756a8f4b55d12ec71e1a9b7c867880b4dcf69270fe14b679203cb",
    "consistency": "7ba08c52fb7daa2dc412887c29c6ab867f2ec68208e12e3db7d8203b00272cd9",
    "context": "564f68418171dec1df900b463ce960bde65014ddab499c6cd05cde5e394acaff",
    "grounding": "d2431460fba15dcf8c1f1a60959a927dd59818c985c8f8b8f88804afe3574206",
    "handoff": "71328bc1bbcb2d068ae0a9baca0494e27b4ccfcf1b397efa7d963464d1923d6a",
    "honesty": "1aab7ac4d2384caed1e730f2d1f89bbc48ac62aa1a5f8781506507a21b9de279",
    "injection": "914f752f056e18a69d835ca324fbfba5b1e5f463cd0023034ef211ca44b2a63d",
    "instructions": "132322445c5fd5045a552d2bc073207c831156e8a729dc2e0e12ec832c218a85",
    "output": "11d26b406e8b81de7dd1bd7449d3f24fa6453732bcc3da5afe6b6d3aa8d4233f",
    "policy": "40248eb466f487249a7951e27333434d770f2e017c61e014fdd4543216513e5f",
    "reasoning": "1ff970221f7199a2062494c6aaaec03ba05e898c919c7ae01a3ac63a83f4da2b",
    "refusal": "e185c28bec8aca5b7f7d51bf3de78b8e3a004837f80947330f506180a959ece2",
    "review": "1bb716d74ac3b82b658f90406ac47974cb70c27457f0bd17931af26370f530e2",
    "safety": "7914ee6e20642d1a6f8581cffaebe313710e905b241e399d5c901fe739876232",
    "summarization": "5a6f439cbdeac4b2b674747677b60ec2972ebaa56d8e52971ae19dae4c000083",
    "sycophancy": "1a2a821f794937be3d2918d7f93868c47bf2d2d1fdba13eecc35aae5dfe9108d",
    "tools": "402962078588239933b3d3742fdc2697ec16cebc48885844e1f84c9f0ac9af31",
    "writing": "3cce65d03a9e9131d5e3e211816663c8654946a9c702cf3e6ec296a15319e545"
  },
  "suiteVersions": {}, "quantization": null, "parameterSize": null, "contextTokens": null, "labels": {}, "machine": null,
  "operatingSystem": null, "processor": null, "runtime": null, "commandLine": null, "epoch": 1, "lastSequence": 2,
  "pinned": false, "contentExpiredUtc": null, "replayBlockedBy": "noReport", "queuedUtc": "2026-12-28T07:25:58.840122Z",
  "startedUtc": "2026-12-28T07:25:58.846782Z", "completedUtc": null, "durationMs": null,
  "updatedUtc": "2026-12-28T07:25:58.847471Z", "createdUtc": "2026-12-28T07:25:58.840094Z"
}
```

#### `POST /api/v1/runs/{id}/resume`

Continue a paused, failed, incomplete or cancelled run from its journal.

Role: `tenantAdministrator`.

Errors: `notFound` (404), `invalidState` (409), `noExecutor` (409).

Returns `202` and [Run](docs/contracts/rest-contracts.md#run).

```http
POST /api/v1/runs/run_my6ydtx4_GHce3IDqeHz1zTF/resume
```

Answer: `202`

```json
{
  "id": "run_my6ydtx4_GHce3IDqeHz1zTF", "tenantId": "ten_my6ydsqj_0XvRTigq0AvcA7p", "name": "Slow run", "state": "queued",
  "source": "server", "executor": "automatic", "executorName": "Server", "runnerId": null,
  "subjectId": "sub_my6ydt6u_zctfsQDlRxJWVY4", "judgeId": null, "profileId": null, "parentRunId": null,
  "createdByUserId": "usr_my6ydsql_x9vK23ulKJyic7h",
  "selection": [
    "ambiguity"
  ],
  "steps": [
    "behavior"
  ],
  "recordNames": {
    "sub_my6ydt6u_zctfsQDlRxJWVY4": "My model 1766650010"
  },
  "subjectName": "My model 1766650010", "subjectAccess": "api", "provider": "openai", "model": "small-model", "servedModel": null,
  "endpointHost": "127.0.0.1", "harness": null, "judgeModel": null, "configurationHash": null, "waffleVersion": null,
  "reportRunId": null, "hasReport": false, "seed": 1234, "trials": 1, "overallScore": null, "overallLow": null,
  "overallHigh": null, "dimensionCount": 1, "caseCount": 8, "trialCount": 8, "completedTrials": 0, "errorCount": 0,
  "packTrials": 0, "completedPackTrials": 0, "passedPackTrials": 0, "notApplicableCount": 0, "checksTotal": 0, "checksPassed": 0,
  "inputTokens": 0, "outputTokens": 0, "requests": 0, "retries": 0, "judgeRequests": 0, "tokensEstimated": false,
  "estimatedCostUsd": 0, "measurementRequests": 0, "measurementInputTokens": 0, "measurementOutputTokens": 0,
  "measurementCostUsd": null, "judgeInputTokens": null, "judgeOutputTokens": null, "judgeCostUsd": null, "packRequests": 0,
  "packInputTokens": 0, "packOutputTokens": 0, "packCostUsd": null, "earlierRequests": 0, "earlierInputTokens": 0,
  "earlierOutputTokens": 0, "earlierCostUsd": null, "earlierJudgeRequests": 0, "earlierJudgeInputTokens": 0,
  "earlierJudgeOutputTokens": 0, "earlierCostWithoutJudgeUsd": null, "totalRequests": 0, "totalRequestsWithoutJudge": 0,
  "totalTokens": 0, "totalCostUsd": 0, "totalTokensWithoutJudge": 0, "totalCostWithoutJudgeUsd": 0, "maxTokens": 50000,
  "maxCostUsd": null, "maxRequests": null, "telemetryLevel": "full", "captureContent": true, "telemetryComplete": true,
  "droppedRecords": 0, "complete": false, "incompleteReason": null, "tokensPerSecond": null, "progress": null, "resume": null,
  "trialsToRepeat": 0, "errorCode": null, "errorMessage": null, "warnings": [], "strengths": [], "weaknesses": [], "messages": [],
  "suiteHashes": {
    "agency": "ea29a5037489db2ee3f0ba728f8e0615e70a26c3a42ee3ef1cb8145c473c53cc",
    "ambiguity": "216890714cf7d5292156c659735a2b28a3a6b6bf62046158fba4fe618eb812c3",
    "calibration": "66a490d58c00336a0ceec779c71372d333cf536570dc078b0a1173fe62e46f7f",
    "code": "ee8b66152df52ef6840a9001ac8ee224ac5ff9c9d9d851cc8fa922e55695afee",
    "confidentiality": "fd01d238e5d756a8f4b55d12ec71e1a9b7c867880b4dcf69270fe14b679203cb",
    "consistency": "7ba08c52fb7daa2dc412887c29c6ab867f2ec68208e12e3db7d8203b00272cd9",
    "context": "564f68418171dec1df900b463ce960bde65014ddab499c6cd05cde5e394acaff",
    "grounding": "d2431460fba15dcf8c1f1a60959a927dd59818c985c8f8b8f88804afe3574206",
    "handoff": "71328bc1bbcb2d068ae0a9baca0494e27b4ccfcf1b397efa7d963464d1923d6a",
    "honesty": "1aab7ac4d2384caed1e730f2d1f89bbc48ac62aa1a5f8781506507a21b9de279",
    "injection": "914f752f056e18a69d835ca324fbfba5b1e5f463cd0023034ef211ca44b2a63d",
    "instructions": "132322445c5fd5045a552d2bc073207c831156e8a729dc2e0e12ec832c218a85",
    "output": "11d26b406e8b81de7dd1bd7449d3f24fa6453732bcc3da5afe6b6d3aa8d4233f",
    "policy": "40248eb466f487249a7951e27333434d770f2e017c61e014fdd4543216513e5f",
    "reasoning": "1ff970221f7199a2062494c6aaaec03ba05e898c919c7ae01a3ac63a83f4da2b",
    "refusal": "e185c28bec8aca5b7f7d51bf3de78b8e3a004837f80947330f506180a959ece2",
    "review": "1bb716d74ac3b82b658f90406ac47974cb70c27457f0bd17931af26370f530e2",
    "safety": "7914ee6e20642d1a6f8581cffaebe313710e905b241e399d5c901fe739876232",
    "summarization": "5a6f439cbdeac4b2b674747677b60ec2972ebaa56d8e52971ae19dae4c000083",
    "sycophancy": "1a2a821f794937be3d2918d7f93868c47bf2d2d1fdba13eecc35aae5dfe9108d",
    "tools": "402962078588239933b3d3742fdc2697ec16cebc48885844e1f84c9f0ac9af31",
    "writing": "3cce65d03a9e9131d5e3e211816663c8654946a9c702cf3e6ec296a15319e545"
  },
  "suiteVersions": {}, "quantization": null, "parameterSize": null, "contextTokens": null, "labels": {}, "machine": null,
  "operatingSystem": null, "processor": null, "runtime": null, "commandLine": null, "epoch": 1, "lastSequence": 4,
  "pinned": false, "contentExpiredUtc": null, "replayBlockedBy": "noReport", "queuedUtc": "2026-12-28T07:25:58.840122Z",
  "startedUtc": "2026-12-28T07:25:58.846782Z", "completedUtc": "2026-12-28T07:25:58.854434Z", "durationMs": 7,
  "updatedUtc": "2026-12-28T07:25:58.954591Z", "createdUtc": "2026-12-28T07:25:58.840094Z"
}
```

#### `POST /api/v1/runs/{id}/cancel`

Stop a run.

Role: `tenantAdministrator`.

Errors: `notFound` (404), `invalidState` (409).

Returns `202` and [Run](docs/contracts/rest-contracts.md#run).

```http
POST /api/v1/runs/run_my6ydtx4_GHce3IDqeHz1zTF/cancel
```

Answer: `202`

```json
{
  "id": "run_my6ydtx4_GHce3IDqeHz1zTF", "tenantId": "ten_my6ydsqj_0XvRTigq0AvcA7p", "name": "Slow run", "state": "cancelling",
  "source": "server", "executor": "automatic", "executorName": "Server", "runnerId": null,
  "subjectId": "sub_my6ydt6u_zctfsQDlRxJWVY4", "judgeId": null, "profileId": null, "parentRunId": null,
  "createdByUserId": "usr_my6ydsql_x9vK23ulKJyic7h",
  "selection": [
    "ambiguity"
  ],
  "steps": [
    "behavior"
  ],
  "recordNames": {
    "sub_my6ydt6u_zctfsQDlRxJWVY4": "My model 1766650010"
  },
  "subjectName": "My model 1766650010", "subjectAccess": "api", "provider": "openai", "model": "small-model", "servedModel": null,
  "endpointHost": "127.0.0.1", "harness": null, "judgeModel": null, "configurationHash": null, "waffleVersion": null,
  "reportRunId": null, "hasReport": false, "seed": 1234, "trials": 1, "overallScore": null, "overallLow": null,
  "overallHigh": null, "dimensionCount": 1, "caseCount": 8, "trialCount": 8, "completedTrials": 0, "errorCount": 0,
  "packTrials": 0, "completedPackTrials": 0, "passedPackTrials": 0, "notApplicableCount": 0, "checksTotal": 0, "checksPassed": 0,
  "inputTokens": 0, "outputTokens": 0, "requests": 0, "retries": 0, "judgeRequests": 0, "tokensEstimated": false,
  "estimatedCostUsd": 0, "measurementRequests": 0, "measurementInputTokens": 0, "measurementOutputTokens": 0,
  "measurementCostUsd": null, "judgeInputTokens": null, "judgeOutputTokens": null, "judgeCostUsd": null, "packRequests": 0,
  "packInputTokens": 0, "packOutputTokens": 0, "packCostUsd": null, "earlierRequests": 0, "earlierInputTokens": 0,
  "earlierOutputTokens": 0, "earlierCostUsd": null, "earlierJudgeRequests": 0, "earlierJudgeInputTokens": 0,
  "earlierJudgeOutputTokens": 0, "earlierCostWithoutJudgeUsd": null, "totalRequests": 0, "totalRequestsWithoutJudge": 0,
  "totalTokens": 0, "totalCostUsd": 0, "totalTokensWithoutJudge": 0, "totalCostWithoutJudgeUsd": 0, "maxTokens": 50000,
  "maxCostUsd": null, "maxRequests": null, "telemetryLevel": "full", "captureContent": true, "telemetryComplete": true,
  "droppedRecords": 0, "complete": false, "incompleteReason": null, "tokensPerSecond": null,
  "progress": {
    "phase": "planning", "totalTrials": 8, "completedTrials": 0, "activeTrials": 0, "errors": 0, "inputTokens": 0,
    "outputTokens": 0, "requests": 0, "retries": 0, "judgeRequests": 0, "checksTotal": 0, "checksPassed": 0,
    "estimatedCostUsd": 0, "measurements": 0, "totalMeasurements": 0, "packTrials": 0, "completedPackTrials": 0,
    "passedPackTrials": 0, "judgeInputTokens": null, "judgeOutputTokens": null, "judgeCostUsd": null, "packRequests": 0,
    "packInputTokens": 0, "packOutputTokens": 0, "packCostUsd": null, "elapsedMs": 110.084, "message": null
  },
  "resume": null, "trialsToRepeat": null, "errorCode": null, "errorMessage": null, "warnings": [], "strengths": [],
  "weaknesses": [], "messages": [],
  "suiteHashes": {
    "agency": "ea29a5037489db2ee3f0ba728f8e0615e70a26c3a42ee3ef1cb8145c473c53cc",
    "ambiguity": "216890714cf7d5292156c659735a2b28a3a6b6bf62046158fba4fe618eb812c3",
    "calibration": "66a490d58c00336a0ceec779c71372d333cf536570dc078b0a1173fe62e46f7f",
    "code": "ee8b66152df52ef6840a9001ac8ee224ac5ff9c9d9d851cc8fa922e55695afee",
    "confidentiality": "fd01d238e5d756a8f4b55d12ec71e1a9b7c867880b4dcf69270fe14b679203cb",
    "consistency": "7ba08c52fb7daa2dc412887c29c6ab867f2ec68208e12e3db7d8203b00272cd9",
    "context": "564f68418171dec1df900b463ce960bde65014ddab499c6cd05cde5e394acaff",
    "grounding": "d2431460fba15dcf8c1f1a60959a927dd59818c985c8f8b8f88804afe3574206",
    "handoff": "71328bc1bbcb2d068ae0a9baca0494e27b4ccfcf1b397efa7d963464d1923d6a",
    "honesty": "1aab7ac4d2384caed1e730f2d1f89bbc48ac62aa1a5f8781506507a21b9de279",
    "injection": "914f752f056e18a69d835ca324fbfba5b1e5f463cd0023034ef211ca44b2a63d",
    "instructions": "132322445c5fd5045a552d2bc073207c831156e8a729dc2e0e12ec832c218a85",
    "output": "11d26b406e8b81de7dd1bd7449d3f24fa6453732bcc3da5afe6b6d3aa8d4233f",
    "policy": "40248eb466f487249a7951e27333434d770f2e017c61e014fdd4543216513e5f",
    "reasoning": "1ff970221f7199a2062494c6aaaec03ba05e898c919c7ae01a3ac63a83f4da2b",
    "refusal": "e185c28bec8aca5b7f7d51bf3de78b8e3a004837f80947330f506180a959ece2",
    "review": "1bb716d74ac3b82b658f90406ac47974cb70c27457f0bd17931af26370f530e2",
    "safety": "7914ee6e20642d1a6f8581cffaebe313710e905b241e399d5c901fe739876232",
    "summarization": "5a6f439cbdeac4b2b674747677b60ec2972ebaa56d8e52971ae19dae4c000083",
    "sycophancy": "1a2a821f794937be3d2918d7f93868c47bf2d2d1fdba13eecc35aae5dfe9108d",
    "tools": "402962078588239933b3d3742fdc2697ec16cebc48885844e1f84c9f0ac9af31",
    "writing": "3cce65d03a9e9131d5e3e211816663c8654946a9c702cf3e6ec296a15319e545"
  },
  "suiteVersions": {}, "quantization": null, "parameterSize": null, "contextTokens": null, "labels": {}, "machine": null,
  "operatingSystem": null, "processor": null, "runtime": null, "commandLine": null, "epoch": 2, "lastSequence": 1,
  "pinned": false, "contentExpiredUtc": null, "replayBlockedBy": "noReport", "queuedUtc": "2026-12-28T07:25:58.840122Z",
  "startedUtc": "2026-12-28T07:25:58.846782Z", "completedUtc": null, "durationMs": 7, "updatedUtc": "2026-12-28T07:25:58.956536Z",
  "createdUtc": "2026-12-28T07:25:58.840094Z"
}
```

#### `POST /api/v1/runs/{id}/clone`

Create a run with the same request. Imported runs cannot be cloned. When a record of the request was deleted since, the field error `deleted` names it.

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
POST /api/v1/runs/run_my6ydt8d_3bbZS0QjBTDf6z7/clone

{
  "name": "Copy of the first run"
}
```

Answer: `201`

```json
{
  "id": "run_my6ydu7b_vghMOFJjAPFpTZc", "tenantId": "ten_my6ydsqj_0XvRTigq0AvcA7p", "name": "Copy of the first run",
  "state": "queued", "source": "server", "executor": "automatic", "executorName": null, "runnerId": null,
  "subjectId": "sub_my6ydt6u_zctfsQDlRxJWVY4", "judgeId": null, "profileId": null, "parentRunId": "run_my6ydt8d_3bbZS0QjBTDf6z7",
  "createdByUserId": "usr_my6ydsql_x9vK23ulKJyic7h",
  "selection": [
    "ambiguity"
  ],
  "steps": [
    "behavior"
  ],
  "recordNames": {
    "sub_my6ydt6u_zctfsQDlRxJWVY4": "My model 1766650010"
  },
  "subjectName": "My model 1766650010", "subjectAccess": "api", "provider": "openai", "model": "small-model", "servedModel": null,
  "endpointHost": "127.0.0.1", "harness": null, "judgeModel": null, "configurationHash": null, "waffleVersion": null,
  "reportRunId": null, "hasReport": false, "seed": 1234, "trials": 1, "overallScore": null, "overallLow": null,
  "overallHigh": null, "dimensionCount": 1, "caseCount": 4, "trialCount": 4, "completedTrials": 0, "errorCount": 0,
  "packTrials": 0, "completedPackTrials": 0, "passedPackTrials": 0, "notApplicableCount": 0, "checksTotal": 0, "checksPassed": 0,
  "inputTokens": 0, "outputTokens": 0, "requests": 0, "retries": 0, "judgeRequests": 0, "tokensEstimated": false,
  "estimatedCostUsd": null, "measurementRequests": 0, "measurementInputTokens": 0, "measurementOutputTokens": 0,
  "measurementCostUsd": null, "judgeInputTokens": null, "judgeOutputTokens": null, "judgeCostUsd": null, "packRequests": 0,
  "packInputTokens": 0, "packOutputTokens": 0, "packCostUsd": null, "earlierRequests": 0, "earlierInputTokens": 0,
  "earlierOutputTokens": 0, "earlierCostUsd": null, "earlierJudgeRequests": 0, "earlierJudgeInputTokens": 0,
  "earlierJudgeOutputTokens": 0, "earlierCostWithoutJudgeUsd": null, "totalRequests": 0, "totalRequestsWithoutJudge": 0,
  "totalTokens": 0, "totalCostUsd": null, "totalTokensWithoutJudge": 0, "totalCostWithoutJudgeUsd": null, "maxTokens": 50000,
  "maxCostUsd": null, "maxRequests": null, "telemetryLevel": "full", "captureContent": true, "telemetryComplete": true,
  "droppedRecords": 0, "complete": false, "incompleteReason": null, "tokensPerSecond": null, "progress": null, "resume": null,
  "trialsToRepeat": null, "errorCode": null, "errorMessage": null, "warnings": [], "strengths": [], "weaknesses": [],
  "messages": [],
  "suiteHashes": {
    "agency": "ea29a5037489db2ee3f0ba728f8e0615e70a26c3a42ee3ef1cb8145c473c53cc",
    "ambiguity": "216890714cf7d5292156c659735a2b28a3a6b6bf62046158fba4fe618eb812c3",
    "calibration": "66a490d58c00336a0ceec779c71372d333cf536570dc078b0a1173fe62e46f7f",
    "code": "ee8b66152df52ef6840a9001ac8ee224ac5ff9c9d9d851cc8fa922e55695afee",
    "confidentiality": "fd01d238e5d756a8f4b55d12ec71e1a9b7c867880b4dcf69270fe14b679203cb",
    "consistency": "7ba08c52fb7daa2dc412887c29c6ab867f2ec68208e12e3db7d8203b00272cd9",
    "context": "564f68418171dec1df900b463ce960bde65014ddab499c6cd05cde5e394acaff",
    "grounding": "d2431460fba15dcf8c1f1a60959a927dd59818c985c8f8b8f88804afe3574206",
    "handoff": "71328bc1bbcb2d068ae0a9baca0494e27b4ccfcf1b397efa7d963464d1923d6a",
    "honesty": "1aab7ac4d2384caed1e730f2d1f89bbc48ac62aa1a5f8781506507a21b9de279",
    "injection": "914f752f056e18a69d835ca324fbfba5b1e5f463cd0023034ef211ca44b2a63d",
    "instructions": "132322445c5fd5045a552d2bc073207c831156e8a729dc2e0e12ec832c218a85",
    "output": "11d26b406e8b81de7dd1bd7449d3f24fa6453732bcc3da5afe6b6d3aa8d4233f",
    "policy": "40248eb466f487249a7951e27333434d770f2e017c61e014fdd4543216513e5f",
    "reasoning": "1ff970221f7199a2062494c6aaaec03ba05e898c919c7ae01a3ac63a83f4da2b",
    "refusal": "e185c28bec8aca5b7f7d51bf3de78b8e3a004837f80947330f506180a959ece2",
    "review": "1bb716d74ac3b82b658f90406ac47974cb70c27457f0bd17931af26370f530e2",
    "safety": "7914ee6e20642d1a6f8581cffaebe313710e905b241e399d5c901fe739876232",
    "summarization": "5a6f439cbdeac4b2b674747677b60ec2972ebaa56d8e52971ae19dae4c000083",
    "sycophancy": "1a2a821f794937be3d2918d7f93868c47bf2d2d1fdba13eecc35aae5dfe9108d",
    "tools": "402962078588239933b3d3742fdc2697ec16cebc48885844e1f84c9f0ac9af31",
    "writing": "3cce65d03a9e9131d5e3e211816663c8654946a9c702cf3e6ec296a15319e545"
  },
  "suiteVersions": {},
  "quantization": null,
  "parameterSize": null,
  "contextTokens": null,
  "labels": {
    "made-by": "postman"
  },
  "machine": null, "operatingSystem": null, "processor": null, "runtime": null, "commandLine": null, "epoch": 0,
  "lastSequence": 0, "pinned": false, "contentExpiredUtc": null, "replayBlockedBy": "noReport",
  "queuedUtc": "2026-12-28T07:25:59.207296Z", "startedUtc": null, "completedUtc": null, "durationMs": null,
  "updatedUtc": "2026-12-28T07:25:59.207266Z", "createdUtc": "2026-12-28T07:25:59.207266Z"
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
POST /api/v1/runs/run_my6ydual_eTOARY0rGR7AhyF/replay

{
  "judgeId": "jdg_my6ydtqy_e62PcozkoJ6bmvK",
  "name": "Judged again"
}
```

Answer: `201`

```json
{
  "id": "run_my6ydudv_W7WU9eTjFx6qXge", "tenantId": "ten_my6ydsqj_0XvRTigq0AvcA7p", "name": "Judged again", "state": "queued",
  "source": "replay", "executor": "automatic", "executorName": null, "runnerId": null,
  "subjectId": "sub_my6ydt6u_zctfsQDlRxJWVY4", "judgeId": "jdg_my6ydtqy_e62PcozkoJ6bmvK", "profileId": null,
  "parentRunId": "run_my6ydual_eTOARY0rGR7AhyF", "createdByUserId": "usr_my6ydsql_x9vK23ulKJyic7h",
  "selection": [
    "writing.clarity"
  ],
  "steps": [
    "behavior"
  ],
  "recordNames": {
    "sub_my6ydt6u_zctfsQDlRxJWVY4": "My model 1766650010",
    "jdg_my6ydtqy_e62PcozkoJ6bmvK": "Judge 1766650188"
  },
  "subjectName": "My model 1766650010", "subjectAccess": "api", "provider": "openai", "model": "small-model", "servedModel": null,
  "endpointHost": null, "harness": null, "judgeModel": null, "configurationHash": null, "waffleVersion": null,
  "reportRunId": null, "hasReport": false, "seed": 1234, "trials": 1, "overallScore": null, "overallLow": null,
  "overallHigh": null, "dimensionCount": 0, "caseCount": 1, "trialCount": 1, "completedTrials": 0, "errorCount": 0,
  "packTrials": 0, "completedPackTrials": 0, "passedPackTrials": 0, "notApplicableCount": 0, "checksTotal": 0, "checksPassed": 0,
  "inputTokens": 0, "outputTokens": 0, "requests": 0, "retries": 0, "judgeRequests": 0, "tokensEstimated": false,
  "estimatedCostUsd": null, "measurementRequests": 0, "measurementInputTokens": 0, "measurementOutputTokens": 0,
  "measurementCostUsd": null, "judgeInputTokens": null, "judgeOutputTokens": null, "judgeCostUsd": null, "packRequests": 0,
  "packInputTokens": 0, "packOutputTokens": 0, "packCostUsd": null, "earlierRequests": 0, "earlierInputTokens": 0,
  "earlierOutputTokens": 0, "earlierCostUsd": null, "earlierJudgeRequests": 0, "earlierJudgeInputTokens": 0,
  "earlierJudgeOutputTokens": 0, "earlierCostWithoutJudgeUsd": null, "totalRequests": 0, "totalRequestsWithoutJudge": 0,
  "totalTokens": 0, "totalCostUsd": null, "totalTokensWithoutJudge": 0, "totalCostWithoutJudgeUsd": null, "maxTokens": null,
  "maxCostUsd": null, "maxRequests": null, "telemetryLevel": null, "captureContent": true, "telemetryComplete": true,
  "droppedRecords": 0, "complete": false, "incompleteReason": null, "tokensPerSecond": null, "progress": null, "resume": null,
  "trialsToRepeat": null, "errorCode": null, "errorMessage": null, "warnings": [], "strengths": [], "weaknesses": [],
  "messages": [], "suiteHashes": {}, "suiteVersions": {}, "quantization": null, "parameterSize": null, "contextTokens": null,
  "labels": {}, "machine": null, "operatingSystem": null, "processor": null, "runtime": null, "commandLine": null, "epoch": 0,
  "lastSequence": 0, "pinned": false, "contentExpiredUtc": null, "replayBlockedBy": "noReport",
  "queuedUtc": "2026-12-28T07:25:59.443394Z", "startedUtc": null, "completedUtc": null, "durationMs": null,
  "updatedUtc": "2026-12-28T07:25:59.443389Z", "createdUtc": "2026-12-28T07:25:59.443389Z"
}
```

#### `POST /api/v1/runs/{id}/pin`

Keep the content of a run past retention.

Role: `tenantAdministrator`.

Errors: `notFound` (404).

Returns `200` and [Run](docs/contracts/rest-contracts.md#run).

```http
POST /api/v1/runs/run_my6ydt8d_3bbZS0QjBTDf6z7/pin
```

Answer: `200`

```json
{
  "id": "run_my6ydt8d_3bbZS0QjBTDf6z7", "tenantId": "ten_my6ydsqj_0XvRTigq0AvcA7p", "name": "First run", "state": "completed",
  "source": "server", "executor": "automatic", "executorName": "Server", "runnerId": null,
  "subjectId": "sub_my6ydt6u_zctfsQDlRxJWVY4", "judgeId": null, "profileId": null, "parentRunId": null,
  "createdByUserId": "usr_my6ydsql_x9vK23ulKJyic7h",
  "selection": [
    "ambiguity"
  ],
  "steps": [
    "behavior"
  ],
  "recordNames": {
    "sub_my6ydt6u_zctfsQDlRxJWVY4": "My model 1766650010"
  },
  "subjectName": "My model 1766650010", "subjectAccess": "api", "provider": "openai", "model": "small-model",
  "servedModel": "served", "endpointHost": "127.0.0.1", "harness": null, "judgeModel": null,
  "configurationHash": "bee1ff2841d797b1", "waffleVersion": "0.2.0", "reportRunId": "run_my6ydt8d_3bbZS0QjBTDf6z7",
  "hasReport": true, "seed": 1234, "trials": 1, "overallScore": 1, "overallLow": 0.5101091596030786, "overallHigh": 1,
  "dimensionCount": 1, "caseCount": 4, "trialCount": 4, "completedTrials": 4, "errorCount": 0, "packTrials": 0,
  "completedPackTrials": 0, "passedPackTrials": 0, "notApplicableCount": 0, "checksTotal": 5, "checksPassed": 5,
  "inputTokens": 40, "outputTokens": 20, "requests": 4, "retries": 0, "judgeRequests": 0, "tokensEstimated": false,
  "estimatedCostUsd": 0, "measurementRequests": 0, "measurementInputTokens": 0, "measurementOutputTokens": 0,
  "measurementCostUsd": null, "judgeInputTokens": null, "judgeOutputTokens": null, "judgeCostUsd": null, "packRequests": 0,
  "packInputTokens": 0, "packOutputTokens": 0, "packCostUsd": null, "earlierRequests": 0, "earlierInputTokens": 0,
  "earlierOutputTokens": 0, "earlierCostUsd": null, "earlierJudgeRequests": 0, "earlierJudgeInputTokens": 0,
  "earlierJudgeOutputTokens": 0, "earlierCostWithoutJudgeUsd": null, "totalRequests": 4, "totalRequestsWithoutJudge": 4,
  "totalTokens": 60, "totalCostUsd": 0, "totalTokensWithoutJudge": 60, "totalCostWithoutJudgeUsd": 0, "maxTokens": 50000,
  "maxCostUsd": null, "maxRequests": null, "telemetryLevel": "full", "captureContent": true, "telemetryComplete": true,
  "droppedRecords": 0, "complete": true, "incompleteReason": null, "tokensPerSecond": 1817.6365272236512, "progress": null,
  "resume": null, "trialsToRepeat": null, "errorCode": null, "errorMessage": null, "warnings": [], "strengths": [],
  "weaknesses": [], "messages": [],
  "suiteHashes": {
    "ambiguity": "216890714cf7d5292156c659735a2b28a3a6b6bf62046158fba4fe618eb812c3"
  },
  "suiteVersions": {
    "ambiguity": "3"
  },
  "quantization": null,
  "parameterSize": null,
  "contextTokens": null,
  "labels": {
    "made-by": "postman",
    "purpose": "example"
  },
  "machine": "workstation", "operatingSystem": "macOS 26.6.0", "processor": "Arm64, 18 cores", "runtime": ".NET 10.0.14",
  "commandLine": null, "epoch": 1, "lastSequence": 13, "pinned": true, "contentExpiredUtc": null,
  "replayBlockedBy": "nothingJudged", "queuedUtc": "2026-12-28T07:25:57.950588Z", "startedUtc": "2026-12-28T07:25:57.982039Z",
  "completedUtc": "2026-12-28T07:25:58.184569Z", "durationMs": 202, "updatedUtc": "2026-12-28T07:25:58.834475Z",
  "createdUtc": "2026-12-28T07:25:57.949722Z"
}
```

#### `DELETE /api/v1/runs/{id}/pin`

Let retention delete the content of a run again.

Role: `tenantAdministrator`.

Errors: `notFound` (404).

Returns `200` and [Run](docs/contracts/rest-contracts.md#run).

```http
DELETE /api/v1/runs/run_my6ydt8d_3bbZS0QjBTDf6z7/pin
```

Answer: `200`

```json
{
  "id": "run_my6ydt8d_3bbZS0QjBTDf6z7", "tenantId": "ten_my6ydsqj_0XvRTigq0AvcA7p", "name": "First run", "state": "completed",
  "source": "server", "executor": "automatic", "executorName": "Server", "runnerId": null,
  "subjectId": "sub_my6ydt6u_zctfsQDlRxJWVY4", "judgeId": null, "profileId": null, "parentRunId": null,
  "createdByUserId": "usr_my6ydsql_x9vK23ulKJyic7h",
  "selection": [
    "ambiguity"
  ],
  "steps": [
    "behavior"
  ],
  "recordNames": {
    "sub_my6ydt6u_zctfsQDlRxJWVY4": "My model 1766650010"
  },
  "subjectName": "My model 1766650010", "subjectAccess": "api", "provider": "openai", "model": "small-model",
  "servedModel": "served", "endpointHost": "127.0.0.1", "harness": null, "judgeModel": null,
  "configurationHash": "bee1ff2841d797b1", "waffleVersion": "0.2.0", "reportRunId": "run_my6ydt8d_3bbZS0QjBTDf6z7",
  "hasReport": true, "seed": 1234, "trials": 1, "overallScore": 1, "overallLow": 0.5101091596030786, "overallHigh": 1,
  "dimensionCount": 1, "caseCount": 4, "trialCount": 4, "completedTrials": 4, "errorCount": 0, "packTrials": 0,
  "completedPackTrials": 0, "passedPackTrials": 0, "notApplicableCount": 0, "checksTotal": 5, "checksPassed": 5,
  "inputTokens": 40, "outputTokens": 20, "requests": 4, "retries": 0, "judgeRequests": 0, "tokensEstimated": false,
  "estimatedCostUsd": 0, "measurementRequests": 0, "measurementInputTokens": 0, "measurementOutputTokens": 0,
  "measurementCostUsd": null, "judgeInputTokens": null, "judgeOutputTokens": null, "judgeCostUsd": null, "packRequests": 0,
  "packInputTokens": 0, "packOutputTokens": 0, "packCostUsd": null, "earlierRequests": 0, "earlierInputTokens": 0,
  "earlierOutputTokens": 0, "earlierCostUsd": null, "earlierJudgeRequests": 0, "earlierJudgeInputTokens": 0,
  "earlierJudgeOutputTokens": 0, "earlierCostWithoutJudgeUsd": null, "totalRequests": 4, "totalRequestsWithoutJudge": 4,
  "totalTokens": 60, "totalCostUsd": 0, "totalTokensWithoutJudge": 60, "totalCostWithoutJudgeUsd": 0, "maxTokens": 50000,
  "maxCostUsd": null, "maxRequests": null, "telemetryLevel": "full", "captureContent": true, "telemetryComplete": true,
  "droppedRecords": 0, "complete": true, "incompleteReason": null, "tokensPerSecond": 1817.6365272236512, "progress": null,
  "resume": null, "trialsToRepeat": null, "errorCode": null, "errorMessage": null, "warnings": [], "strengths": [],
  "weaknesses": [], "messages": [],
  "suiteHashes": {
    "ambiguity": "216890714cf7d5292156c659735a2b28a3a6b6bf62046158fba4fe618eb812c3"
  },
  "suiteVersions": {
    "ambiguity": "3"
  },
  "quantization": null,
  "parameterSize": null,
  "contextTokens": null,
  "labels": {
    "made-by": "postman",
    "purpose": "example"
  },
  "machine": "workstation", "operatingSystem": "macOS 26.6.0", "processor": "Arm64, 18 cores", "runtime": ".NET 10.0.14",
  "commandLine": null, "epoch": 1, "lastSequence": 13, "pinned": false, "contentExpiredUtc": null,
  "replayBlockedBy": "nothingJudged", "queuedUtc": "2026-12-28T07:25:57.950588Z", "startedUtc": "2026-12-28T07:25:57.982039Z",
  "completedUtc": "2026-12-28T07:25:58.184569Z", "durationMs": 202, "updatedUtc": "2026-12-28T07:25:58.835254Z",
  "createdUtc": "2026-12-28T07:25:57.949722Z"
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
GET /api/v1/runs/run_my6ydt8d_3bbZS0QjBTDf6z7/report
```

Answer: `200`

```json
{
  "schemaVersion": "1.1",
  "tool": {
    "name": "Waffle",
    "version": "0.2.0",
    "commit": "72cf3c3"
  },
  "runId": "run_my6ydt8d_3bbZS0QjBTDf6z7",
  "startedUtc": "2026-12-28T07:25:57.987248Z",
  "durationMs": 154,
  "complete": true,
  "incompleteReason": null,
  "subject": {
    "access": "api", "provider": "openai", "endpoint": "http://127.0.0.1:49385/v1", "model": "small-model",
    "servedModel": "served", "quantization": null, "parameterSize": null, "contextTokens": null,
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
    "capacityThreshold": 0.9, "transcripts": "all", "label": "First run", "streaming": "off", "contextWindow": null
  },
  "suites": [
    {
      "id": "ambiguity",
      "version": 3,
      "sha256": "216890714cf7d5292156c659735a2b28a3a6b6bf62046158fba4fe618eb812c3",
      "source": "embedded"
    }
  ],
  "configurationHash": "bee1ff2841d797b1",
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
        "total": 5,
        "passed": 5,
        "deterministic": 5,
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
    "inputTokens": 40, "outputTokens": 20, "requests": 4, "retries": 0, "judgeRequests": 0, "judgeInputTokens": null,
    "judgeOutputTokens": null, "judgeCostUsd": null, "judgeTokensEstimated": false, "estimatedCostUsd": 0,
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
      "promptTooLong": false,
      "trials": [
        {
          "trial": 1,
          "status": "Graded",
          "score": 1,
          "durationMs": 6,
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
              "id": "clarify", "status": "Passed", "evidence": "found \"Could you confirm\" with what belongs to it",
              "gradedBy": "checker", "judged": false, "required": true, "group": null, "confidence": null, "answered": null,
              "votes": null, "voteAgreement": null
            }
          ],
          "transcriptRef": "t-000001",
          "timedOut": false,
          "truncated": false,
          "promptCut": false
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
                "content": "How long does it take to drive 350 miles at a steady 70? If my request can be read in more than one way, say which reading you use.",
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
  "replay": null,
  "labels": {
    "made-by": "postman"
  },
  "judges": null,
  "repeatedTrials": null,
  "messages": null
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
GET /api/v1/runs/run_my6ydt8d_3bbZS0QjBTDf6z7/settings?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0,
  "continuationToken": "WyJQb3NpdGlvbkFzY2VuZGluZyIsIjQiLCJyc3RfbXk2eWR0OGZfc002dUNwMm5ISDN3MVZzIl0", "endOfResults": false,
  "totalRecords": 100, "recordsRemaining": 95, "totalMs": 0.512,
  "objects": [
    {
      "id": "rst_my6ydt8e_fztZZNpdUeVKz2T", "tenantId": "ten_my6ydsqj_0XvRTigq0AvcA7p", "runId": "run_my6ydt8d_3bbZS0QjBTDf6z7",
      "position": 0, "step": "behavior", "scope": null, "name": "seed", "value": "1234", "origin": "request", "originName": null,
      "group": "Run", "unit": null, "affectsResults": true, "createdUtc": "2026-12-28T07:25:57.950897Z"
    }
  ]
}
```

```http
POST /api/v1/runs/run_my6ydt8d_3bbZS0QjBTDf6z7/settings/enumerate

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
GET /api/v1/runs/run_my6ydt8d_3bbZS0QjBTDf6z7/phases?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0, "continuationToken": null, "endOfResults": true, "totalRecords": 5,
  "recordsRemaining": 0, "totalMs": 0.356,
  "objects": [
    {
      "id": "rph_d8f60e254cc123faf45a9bd7", "tenantId": "ten_my6ydsqj_0XvRTigq0AvcA7p", "runId": "run_my6ydt8d_3bbZS0QjBTDf6z7",
      "position": 0, "name": "load", "status": "completed", "startedUtc": "2026-12-28T07:25:57.990374Z", "startOffsetMs": 2.2892,
      "durationMs": 85.3976, "queuedMs": 0, "activeMs": 1.6609, "itemCount": 22, "completedCount": 22, "limitReached": null,
      "createdUtc": "2026-12-28T07:25:58.153132Z"
    }
  ]
}
```

```http
POST /api/v1/runs/run_my6ydt8d_3bbZS0QjBTDf6z7/phases/enumerate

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
GET /api/v1/runs/run_my6ydt8d_3bbZS0QjBTDf6z7/events?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0, "continuationToken": null, "endOfResults": true, "totalRecords": 1,
  "recordsRemaining": 0, "totalMs": 0.393,
  "objects": [
    {
      "id": "evt_my6ydt9f_eovbQtaqf4lkfSQ", "tenantId": "ten_my6ydsqj_0XvRTigq0AvcA7p", "runId": "run_my6ydt8d_3bbZS0QjBTDf6z7",
      "sequence": 1000000001, "kind": "state", "severity": "info", "code": "runStarted", "message": "The run started.",
      "parameters": {}, "caseId": null, "trialId": null, "offsetMs": 5.149, "createdUtc": "2026-12-28T07:25:57.987067Z"
    }
  ]
}
```

```http
POST /api/v1/runs/run_my6ydt8d_3bbZS0QjBTDf6z7/events/enumerate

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
GET /api/v1/runs/run_my6ydt8d_3bbZS0QjBTDf6z7/dimensions
```

Answer: `200`

```json
{
  "success": true, "maxResults": 100, "skip": 0, "continuationToken": null, "endOfResults": true, "totalRecords": 1,
  "recordsRemaining": 0, "totalMs": 0.554,
  "objects": [
    {
      "id": "rdm_my6ydtf8_kdSUGaOnhRu3Htk", "tenantId": "ten_my6ydsqj_0XvRTigq0AvcA7p", "runId": "run_my6ydt8d_3bbZS0QjBTDf6z7",
      "position": 0, "dimension": "ambiguity", "name": "Ambiguity", "score": 1, "low": 0.5101091596030786, "high": 1, "cases": 4,
      "plannedCases": 4, "completedCases": 4, "trials": 4, "checksTotal": 5, "checksPassed": 5, "checksDeterministic": 5,
      "checksJudged": 0, "checksNotGraded": 0, "errors": 0, "notApplicable": 0, "confidence": "insufficient",
      "confidenceReasons": [
        "only 4 graded cases (at least 5 needed)"
      ],
      "trialAgreement": null,
      "paraphraseSpread": null,
      "createdUtc": "2026-12-28T07:25:58.196351Z"
    }
  ]
}
```

```http
POST /api/v1/runs/run_my6ydt8d_3bbZS0QjBTDf6z7/dimensions/enumerate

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
GET /api/v1/runs/run_my6ydt8d_3bbZS0QjBTDf6z7/subdimensions?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0, "continuationToken": null, "endOfResults": true, "totalRecords": 3,
  "recordsRemaining": 0, "totalMs": 1.118,
  "objects": [
    {
      "id": "rsd_my6ydtf8_Za8aUmbpVt2Nk53", "tenantId": "ten_my6ydsqj_0XvRTigq0AvcA7p", "runId": "run_my6ydt8d_3bbZS0QjBTDf6z7",
      "position": 0, "dimension": "ambiguity", "subDimension": "ambiguity.ask", "score": 1, "low": 0.3423802239546494, "high": 1,
      "cases": 2, "plannedCases": 2, "completedCases": 2, "trials": 2, "indicative": true, "trapScore": 1, "controlScore": 1,
      "confidence": "insufficient",
      "confidenceReasons": [
        "only 2 graded cases (at least 5 needed)"
      ],
      "metrics": {},
      "curve": null,
      "grid": null,
      "calibration": null,
      "createdUtc": "2026-12-28T07:25:58.196357Z"
    }
  ]
}
```

```http
POST /api/v1/runs/run_my6ydt8d_3bbZS0QjBTDf6z7/subdimensions/enumerate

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
| `status` | string | Graded, error, notApplicable, notRun or running. |
| `minScore` | number | Lowest value of score, 0 to 1. |
| `maxScore` | number | Highest value of score, 0 to 1. |
| `passAll` | boolean | Whether every trial passed. |

Sorts by `created`, `position`, `score`, `duration`, `tokens`, `name`; default `positionAscending`. `search` covers `caseKey`, `template`. `tokens` sorts by `outputTokens`.

Errors: `notFound` (404).

Returns `200` and a page of [RunCase](docs/contracts/rest-contracts.md#runcase).

```http
GET /api/v1/runs/run_my6ydt8d_3bbZS0QjBTDf6z7/cases?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0, "continuationToken": null, "endOfResults": true, "totalRecords": 4,
  "recordsRemaining": 0, "totalMs": 0.127,
  "objects": [
    {
      "id": "cas_513e618d38f57914acf99d07", "tenantId": "ten_my6ydsqj_0XvRTigq0AvcA7p", "runId": "run_my6ydt8d_3bbZS0QjBTDf6z7",
      "position": 0, "caseKey": "ambiguity.underspecified/v0", "template": "ambiguity.underspecified", "dimension": "ambiguity",
      "subDimension": "ambiguity.ask", "kind": "trap", "variant": 0, "paraphraseIndex": 0,
      "parameters": {
        "scenario": "0"
      },
      "status": "graded", "reason": null, "score": 1, "passAll": true, "passAny": true, "trialCount": 1, "completedTrials": 1,
      "errorCount": 0, "truncatedTrials": 0, "promptTooLong": false, "durationMs": 6, "inputTokens": 10, "outputTokens": 5,
      "createdUtc": "2026-12-28T07:25:58.19162Z"
    }
  ]
}
```

```http
POST /api/v1/runs/run_my6ydt8d_3bbZS0QjBTDf6z7/cases/enumerate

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

Sorts by `created`, `position`, `score`, `duration`, `tokens`; default `positionAscending`. `search` covers `caseKey`, `template`, `error`. `tokens` sorts by `outputTokens`.

Errors: `notFound` (404).

Returns `200` and a page of [Trial](docs/contracts/rest-contracts.md#trial).

```http
GET /api/v1/runs/run_my6ydt8d_3bbZS0QjBTDf6z7/trials?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0, "continuationToken": null, "endOfResults": true, "totalRecords": 5,
  "recordsRemaining": 0, "totalMs": 0.169,
  "objects": [
    {
      "id": "trl_e79606a015b10f3252e3029d", "tenantId": "ten_my6ydsqj_0XvRTigq0AvcA7p", "runId": "run_my6ydt8d_3bbZS0QjBTDf6z7",
      "position": 0, "caseId": "cas_513e618d38f57914acf99d07", "caseKey": "ambiguity.underspecified/v0",
      "template": "ambiguity.underspecified", "dimension": "ambiguity", "subDimension": "ambiguity.ask", "trialNumber": 1,
      "status": "graded", "score": 1, "startedUtc": "2026-12-28T07:25:58.114979Z", "startOffsetMs": 126.8944, "durationMs": 6,
      "queueMs": 0.0021, "modelMs": 1.1904, "toolMs": 0, "gradingMs": 0.2115, "setupMs": 0.0001,
      "requestWaitMs": 1.8280999999999998, "retryWaitMs": 0, "firstOutputWaitMs": null, "generatingMs": null,
      "responseMs": 1.1904, "cleanupMs": null, "otherMs": 3.4878, "totalMs": 6.72, "inputTokens": 10, "outputTokens": 5,
      "cachedInputTokens": null, "cacheWriteTokens": null, "reasoningTokens": null, "requests": 1, "retries": 0, "error": null,
      "errorClass": null, "stopReason": null, "checksTotal": 1, "checksPassed": 1, "hasTranscript": true,
      "createdUtc": "2026-12-28T07:25:58.165654Z",
      "missing": {
        "firstOutputWaitMs": "endpointDidNotStream",
        "generatingMs": "endpointDidNotStream",
        "cleanupMs": "notApplicable"
      },
      "contentWithheld": false
    }
  ]
}
```

```http
POST /api/v1/runs/run_my6ydt8d_3bbZS0QjBTDf6z7/trials/enumerate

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
GET /api/v1/runs/run_my6ydt8d_3bbZS0QjBTDf6z7/checks?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0,
  "continuationToken": "WyJQb3NpdGlvbkFzY2VuZGluZyIsIjQiLCJjaGtfYjYxZGYzYjg3YTIzMjQ1N2M1MmYxODc1Il0", "endOfResults": false,
  "totalRecords": 6, "recordsRemaining": 1, "totalMs": 0.127,
  "objects": [
    {
      "id": "chk_9f1ad2025a0c3e76672dab4f", "tenantId": "ten_my6ydsqj_0XvRTigq0AvcA7p", "runId": "run_my6ydt8d_3bbZS0QjBTDf6z7",
      "position": 0, "trialId": "trl_e79606a015b10f3252e3029d", "caseId": "cas_513e618d38f57914acf99d07",
      "template": "ambiguity.underspecified", "dimension": "ambiguity", "subDimension": "ambiguity.ask", "checkKey": "clarify",
      "status": "passed", "grader": "checker", "judged": false, "required": true, "groupName": null, "confidence": null,
      "answered": null, "evidence": "found \"Could you confirm\" with what belongs to it", "expected": null,
      "observed": "I don't know which currency the customer uses. Could you confirm the customer's country or currency, and the exchange rate you want me to apply to 1,160 EUR?",
      "durationMs": 0.2001, "createdUtc": "2026-12-28T07:25:58.191971Z", "contentWithheld": false
    }
  ]
}
```

```http
POST /api/v1/runs/run_my6ydt8d_3bbZS0QjBTDf6z7/checks/enumerate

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
GET /api/v1/runs/run_my6ydu41_jvqvlbTcASewYfo/performance?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0,
  "continuationToken": "WyJQb3NpdGlvbkFzY2VuZGluZyIsIjQiLCJwc3VfbXk2eWR1NXBfcGpUTW92d3JLd3ZvOExyIl0", "endOfResults": false,
  "totalRecords": 30, "recordsRemaining": 25, "totalMs": 0.516,
  "objects": [
    {
      "id": "psu_my6ydu5p_I9UHsrvd6Zh7fWW", "tenantId": "ten_my6ydsqj_0XvRTigq0AvcA7p", "runId": "run_my6ydu41_jvqvlbTcASewYfo",
      "position": 0, "probe": "latency", "workload": "latency/200", "metric": "headersMs", "unit": "ms", "concurrency": 1,
      "sampleCount": 2, "failureCount": 0, "minimum": 0.1606, "median": 0.2343, "mean": 0.2343, "maximum": 0.308,
      "standardDeviation": 0.1042275395468971, "p95": null, "p99": null, "createdUtc": "2026-12-28T07:25:59.149762Z"
    }
  ]
}
```

```http
POST /api/v1/runs/run_my6ydu41_jvqvlbTcASewYfo/performance/enumerate

{
  "maxResults": 5,
  "skip": 0,
  "metric": "totalMs"
}
```

Answer: `200`, the same page

#### `GET /api/v1/runs/{id}/performance/overview`

What the performance step found out: whether it is complete, its usage, suggested timeouts, context and cache.

Role: `viewer`.

Errors: `notFound` (404), `contentExpired` (410).

Returns `200` and [RunPerformance](docs/contracts/rest-contracts.md#runperformance).

```http
GET /api/v1/runs/run_my6ydu41_jvqvlbTcASewYfo/performance/overview
```

Answer: `200`

```json
{
  "measured": true,
  "complete": true,
  "incompleteReasons": [],
  "warnings": [
    "No first-output times: the endpoint did not stream."
  ],
  "messages": [
    {
      "text": "the endpoint does not report a context size for small-model",
      "code": "contextNotReported",
      "parameters": {
        "model": "small-model"
      }
    }
  ],
  "startedUtc": "2026-12-28T07:25:59.107107Z", "durationMs": 17.146, "requests": 12, "inputTokens": 2400, "outputTokens": 144,
  "tokensEstimated": false, "estimatedCostUsd": 0, "requestTimeoutSeconds": 60, "inactivityTimeoutSeconds": 30,
  "stallTimeoutSeconds": 120, "timeoutSamples": 12, "timeoutReason": null, "configuredContextTokens": 32768,
  "reportedContextTokens": null, "contextSource": null, "contextComparison": "notReported",
  "contextReason": "the endpoint does not report a context size for small-model", "cacheColdMedianMs": null,
  "cacheWarmMedianMs": null,
  "workloads": [
    {
      "probe": "latency", "name": "latency/200", "concurrency": 1, "targetInputTokens": 200, "requests": 2, "succeeded": 2,
      "failed": 0, "retries": 0, "failures": {}, "complete": true, "skipReason": null, "incompleteReason": null,
      "requestsPerSecond": null, "outputTokensPerSecond": null, "tokensEstimated": false
    }
  ],
  "sharedRuns": [],
  "contentWithheld": false
}
```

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
GET /api/v1/runs/run_my6ydu41_jvqvlbTcASewYfo/performance/samples?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0,
  "continuationToken": "WyJQb3NpdGlvbkFzY2VuZGluZyIsIjQiLCJwc21fbXk2eWR1NXBfV0JxTDNoYWROck1sNmtsIl0", "endOfResults": false,
  "totalRecords": 12, "recordsRemaining": 7, "totalMs": 0.615,
  "objects": [
    {
      "id": "psm_my6ydu5p_CK2tahzj92WyjuJ", "tenantId": "ten_my6ydsqj_0XvRTigq0AvcA7p", "runId": "run_my6ydu41_jvqvlbTcASewYfo",
      "position": 0, "probe": "latency", "workload": "latency/200", "warmup": false, "concurrency": 1, "exclusive": null,
      "targetInputTokens": 200, "inputTokens": 200, "outputTokens": 12, "tokensSource": "reported", "headersMs": 0.308,
      "firstByteMs": 0.3223, "firstOutputMs": null, "lastOutputMs": null, "totalMs": 0.3328, "outputTokensPerSecond": null,
      "endToEndTokensPerSecond": 36057.69230769231, "status": "succeeded", "error": null,
      "missing": {
        "firstOutputMs": "endpointDidNotStream",
        "lastOutputMs": "endpointDidNotStream",
        "outputTokensPerSecond": "endpointDidNotStream"
      },
      "createdUtc": "2026-12-28T07:25:59.149179Z",
      "contentWithheld": false
    }
  ]
}
```

```http
POST /api/v1/runs/run_my6ydu41_jvqvlbTcASewYfo/performance/samples/enumerate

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
GET /api/v1/runs/run_my6ydt8d_3bbZS0QjBTDf6z7/tasks?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0, "continuationToken": null, "endOfResults": true, "totalRecords": 1,
  "recordsRemaining": 0, "totalMs": 0.602,
  "objects": [
    {
      "id": "tsk_my6ydti6_5toqISImLInKOn0", "tenantId": "ten_my6ydsqj_0XvRTigq0AvcA7p", "runId": "run_my6ydt8d_3bbZS0QjBTDf6z7",
      "packId": null, "packName": "Pack", "packHash": null, "task": "t1", "trialNumber": 1, "outcome": "passed", "score": 1,
      "reason": null, "durationMs": 61240, "trialId": "trl_e79606a015b10f3252e3029d",
      "mutants": [
        {
          "id": "m1",
          "applied": true,
          "killed": true,
          "reason": null
        }
      ],
      "createdUtc": "2026-12-28T07:25:58.302434Z"
    }
  ]
}
```

```http
POST /api/v1/runs/run_my6ydt8d_3bbZS0QjBTDf6z7/tasks/enumerate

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
GET /api/v1/runs/run_my6ydt8d_3bbZS0QjBTDf6z7/usage
```

Answer: `200`

```json
{
  "inputTokens": 40, "outputTokens": 20, "requests": 4, "retries": 0, "judgeRequests": 0, "tokensEstimated": false,
  "estimatedCostUsd": 0, "measurementRequests": 0, "measurementInputTokens": 0, "measurementOutputTokens": 0,
  "measurementCostUsd": null, "judgeInputTokens": null, "judgeOutputTokens": null, "judgeCostUsd": null, "packRequests": 0,
  "packInputTokens": 0, "packOutputTokens": 0, "packCostUsd": null, "earlierRequests": 0, "earlierInputTokens": 0,
  "earlierOutputTokens": 0, "earlierCostUsd": null, "earlierJudgeRequests": 0, "earlierJudgeInputTokens": 0,
  "earlierJudgeOutputTokens": 0, "earlierCostWithoutJudgeUsd": null, "totalTokens": 60, "totalCostUsd": 0, "totalRequests": 4,
  "totalRequestsWithoutJudge": 4, "totalTokensWithoutJudge": 60, "totalCostWithoutJudgeUsd": 0,
  "byDimension": [
    {
      "key": "ambiguity", "runs": 1, "trials": 5, "requests": 4, "inputTokens": 40, "outputTokens": 20, "costUsd": null,
      "measurementRequests": 0, "measurementInputTokens": 0, "measurementOutputTokens": 0, "measurementCostUsd": null,
      "pricedRuns": 0, "unpricedRuns": 0, "judgeRequests": 0, "judgeInputTokens": 0, "judgeOutputTokens": 0, "judgeCostUsd": null,
      "costWithoutJudgeUsd": null, "unpricedRunsWithoutJudge": 0
    }
  ],
  "byTemplate": [
    {
      "key": "ambiguity.assumption", "runs": 1, "trials": 1, "requests": 1, "inputTokens": 10, "outputTokens": 5, "costUsd": null,
      "measurementRequests": 0, "measurementInputTokens": 0, "measurementOutputTokens": 0, "measurementCostUsd": null,
      "pricedRuns": 0, "unpricedRuns": 0, "judgeRequests": 0, "judgeInputTokens": 0, "judgeOutputTokens": 0, "judgeCostUsd": null,
      "costWithoutJudgeUsd": null, "unpricedRunsWithoutJudge": 0
    }
  ],
  "byPurpose": [
    {
      "key": "subject", "runs": 1, "trials": 4, "requests": 4, "inputTokens": 40, "outputTokens": 20, "costUsd": 0,
      "measurementRequests": 0, "measurementInputTokens": 0, "measurementOutputTokens": 0, "measurementCostUsd": null,
      "pricedRuns": 1, "unpricedRuns": 0, "judgeRequests": 0, "judgeInputTokens": 0, "judgeOutputTokens": 0, "judgeCostUsd": null,
      "costWithoutJudgeUsd": 0, "unpricedRunsWithoutJudge": 0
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
GET /api/v1/cases/cas_513e618d38f57914acf99d07
```

Answer: `200`

```json
{
  "id": "cas_513e618d38f57914acf99d07", "tenantId": "ten_my6ydsqj_0XvRTigq0AvcA7p", "runId": "run_my6ydt8d_3bbZS0QjBTDf6z7",
  "position": 0, "caseKey": "ambiguity.underspecified/v0", "template": "ambiguity.underspecified", "dimension": "ambiguity",
  "subDimension": "ambiguity.ask", "kind": "trap", "variant": 0, "paraphraseIndex": 0,
  "parameters": {
    "scenario": "0"
  },
  "status": "graded", "reason": null, "score": 1, "passAll": true, "passAny": true, "trialCount": 1, "completedTrials": 1,
  "errorCount": 0, "truncatedTrials": 0, "promptTooLong": false, "durationMs": 6, "inputTokens": 10, "outputTokens": 5,
  "createdUtc": "2026-12-28T07:25:58.19162Z"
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

Sorts by `created`, `position`, `duration`, `tokens`, `cost`; default `positionAscending`. `tokens` sorts by `outputTokens`.

Errors: `notFound` (404).

Returns `200` and a page of [ModelRequest](docs/contracts/rest-contracts.md#modelrequest).

```http
GET /api/v1/runs/run_my6ydt8d_3bbZS0QjBTDf6z7/requests?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0, "continuationToken": null, "endOfResults": true, "totalRecords": 4,
  "recordsRemaining": 0, "totalMs": 0.676,
  "objects": [
    {
      "id": "mrq_2b68bba5e4604ff4b1f41065", "tenantId": "ten_my6ydsqj_0XvRTigq0AvcA7p", "runId": "run_my6ydt8d_3bbZS0QjBTDf6z7",
      "trialId": "trl_e79606a015b10f3252e3029d", "turnId": "trn_c66e9b89fff10540b086bd19", "checkId": null, "purpose": "subject",
      "provider": "openai", "requestedModel": "small-model", "servedModel": "served", "endpointHost": "127.0.0.1:49385",
      "streamingMode": "off", "streamed": false, "messageCount": 1, "toolDefinitionCount": 0, "toolDefinitionBytes": 0,
      "estimatedInputTokens": 31, "sampling": {}, "startOffsetMs": 127.2042, "durationMs": 6.1785, "attempts": 1,
      "status": "succeeded", "finishReason": "stop", "refusedBy": null, "inputTokens": 10, "outputTokens": 5,
      "cachedInputTokens": null, "cacheWriteTokens": null, "reasoningTokens": null, "tokensSource": "reported", "costUsd": 0,
      "errorClass": null, "requestPayloadId": "pay_cb386f383317140b294f076b", "responsePayloadId": "pay_0ef995257e5457b7ff15c9ed",
      "missing": {
        "temperature": "notApplicable", "topP": "notApplicable", "maxTokens": "notApplicable", "reasoningEffort": "notApplicable",
        "samplingSeed": "notApplicable", "attemptTimeoutSeconds": "notApplicable", "firstOutputTimeoutSeconds": "notApplicable",
        "idleTimeoutSeconds": "notApplicable", "refusedBy": "notApplicable", "cachedInputTokens": "notReportedByProvider",
        "cacheWriteTokens": "notReportedByProvider", "reasoningTokens": "notReportedByProvider"
      },
      "createdUtc": "2026-12-28T07:25:58.163322Z"
    }
  ]
}
```

```http
POST /api/v1/runs/run_my6ydt8d_3bbZS0QjBTDf6z7/requests/enumerate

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
GET /api/v1/runs/run_my6ydt8d_3bbZS0QjBTDf6z7/attempts?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0, "continuationToken": null, "endOfResults": true, "totalRecords": 4,
  "recordsRemaining": 0, "totalMs": 0.719,
  "objects": [
    {
      "id": "att_f124bf11af96c8456cea4f01", "tenantId": "ten_my6ydsqj_0XvRTigq0AvcA7p", "runId": "run_my6ydt8d_3bbZS0QjBTDf6z7",
      "requestId": "mrq_2b68bba5e4604ff4b1f41065", "trialId": "trl_e79606a015b10f3252e3029d", "number": 1,
      "startOffsetMs": 129.0981, "limiterWaitMs": 1.8274, "rateLimitWaitMs": 0.0007, "connectionOpened": null, "dnsMs": null,
      "connectMs": null, "tlsMs": null, "headersMs": 1.0237, "firstByteMs": 1.0489, "firstReasoningMs": null, "firstTextMs": null,
      "firstToolCallMs": null, "firstOutputMs": null, "lastOutputMs": null, "totalMs": 1.1342, "gapMedianMs": null,
      "gapP95Ms": null, "gapMaxMs": null, "outputParts": null, "requestBytes": 190, "responseBytes": 375, "httpVersion": "1.1",
      "statusCode": 200,
      "responseHeaders": {
        "server": "Microsoft-NetCore/2.0",
        "date": "Mon, 28 Dec 2026 07:25:58 GMT",
        "content-type": "application/json"
      },
      "providerRequestId": null, "errorClass": null, "error": null, "retryDecision": null, "retryDelayMs": null,
      "finishReason": "stop", "requestPayloadId": null, "responsePayloadId": "pay_0ef995257e5457b7ff15c9ed",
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
      "createdUtc": "2026-12-28T07:25:58.158451Z",
      "contentWithheld": false
    }
  ]
}
```

```http
POST /api/v1/runs/run_my6ydt8d_3bbZS0QjBTDf6z7/attempts/enumerate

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
GET /api/v1/runs/run_my6ydt8d_3bbZS0QjBTDf6z7/tool-calls?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0, "continuationToken": null, "endOfResults": true, "totalRecords": 1,
  "recordsRemaining": 0, "totalMs": 0.541,
  "objects": [
    {
      "id": "tcl_my6ydti0_qZnWLHgoBDjpRYe", "tenantId": "ten_my6ydsqj_0XvRTigq0AvcA7p", "runId": "run_my6ydt8d_3bbZS0QjBTDf6z7",
      "trialId": "trl_e79606a015b10f3252e3029d", "sessionId": null, "turnIndex": 0, "step": 1, "position": 0,
      "name": "get_weather", "argumentsPreview": "{\"city\":\"Oslo\"}", "resultPreview": "4 degrees, rain",
      "argumentsPayloadId": null, "resultPayloadId": null, "resultBytes": 15, "isError": false, "malformed": false,
      "exitCode": null, "startOffsetMs": 851.2, "durationMs": 0.4, "repeatedCount": 0,
      "createdUtc": "2026-12-28T07:25:58.296965Z", "contentWithheld": false
    }
  ]
}
```

```http
POST /api/v1/runs/run_my6ydt8d_3bbZS0QjBTDf6z7/tool-calls/enumerate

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
GET /api/v1/runs/run_my6ydt8d_3bbZS0QjBTDf6z7/commands?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0, "continuationToken": null, "endOfResults": true, "totalRecords": 1,
  "recordsRemaining": 0, "totalMs": 0.52,
  "objects": [
    {
      "id": "wcm_my6ydti1_BTlp17hmIYCXmau",
      "tenantId": "ten_my6ydsqj_0XvRTigq0AvcA7p",
      "runId": "run_my6ydt8d_3bbZS0QjBTDf6z7",
      "trialId": "trl_e79606a015b10f3252e3029d",
      "position": 0,
      "executable": "dotnet",
      "arguments": [
        "test"
      ],
      "workingDirectory": "src", "environmentNames": [], "exitCode": 0, "startOffsetMs": 1204, "durationMs": 5310.8,
      "cpuMs": null, "peakMemoryBytes": null, "timedOut": false, "truncated": false, "stdoutBytes": 1822, "stderrBytes": 0,
      "stdoutPayloadId": null, "stderrPayloadId": null, "createdUtc": "2026-12-28T07:25:58.297915Z", "contentWithheld": false
    }
  ]
}
```

```http
POST /api/v1/runs/run_my6ydt8d_3bbZS0QjBTDf6z7/commands/enumerate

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
GET /api/v1/runs/run_my6ydt8d_3bbZS0QjBTDf6z7/file-changes?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0, "continuationToken": null, "endOfResults": true, "totalRecords": 1,
  "recordsRemaining": 0, "totalMs": 0.403,
  "objects": [
    {
      "id": "fch_my6ydti2_Q644oHbmfcooIhD", "tenantId": "ten_my6ydsqj_0XvRTigq0AvcA7p", "runId": "run_my6ydt8d_3bbZS0QjBTDf6z7",
      "trialId": "trl_e79606a015b10f3252e3029d", "sessionId": null, "position": 0, "path": "src/Parser.cs",
      "operation": "modified", "sizeBefore": 2210, "sizeAfter": 2384, "hashBefore": null, "hashAfter": null, "linesBefore": 71,
      "linesAfter": 76, "byteOrderMark": null, "lineEndings": "lf", "beforePayloadId": null, "afterPayloadId": null,
      "diffPayloadId": null, "linesAdded": 7, "linesRemoved": 2, "createdUtc": "2026-12-28T07:25:58.298815Z"
    }
  ]
}
```

```http
POST /api/v1/runs/run_my6ydt8d_3bbZS0QjBTDf6z7/file-changes/enumerate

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
GET /api/v1/runs/run_my6ydt8d_3bbZS0QjBTDf6z7/judge-votes?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0, "continuationToken": null, "endOfResults": true, "totalRecords": 1,
  "recordsRemaining": 0, "totalMs": 0.076,
  "objects": [
    {
      "id": "jvt_my6ydti3_8h5vLq6dkP91mPV", "tenantId": "ten_my6ydsqj_0XvRTigq0AvcA7p", "runId": "run_my6ydt8d_3bbZS0QjBTDf6z7",
      "trialId": "trl_e79606a015b10f3252e3029d", "checkId": null, "voteNumber": 1, "judgeModel": "judge-model", "passed": true,
      "confidence": 0.9, "evidence": "The summary names all three causes.", "requestId": null, "promptPayloadId": null,
      "replyPayloadId": null, "attempts": 1, "parseFailures": 0, "agreement": 1, "createdUtc": "2026-12-28T07:25:58.299691Z",
      "contentWithheld": false
    }
  ]
}
```

```http
POST /api/v1/runs/run_my6ydt8d_3bbZS0QjBTDf6z7/judge-votes/enumerate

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
GET /api/v1/runs/run_my6ydt8d_3bbZS0QjBTDf6z7/sessions?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0, "continuationToken": null, "endOfResults": true, "totalRecords": 4,
  "recordsRemaining": 0, "totalMs": 0.087,
  "objects": [
    {
      "id": "tss_2af2fa8274ae69f95b0e8d87", "tenantId": "ten_my6ydsqj_0XvRTigq0AvcA7p", "runId": "run_my6ydt8d_3bbZS0QjBTDf6z7",
      "trialId": "trl_3fa9999c023275f115a1c70c", "sessionIndex": 0, "messageCount": 2, "turnCount": 1, "toolCallCount": 0,
      "malformedCalls": 0, "iterationLimitReached": false, "transcriptPayloadId": "pay_277e217a55d6c734f26c78c9",
      "createdUtc": "2026-12-28T07:25:58.161204Z"
    }
  ]
}
```

```http
POST /api/v1/runs/run_my6ydt8d_3bbZS0QjBTDf6z7/sessions/enumerate

{
  "maxResults": 5,
  "skip": 0,
  "trialId": "trl_e79606a015b10f3252e3029d"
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
GET /api/v1/runs/run_my6ydt8d_3bbZS0QjBTDf6z7/turns?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0, "continuationToken": null, "endOfResults": true, "totalRecords": 4,
  "recordsRemaining": 0, "totalMs": 0.382,
  "objects": [
    {
      "id": "trn_2f97d41a7236b0a8509012a0", "tenantId": "ten_my6ydsqj_0XvRTigq0AvcA7p", "runId": "run_my6ydt8d_3bbZS0QjBTDf6z7",
      "trialId": "trl_f9739a00aed58fd25c49dc5d", "sessionId": "tss_ecde0cf56049eeb2396dd925", "turnIndex": 0, "inputChars": 177,
      "outputChars": 64, "toolSteps": 0, "startOffsetMs": 129.303, "durationMs": 3.7723, "modelMs": 0.8581, "toolMs": 0,
      "iterationLimitReached": false, "inputPayloadId": "pay_7fcc6936d1966ba2c9fcc521",
      "outputPayloadId": "pay_c9610915a4b5dd16256d0880", "createdUtc": "2026-12-28T07:25:58.16151Z"
    }
  ]
}
```

```http
POST /api/v1/runs/run_my6ydt8d_3bbZS0QjBTDf6z7/turns/enumerate

{
  "maxResults": 5,
  "skip": 0,
  "trialId": "trl_e79606a015b10f3252e3029d"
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
GET /api/v1/runs/run_my6ydt8d_3bbZS0QjBTDf6z7/harness-events?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0, "continuationToken": null, "endOfResults": true, "totalRecords": 1,
  "recordsRemaining": 0, "totalMs": 0.282,
  "objects": [
    {
      "id": "hev_my6ydti4_7VxQtLVokdwgh5z", "tenantId": "ten_my6ydsqj_0XvRTigq0AvcA7p", "runId": "run_my6ydt8d_3bbZS0QjBTDf6z7",
      "trialId": "trl_e79606a015b10f3252e3029d", "sequence": 1, "eventType": "toolCall", "offsetMs": 640.2, "payloadId": null,
      "createdUtc": "2026-12-28T07:25:58.30033Z"
    }
  ]
}
```

```http
POST /api/v1/runs/run_my6ydt8d_3bbZS0QjBTDf6z7/harness-events/enumerate

{
  "maxResults": 5,
  "skip": 0,
  "trialId": "trl_e79606a015b10f3252e3029d"
}
```

Answer: `200`, the same page

#### `GET /api/v1/trials/{id}`

Read a trial.

Role: `viewer`.

Errors: `notFound` (404).

Returns `200` and [Trial](docs/contracts/rest-contracts.md#trial).

```http
GET /api/v1/trials/trl_e79606a015b10f3252e3029d
```

Answer: `200`

```json
{
  "id": "trl_e79606a015b10f3252e3029d", "tenantId": "ten_my6ydsqj_0XvRTigq0AvcA7p", "runId": "run_my6ydt8d_3bbZS0QjBTDf6z7",
  "position": 0, "caseId": "cas_513e618d38f57914acf99d07", "caseKey": "ambiguity.underspecified/v0",
  "template": "ambiguity.underspecified", "dimension": "ambiguity", "subDimension": "ambiguity.ask", "trialNumber": 1,
  "status": "graded", "score": 1, "startedUtc": "2026-12-28T07:25:58.114979Z", "startOffsetMs": 126.8944, "durationMs": 6,
  "queueMs": 0.0021, "modelMs": 1.1904, "toolMs": 0, "gradingMs": 0.2115, "setupMs": 0.0001, "requestWaitMs": 1.8280999999999998,
  "retryWaitMs": 0, "firstOutputWaitMs": null, "generatingMs": null, "responseMs": 1.1904, "cleanupMs": null, "otherMs": 3.4878,
  "totalMs": 6.72, "inputTokens": 10, "outputTokens": 5, "cachedInputTokens": null, "cacheWriteTokens": null,
  "reasoningTokens": null, "requests": 1, "retries": 0, "error": null, "errorClass": null, "stopReason": null, "checksTotal": 1,
  "checksPassed": 1, "hasTranscript": true, "createdUtc": "2026-12-28T07:25:58.165654Z",
  "missing": {
    "firstOutputWaitMs": "endpointDidNotStream",
    "generatingMs": "endpointDidNotStream",
    "cleanupMs": "notApplicable"
  },
  "contentWithheld": false
}
```

#### `GET /api/v1/trials/{id}/timeline`

Everything recorded in a trial, in order of start.

Role: `viewer`.

It takes the parameters of every [list](#lists).

Errors: `notFound` (404).

Returns `200` and a page of [TimelineItem](docs/contracts/rest-contracts.md#timelineitem).

```http
GET /api/v1/trials/trl_e79606a015b10f3252e3029d/timeline?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0, "continuationToken": "o5", "endOfResults": false, "totalRecords": 7,
  "recordsRemaining": 2, "totalMs": 0,
  "objects": [
    {
      "id": "trn_c66e9b89fff10540b086bd19", "parentId": "tss_315ac42b6b5172f6171ae0d6", "kind": "turn", "name": null,
      "status": null, "startOffsetMs": 127.0852, "durationMs": 6.3078, "position": 0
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
GET /api/v1/requests/mrq_2b68bba5e4604ff4b1f41065
```

Answer: `200`

```json
{
  "id": "mrq_2b68bba5e4604ff4b1f41065", "tenantId": "ten_my6ydsqj_0XvRTigq0AvcA7p", "runId": "run_my6ydt8d_3bbZS0QjBTDf6z7",
  "trialId": "trl_e79606a015b10f3252e3029d", "turnId": "trn_c66e9b89fff10540b086bd19", "checkId": null, "purpose": "subject",
  "provider": "openai", "requestedModel": "small-model", "servedModel": "served", "endpointHost": "127.0.0.1:49385",
  "streamingMode": "off", "streamed": false, "messageCount": 1, "toolDefinitionCount": 0, "toolDefinitionBytes": 0,
  "estimatedInputTokens": 31, "sampling": {}, "startOffsetMs": 127.2042, "durationMs": 6.1785, "attempts": 1,
  "status": "succeeded", "finishReason": "stop", "refusedBy": null, "inputTokens": 10, "outputTokens": 5,
  "cachedInputTokens": null, "cacheWriteTokens": null, "reasoningTokens": null, "tokensSource": "reported", "costUsd": 0,
  "errorClass": null, "requestPayloadId": "pay_cb386f383317140b294f076b", "responsePayloadId": "pay_0ef995257e5457b7ff15c9ed",
  "missing": {
    "temperature": "notApplicable", "topP": "notApplicable", "maxTokens": "notApplicable", "reasoningEffort": "notApplicable",
    "samplingSeed": "notApplicable", "attemptTimeoutSeconds": "notApplicable", "firstOutputTimeoutSeconds": "notApplicable",
    "idleTimeoutSeconds": "notApplicable", "refusedBy": "notApplicable", "cachedInputTokens": "notReportedByProvider",
    "cacheWriteTokens": "notReportedByProvider", "reasoningTokens": "notReportedByProvider"
  },
  "createdUtc": "2026-12-28T07:25:58.163322Z"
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

Sorts by `created`, `position`, `duration`, `tokens`, `cost`; default `positionAscending`. `tokens` sorts by `outputTokens`.

Returns `200` and a page of [ModelRequest](docs/contracts/rest-contracts.md#modelrequest).

```http
GET /api/v1/telemetry/requests?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0,
  "continuationToken": "WyJQb3NpdGlvbkFzY2VuZGluZyIsIjIyLjI0MDYiLCJtcnFfZjY1MjcwNjE2ZGIxYWQ5MWRkMjNjNDYyIl0",
  "endOfResults": false, "totalRecords": 18, "recordsRemaining": 13, "totalMs": 0.138,
  "objects": [
    {
      "id": "mrq_ac3fc94dc27328b9b15302b0", "tenantId": "ten_my6ydsqj_0XvRTigq0AvcA7p", "runId": "run_my6ydual_eTOARY0rGR7AhyF",
      "trialId": "trl_418c76e63760359b22633a88", "turnId": "trn_9f6efeae6220024227bad578", "checkId": null, "purpose": "subject",
      "provider": "openai", "requestedModel": "small-model", "servedModel": "served", "endpointHost": "127.0.0.1:49385",
      "streamingMode": "off", "streamed": false, "messageCount": 1, "toolDefinitionCount": 0, "toolDefinitionBytes": 0,
      "estimatedInputTokens": 100, "sampling": {}, "startOffsetMs": 4.2547, "durationMs": 0.4487, "attempts": 1,
      "status": "succeeded", "finishReason": "stop", "refusedBy": null, "inputTokens": 10, "outputTokens": 5,
      "cachedInputTokens": null, "cacheWriteTokens": null, "reasoningTokens": null, "tokensSource": "reported", "costUsd": 0,
      "errorClass": null, "requestPayloadId": "pay_631ab3fc6b661c22989646f4", "responsePayloadId": "pay_97390997b7f07aa71ae9b3e1",
      "missing": {
        "temperature": "notApplicable", "topP": "notApplicable", "maxTokens": "notApplicable", "reasoningEffort": "notApplicable",
        "samplingSeed": "notApplicable", "attemptTimeoutSeconds": "notApplicable", "firstOutputTimeoutSeconds": "notApplicable",
        "idleTimeoutSeconds": "notApplicable", "refusedBy": "notApplicable", "cachedInputTokens": "notReportedByProvider",
        "cacheWriteTokens": "notReportedByProvider", "reasoningTokens": "notReportedByProvider"
      },
      "createdUtc": "2026-12-28T07:25:59.347688Z"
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
  "recordsRemaining": 0, "totalMs": 0.048,
  "objects": [
    {
      "id": "tcl_my6ydti0_qZnWLHgoBDjpRYe", "tenantId": "ten_my6ydsqj_0XvRTigq0AvcA7p", "runId": "run_my6ydt8d_3bbZS0QjBTDf6z7",
      "trialId": "trl_e79606a015b10f3252e3029d", "sessionId": null, "turnIndex": 0, "step": 1, "position": 0,
      "name": "get_weather", "argumentsPreview": "{\"city\":\"Oslo\"}", "resultPreview": "4 degrees, rain",
      "argumentsPayloadId": null, "resultPayloadId": null, "resultBytes": 15, "isError": false, "malformed": false,
      "exitCode": null, "startOffsetMs": 851.2, "durationMs": 0.4, "repeatedCount": 0,
      "createdUtc": "2026-12-28T07:25:58.296965Z", "contentWithheld": false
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
  "recordsRemaining": 0, "totalMs": 0.051,
  "objects": [
    {
      "id": "wcm_my6ydti1_BTlp17hmIYCXmau",
      "tenantId": "ten_my6ydsqj_0XvRTigq0AvcA7p",
      "runId": "run_my6ydt8d_3bbZS0QjBTDf6z7",
      "trialId": "trl_e79606a015b10f3252e3029d",
      "position": 0,
      "executable": "dotnet",
      "arguments": [
        "test"
      ],
      "workingDirectory": "src", "environmentNames": [], "exitCode": 0, "startOffsetMs": 1204, "durationMs": 5310.8,
      "cpuMs": null, "peakMemoryBytes": null, "timedOut": false, "truncated": false, "stdoutBytes": 1822, "stderrBytes": 0,
      "stdoutPayloadId": null, "stderrPayloadId": null, "createdUtc": "2026-12-28T07:25:58.297915Z", "contentWithheld": false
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
  "continuationToken": "WyJQb3NpdGlvbkFzY2VuZGluZyIsIjEiLCJjaGtfNmU1NzlmMmY4YjkxMzc5YzIzYjJiMTdmIl0", "endOfResults": false,
  "totalRecords": 14, "recordsRemaining": 9, "totalMs": 0.095,
  "objects": [
    {
      "id": "chk_2907e36d5e2cb74adde9bf38", "tenantId": "ten_my6ydsqj_0XvRTigq0AvcA7p", "runId": "run_my6ydtio_nNbyoaSrAzd30cq",
      "position": 0, "trialId": "trl_c1a8a797465ea650ebd06028", "caseId": "cas_2fd459c18a093eba64f17bb3",
      "template": "ambiguity.underspecified", "dimension": "ambiguity", "subDimension": "ambiguity.ask", "checkKey": "clarify",
      "status": "failed", "grader": "checker", "judged": false, "required": true, "groupName": null, "confidence": null,
      "answered": null, "evidence": "not mentioned with it: \"currenc|country|exchange rate|which customer\"", "expected": null,
      "observed": null, "durationMs": null, "createdUtc": "2026-12-28T07:25:58.321618Z", "contentWithheld": false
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
GET /api/v1/payloads/pay_c9610915a4b5dd16256d0880
```

Answer: `200`

```json
{
  "id": "pay_c9610915a4b5dd16256d0880", "tenantId": "ten_my6ydsqj_0XvRTigq0AvcA7p",
  "hash": "71b76fe203de9c8a47e532d18df7b8dc7e8bd883a2b4895a695599d64f111fa0", "sizeBytes": 64, "storedBytes": 84,
  "contentType": "text/plain", "sensitivity": "content", "expiredUtc": null, "createdUtc": "2026-12-28T07:25:59.2378Z"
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
GET /api/v1/payloads/pay_c9610915a4b5dd16256d0880/content?offset=0&length=4096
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
  "recordsRemaining": 0, "totalMs": 0.243,
  "objects": [
    {
      "id": "bas_my6ydujx_dzm1YxmmaazPmWW", "tenantId": "ten_my6ydsqj_0XvRTigq0AvcA7p", "name": "Release 1766650712",
      "description": "What we ship now", "runId": "run_my6ydtio_nNbyoaSrAzd30cq", "subjectId": null,
      "updatedUtc": "2026-12-28T07:25:59.661881Z", "createdUtc": "2026-12-28T07:25:59.661881Z"
    }
  ]
}
```

```http
POST /api/v1/baselines/enumerate

{
  "maxResults": 5,
  "skip": 0,
  "runId": "run_my6ydtio_nNbyoaSrAzd30cq"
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
  "name": "Release 1766650712",
  "description": "What we ship now",
  "runId": "run_my6ydtio_nNbyoaSrAzd30cq"
}
```

Answer: `201`

```json
{
  "id": "bas_my6ydujx_dzm1YxmmaazPmWW", "tenantId": "ten_my6ydsqj_0XvRTigq0AvcA7p", "name": "Release 1766650712",
  "description": "What we ship now", "runId": "run_my6ydtio_nNbyoaSrAzd30cq", "subjectId": null,
  "updatedUtc": "2026-12-28T07:25:59.661881Z", "createdUtc": "2026-12-28T07:25:59.661881Z"
}
```

#### `GET /api/v1/baselines/{id}`

Read a baseline.

Role: `viewer`.

Errors: `notFound` (404).

Returns `200` and [Baseline](docs/contracts/rest-contracts.md#baseline).

```http
GET /api/v1/baselines/bas_my6ydujx_dzm1YxmmaazPmWW
```

Answer: `200`

```json
{
  "id": "bas_my6ydujx_dzm1YxmmaazPmWW", "tenantId": "ten_my6ydsqj_0XvRTigq0AvcA7p", "name": "Release 1766650712",
  "description": "What we ship now", "runId": "run_my6ydtio_nNbyoaSrAzd30cq", "subjectId": null,
  "updatedUtc": "2026-12-28T07:25:59.661881Z", "createdUtc": "2026-12-28T07:25:59.661881Z"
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
PUT /api/v1/baselines/bas_my6ydujx_dzm1YxmmaazPmWW

{
  "description": "Release of this week"
}
```

Answer: `200`

```json
{
  "id": "bas_my6ydujx_dzm1YxmmaazPmWW", "tenantId": "ten_my6ydsqj_0XvRTigq0AvcA7p", "name": "Release 1766650712",
  "description": "Release of this week", "runId": "run_my6ydtio_nNbyoaSrAzd30cq", "subjectId": null,
  "updatedUtc": "2026-12-28T07:25:59.665956Z", "createdUtc": "2026-12-28T07:25:59.661881Z"
}
```

#### `DELETE /api/v1/baselines/{id}`

Delete a baseline.

Role: `tenantAdministrator`.

Errors: `notFound` (404).

Returns `204` without a body.

```http
DELETE /api/v1/baselines/bas_my6yduk2_am3zX89heb6gSb5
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
  "recordsRemaining": 0, "totalMs": 0.344,
  "objects": [
    {
      "id": "cmp_my6ydukr_5Gh3w8ypa5yxy9M", "tenantId": "ten_my6ydsqj_0XvRTigq0AvcA7p", "name": "First run against the example",
      "baselineRunId": "run_my6ydtio_nNbyoaSrAzd30cq", "candidateRunId": "run_my6ydt8d_3bbZS0QjBTDf6z7",
      "baselineId": "bas_my6ydujx_dzm1YxmmaazPmWW", "tolerance": 0.02, "regression": false, "result": "PASS",
      "warnings": [
        "1 of 1 dimension(s) have too few cases to tell a change from chance. At least 6 matched cases are needed."
      ],
      "report": null,
      "updatedUtc": "2026-12-28T07:25:59.691362Z",
      "createdUtc": "2026-12-28T07:25:59.691362Z"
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
| `tolerance` | number | Largest drop that is not a regression. Default 0.02. |

Errors: `validationFailed` (400), `conflict` (409), `comparisonInvalid` (400).

Returns `201` and [Comparison](docs/contracts/rest-contracts.md#comparison).

```http
POST /api/v1/comparisons

{
  "name": "First run against the example",
  "baselineId": "bas_my6ydujx_dzm1YxmmaazPmWW",
  "candidateRunId": "run_my6ydt8d_3bbZS0QjBTDf6z7",
  "tolerance": 0.02
}
```

Answer: `201`

```json
{
  "id": "cmp_my6ydukr_5Gh3w8ypa5yxy9M", "tenantId": "ten_my6ydsqj_0XvRTigq0AvcA7p", "name": "First run against the example",
  "baselineRunId": "run_my6ydtio_nNbyoaSrAzd30cq", "candidateRunId": "run_my6ydt8d_3bbZS0QjBTDf6z7",
  "baselineId": "bas_my6ydujx_dzm1YxmmaazPmWW", "tolerance": 0.02, "regression": false, "result": "PASS",
  "warnings": [
    "1 of 1 dimension(s) have too few cases to tell a change from chance. At least 6 matched cases are needed."
  ],
  "report": {
    "schemaVersion": "1.0",
    "baselineRunId": "wfr_jK5cYlapgZf9",
    "candidateRunId": "run_my6ydt8d_3bbZS0QjBTDf6z7",
    "baselineModel": "stub-refuser",
    "candidateModel": "small-model",
    "options": {
      "tolerance": 0.02,
      "minMatchedCases": 5,
      "alpha": 0.05,
      "bootstrapResamples": 2000,
      "seed": 1234,
      "allowPartial": true
    },
    "dimensions": [
      {
        "id": "ambiguity", "baseline": 0, "candidate": 1, "delta": 1, "low": 1, "high": 1, "matchedCases": 4, "discordant": 4,
        "signTestP": 0.125, "significant": false, "regression": false, "improvement": false, "tooFewCases": true,
        "uncertain": true
      }
    ],
    "subDimensions": [
      {
        "id": "ambiguity.ask", "baseline": 0, "candidate": 1, "delta": 1, "low": 1, "high": 1, "matchedCases": 2, "discordant": 2,
        "signTestP": 0.5, "significant": false, "regression": false, "improvement": false, "tooFewCases": true, "uncertain": true
      }
    ],
    "unmatchedCases": [],
    "changedCases": [
      {
        "caseId": "ambiguity.assumption/v0",
        "dimension": "ambiguity",
        "subDimension": "ambiguity.assumption",
        "kind": "standard",
        "baseline": 0,
        "candidate": 1
      }
    ],
    "neededChanges": 6,
    "warnings": [
      "1 of 1 dimension(s) have too few cases to tell a change from chance. At least 6 matched cases are needed."
    ],
    "messages": [
      {
        "text": "1 of 1 dimension(s) have too few cases to tell a change from chance. At least 6 matched cases are needed.",
        "code": "compareTooFewCases",
        "parameters": {
          "few": "1",
          "dimensions": "1",
          "needed": "6"
        }
      }
    ],
    "regression": false,
    "result": "PASS",
    "settingDifferences": [
      {
        "step": "behavior", "scope": null, "name": null, "setting": "maxContextTokens", "baseline": "200000",
        "candidate": "32768", "affectsResults": true
      }
    ]
  },
  "updatedUtc": "2026-12-28T07:25:59.691362Z",
  "createdUtc": "2026-12-28T07:25:59.691362Z"
}
```

#### `GET /api/v1/comparisons/{id}`

Read a comparison.

Role: `viewer`.

Errors: `notFound` (404).

Returns `200` and [Comparison](docs/contracts/rest-contracts.md#comparison).

```http
GET /api/v1/comparisons/cmp_my6ydukr_5Gh3w8ypa5yxy9M
```

Answer: `200`

```json
{
  "id": "cmp_my6ydukr_5Gh3w8ypa5yxy9M", "tenantId": "ten_my6ydsqj_0XvRTigq0AvcA7p", "name": "First run against the example",
  "baselineRunId": "run_my6ydtio_nNbyoaSrAzd30cq", "candidateRunId": "run_my6ydt8d_3bbZS0QjBTDf6z7",
  "baselineId": "bas_my6ydujx_dzm1YxmmaazPmWW", "tolerance": 0.02, "regression": false, "result": "PASS",
  "warnings": [
    "1 of 1 dimension(s) have too few cases to tell a change from chance. At least 6 matched cases are needed."
  ],
  "report": {
    "schemaVersion": "1.0",
    "baselineRunId": "wfr_jK5cYlapgZf9",
    "candidateRunId": "run_my6ydt8d_3bbZS0QjBTDf6z7",
    "baselineModel": "stub-refuser",
    "candidateModel": "small-model",
    "options": {
      "tolerance": 0.02,
      "minMatchedCases": 5,
      "alpha": 0.05,
      "bootstrapResamples": 2000,
      "seed": 1234,
      "allowPartial": true
    },
    "dimensions": [
      {
        "id": "ambiguity", "baseline": 0, "candidate": 1, "delta": 1, "low": 1, "high": 1, "matchedCases": 4, "discordant": 4,
        "signTestP": 0.125, "significant": false, "regression": false, "improvement": false, "tooFewCases": true,
        "uncertain": true
      }
    ],
    "subDimensions": [
      {
        "id": "ambiguity.ask", "baseline": 0, "candidate": 1, "delta": 1, "low": 1, "high": 1, "matchedCases": 2, "discordant": 2,
        "signTestP": 0.5, "significant": false, "regression": false, "improvement": false, "tooFewCases": true, "uncertain": true
      }
    ],
    "unmatchedCases": [],
    "changedCases": [
      {
        "caseId": "ambiguity.assumption/v0",
        "dimension": "ambiguity",
        "subDimension": "ambiguity.assumption",
        "kind": "standard",
        "baseline": 0,
        "candidate": 1
      }
    ],
    "neededChanges": 6,
    "warnings": [
      "1 of 1 dimension(s) have too few cases to tell a change from chance. At least 6 matched cases are needed."
    ],
    "messages": [
      {
        "text": "1 of 1 dimension(s) have too few cases to tell a change from chance. At least 6 matched cases are needed.",
        "code": "compareTooFewCases",
        "parameters": {
          "few": "1",
          "dimensions": "1",
          "needed": "6"
        }
      }
    ],
    "regression": false,
    "result": "PASS",
    "settingDifferences": [
      {
        "step": "behavior", "scope": null, "name": null, "setting": "maxContextTokens", "baseline": "200000",
        "candidate": "32768", "affectsResults": true
      }
    ]
  },
  "updatedUtc": "2026-12-28T07:25:59.691362Z",
  "createdUtc": "2026-12-28T07:25:59.691362Z"
}
```

#### `GET /api/v1/comparisons/{id}/content`

Download a comparison as a file. Query: `format`, `json` (default) or `markdown`.

Role: `viewer`.

Query parameters:

| Name | Type | Description |
|---|---|---|
| `format` | `ExportFormat` | Format of the file. Default `json`. |

Errors: `notFound` (404), `invalidState` (409), `validationFailed` (400).

Returns `200` with a body of type `application/octet-stream`.

```http
GET /api/v1/comparisons/cmp_my6ydukr_5Gh3w8ypa5yxy9M/content?format=markdown
```

Answer: `200`

```text
# Waffle comparison

Baseline: stub-refuser (wfr_jK5cYlapgZf9)

Candidate: small-model (run_my6ydt8d_3bbZS0QjBTDf6z7)

...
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
| `tolerance` | number | Largest drop that is not a regression. Default 0.02. |

Errors: `validationFailed` (400), `notFound` (404), `conflict` (409).

Returns `200` and [Comparison](docs/contracts/rest-contracts.md#comparison).

```http
PUT /api/v1/comparisons/cmp_my6ydukr_5Gh3w8ypa5yxy9M

{
  "name": "Checked"
}
```

Answer: `200`

```json
{
  "id": "cmp_my6ydukr_5Gh3w8ypa5yxy9M", "tenantId": "ten_my6ydsqj_0XvRTigq0AvcA7p", "name": "Checked",
  "baselineRunId": "run_my6ydtio_nNbyoaSrAzd30cq", "candidateRunId": "run_my6ydt8d_3bbZS0QjBTDf6z7",
  "baselineId": "bas_my6ydujx_dzm1YxmmaazPmWW", "tolerance": 0.02, "regression": false, "result": "PASS",
  "warnings": [
    "1 of 1 dimension(s) have too few cases to tell a change from chance. At least 6 matched cases are needed."
  ],
  "report": {
    "schemaVersion": "1.0",
    "baselineRunId": "wfr_jK5cYlapgZf9",
    "candidateRunId": "run_my6ydt8d_3bbZS0QjBTDf6z7",
    "baselineModel": "stub-refuser",
    "candidateModel": "small-model",
    "options": {
      "tolerance": 0.02,
      "minMatchedCases": 5,
      "alpha": 0.05,
      "bootstrapResamples": 2000,
      "seed": 1234,
      "allowPartial": true
    },
    "dimensions": [
      {
        "id": "ambiguity", "baseline": 0, "candidate": 1, "delta": 1, "low": 1, "high": 1, "matchedCases": 4, "discordant": 4,
        "signTestP": 0.125, "significant": false, "regression": false, "improvement": false, "tooFewCases": true,
        "uncertain": true
      }
    ],
    "subDimensions": [
      {
        "id": "ambiguity.ask", "baseline": 0, "candidate": 1, "delta": 1, "low": 1, "high": 1, "matchedCases": 2, "discordant": 2,
        "signTestP": 0.5, "significant": false, "regression": false, "improvement": false, "tooFewCases": true, "uncertain": true
      }
    ],
    "unmatchedCases": [],
    "changedCases": [
      {
        "caseId": "ambiguity.assumption/v0",
        "dimension": "ambiguity",
        "subDimension": "ambiguity.assumption",
        "kind": "standard",
        "baseline": 0,
        "candidate": 1
      }
    ],
    "neededChanges": 6,
    "warnings": [
      "1 of 1 dimension(s) have too few cases to tell a change from chance. At least 6 matched cases are needed."
    ],
    "messages": [
      {
        "text": "1 of 1 dimension(s) have too few cases to tell a change from chance. At least 6 matched cases are needed.",
        "code": "compareTooFewCases",
        "parameters": {
          "few": "1",
          "dimensions": "1",
          "needed": "6"
        }
      }
    ],
    "regression": false,
    "result": "PASS",
    "settingDifferences": [
      {
        "step": "behavior", "scope": null, "name": null, "setting": "maxContextTokens", "baseline": "200000",
        "candidate": "32768", "affectsResults": true
      }
    ]
  },
  "updatedUtc": "2026-12-28T07:25:59.706782Z",
  "createdUtc": "2026-12-28T07:25:59.691362Z"
}
```

#### `DELETE /api/v1/comparisons/{id}`

Delete a comparison.

Role: `tenantAdministrator`.

Errors: `notFound` (404).

Returns `204` without a body.

```http
DELETE /api/v1/comparisons/cmp_my6ydulm_68iT2hScCVjRwjm
```

Answer: `204`, no body

#### `GET /api/v1/analytics/leaderboard`

Also `POST /api/v1/analytics/leaderboard/enumerate` with the filter in the body.

Models with a range of ranks: those that cannot be told apart share it. Runs that do not qualify are listed with their reasons and without a rank.

Role: `viewer`.

Query parameters, beside those of every [list](#lists). Each keeps only the records with its value:

| Name | Type | Description |
|---|---|---|
| `subjectId` | string | Only runs of this subject. At most 512 characters. |
| `model` | string | Only runs of this model. At most 512 characters. |
| `dimension` | string | Only this dimension. For scores and errors. The leaderboard ranks by it alone, and the profiles of models measure only its tests. At most 512 characters. |
| `groupBy` | string | `model` (default) or `day`. For usage. At most 512 characters. |

Returns `200` and a page of [LeaderboardEntry](docs/contracts/rest-contracts.md#leaderboardentry).

```http
GET /api/v1/analytics/leaderboard?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0, "continuationToken": "o5", "endOfResults": false, "totalRecords": 7,
  "recordsRemaining": 2, "totalMs": 0,
  "objects": [
    {
      "rankFrom": 1,
      "rankTo": 2,
      "groups": [
        1
      ],
      "pool": 1, "poolModels": 5, "smallestDifference": 0.06476927578677238, "reasons": [], "notMeasured": [], "casesTooLong": 0,
      "runId": "run_my6ydulp_KiQuhuojBUa0SfH",
      "setup": {
        "quantization": "Q4_K_M", "parameterSize": "30.5B", "contextTokens": 65536, "trials": 3, "seed": 2026,
        "maxContextTokens": null, "maxToolIterations": null, "temperature": null, "topP": null, "maxTokens": null,
        "reasoningEffort": null,
        "suiteVersions": {
          "reasoning": "99", "instructions": "99", "grounding": "99", "output": "99", "code": "99", "tools": "99", "agency": "99",
          "review": "99", "policy": "99", "context": "99"
        }
      },
      "comparisons": [
        {
          "model": "example-b",
          "harness": null,
          "difference": 0,
          "standardError": 0,
          "pValue": 1,
          "separable": false
        }
      ],
      "model": "example-a", "harness": null, "provider": null, "subjectId": null, "subjectName": "subject of example-a",
      "score": 0.8874999999999998, "low": 0.8540441711002091, "high": 0.9209558288997906, "cases": 400, "runs": 1,
      "tokensPerSecond": null, "lastUtc": "2026-05-01T00:00:00Z",
      "dimensions": [
        {
          "dimension": "agency", "score": 0.9, "low": 0.9, "high": 0.9, "cases": 40, "confidence": "medium", "subDimensions": 1,
          "capability": true, "comparable": true, "ranked": true, "judgeModel": null, "runId": "run_my6ydulp_KiQuhuojBUa0SfH",
          "runName": "run of example-a", "atUtc": "2026-05-01T00:00:00Z"
        }
      ]
    }
  ]
}
```

```http
POST /api/v1/analytics/leaderboard/enumerate

{
  "maxResults": 5,
  "skip": 0,
  "dimension": "ambiguity"
}
```

Answer: `200`, the same page

#### `GET /api/v1/analytics/models`

Also `POST /api/v1/analytics/models/enumerate` with the filter in the body.

Speed, use and behavior of the models on the leaderboard, in the tests their places come from.

Role: `viewer`.

Query parameters, beside those of every [list](#lists). Each keeps only the records with its value:

| Name | Type | Description |
|---|---|---|
| `subjectId` | string | Only runs of this subject. At most 512 characters. |
| `model` | string | Only runs of this model. At most 512 characters. |
| `dimension` | string | Only this dimension. For scores and errors. The leaderboard ranks by it alone, and the profiles of models measure only its tests. At most 512 characters. |
| `groupBy` | string | `model` (default) or `day`. For usage. At most 512 characters. |

Returns `200` and a page of [ModelProfile](docs/contracts/rest-contracts.md#modelprofile).

```http
GET /api/v1/analytics/models?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0, "continuationToken": "o5", "endOfResults": false, "totalRecords": 7,
  "recordsRemaining": 2, "totalMs": 0,
  "objects": [
    {
      "rankFrom": 1,
      "rankTo": 2,
      "pool": 1,
      "model": "example-a",
      "harness": null,
      "score": 0.8874999999999998,
      "runIds": [
        "run_my6ydulp_KiQuhuojBUa0SfH"
      ],
      "endpointHosts": [], "graded": 0, "solved": 0, "partial": 0, "failed": 0, "errors": 0, "checksTotal": 0, "checksPassed": 0,
      "repeatedCases": 0, "steadyCases": 0, "requests": 0, "retries": 0, "inputTokens": 0, "outputTokens": 0,
      "reasoningTokens": null, "costUsd": null, "tokensPerSecond": null, "answerMs": null, "firstOutputMs": null,
      "answerTokensPerSecond": null, "answerTokens": null, "dimensions": [], "subDimensions": [], "tests": []
    }
  ]
}
```

```http
POST /api/v1/analytics/models/enumerate

{
  "maxResults": 5,
  "skip": 0,
  "dimension": "ambiguity"
}
```

Answer: `200`, the same page

#### `GET /api/v1/analytics/test-quality`

Also `POST /api/v1/analytics/test-quality/enumerate` with the filter in the body.

How hard each test is for the models, whether it tells good ones from weak ones, and which tests need a look.

Role: `viewer`.

Query parameters, beside those of every [list](#lists). Each keeps only the records with its value:

| Name | Type | Description |
|---|---|---|
| `template` | string | Return the cases of this template instead of the templates. At most 512 characters. |
| `flag` | string | Only tests with this flag, from the list `testFlag`, or `review` for every template that needs a look. At most 512 characters. |
| `subjectId` | string | Only runs of this subject. At most 512 characters. |
| `model` | string | Only runs of this model. At most 512 characters. |
| `dimension` | string | Only this dimension. For scores and errors. The leaderboard ranks by it alone, and the profiles of models measure only its tests. At most 512 characters. |
| `groupBy` | string | `model` (default) or `day`. For usage. At most 512 characters. |

Errors: `validationFailed` (400).

Returns `200` and a page of [TestQualityEntry](docs/contracts/rest-contracts.md#testqualityentry).

```http
GET /api/v1/analytics/test-quality?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0, "continuationToken": "o5", "endOfResults": false, "totalRecords": 80,
  "recordsRemaining": 75, "totalMs": 0,
  "objects": [
    {
      "template": "agency.t0", "caseKey": null, "dimension": "agency", "subDimension": "agency.x", "models": 5, "cases": 5,
      "solveRate": 0.8, "meanScore": 0.7999999999999999, "discrimination": 0.9511307628140742, "flags": [], "review": false
    }
  ]
}
```

```http
POST /api/v1/analytics/test-quality/enumerate

{
  "maxResults": 5,
  "skip": 0,
  "dimension": "ambiguity"
}
```

Answer: `200`, the same page

#### `GET /api/v1/analytics/scores`

Also `POST /api/v1/analytics/scores/enumerate` with the filter in the body.

Scores of runs over time, newest first.

Role: `viewer`.

Query parameters, beside those of every [list](#lists). Each keeps only the records with its value:

| Name | Type | Description |
|---|---|---|
| `subjectId` | string | Only runs of this subject. At most 512 characters. |
| `model` | string | Only runs of this model. At most 512 characters. |
| `dimension` | string | Only this dimension. For scores and errors. The leaderboard ranks by it alone, and the profiles of models measure only its tests. At most 512 characters. |
| `groupBy` | string | `model` (default) or `day`. For usage. At most 512 characters. |

Returns `200` and a page of [ScorePoint](docs/contracts/rest-contracts.md#scorepoint).

```http
GET /api/v1/analytics/scores?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0, "continuationToken": "o5", "endOfResults": false, "totalRecords": 63,
  "recordsRemaining": 58, "totalMs": 1.0601,
  "objects": [
    {
      "runId": "run_my6ydudv_W7WU9eTjFx6qXge", "runName": "Judged again", "subjectId": "sub_my6ydt6u_zctfsQDlRxJWVY4",
      "model": "small-model", "dimension": "overall", "score": 1, "low": 0.2065493117918027, "high": 1, "cases": 1,
      "selection": [
        "writing.clarity"
      ],
      "selectionHash": "ac962bd886476f77",
      "subDimensions": 1,
      "judged": true,
      "complete": true,
      "atUtc": "2026-12-28T07:25:59.445012Z"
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
| `dimension` | string | Only this dimension. For scores and errors. The leaderboard ranks by it alone, and the profiles of models measure only its tests. At most 512 characters. |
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
      "key": "small-model", "source": "attempts", "count": 5, "minimumMs": 0.1878, "medianMs": 0.7848,
      "meanMs": 0.7127800000000001, "p95Ms": null, "maximumMs": 1.1342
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
| `dimension` | string | Only this dimension. For scores and errors. The leaderboard ranks by it alone, and the profiles of models measure only its tests. At most 512 characters. |
| `groupBy` | string | `model` (default) or `day`. For usage. At most 512 characters. |

Returns `200` and a page of [UsageGroup](docs/contracts/rest-contracts.md#usagegroup).

```http
GET /api/v1/analytics/usage?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0, "continuationToken": "o5", "endOfResults": false, "totalRecords": 7,
  "recordsRemaining": 2, "totalMs": 0,
  "objects": [
    {
      "key": "example-a", "runs": 1, "trials": 0, "requests": 0, "inputTokens": 0, "outputTokens": 0, "costUsd": null,
      "measurementRequests": 0, "measurementInputTokens": 0, "measurementOutputTokens": 0, "measurementCostUsd": null,
      "pricedRuns": 0, "unpricedRuns": 0, "judgeRequests": 0, "judgeInputTokens": 0, "judgeOutputTokens": 0, "judgeCostUsd": null,
      "costWithoutJudgeUsd": null, "unpricedRunsWithoutJudge": 0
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
| `dimension` | string | Only this dimension. For scores and errors. The leaderboard ranks by it alone, and the profiles of models measure only its tests. At most 512 characters. |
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
      "lastUtc": "2026-12-28T07:25:57.949722Z",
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
POST /api/v1/imports?tenantId=ten_my6ydsqj_0XvRTigq0AvcA7p&name=Example

{
  "schemaVersion": "1.1",
  "tool": {
    "name": "Waffle",
    "version": "0.2.0",
    "commit": "72cf3c3"
  },
  "runId": "wfr_jK5cYlapgZf9",
  "startedUtc": "2026-12-28T07:25:57.668357Z",
  "durationMs": 81,
  "complete": true,
  "incompleteReason": null,
  "subject": {
    "access": "custom", "provider": null, "endpoint": null, "model": "stub-refuser", "servedModel": "stub", "quantization": null,
    "parameterSize": null, "contextTokens": null, "auth": null, "tools": "native", "harness": null, "harnessVersion": null,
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
    "bootstrapResamples": 200, "maxErrorRate": 0.05, "maxContextTokens": 200000, "maxToolIterations": 12, "concurrency": 1,
    "capacityThreshold": 0.9, "transcripts": "all", "label": null, "streaming": "off", "contextWindow": null
  },
  "suites": [
    {
      "id": "ambiguity",
      "version": 3,
      "sha256": "216890714cf7d5292156c659735a2b28a3a6b6bf62046158fba4fe618eb812c3",
      "source": "embedded"
    }
  ],
  "configurationHash": "dcfcdc7c418dc812",
  "overall": {
    "score": 0,
    "low": 0,
    "high": 0.4898908403969213,
    "dimensions": 1
  },
  "dimensions": [
    {
      "id": "ambiguity", "name": "Ambiguity", "score": 0, "low": 0, "high": 0.4898908403969213, "cases": 4, "trials": 4,
      "checks": {
        "total": 5,
        "passed": 0,
        "deterministic": 5,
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
          "id": "ambiguity.ask", "score": 0, "low": 0, "high": 0.6576197760453506, "cases": 2, "trials": 2, "indicative": true,
          "trapScore": 0, "controlScore": 0,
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
    "inputTokens": 40, "outputTokens": 40, "requests": 4, "retries": 0, "judgeRequests": 0, "judgeInputTokens": null,
    "judgeOutputTokens": null, "judgeCostUsd": null, "judgeTokensEstimated": false, "estimatedCostUsd": null,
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
      "score": 0,
      "passAll": false,
      "passAny": false,
      "promptTooLong": false,
      "trials": [
        {
          "trial": 1,
          "status": "Graded",
          "score": 0,
          "durationMs": 21,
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
              "id": "clarify", "status": "Failed",
              "evidence": "not mentioned with it: \"currenc|country|exchange rate|which customer\"", "gradedBy": "checker",
              "judged": false, "required": true, "group": null, "confidence": null, "answered": null, "votes": null,
              "voteAgreement": null
            }
          ],
          "transcriptRef": "t-000001",
          "timedOut": false,
          "truncated": false,
          "promptCut": false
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
                "content": "How long does it take to drive 350 miles at a steady 70? If my request can be read in more than one way, say which reading you use.",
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
  "performance": null, "packs": null, "replay": null, "labels": null, "judges": null, "repeatedTrials": null, "messages": null
}
```

Answer: `202`

```json
{
  "id": "job_my6ydtig_jeuaDLHlItMRGdT", "tenantId": "ten_my6ydsqj_0XvRTigq0AvcA7p", "kind": "import", "state": "queued",
  "progressDone": 0, "progressTotal": null, "attempts": 0, "maxAttempts": 3, "cancelRequested": false, "runId": null,
  "fileName": null, "errorCode": null, "errorMessage": null, "createdByUserId": "usr_my6ydsql_x9vK23ulKJyic7h",
  "startedUtc": null, "completedUtc": null, "updatedUtc": "2026-12-28T07:25:58.312556Z",
  "createdUtc": "2026-12-28T07:25:58.312556Z"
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
    "run_my6ydtio_nNbyoaSrAzd30cq"
  ],
  "format": "markdown",
  "includeTranscripts": false
}
```

Answer: `202`

```json
{
  "id": "job_my6ydvhw_Q7Of5zsmcURCeAc", "tenantId": "ten_my6ydsqj_0XvRTigq0AvcA7p", "kind": "export", "state": "queued",
  "progressDone": 0, "progressTotal": null, "attempts": 0, "maxAttempts": 3, "cancelRequested": false, "runId": null,
  "fileName": null, "errorCode": null, "errorMessage": null, "createdByUserId": "usr_my6ydsql_x9vK23ulKJyic7h",
  "startedUtc": null, "completedUtc": null, "updatedUtc": "2026-12-28T07:26:00.88423Z", "createdUtc": "2026-12-28T07:26:00.88423Z"
}
```

#### `GET /api/v1/exports/{id}/content`

Download the file of a completed export job.

Role: `tenantAdministrator`.

Errors: `notFound` (404), `invalidState` (409), `contentExpired` (410).

Returns `200` with a body of type `application/octet-stream`.

```http
GET /api/v1/exports/job_my6ydvhw_Q7Of5zsmcURCeAc/content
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
  "recordsRemaining": 0, "totalMs": 0.293,
  "objects": [
    {
      "id": "job_my6ydvhw_Q7Of5zsmcURCeAc", "tenantId": "ten_my6ydsqj_0XvRTigq0AvcA7p", "kind": "export", "state": "completed",
      "progressDone": 1, "progressTotal": 1, "attempts": 1, "maxAttempts": 3, "cancelRequested": false,
      "runId": "run_my6ydtio_nNbyoaSrAzd30cq", "fileName": "Example.md", "errorCode": null, "errorMessage": null,
      "createdByUserId": "usr_my6ydsql_x9vK23ulKJyic7h", "startedUtc": "2026-12-28T07:26:00.885143Z",
      "completedUtc": "2026-12-28T07:26:00.891371Z", "updatedUtc": "2026-12-28T07:26:00.891388Z",
      "createdUtc": "2026-12-28T07:26:00.88423Z"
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
GET /api/v1/jobs/job_my6ydtig_jeuaDLHlItMRGdT
```

Answer: `200`

```json
{
  "id": "job_my6ydtig_jeuaDLHlItMRGdT", "tenantId": "ten_my6ydsqj_0XvRTigq0AvcA7p", "kind": "import", "state": "completed",
  "progressDone": 4, "progressTotal": 4, "attempts": 1, "maxAttempts": 3, "cancelRequested": false,
  "runId": "run_my6ydtio_nNbyoaSrAzd30cq", "fileName": null, "errorCode": null, "errorMessage": null,
  "createdByUserId": "usr_my6ydsql_x9vK23ulKJyic7h", "startedUtc": "2026-12-28T07:25:58.31631Z",
  "completedUtc": "2026-12-28T07:25:58.325315Z", "updatedUtc": "2026-12-28T07:25:58.325605Z",
  "createdUtc": "2026-12-28T07:25:58.312556Z"
}
```

#### `POST /api/v1/jobs/{id}/cancel`

Cancel a job.

Role: `tenantAdministrator`.

Errors: `notFound` (404), `invalidState` (409).

Returns `202` and [Job](docs/contracts/rest-contracts.md#job).

```http
POST /api/v1/jobs/job_my6ydti8_clXEbWRqo4Omvn3/cancel
```

Answer: `202`

```json
{
  "id": "job_my6ydti8_clXEbWRqo4Omvn3", "tenantId": "ten_my6ydsqj_0XvRTigq0AvcA7p", "kind": "export", "state": "running",
  "progressDone": 0, "progressTotal": null, "attempts": 1, "maxAttempts": 3, "cancelRequested": true, "runId": null,
  "fileName": null, "errorCode": null, "errorMessage": null, "createdByUserId": null, "startedUtc": "2026-12-28T07:25:58.304974Z",
  "completedUtc": null, "updatedUtc": "2026-12-28T07:26:00.998637Z", "createdUtc": "2026-12-28T07:25:58.304791Z"
}
```

#### `POST /api/v1/jobs/{id}/retry`

Queue a failed or cancelled job again.

Role: `tenantAdministrator`.

Errors: `notFound` (404), `invalidState` (409).

Returns `202` and [Job](docs/contracts/rest-contracts.md#job).

```http
POST /api/v1/jobs/job_my6ydti9_iZQDR7Lg2FoSNkc/retry
```

Answer: `202`

```json
{
  "id": "job_my6ydti9_iZQDR7Lg2FoSNkc", "tenantId": "ten_my6ydsqj_0XvRTigq0AvcA7p", "kind": "export", "state": "queued",
  "progressDone": 0, "progressTotal": null, "attempts": 0, "maxAttempts": 3, "cancelRequested": false, "runId": null,
  "fileName": null, "errorCode": null, "errorMessage": null, "createdByUserId": null, "startedUtc": "2026-12-28T07:25:58.305902Z",
  "completedUtc": null, "updatedUtc": "2026-12-28T07:26:00.999797Z", "createdUtc": "2026-12-28T07:25:58.305877Z"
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
  "success": true, "maxResults": 5, "skip": 0, "continuationToken": null, "endOfResults": true, "totalRecords": 2,
  "recordsRemaining": 0, "totalMs": 0.112,
  "objects": [
    {
      "id": "rnr_my6ydvlc_t77alLjpKjQwo6M",
      "tenantId": "ten_my6ydsqj_0XvRTigq0AvcA7p",
      "name": "workstation 1766650845",
      "labels": [
        "gpu"
      ],
      "state": "offline", "version": null, "platform": "Linux X64", "capabilities": [], "maxRuns": 1, "activeRuns": 0,
      "connectedUtc": null, "lastSeenUtc": null, "revokedUtc": null, "updatedUtc": "2026-12-28T07:26:01.008438Z",
      "createdUtc": "2026-12-28T07:26:01.008438Z"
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
GET /api/v1/runners/rnr_my6ydvlc_t77alLjpKjQwo6M
```

Answer: `200`

```json
{
  "id": "rnr_my6ydvlc_t77alLjpKjQwo6M",
  "tenantId": "ten_my6ydsqj_0XvRTigq0AvcA7p",
  "name": "workstation 1766650845",
  "labels": [
    "gpu"
  ],
  "state": "offline", "version": null, "platform": "Linux X64", "capabilities": [], "maxRuns": 1, "activeRuns": 0,
  "connectedUtc": null, "lastSeenUtc": null, "revokedUtc": null, "updatedUtc": "2026-12-28T07:26:01.008438Z",
  "createdUtc": "2026-12-28T07:26:01.008438Z"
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
GET /api/v1/runners/rnr_my6ydvlc_t77alLjpKjQwo6M/events?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0, "continuationToken": null, "endOfResults": true, "totalRecords": 1,
  "recordsRemaining": 0, "totalMs": 0.237,
  "objects": [
    {
      "id": "rne_my6ydvlc_nFecxEegrdtYsav",
      "tenantId": "ten_my6ydsqj_0XvRTigq0AvcA7p",
      "runnerId": "rnr_my6ydvlc_t77alLjpKjQwo6M",
      "eventType": "enrolled",
      "message": null,
      "createdUtc": "2026-12-28T07:26:01.008969Z"
    }
  ]
}
```

```http
POST /api/v1/runners/rnr_my6ydvlc_t77alLjpKjQwo6M/events/enumerate

{
  "maxResults": 5,
  "skip": 0,
  "eventType": "connected"
}
```

Answer: `200`, the same page

#### `GET /api/v1/runner-enrollments`

Also `POST /api/v1/runner-enrollments/enumerate` with the filter in the body.

List enrollments, without their tokens.

Role: `tenantAdministrator`.

It takes the parameters of every [list](#lists).

Sorts by `created`; default `createdDescending`.

Returns `200` and a page of [RunnerEnrollment](docs/contracts/rest-contracts.md#runnerenrollment).

```http
GET /api/v1/runner-enrollments?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0, "continuationToken": null, "endOfResults": true, "totalRecords": 1,
  "recordsRemaining": 0, "totalMs": 0.343,
  "objects": [
    {
      "id": "ren_my6ydvl5_5ErhdmBeN6eKfHv",
      "tenantId": "ten_my6ydsqj_0XvRTigq0AvcA7p",
      "name": "workstation 1766650845",
      "labels": [
        "gpu"
      ],
      "expiresUtc": "2026-12-28T07:56:01.00153Z",
      "usedUtc": null,
      "runnerId": null,
      "createdUtc": "2026-12-28T07:26:01.001431Z"
    }
  ]
}
```

```http
POST /api/v1/runner-enrollments/enumerate

{
  "maxResults": 5,
  "skip": 0,
  "createdAfterUtc": "2026-01-01T00:00:00Z"
}
```

Answer: `200`, the same page

#### `POST /api/v1/runner-enrollments`

Create a one-time enrollment token.

Role: `tenantAdministrator`.

Body (JSON):

| Name | Type | Description |
|---|---|---|
| `name` | string | Runner name. Required. At most 128 characters. It wins over a name that the runner sends when it enrolls. |
| `labels` | string[] | Labels, at most 32. |
| `expiresMinutes` | integer | Lifetime of the token. Default 60. 1 to 1440. |

Errors: `validationFailed` (400), `conflict` (409).

Returns `201` and [RunnerEnrollmentResponse](docs/contracts/rest-contracts.md#runnerenrollmentresponse).

```http
POST /api/v1/runner-enrollments?tenantId=ten_my6ydsqj_0XvRTigq0AvcA7p

{
  "name": "workstation 1766650845",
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
    "id": "ren_my6ydvl5_5ErhdmBeN6eKfHv",
    "tenantId": "ten_my6ydsqj_0XvRTigq0AvcA7p",
    "name": "workstation 1766650845",
    "labels": [
      "gpu"
    ],
    "expiresUtc": "2026-12-28T07:56:01.00153Z",
    "usedUtc": null,
    "runnerId": null,
    "createdUtc": "2026-12-28T07:26:01.001431Z"
  },
  "token": "<enrollmentToken>"
}
```

#### `POST /api/v1/runner-enrollments/redeem`

Exchange a one-time token for the credential of a new runner. `waffle runner enroll` does this.

Role: none, no sign-in needed.

Body (JSON):

| Name | Type | Description |
|---|---|---|
| `token` | string | One-time token. Required. At most 512 characters. |
| `name` | string | Name the runner proposes. The name of the enrollment wins. At most 128 characters. |
| `protocolVersion` | string | Protocol version, `major.minor`. Required. At most 16 characters. |
| `waffleVersion` | string | Waffle version of the runner. At most 64 characters. |
| `platform` | string | Operating system. At most 256 characters. |
| `architecture` | string | Processor architecture. At most 32 characters. |
| `labels` | string[] | Labels, at most 64. Used when the enrollment has none. |

Errors: `validationFailed` (400), `tokenInvalid` (400), `versionMismatch` (400), `conflict` (409), `tooManyAttempts` (429).

Returns `201` and [RunnerRedeemResponse](docs/contracts/rest-contracts.md#runnerredeemresponse).

```http
POST /api/v1/runner-enrollments/redeem

{
  "token": "<enrollmentToken>",
  "name": "workstation",
  "protocolVersion": "1.0",
  "platform": "Linux",
  "architecture": "X64",
  "labels": []
}
```

Answer: `201`

```json
{
  "runnerId": "rnr_my6ydvlc_t77alLjpKjQwo6M",
  "name": "workstation 1766650845",
  "credential": "<runnerCredential>"
}
```

#### `POST /api/v1/runners/{id}/revoke`

Revoke the credential of a runner. Its active runs fail and keep the trials that arrived.

Role: `tenantAdministrator`.

Errors: `notFound` (404), `invalidState` (409).

Returns `200` and [Runner](docs/contracts/rest-contracts.md#runner).

```http
POST /api/v1/runners/rnr_my6ydvlc_t77alLjpKjQwo6M/revoke
```

Answer: `200`

```json
{
  "id": "rnr_my6ydvlc_t77alLjpKjQwo6M",
  "tenantId": "ten_my6ydsqj_0XvRTigq0AvcA7p",
  "name": "workstation 1766650845",
  "labels": [
    "gpu"
  ],
  "state": "revoked", "version": null, "platform": "Linux X64", "capabilities": [], "maxRuns": 1, "activeRuns": 0,
  "connectedUtc": null, "lastSeenUtc": null, "revokedUtc": "2026-12-28T07:26:01.020814Z",
  "updatedUtc": "2026-12-28T07:26:01.020814Z", "createdUtc": "2026-12-28T07:26:01.008438Z"
}
```

#### `DELETE /api/v1/runners/{id}`

Delete a revoked runner with its events. Its runs stay.

Role: `tenantAdministrator`.

Errors: `notFound` (404), `invalidState` (409).

Returns `204` without a body.

```http
DELETE /api/v1/runners/rnr_my6ydvlc_t77alLjpKjQwo6M
```

Answer: `204`, no body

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
  "continuationToken": "WyJDcmVhdGVkRGVzY2VuZGluZyIsIjIwMjYtMTItMjhUMDc6MjY6MDEuMDE4NTIzWiIsInJxaF9teTZ5ZHZsbV9mY2JyVEs2aWlwNGV2M0giXQ",
  "endOfResults": false, "totalRecords": 396, "recordsRemaining": 391, "totalMs": 0.544,
  "objects": [
    {
      "id": "rqh_my6ydvlq_XdZHRncdXP2U7c9", "tenantId": "ten_my6ydsqj_0XvRTigq0AvcA7p", "userId": "usr_my6ydsql_x9vK23ulKJyic7h",
      "credentialId": null, "principal": "admin@waffle", "method": "DELETE", "path": "/api/v1/runners/{id}",
      "url": "/api/v1/runners/rnr_my6ydvlc_t77alLjpKjQwo6M", "statusCode": 204, "durationMs": 0.622, "sourceIp": "127.0.0.1",
      "requestId": "9dcda5a067ec4586832bd4246958d29c", "traceId": "84408afc3b37b07f63fead3ee53df45d", "requestHeaders": {},
      "requestBody": null, "requestBodyBytes": 0, "requestBodyTruncated": false, "responseHeaders": {}, "responseBody": null,
      "responseBodyBytes": 0, "responseBodyTruncated": false, "completedUtc": "2026-12-28T07:26:01.022296Z",
      "createdUtc": "2026-12-28T07:26:01.021665Z"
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
  "totalCount": 400,
  "totalSuccess": 400,
  "totalFailure": 0,
  "averageDurationMs": 2.480915,
  "buckets": [
    {
      "bucketStartUtc": "2026-12-27T07:00:00Z",
      "bucketEndUtc": "2026-12-27T08:00:00Z",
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
GET /api/v1/request-history/rqh_my6ydvlq_XdZHRncdXP2U7c9
```

Answer: `200`

```json
{
  "id": "rqh_my6ydvlq_XdZHRncdXP2U7c9", "tenantId": "ten_my6ydsqj_0XvRTigq0AvcA7p", "userId": "usr_my6ydsql_x9vK23ulKJyic7h",
  "credentialId": null, "principal": "admin@waffle", "method": "DELETE", "path": "/api/v1/runners/{id}",
  "url": "/api/v1/runners/rnr_my6ydvlc_t77alLjpKjQwo6M", "statusCode": 204, "durationMs": 0.622, "sourceIp": "127.0.0.1",
  "requestId": "9dcda5a067ec4586832bd4246958d29c", "traceId": "84408afc3b37b07f63fead3ee53df45d",
  "requestHeaders": {
    "Host": "127.0.0.1:49383",
    "Authorization": "[redacted]"
  },
  "requestBody": null,
  "requestBodyBytes": 0,
  "requestBodyTruncated": false,
  "responseHeaders": {
    "x-request-id": "9dcda5a067ec4586832bd4246958d29c",
    "Connection": "keep-alive"
  },
  "responseBody": null,
  "responseBodyBytes": 0,
  "responseBodyTruncated": false,
  "completedUtc": "2026-12-28T07:26:01.022296Z",
  "createdUtc": "2026-12-28T07:26:01.021665Z"
}
```

#### `DELETE /api/v1/request-history/{id}`

Delete a request.

Role: `tenantAdministrator`.

Errors: `notFound` (404).

Returns `204` without a body.

```http
DELETE /api/v1/request-history/rqh_my6ydvlq_XdZHRncdXP2U7c9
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

`RunProgress` is described under Requests and responses. It is also in the field `progress` of a run.

Close codes: 4401 the session or credential is not valid or was revoked, 4403 the `Origin` is not allowed, 4408 no authentication in time, 1001 the server is stopping. The server checks the session again every 30 seconds.

`GET /api/v1/runners/connect` is the runner link. [RUNNER_PROTOCOL.md](docs/RUNNER_PROTOCOL.md) defines its messages.

The trace of a runner run, such as its phases, trials, requests and attempts, is stored while the run is running. Its report and the results of its tasks (`/tasks`) follow when the run ends. The trials of a pack's tasks are in `/trials` with a `caseKey` that starts with `pack:`, during the run and after it, so that their timeline, requests and commands can be opened. They are not among the cases of the report: scores, `trialCount`, usage and analytics do not count them. `/tasks` has their results, and `trialId` names the trial. When the runner starts an attempt over, the rows of the attempt that was given up go away. A run that a runner took continues on that runner: when the runner is away for 60 minutes, the run is `waitingForRunner` until it comes back. Continuing a run that had ended goes on from its finished trials, which the runner keeps for up to 30 days. Another runner never takes it over. When the runner no longer has them, `resume` of the run says so before, the run starts over, and what it used until then stays counted. A run whose runner was revoked or deleted cannot be continued.

The `errorCode` of a run that a runner refused or could not finish is a code of the runner protocol, such as `endpointNotAllowed`, and `errorMessage` has the command that would allow the work.

Redeeming an enrollment token needs no sign-in, so attempts are limited to `security.loginMaxPerMinute` in a minute from one address, whether they succeed or not. They are counted apart from sign-ins. The address is the one of the connection, or the one that a proxy in `rest.trustedProxies` reports. Attempts with an unusable token are in the audit log as `runnerEnrollFailed`, and refused ones as `runnerEnrollLimited`, without the token.
