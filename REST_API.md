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
- A system administrator sees every tenant. Add `?tenantId=` to a list to see one tenant, or to a create request to create the record there. Without it, new records go to the administrator's own tenant.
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
| 400 | `invalidCredentials` | Wrong current password in a password change. |
| 401 | `invalidCredentials` | Unknown address or wrong password in a sign-in. |
| 409 | `tenantRequired` | The address and password match in several tenants. Send `tenantId`. |
| 429 | `tooManyAttempts` | Too many failed sign-ins, or too many attempts to enroll a runner. Wait `Retry-After` seconds, which are also in the parameter `retryAfterSeconds`. |
| 400 | `endpointBlocked` | The endpoint address is not allowed. `parameters.reason` is `linkLocal`, `metadata`, `unspecified`, `multicast` or `notAllowed`. |
| 400 | `subjectInvalid` | The subject cannot be used as it is stored. |
| 502 | `endpointFailed` | The endpoint did not answer or refused. |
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
| 409 | `conflict` | Another record already has this name, or a last administrator would be lost. |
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
dotnet_exceptions_total{error_type="TaskCanceledException"} 34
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
  "product": "Waffle", "version": "0.2.0", "commit": "38bde2552f8931dbc1148ded215e29e077776b2f", "runtime": ".NET 10.0.14",
  "operatingSystem": "macOS 26.6.0", "instanceId": "5421511160904e8196563852407dda10",
  "startedUtc": "2026-12-26T03:46:08.671048Z", "databaseType": "sqlite", "schemaVersion": 1, "developmentKeys": true,
  "serverExecutorAvailable": true, "activeRuns": 0, "queuedRuns": 0, "contentBytes": 25026, "contentLimitBytes": 21474836480,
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
  "expiresUtc": "2026-12-27T03:46:09.467429Z",
  "user": {
    "id": "usr_my3vnf1q_LEwJ0aqd2vyAoin", "tenantId": "ten_my3vnf1n_SIVQSVPrPp77QBz", "email": "admin@waffle", "firstName": null,
    "lastName": null, "role": "systemAdministrator", "active": true, "protected": true,
    "lastLoginUtc": "2026-12-26T03:46:09.468071Z", "updatedUtc": "2026-12-26T03:46:08.750316Z",
    "createdUtc": "2026-12-26T03:46:08.750316Z"
  },
  "tenant": {
    "id": "ten_my3vnf1n_SIVQSVPrPp77QBz", "name": "default", "active": true, "protected": true, "allowViewerContent": false,
    "updatedUtc": "2026-12-26T03:46:08.747425Z", "createdUtc": "2026-12-26T03:46:08.747426Z"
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
    "id": "usr_my3vnf1q_LEwJ0aqd2vyAoin", "tenantId": "ten_my3vnf1n_SIVQSVPrPp77QBz", "email": "admin@waffle", "firstName": null,
    "lastName": null, "role": "systemAdministrator", "active": true, "protected": true,
    "lastLoginUtc": "2026-12-26T03:46:09.468071Z", "updatedUtc": "2026-12-26T03:46:08.750316Z",
    "createdUtc": "2026-12-26T03:46:08.750316Z"
  },
  "tenant": {
    "id": "ten_my3vnf1n_SIVQSVPrPp77QBz", "name": "default", "active": true, "protected": true, "allowViewerContent": false,
    "updatedUtc": "2026-12-26T03:46:08.747425Z", "createdUtc": "2026-12-26T03:46:08.747426Z"
  },
  "role": "systemAdministrator",
  "credentialId": null,
  "sessionId": "ses_my3vnfln_eQzIeBAhDqH8Shm",
  "expiresUtc": "2026-12-27T03:46:09.467429Z",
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
  "recordsRemaining": 0, "totalMs": 0.074,
  "objects": [
    {
      "id": "ten_my3vnfb4_LeD4sJ5eoODNL1W", "name": "tenant b", "active": true, "protected": false, "allowViewerContent": false,
      "updatedUtc": "2026-12-26T03:46:09.088941Z", "createdUtc": "2026-12-26T03:46:09.088941Z"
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
  "name": "Research 1766650065"
}
```

Answer: `201`

```json
{
  "id": "ten_my3vng2q_WwhGsVmrYY2gHlA", "name": "Research 1766650065", "active": true, "protected": false,
  "allowViewerContent": false, "updatedUtc": "2026-12-26T03:46:10.082198Z", "createdUtc": "2026-12-26T03:46:10.082198Z"
}
```

#### `GET /api/v1/tenants/{id}`

Read a tenant.

Role: `systemAdministrator`.

Errors: `notFound` (404).

Returns `200` and [Tenant](docs/contracts/rest-contracts.md#tenant).

```http
GET /api/v1/tenants/ten_my3vnf1n_SIVQSVPrPp77QBz
```

Answer: `200`

```json
{
  "id": "ten_my3vnf1n_SIVQSVPrPp77QBz", "name": "default", "active": true, "protected": true, "allowViewerContent": false,
  "updatedUtc": "2026-12-26T03:46:08.747425Z", "createdUtc": "2026-12-26T03:46:08.747426Z"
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
PUT /api/v1/tenants/ten_my3vng2q_WwhGsVmrYY2gHlA

{
  "allowViewerContent": false,
  "active": false
}
```

Answer: `200`

```json
{
  "id": "ten_my3vng2q_WwhGsVmrYY2gHlA", "name": "Research 1766650065", "active": false, "protected": false,
  "allowViewerContent": false, "updatedUtc": "2026-12-26T03:46:10.100008Z", "createdUtc": "2026-12-26T03:46:10.082198Z"
}
```

#### `DELETE /api/v1/tenants/{id}`

Delete a tenant.

Role: `systemAdministrator`.

Errors: `notFound` (404), `protected` (409), `conflict` (409).

Returns `204` without a body.

```http
DELETE /api/v1/tenants/ten_my3vng2q_WwhGsVmrYY2gHlA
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
  "recordsRemaining": 0, "totalMs": 0.137,
  "objects": [
    {
      "id": "usr_my3vnfbz_uHeOtRmqVRuA5t8", "tenantId": "ten_my3vnfb4_LeD4sJ5eoODNL1W", "email": "viewer@b", "firstName": null,
      "lastName": null, "role": "viewer", "active": true, "protected": false, "lastLoginUtc": "2026-12-26T03:46:09.147747Z",
      "updatedUtc": "2026-12-26T03:46:09.119428Z", "createdUtc": "2026-12-26T03:46:09.119428Z"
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
POST /api/v1/users?tenantId=ten_my3vng2q_WwhGsVmrYY2gHlA

{
  "email": "reader@research.example",
  "password": "<userPassword>"
}
```

Answer: `201`

```json
{
  "id": "usr_my3vng2s_eMIdUMWqZpeaWsd", "tenantId": "ten_my3vng2q_WwhGsVmrYY2gHlA", "email": "reader@research.example",
  "firstName": null, "lastName": null, "role": "viewer", "active": true, "protected": false, "lastLoginUtc": null,
  "updatedUtc": "2026-12-26T03:46:10.084936Z", "createdUtc": "2026-12-26T03:46:10.084936Z"
}
```

#### `GET /api/v1/users/{id}`

Read a user.

Role: `tenantAdministrator`.

Errors: `notFound` (404).

Returns `200` and [User](docs/contracts/rest-contracts.md#user).

```http
GET /api/v1/users/usr_my3vng3i_LCtwqbYfmiKb3EI
```

Answer: `200`

```json
{
  "id": "usr_my3vng3i_LCtwqbYfmiKb3EI", "tenantId": "ten_my3vnf1n_SIVQSVPrPp77QBz", "email": "user@waffle.example",
  "firstName": "Example", "lastName": "User", "role": "viewer", "active": true, "protected": false, "lastLoginUtc": null,
  "updatedUtc": "2026-12-26T03:46:10.11074Z", "createdUtc": "2026-12-26T03:46:10.11074Z"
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
PUT /api/v1/users/usr_my3vng3i_LCtwqbYfmiKb3EI

{
  "lastName": "Reader"
}
```

Answer: `200`

```json
{
  "id": "usr_my3vng3i_LCtwqbYfmiKb3EI", "tenantId": "ten_my3vnf1n_SIVQSVPrPp77QBz", "email": "user@waffle.example",
  "firstName": "Example", "lastName": "Reader", "role": "viewer", "active": true, "protected": false, "lastLoginUtc": null,
  "updatedUtc": "2026-12-26T03:46:10.126763Z", "createdUtc": "2026-12-26T03:46:10.11074Z"
}
```

#### `DELETE /api/v1/users/{id}`

Delete a user.

Role: `tenantAdministrator`.

Errors: `notFound` (404), `protected` (409), `conflict` (409).

Returns `204` without a body.

```http
DELETE /api/v1/users/usr_my3vng3i_LCtwqbYfmiKb3EI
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
  "recordsRemaining": 0, "totalMs": 0.483,
  "objects": [
    {
      "id": "crd_my3vng5b_nmfWdgfh6nsVJas", "tenantId": "ten_my3vnf1n_SIVQSVPrPp77QBz", "userId": "usr_my3vnf1q_LEwJ0aqd2vyAoin",
      "name": "Build server 1766650106", "accessKey": "access_fa6e9be48fb865345dd6b1e23538545e", "secretLast4": "c7d6",
      "role": "viewer", "active": true, "expiresUtc": null, "lastUsedUtc": null, "updatedUtc": "2026-12-26T03:46:10.175939Z",
      "createdUtc": "2026-12-26T03:46:10.175939Z"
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
  "name": "Build server 1766650106",
  "role": "viewer"
}
```

Answer: `201`

```json
{
  "credential": {
    "id": "crd_my3vng5b_nmfWdgfh6nsVJas", "tenantId": "ten_my3vnf1n_SIVQSVPrPp77QBz", "userId": "usr_my3vnf1q_LEwJ0aqd2vyAoin",
    "name": "Build server 1766650106", "accessKey": "access_fa6e9be48fb865345dd6b1e23538545e", "secretLast4": "c7d6",
    "role": "viewer", "active": true, "expiresUtc": null, "lastUsedUtc": null, "updatedUtc": "2026-12-26T03:46:10.175939Z",
    "createdUtc": "2026-12-26T03:46:10.175939Z"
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
GET /api/v1/credentials/crd_my3vng5b_nmfWdgfh6nsVJas
```

Answer: `200`

```json
{
  "id": "crd_my3vng5b_nmfWdgfh6nsVJas", "tenantId": "ten_my3vnf1n_SIVQSVPrPp77QBz", "userId": "usr_my3vnf1q_LEwJ0aqd2vyAoin",
  "name": "Build server 1766650106", "accessKey": "access_fa6e9be48fb865345dd6b1e23538545e", "secretLast4": "c7d6",
  "role": "viewer", "active": true, "expiresUtc": null, "lastUsedUtc": "2026-12-26T03:46:10.182848Z",
  "updatedUtc": "2026-12-26T03:46:10.175939Z", "createdUtc": "2026-12-26T03:46:10.175939Z"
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
PUT /api/v1/credentials/crd_my3vng5b_nmfWdgfh6nsVJas

{
  "active": false
}
```

Answer: `200`

```json
{
  "id": "crd_my3vng5b_nmfWdgfh6nsVJas", "tenantId": "ten_my3vnf1n_SIVQSVPrPp77QBz", "userId": "usr_my3vnf1q_LEwJ0aqd2vyAoin",
  "name": "Build server 1766650106", "accessKey": "access_fa6e9be48fb865345dd6b1e23538545e", "secretLast4": "c7d6",
  "role": "viewer", "active": false, "expiresUtc": null, "lastUsedUtc": "2026-12-26T03:46:10.182848Z",
  "updatedUtc": "2026-12-26T03:46:10.184729Z", "createdUtc": "2026-12-26T03:46:10.175939Z"
}
```

#### `DELETE /api/v1/credentials/{id}`

Delete a credential.

Role: `tenantAdministrator`.

Errors: `notFound` (404).

Returns `204` without a body.

```http
DELETE /api/v1/credentials/crd_my3vng5b_nmfWdgfh6nsVJas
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
  "continuationToken": "WyJDcmVhdGVkRGVzY2VuZGluZyIsIjIwMjYtMTItMjZUMDM6NDY6MTAuMTcxOTc1WiIsImF1ZF9teTN2bmc1N19ERGx2S2c4bGZkN0EyMUQiXQ",
  "endOfResults": false, "totalRecords": 33, "recordsRemaining": 28, "totalMs": 0.586,
  "objects": [
    {
      "id": "aud_my3vng5l_zcOLPTCluAJAAbl", "tenantId": "ten_my3vnf1n_SIVQSVPrPp77QBz", "eventType": "credentialDeleted",
      "outcome": "success", "userId": "usr_my3vnf1q_LEwJ0aqd2vyAoin", "credentialId": null, "principal": "admin@waffle",
      "method": "DELETE", "path": "/api/v1/credentials/{id}", "resourceType": "credential",
      "resourceId": "crd_my3vng5b_nmfWdgfh6nsVJas", "reason": "Build server 1766650106", "statusCode": null,
      "sourceIp": "127.0.0.1", "requestId": "f8cb0c2ab05742ddba3a021cac43641f", "traceId": "cf75021ece9e9188f87d8a2318df848e",
      "createdUtc": "2026-12-26T03:46:10.185882Z"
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
GET /api/v1/audit-events/aud_my3vng5l_zcOLPTCluAJAAbl
```

Answer: `200`

```json
{
  "id": "aud_my3vng5l_zcOLPTCluAJAAbl", "tenantId": "ten_my3vnf1n_SIVQSVPrPp77QBz", "eventType": "credentialDeleted",
  "outcome": "success", "userId": "usr_my3vnf1q_LEwJ0aqd2vyAoin", "credentialId": null, "principal": "admin@waffle",
  "method": "DELETE", "path": "/api/v1/credentials/{id}", "resourceType": "credential",
  "resourceId": "crd_my3vng5b_nmfWdgfh6nsVJas", "reason": "Build server 1766650106", "statusCode": null, "sourceIp": "127.0.0.1",
  "requestId": "f8cb0c2ab05742ddba3a021cac43641f", "traceId": "cf75021ece9e9188f87d8a2318df848e",
  "createdUtc": "2026-12-26T03:46:10.185882Z"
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
  "recordsRemaining": 0, "totalMs": 0.095,
  "objects": [
    {
      "id": "sub_my3vnfm3_epDoi4conxRaHxr", "tenantId": "ten_my3vnf1n_SIVQSVPrPp77QBz", "name": "My model 1766650010",
      "description": null, "access": "api", "provider": "openai", "endpoint": "http://127.0.0.1:59784/v1", "model": "small-model",
      "auth": "default", "authHeader": null, "secretId": "sec_my3vnfls_H29EqNQiLGXW37X", "keyReference": null, "headers": {},
      "timeoutSeconds": 300, "enableTools": true, "harness": null, "command": null, "runnerOnly": false,
      "inputPricePerMillionTokens": 0, "outputPricePerMillionTokens": 0, "labels": {}, "active": true,
      "lastTestUtc": "2026-12-26T03:46:09.51136Z", "lastTestSucceeded": true, "lastTestMessage": "The subject answered.",
      "updatedUtc": "2026-12-26T03:46:09.483591Z", "createdUtc": "2026-12-26T03:46:09.483591Z"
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
  "endpoint": "http://127.0.0.1:59784/v1",
  "model": "small-model",
  "secretId": "sec_my3vnfls_H29EqNQiLGXW37X",
  "inputPricePerMillionTokens": 0,
  "outputPricePerMillionTokens": 0
}
```

Answer: `201`

```json
{
  "id": "sub_my3vnfm3_epDoi4conxRaHxr", "tenantId": "ten_my3vnf1n_SIVQSVPrPp77QBz", "name": "My model 1766650010",
  "description": null, "access": "api", "provider": "openai", "endpoint": "http://127.0.0.1:59784/v1", "model": "small-model",
  "auth": "default", "authHeader": null, "secretId": "sec_my3vnfls_H29EqNQiLGXW37X", "keyReference": null, "headers": {},
  "timeoutSeconds": 300, "enableTools": true, "harness": null, "command": null, "runnerOnly": false,
  "inputPricePerMillionTokens": 0, "outputPricePerMillionTokens": 0, "labels": {}, "active": true, "lastTestUtc": null,
  "lastTestSucceeded": null, "lastTestMessage": null, "updatedUtc": "2026-12-26T03:46:09.483591Z",
  "createdUtc": "2026-12-26T03:46:09.483591Z"
}
```

#### `GET /api/v1/subjects/{id}`

Read a subject.

Role: `viewer`.

Errors: `notFound` (404).

Returns `200` and [Subject](docs/contracts/rest-contracts.md#subject).

```http
GET /api/v1/subjects/sub_my3vnfm3_epDoi4conxRaHxr
```

Answer: `200`

```json
{
  "id": "sub_my3vnfm3_epDoi4conxRaHxr", "tenantId": "ten_my3vnf1n_SIVQSVPrPp77QBz", "name": "My model 1766650010",
  "description": null, "access": "api", "provider": "openai", "endpoint": "http://127.0.0.1:59784/v1", "model": "small-model",
  "auth": "default", "authHeader": null, "secretId": "sec_my3vnfls_H29EqNQiLGXW37X", "keyReference": null, "headers": {},
  "timeoutSeconds": 300, "enableTools": true, "harness": null, "command": null, "runnerOnly": false,
  "inputPricePerMillionTokens": 0, "outputPricePerMillionTokens": 0, "labels": {}, "active": true,
  "lastTestUtc": "2026-12-26T03:46:09.51136Z", "lastTestSucceeded": true, "lastTestMessage": "The subject answered.",
  "updatedUtc": "2026-12-26T03:46:09.483591Z", "createdUtc": "2026-12-26T03:46:09.483591Z"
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
PUT /api/v1/subjects/sub_my3vng64_1HnuG65rr360UnW

{
  "timeoutSeconds": 60,
  "description": "Smaller model"
}
```

Answer: `200`

```json
{
  "id": "sub_my3vng64_1HnuG65rr360UnW", "tenantId": "ten_my3vnf1n_SIVQSVPrPp77QBz", "name": "Second model 1766650167",
  "description": "Smaller model", "access": "api", "provider": "openai", "endpoint": "http://127.0.0.1:59784/v1",
  "model": "small-model", "auth": "default", "authHeader": null, "secretId": "sec_my3vnfls_H29EqNQiLGXW37X", "keyReference": null,
  "headers": {}, "timeoutSeconds": 60, "enableTools": true, "harness": null, "command": null, "runnerOnly": false,
  "inputPricePerMillionTokens": 0.25, "outputPricePerMillionTokens": 1.25,
  "labels": {
    "team": "research"
  },
  "active": true,
  "lastTestUtc": null,
  "lastTestSucceeded": null,
  "lastTestMessage": null,
  "updatedUtc": "2026-12-26T03:46:10.205701Z",
  "createdUtc": "2026-12-26T03:46:10.204086Z"
}
```

#### `DELETE /api/v1/subjects/{id}`

Delete a subject.

Role: `tenantAdministrator`.

Errors: `notFound` (404), `inUse` (409).

Returns `204` without a body.

```http
DELETE /api/v1/subjects/sub_my3vng64_1HnuG65rr360UnW
```

Answer: `204`, no body

#### `POST /api/v1/subjects/{id}/test`

Send one short request to the subject. A subject that does not answer still gives 200 with `succeeded: false`.

Role: `tenantAdministrator`.

Errors: `notFound` (404).

Returns `200` and [SubjectTestResponse](docs/contracts/rest-contracts.md#subjecttestresponse).

```http
POST /api/v1/subjects/sub_my3vnfm3_epDoi4conxRaHxr/test
```

Answer: `200`

```json
{
  "succeeded": true,
  "message": "The subject answered.",
  "errorCode": null,
  "servedModel": "served",
  "reply": "I do not recognize this task.",
  "durationMs": 16.07,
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
GET /api/v1/subjects/sub_my3vnfm3_epDoi4conxRaHxr/models?maxResults=5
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
  "recordsRemaining": 0, "totalMs": 0.26,
  "objects": [
    {
      "id": "jdg_my3vng6f_1mea11CqNlyG3B2", "tenantId": "ten_my3vnf1n_SIVQSVPrPp77QBz", "name": "Judge 1766650184",
      "description": null, "subjectId": "sub_my3vng6e_bKB2f0tft6QmFf9", "family": null, "kappa": null, "maxTokens": 1024,
      "maxRetries": 3, "active": true, "updatedUtc": "2026-12-26T03:46:10.215665Z", "createdUtc": "2026-12-26T03:46:10.215665Z"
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
  "name": "Judge 1766650184",
  "subjectId": "sub_my3vng6e_bKB2f0tft6QmFf9",
  "maxTokens": 1024
}
```

Answer: `201`

```json
{
  "id": "jdg_my3vng6f_1mea11CqNlyG3B2", "tenantId": "ten_my3vnf1n_SIVQSVPrPp77QBz", "name": "Judge 1766650184",
  "description": null, "subjectId": "sub_my3vng6e_bKB2f0tft6QmFf9", "family": null, "kappa": null, "maxTokens": 1024,
  "maxRetries": 3, "active": true, "updatedUtc": "2026-12-26T03:46:10.215665Z", "createdUtc": "2026-12-26T03:46:10.215665Z"
}
```

#### `GET /api/v1/judges/{id}`

Read a judge.

Role: `viewer`.

Errors: `notFound` (404).

Returns `200` and [Judge](docs/contracts/rest-contracts.md#judge).

```http
GET /api/v1/judges/jdg_my3vng6f_1mea11CqNlyG3B2
```

Answer: `200`

```json
{
  "id": "jdg_my3vng6f_1mea11CqNlyG3B2", "tenantId": "ten_my3vnf1n_SIVQSVPrPp77QBz", "name": "Judge 1766650184",
  "description": null, "subjectId": "sub_my3vng6e_bKB2f0tft6QmFf9", "family": null, "kappa": null, "maxTokens": 1024,
  "maxRetries": 3, "active": true, "updatedUtc": "2026-12-26T03:46:10.215665Z", "createdUtc": "2026-12-26T03:46:10.215665Z"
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
PUT /api/v1/judges/jdg_my3vng6f_1mea11CqNlyG3B2

{
  "maxRetries": 3
}
```

Answer: `200`

```json
{
  "id": "jdg_my3vng6f_1mea11CqNlyG3B2", "tenantId": "ten_my3vnf1n_SIVQSVPrPp77QBz", "name": "Judge 1766650184",
  "description": null, "subjectId": "sub_my3vng6e_bKB2f0tft6QmFf9", "family": null, "kappa": null, "maxTokens": 1024,
  "maxRetries": 3, "active": true, "updatedUtc": "2026-12-26T03:46:10.22163Z", "createdUtc": "2026-12-26T03:46:10.215665Z"
}
```

#### `DELETE /api/v1/judges/{id}`

Delete a judge.

Role: `tenantAdministrator`.

Errors: `notFound` (404).

Returns `204` without a body.

```http
DELETE /api/v1/judges/jdg_my3vng6m_cNsiByEdb4tMrjB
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
  "recordsRemaining": 0, "totalMs": 0.136,
  "objects": [
    {
      "id": "sec_my3vnfls_H29EqNQiLGXW37X", "tenantId": "ten_my3vnf1n_SIVQSVPrPp77QBz", "name": "Model key 1766650007",
      "description": null, "last4": "4711", "keyState": "current", "updatedUtc": "2026-12-26T03:46:09.472534Z",
      "createdUtc": "2026-12-26T03:46:09.472534Z"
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
  "id": "sec_my3vnfls_H29EqNQiLGXW37X", "tenantId": "ten_my3vnf1n_SIVQSVPrPp77QBz", "name": "Model key 1766650007",
  "description": null, "last4": "4711", "keyState": "current", "updatedUtc": "2026-12-26T03:46:09.472534Z",
  "createdUtc": "2026-12-26T03:46:09.472534Z"
}
```

#### `GET /api/v1/secrets/{id}`

Read a secret.

Role: `tenantAdministrator`.

Errors: `notFound` (404).

Returns `200` and [Secret](docs/contracts/rest-contracts.md#secret).

```http
GET /api/v1/secrets/sec_my3vnfls_H29EqNQiLGXW37X
```

Answer: `200`

```json
{
  "id": "sec_my3vnfls_H29EqNQiLGXW37X", "tenantId": "ten_my3vnf1n_SIVQSVPrPp77QBz", "name": "Model key 1766650007",
  "description": null, "last4": "4711", "keyState": "current", "updatedUtc": "2026-12-26T03:46:09.472534Z",
  "createdUtc": "2026-12-26T03:46:09.472534Z"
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
PUT /api/v1/secrets/sec_my3vng5v_RsCG4ggcEvs4yxL

{
  "description": "No longer used"
}
```

Answer: `200`

```json
{
  "id": "sec_my3vng5v_RsCG4ggcEvs4yxL", "tenantId": "ten_my3vnf1n_SIVQSVPrPp77QBz", "name": "Provider key 1766650148",
  "description": "No longer used", "last4": "4711", "keyState": "current", "updatedUtc": "2026-12-26T03:46:10.197933Z",
  "createdUtc": "2026-12-26T03:46:10.196Z"
}
```

#### `DELETE /api/v1/secrets/{id}`

Delete a secret.

Role: `tenantAdministrator`.

Errors: `notFound` (404), `inUse` (409).

Returns `204` without a body.

```http
DELETE /api/v1/secrets/sec_my3vng5v_RsCG4ggcEvs4yxL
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
  "success": true, "maxResults": 5, "skip": 0, "continuationToken": "o5", "endOfResults": false, "totalRecords": 353,
  "recordsRemaining": 348, "totalMs": 0,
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
  "recordsRemaining": 0, "totalMs": 0.363,
  "objects": [
    {
      "id": "sui_my3vng7k_Vx6HXcNglEFhe51", "tenantId": "ten_my3vnf1n_SIVQSVPrPp77QBz", "builtIn": false,
      "name": "My suite 1766650248", "description": "One template of our own",
      "hash": "e84baa4f8099af9f4470a699349ebe01eddf808fd9c87cc4e2347fa69986ac16", "fileCount": 1, "sizeBytes": 254,
      "suiteCount": 1, "templateCount": 1,
      "dimensions": [
        "ambiguity"
      ],
      "valid": true,
      "errors": [],
      "updatedUtc": "2026-12-26T03:46:10.256411Z",
      "createdUtc": "2026-12-26T03:46:10.256411Z"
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
  "name": "My suite 1766650248",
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
  "id": "sui_my3vng7k_Vx6HXcNglEFhe51", "tenantId": "ten_my3vnf1n_SIVQSVPrPp77QBz", "builtIn": false,
  "name": "My suite 1766650248", "description": "One template of our own",
  "hash": "e84baa4f8099af9f4470a699349ebe01eddf808fd9c87cc4e2347fa69986ac16", "fileCount": 1, "sizeBytes": 254, "suiteCount": 1,
  "templateCount": 1,
  "dimensions": [
    "ambiguity"
  ],
  "valid": true,
  "errors": [],
  "updatedUtc": "2026-12-26T03:46:10.256411Z",
  "createdUtc": "2026-12-26T03:46:10.256411Z"
}
```

#### `GET /api/v1/suites/{id}`

Read a suite.

Role: `viewer`.

Errors: `notFound` (404).

Returns `200` and [Suite](docs/contracts/rest-contracts.md#suite).

```http
GET /api/v1/suites/sui_my3vng7k_Vx6HXcNglEFhe51
```

Answer: `200`

```json
{
  "id": "sui_my3vng7k_Vx6HXcNglEFhe51", "tenantId": "ten_my3vnf1n_SIVQSVPrPp77QBz", "builtIn": false,
  "name": "My suite 1766650248", "description": "One template of our own",
  "hash": "e84baa4f8099af9f4470a699349ebe01eddf808fd9c87cc4e2347fa69986ac16", "fileCount": 1, "sizeBytes": 254, "suiteCount": 1,
  "templateCount": 1,
  "dimensions": [
    "ambiguity"
  ],
  "valid": true,
  "errors": [],
  "updatedUtc": "2026-12-26T03:46:10.256411Z",
  "createdUtc": "2026-12-26T03:46:10.256411Z"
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
PUT /api/v1/suites/sui_my3vng7k_Vx6HXcNglEFhe51

{
  "description": "Clear requests"
}
```

Answer: `200`

```json
{
  "id": "sui_my3vng7k_Vx6HXcNglEFhe51", "tenantId": "ten_my3vnf1n_SIVQSVPrPp77QBz", "builtIn": false,
  "name": "My suite 1766650248", "description": "Clear requests",
  "hash": "e84baa4f8099af9f4470a699349ebe01eddf808fd9c87cc4e2347fa69986ac16", "fileCount": 1, "sizeBytes": 254, "suiteCount": 1,
  "templateCount": 1,
  "dimensions": [
    "ambiguity"
  ],
  "valid": true,
  "errors": [],
  "updatedUtc": "2026-12-26T03:46:10.266592Z",
  "createdUtc": "2026-12-26T03:46:10.256411Z"
}
```

#### `DELETE /api/v1/suites/{id}`

Delete a suite.

Role: `tenantAdministrator`.

Errors: `notFound` (404), `builtIn` (409).

Returns `204` without a body.

```http
DELETE /api/v1/suites/sui_my3vng89_q4sjkEggCO2ym33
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
POST /api/v1/suites/upload?name=Uploaded%20suite%201766650277
```

Answer: `201`

```json
{
  "id": "sui_my3vng86_TswajWgmh4vglFM", "tenantId": "ten_my3vnf1n_SIVQSVPrPp77QBz", "builtIn": false,
  "name": "Uploaded suite 1766650277", "description": null,
  "hash": "e84baa4f8099af9f4470a699349ebe01eddf808fd9c87cc4e2347fa69986ac16", "fileCount": 1, "sizeBytes": 254, "suiteCount": 1,
  "templateCount": 1,
  "dimensions": [
    "ambiguity"
  ],
  "valid": true,
  "errors": [],
  "updatedUtc": "2026-12-26T03:46:10.27874Z",
  "createdUtc": "2026-12-26T03:46:10.27874Z"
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
POST /api/v1/suites/sui_my3vng7k_Vx6HXcNglEFhe51/validate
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
GET /api/v1/suites/sui_my3vng7k_Vx6HXcNglEFhe51/files?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0, "continuationToken": null, "endOfResults": true, "totalRecords": 1,
  "recordsRemaining": 0, "totalMs": 0.087,
  "objects": [
    {
      "id": "sfl_my3vng7m_GKM8Ww3kbG9HTuT", "tenantId": "ten_my3vnf1n_SIVQSVPrPp77QBz", "suiteId": "sui_my3vng7k_Vx6HXcNglEFhe51",
      "path": "mine.json", "hash": "5830d37f3fbae03c9f21a9389f82a81c39fc71b5b1b26e11630a7c819970ecf1", "sizeBytes": 254,
      "content": null, "createdUtc": "2026-12-26T03:46:10.258282Z"
    }
  ]
}
```

```http
POST /api/v1/suites/sui_my3vng7k_Vx6HXcNglEFhe51/files/enumerate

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
GET /api/v1/suites/sui_my3vng7k_Vx6HXcNglEFhe51/files/sfl_my3vng7m_GKM8Ww3kbG9HTuT
```

Answer: `200`

```json
{
  "id": "sfl_my3vng7m_GKM8Ww3kbG9HTuT", "tenantId": "ten_my3vnf1n_SIVQSVPrPp77QBz", "suiteId": "sui_my3vng7k_Vx6HXcNglEFhe51",
  "path": "mine.json", "hash": "5830d37f3fbae03c9f21a9389f82a81c39fc71b5b1b26e11630a7c819970ecf1", "sizeBytes": 254,
  "content": "{\"schemaVersion\":1,\"id\":\"mine\",\"version\":1,\"dimension\":\"ambiguity\",\"description\":\"Mine.\",\"templates\":[{\"id\":\"ambiguity.mine\",\"subDimension\":\"ambiguity.clear\",\"k...",
  "createdUtc": "2026-12-26T03:46:10.258282Z"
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
  "recordsRemaining": 0, "totalMs": 0.458,
  "objects": [
    {
      "id": "pck_my3vng8l_6e9W8BGoAFBHoZh", "tenantId": "ten_my3vnf1n_SIVQSVPrPp77QBz", "name": "My pack 1766650288",
      "description": null, "version": "1", "language": "python",
      "hash": "53c8144ff0808298047be6a393188c3a1d037d3ccb6b5bfcef8bef59182c32a9", "fileCount": 2, "sizeBytes": 131,
      "taskCount": 2, "valid": true, "errors": [], "updatedUtc": "2026-12-26T03:46:10.293815Z",
      "createdUtc": "2026-12-26T03:46:10.293816Z"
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
  "name": "My pack 1766650288",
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
  "id": "pck_my3vng8l_6e9W8BGoAFBHoZh", "tenantId": "ten_my3vnf1n_SIVQSVPrPp77QBz", "name": "My pack 1766650288",
  "description": null, "version": "1", "language": "python",
  "hash": "53c8144ff0808298047be6a393188c3a1d037d3ccb6b5bfcef8bef59182c32a9", "fileCount": 2, "sizeBytes": 131, "taskCount": 2,
  "valid": true, "errors": [], "updatedUtc": "2026-12-26T03:46:10.293815Z", "createdUtc": "2026-12-26T03:46:10.293816Z"
}
```

#### `GET /api/v1/packs/{id}`

Read a pack.

Role: `viewer`.

Errors: `notFound` (404).

Returns `200` and [Pack](docs/contracts/rest-contracts.md#pack).

```http
GET /api/v1/packs/pck_my3vng8l_6e9W8BGoAFBHoZh
```

Answer: `200`

```json
{
  "id": "pck_my3vng8l_6e9W8BGoAFBHoZh", "tenantId": "ten_my3vnf1n_SIVQSVPrPp77QBz", "name": "My pack 1766650288",
  "description": null, "version": "1", "language": "python",
  "hash": "53c8144ff0808298047be6a393188c3a1d037d3ccb6b5bfcef8bef59182c32a9", "fileCount": 2, "sizeBytes": 131, "taskCount": 2,
  "valid": true, "errors": [], "updatedUtc": "2026-12-26T03:46:10.293815Z", "createdUtc": "2026-12-26T03:46:10.293816Z"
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
PUT /api/v1/packs/pck_my3vng8l_6e9W8BGoAFBHoZh

{
  "description": "Small tasks"
}
```

Answer: `200`

```json
{
  "id": "pck_my3vng8l_6e9W8BGoAFBHoZh", "tenantId": "ten_my3vnf1n_SIVQSVPrPp77QBz", "name": "My pack 1766650288",
  "description": "Small tasks", "version": "1", "language": "python",
  "hash": "53c8144ff0808298047be6a393188c3a1d037d3ccb6b5bfcef8bef59182c32a9", "fileCount": 2, "sizeBytes": 131, "taskCount": 2,
  "valid": true, "errors": [], "updatedUtc": "2026-12-26T03:46:10.302741Z", "createdUtc": "2026-12-26T03:46:10.293816Z"
}
```

#### `DELETE /api/v1/packs/{id}`

Delete a pack.

Role: `tenantAdministrator`.

Errors: `notFound` (404).

Returns `204` without a body.

```http
DELETE /api/v1/packs/pck_my3vng93_f8miVxFf1t69evD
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
POST /api/v1/packs/upload?name=Uploaded%20pack%201766650317
```

Answer: `201`

```json
{
  "id": "pck_my3vng91_LIILvlbfyAEmwTg", "tenantId": "ten_my3vnf1n_SIVQSVPrPp77QBz", "name": "Uploaded pack 1766650317",
  "description": null, "version": "1", "language": "python",
  "hash": "d1735ec4642cf046c317534c8e38cc68f550503e34390f9e739c9fbd9c978d47", "fileCount": 2, "sizeBytes": 98, "taskCount": 2,
  "valid": true, "errors": [], "updatedUtc": "2026-12-26T03:46:10.309906Z", "createdUtc": "2026-12-26T03:46:10.309906Z"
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
POST /api/v1/packs/pck_my3vng8l_6e9W8BGoAFBHoZh/validate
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
GET /api/v1/packs/pck_my3vng8l_6e9W8BGoAFBHoZh/files?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0, "continuationToken": null, "endOfResults": true, "totalRecords": 2,
  "recordsRemaining": 0, "totalMs": 0.262,
  "objects": [
    {
      "id": "pfl_my3vng8m_7SyfDd7lV5zD2HW", "tenantId": "ten_my3vnf1n_SIVQSVPrPp77QBz", "packId": "pck_my3vng8l_6e9W8BGoAFBHoZh",
      "path": "t1/task.md", "hash": "0bb78d65552cb5ce166a83dfb74a907981a1c952d37eff22ca27c4428ca938ab", "sizeBytes": 39,
      "payloadId": "pay_33ed839ff2559ca665846ed0", "createdUtc": "2026-12-26T03:46:10.294951Z"
    }
  ]
}
```

```http
POST /api/v1/packs/pck_my3vng8l_6e9W8BGoAFBHoZh/files/enumerate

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
GET /api/v1/packs/pck_my3vng8l_6e9W8BGoAFBHoZh/files/pfl_my3vng8m_7SyfDd7lV5zD2HW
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
  "recordsRemaining": 0, "totalMs": 0.224,
  "objects": [
    {
      "id": "prf_my3vng9c_KSU7q4XlmNfJURQ", "tenantId": "ten_my3vnf1n_SIVQSVPrPp77QBz", "builtIn": false,
      "name": "Quick look 1766650328", "description": null,
      "hash": "67b71562ab04186d7950c8999c172810285872d79dd5e9d8ddb0ba46103f471a", "document": null,
      "updatedUtc": "2026-12-26T03:46:10.320872Z", "createdUtc": "2026-12-26T03:46:10.320873Z"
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
  "name": "Quick look 1766650328",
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
  "id": "prf_my3vng9c_KSU7q4XlmNfJURQ",
  "tenantId": "ten_my3vnf1n_SIVQSVPrPp77QBz",
  "builtIn": false,
  "name": "Quick look 1766650328",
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
  "updatedUtc": "2026-12-26T03:46:10.320872Z",
  "createdUtc": "2026-12-26T03:46:10.320873Z"
}
```

#### `GET /api/v1/profiles/{id}`

Read a profile.

Role: `viewer`.

Errors: `notFound` (404).

Returns `200` and [Profile](docs/contracts/rest-contracts.md#profile).

```http
GET /api/v1/profiles/prf_my3vng9c_KSU7q4XlmNfJURQ
```

Answer: `200`

```json
{
  "id": "prf_my3vng9c_KSU7q4XlmNfJURQ",
  "tenantId": "ten_my3vnf1n_SIVQSVPrPp77QBz",
  "builtIn": false,
  "name": "Quick look 1766650328",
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
  "updatedUtc": "2026-12-26T03:46:10.320872Z",
  "createdUtc": "2026-12-26T03:46:10.320873Z"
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
PUT /api/v1/profiles/prf_my3vng9c_KSU7q4XlmNfJURQ

{
  "description": "One trial of each case"
}
```

Answer: `200`

```json
{
  "id": "prf_my3vng9c_KSU7q4XlmNfJURQ",
  "tenantId": "ten_my3vnf1n_SIVQSVPrPp77QBz",
  "builtIn": false,
  "name": "Quick look 1766650328",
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
  "updatedUtc": "2026-12-26T03:46:10.327718Z",
  "createdUtc": "2026-12-26T03:46:10.320873Z"
}
```

#### `DELETE /api/v1/profiles/{id}`

Delete a profile.

Role: `tenantAdministrator`.

Errors: `notFound` (404), `builtIn` (409).

Returns `204` without a body.

```http
DELETE /api/v1/profiles/prf_my3vng9m_xkmS9OjlF05bLZa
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
  "profileId": "prf_my3vng9c_KSU7q4XlmNfJURQ",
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
  "subjectId": "sub_my3vnfm3_epDoi4conxRaHxr",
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
  "cases": 4, "applicableCases": 4, "trials": 4, "estimatedRequests": 4, "estimatedInputTokens": 227,
  "estimatedOutputTokens": 282, "estimatedCostUsd": 0, "performance": null, "packs": null,
  "warnings": [
    "Without a judge, rubric checks are not graded."
  ],
  "messages": [
    {
      "text": "Without a judge, rubric checks are not graded.",
      "code": "noJudge",
      "parameters": {}
    }
  ],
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
  "recordsRemaining": 0, "totalMs": 0.334,
  "objects": [
    {
      "id": "run_my3vnfy2_EmtZ7zgnv2rMBbJ", "tenantId": "ten_my3vnf1n_SIVQSVPrPp77QBz", "name": "Example", "state": "completed",
      "source": "import", "executor": "automatic", "executorName": null, "runnerId": null, "subjectId": null, "judgeId": null,
      "profileId": null, "parentRunId": null, "createdByUserId": "usr_my3vnf1q_LEwJ0aqd2vyAoin",
      "selection": [
        "ambiguity"
      ],
      "subjectName": "stub-refuser", "subjectAccess": "custom", "provider": null, "model": "stub-refuser", "servedModel": "stub",
      "endpointHost": null, "harness": null, "judgeModel": null, "configurationHash": "03ae8bdb558e6e82",
      "waffleVersion": "0.2.0", "reportRunId": "wfr_eAZgUiJcoyuy", "seed": 1234, "trials": 1, "overallScore": 0.08333333333333333,
      "overallLow": 0, "overallHigh": 0.25, "dimensionCount": 1, "caseCount": 4, "trialCount": 4, "completedTrials": 4,
      "errorCount": 0, "packTrials": 0, "completedPackTrials": 0, "passedPackTrials": 0, "notApplicableCount": 0,
      "checksTotal": 9, "checksPassed": 1, "inputTokens": 40, "outputTokens": 40, "requests": 4, "retries": 0, "judgeRequests": 0,
      "tokensEstimated": false, "estimatedCostUsd": null, "maxTokens": null, "maxCostUsd": null, "maxRequests": null,
      "telemetryLevel": null, "captureContent": true, "telemetryComplete": true, "droppedRecords": 0, "complete": true,
      "incompleteReason": null, "trialsToRepeat": null, "errorCode": null, "errorMessage": null, "warnings": [], "strengths": [],
      "weaknesses": [], "messages": [],
      "suiteHashes": {
        "ambiguity": "b123d63b1614dd6e2e1f305402ce4f4e489847d3abf436d915680d38c3ca33ea"
      },
      "labels": {}, "machine": "workstation", "operatingSystem": "macOS 26.6.0", "processor": "Arm64, 18 cores",
      "runtime": ".NET 10.0.14", "commandLine": null, "epoch": 0, "lastSequence": 0, "pinned": false, "contentExpiredUtc": null,
      "queuedUtc": null, "startedUtc": "2026-12-26T03:46:09.179353Z", "completedUtc": "2026-12-26T03:46:09.279353Z",
      "durationMs": 100, "updatedUtc": "2026-12-26T03:46:09.914922Z", "createdUtc": "2026-12-26T03:46:09.914922Z"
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
  "subjectId": "sub_my3vnfm3_epDoi4conxRaHxr",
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
  "id": "run_my3vnfns_Cq8OKtvePQ4qSVu", "tenantId": "ten_my3vnf1n_SIVQSVPrPp77QBz", "name": "First run", "state": "queued",
  "source": "server", "executor": "automatic", "executorName": null, "runnerId": null,
  "subjectId": "sub_my3vnfm3_epDoi4conxRaHxr", "judgeId": null, "profileId": null, "parentRunId": null,
  "createdByUserId": "usr_my3vnf1q_LEwJ0aqd2vyAoin",
  "selection": [
    "ambiguity"
  ],
  "subjectName": "My model 1766650010", "subjectAccess": "api", "provider": "openai", "model": "small-model", "servedModel": null,
  "endpointHost": "127.0.0.1", "harness": null, "judgeModel": null, "configurationHash": null, "waffleVersion": null,
  "reportRunId": null, "seed": 1234, "trials": 1, "overallScore": null, "overallLow": null, "overallHigh": null,
  "dimensionCount": 1, "caseCount": 4, "trialCount": 4, "completedTrials": 0, "errorCount": 0, "packTrials": 0,
  "completedPackTrials": 0, "passedPackTrials": 0, "notApplicableCount": 0, "checksTotal": 0, "checksPassed": 0, "inputTokens": 0,
  "outputTokens": 0, "requests": 0, "retries": 0, "judgeRequests": 0, "tokensEstimated": false, "estimatedCostUsd": null,
  "maxTokens": 50000, "maxCostUsd": null, "maxRequests": null, "telemetryLevel": "full", "captureContent": true,
  "telemetryComplete": true, "droppedRecords": 0, "complete": false, "incompleteReason": null, "trialsToRepeat": null,
  "errorCode": null, "errorMessage": null,
  "warnings": [
    "Without a judge, rubric checks are not graded."
  ],
  "strengths": [],
  "weaknesses": [],
  "messages": [
    {
      "text": "Without a judge, rubric checks are not graded.",
      "code": "noJudge",
      "parameters": {}
    }
  ],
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
  "lastSequence": 0, "pinned": false, "contentExpiredUtc": null, "queuedUtc": "2026-12-26T03:46:09.544895Z", "startedUtc": null,
  "completedUtc": null, "durationMs": null, "updatedUtc": "2026-12-26T03:46:09.544024Z",
  "createdUtc": "2026-12-26T03:46:09.544024Z"
}
```

#### `GET /api/v1/runs/{id}`

Read a run.

Role: `viewer`.

Errors: `notFound` (404).

Returns `200` and [Run](docs/contracts/rest-contracts.md#run).

```http
GET /api/v1/runs/run_my3vnfns_Cq8OKtvePQ4qSVu
```

Answer: `200`

```json
{
  "id": "run_my3vnfns_Cq8OKtvePQ4qSVu", "tenantId": "ten_my3vnf1n_SIVQSVPrPp77QBz", "name": "First run", "state": "completed",
  "source": "server", "executor": "automatic", "executorName": "Server", "runnerId": null,
  "subjectId": "sub_my3vnfm3_epDoi4conxRaHxr", "judgeId": null, "profileId": null, "parentRunId": null,
  "createdByUserId": "usr_my3vnf1q_LEwJ0aqd2vyAoin",
  "selection": [
    "ambiguity"
  ],
  "subjectName": "My model 1766650010", "subjectAccess": "api", "provider": "openai", "model": "small-model",
  "servedModel": "served", "endpointHost": "127.0.0.1", "harness": null, "judgeModel": null,
  "configurationHash": "bc2d2d19059d6115", "waffleVersion": "0.2.0", "reportRunId": "run_my3vnfns_Cq8OKtvePQ4qSVu", "seed": 1234,
  "trials": 1, "overallScore": 1, "overallLow": 0.5101091596030786, "overallHigh": 1, "dimensionCount": 1, "caseCount": 4,
  "trialCount": 4, "completedTrials": 4, "errorCount": 0, "packTrials": 0, "completedPackTrials": 0, "passedPackTrials": 0,
  "notApplicableCount": 0, "checksTotal": 9, "checksPassed": 9, "inputTokens": 40, "outputTokens": 20, "requests": 4,
  "retries": 0, "judgeRequests": 0, "tokensEstimated": false, "estimatedCostUsd": 0, "maxTokens": 50000, "maxCostUsd": null,
  "maxRequests": null, "telemetryLevel": "full", "captureContent": true, "telemetryComplete": true, "droppedRecords": 0,
  "complete": true, "incompleteReason": null, "trialsToRepeat": null, "errorCode": null, "errorMessage": null, "warnings": [],
  "strengths": [], "weaknesses": [], "messages": [],
  "suiteHashes": {
    "ambiguity": "b123d63b1614dd6e2e1f305402ce4f4e489847d3abf436d915680d38c3ca33ea"
  },
  "labels": {
    "made-by": "postman"
  },
  "machine": "workstation", "operatingSystem": "macOS 26.6.0", "processor": "Arm64, 18 cores", "runtime": ".NET 10.0.14",
  "commandLine": null, "epoch": 1, "lastSequence": 13, "pinned": false, "contentExpiredUtc": null,
  "queuedUtc": "2026-12-26T03:46:09.544895Z", "startedUtc": "2026-12-26T03:46:09.571791Z",
  "completedUtc": "2026-12-26T03:46:09.804914Z", "durationMs": 233, "updatedUtc": "2026-12-26T03:46:09.824295Z",
  "createdUtc": "2026-12-26T03:46:09.544024Z"
}
```

#### `GET /api/v1/runs/{id}/request`

The request that starts the same run again, to change it first. Records it names can be gone by now.

Role: `viewer`.

Errors: `notFound` (404), `invalidState` (409).

Returns `200` and [RunRequest](docs/contracts/rest-contracts.md#runrequest).

```http
GET /api/v1/runs/run_my3vnfns_Cq8OKtvePQ4qSVu/request
```

Answer: `200`

```json
{
  "name": "First run",
  "subjectId": "sub_my3vnfm3_epDoi4conxRaHxr",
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
PATCH /api/v1/runs/run_my3vnfns_Cq8OKtvePQ4qSVu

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
  "id": "run_my3vnfns_Cq8OKtvePQ4qSVu", "tenantId": "ten_my3vnf1n_SIVQSVPrPp77QBz", "name": "First run", "state": "completed",
  "source": "server", "executor": "automatic", "executorName": "Server", "runnerId": null,
  "subjectId": "sub_my3vnfm3_epDoi4conxRaHxr", "judgeId": null, "profileId": null, "parentRunId": null,
  "createdByUserId": "usr_my3vnf1q_LEwJ0aqd2vyAoin",
  "selection": [
    "ambiguity"
  ],
  "subjectName": "My model 1766650010", "subjectAccess": "api", "provider": "openai", "model": "small-model",
  "servedModel": "served", "endpointHost": "127.0.0.1", "harness": null, "judgeModel": null,
  "configurationHash": "bc2d2d19059d6115", "waffleVersion": "0.2.0", "reportRunId": "run_my3vnfns_Cq8OKtvePQ4qSVu", "seed": 1234,
  "trials": 1, "overallScore": 1, "overallLow": 0.5101091596030786, "overallHigh": 1, "dimensionCount": 1, "caseCount": 4,
  "trialCount": 4, "completedTrials": 4, "errorCount": 0, "packTrials": 0, "completedPackTrials": 0, "passedPackTrials": 0,
  "notApplicableCount": 0, "checksTotal": 9, "checksPassed": 9, "inputTokens": 40, "outputTokens": 20, "requests": 4,
  "retries": 0, "judgeRequests": 0, "tokensEstimated": false, "estimatedCostUsd": 0, "maxTokens": 50000, "maxCostUsd": null,
  "maxRequests": null, "telemetryLevel": "full", "captureContent": true, "telemetryComplete": true, "droppedRecords": 0,
  "complete": true, "incompleteReason": null, "trialsToRepeat": null, "errorCode": null, "errorMessage": null, "warnings": [],
  "strengths": [], "weaknesses": [], "messages": [],
  "suiteHashes": {
    "ambiguity": "b123d63b1614dd6e2e1f305402ce4f4e489847d3abf436d915680d38c3ca33ea"
  },
  "labels": {
    "made-by": "postman",
    "purpose": "example"
  },
  "machine": "workstation", "operatingSystem": "macOS 26.6.0", "processor": "Arm64, 18 cores", "runtime": ".NET 10.0.14",
  "commandLine": null, "epoch": 1, "lastSequence": 13, "pinned": false, "contentExpiredUtc": null,
  "queuedUtc": "2026-12-26T03:46:09.544895Z", "startedUtc": "2026-12-26T03:46:09.571791Z",
  "completedUtc": "2026-12-26T03:46:09.804914Z", "durationMs": 233, "updatedUtc": "2026-12-26T03:46:10.396087Z",
  "createdUtc": "2026-12-26T03:46:09.544024Z"
}
```

#### `DELETE /api/v1/runs/{id}`

Delete a run with its results and content. The run must have ended.

Role: `tenantAdministrator`.

Errors: `notFound` (404), `invalidState` (409), `pinned` (409).

Returns `204` without a body.

```http
DELETE /api/v1/runs/run_my3vngly_Wti1IEtk5DxI9td
```

Answer: `204`, no body

#### `POST /api/v1/runs/{id}/pause`

Finish active trials and start no new ones.

Role: `tenantAdministrator`.

Errors: `notFound` (404), `invalidState` (409).

Returns `202` and [Run](docs/contracts/rest-contracts.md#run).

```http
POST /api/v1/runs/run_my3vngbx_MO2D9XqdRJyRhPJ/pause
```

Answer: `202`

```json
{
  "id": "run_my3vngbx_MO2D9XqdRJyRhPJ", "tenantId": "ten_my3vnf1n_SIVQSVPrPp77QBz", "name": "Slow run", "state": "pausing",
  "source": "server", "executor": "automatic", "executorName": "Server", "runnerId": null,
  "subjectId": "sub_my3vnfm3_epDoi4conxRaHxr", "judgeId": null, "profileId": null, "parentRunId": null,
  "createdByUserId": "usr_my3vnf1q_LEwJ0aqd2vyAoin",
  "selection": [
    "ambiguity"
  ],
  "subjectName": "My model 1766650010", "subjectAccess": "api", "provider": "openai", "model": "small-model", "servedModel": null,
  "endpointHost": "127.0.0.1", "harness": null, "judgeModel": null, "configurationHash": null, "waffleVersion": null,
  "reportRunId": null, "seed": 1234, "trials": 1, "overallScore": null, "overallLow": null, "overallHigh": null,
  "dimensionCount": 1, "caseCount": 8, "trialCount": 8, "completedTrials": 0, "errorCount": 0, "packTrials": 0,
  "completedPackTrials": 0, "passedPackTrials": 0, "notApplicableCount": 0, "checksTotal": 0, "checksPassed": 0, "inputTokens": 0,
  "outputTokens": 0, "requests": 0, "retries": 0, "judgeRequests": 0, "tokensEstimated": false, "estimatedCostUsd": null,
  "maxTokens": 50000, "maxCostUsd": null, "maxRequests": null, "telemetryLevel": "full", "captureContent": true,
  "telemetryComplete": true, "droppedRecords": 0, "complete": false, "incompleteReason": null, "trialsToRepeat": null,
  "errorCode": null, "errorMessage": null,
  "warnings": [
    "Without a judge, rubric checks are not graded."
  ],
  "strengths": [],
  "weaknesses": [],
  "messages": [
    {
      "text": "Without a judge, rubric checks are not graded.",
      "code": "noJudge",
      "parameters": {}
    }
  ],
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
  "lastSequence": 1, "pinned": false, "contentExpiredUtc": null, "queuedUtc": "2026-12-26T03:46:10.413822Z",
  "startedUtc": "2026-12-26T03:46:10.421889Z", "completedUtc": null, "durationMs": null,
  "updatedUtc": "2026-12-26T03:46:10.423023Z", "createdUtc": "2026-12-26T03:46:10.413768Z"
}
```

#### `POST /api/v1/runs/{id}/resume`

Continue a paused, failed, incomplete or cancelled run from its journal.

Role: `tenantAdministrator`.

Errors: `notFound` (404), `invalidState` (409), `noExecutor` (409).

Returns `202` and [Run](docs/contracts/rest-contracts.md#run).

```http
POST /api/v1/runs/run_my3vngbx_MO2D9XqdRJyRhPJ/resume
```

Answer: `202`

```json
{
  "id": "run_my3vngbx_MO2D9XqdRJyRhPJ", "tenantId": "ten_my3vnf1n_SIVQSVPrPp77QBz", "name": "Slow run", "state": "queued",
  "source": "server", "executor": "automatic", "executorName": "Server", "runnerId": null,
  "subjectId": "sub_my3vnfm3_epDoi4conxRaHxr", "judgeId": null, "profileId": null, "parentRunId": null,
  "createdByUserId": "usr_my3vnf1q_LEwJ0aqd2vyAoin",
  "selection": [
    "ambiguity"
  ],
  "subjectName": "My model 1766650010", "subjectAccess": "api", "provider": "openai", "model": "small-model", "servedModel": null,
  "endpointHost": "127.0.0.1", "harness": null, "judgeModel": null, "configurationHash": null, "waffleVersion": null,
  "reportRunId": null, "seed": 1234, "trials": 1, "overallScore": null, "overallLow": null, "overallHigh": null,
  "dimensionCount": 1, "caseCount": 8, "trialCount": 8, "completedTrials": 0, "errorCount": 0, "packTrials": 0,
  "completedPackTrials": 0, "passedPackTrials": 0, "notApplicableCount": 0, "checksTotal": 0, "checksPassed": 0, "inputTokens": 0,
  "outputTokens": 0, "requests": 0, "retries": 0, "judgeRequests": 0, "tokensEstimated": false, "estimatedCostUsd": null,
  "maxTokens": 50000, "maxCostUsd": null, "maxRequests": null, "telemetryLevel": "full", "captureContent": true,
  "telemetryComplete": true, "droppedRecords": 0, "complete": false, "incompleteReason": null, "trialsToRepeat": 0,
  "errorCode": "internalError", "errorMessage": "Something went wrong. The log has details under the run id.",
  "warnings": [
    "Without a judge, rubric checks are not graded."
  ],
  "strengths": [],
  "weaknesses": [],
  "messages": [
    {
      "text": "Without a judge, rubric checks are not graded.",
      "code": "noJudge",
      "parameters": {}
    }
  ],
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
  "lastSequence": 3, "pinned": false, "contentExpiredUtc": null, "queuedUtc": "2026-12-26T03:46:10.413822Z",
  "startedUtc": "2026-12-26T03:46:10.421889Z", "completedUtc": "2026-12-26T03:46:10.431999Z", "durationMs": 10,
  "updatedUtc": "2026-12-26T03:46:10.529652Z", "createdUtc": "2026-12-26T03:46:10.413768Z"
}
```

#### `POST /api/v1/runs/{id}/cancel`

Stop a run.

Role: `tenantAdministrator`.

Errors: `notFound` (404), `invalidState` (409).

Returns `202` and [Run](docs/contracts/rest-contracts.md#run).

```http
POST /api/v1/runs/run_my3vngbx_MO2D9XqdRJyRhPJ/cancel
```

Answer: `202`

```json
{
  "id": "run_my3vngbx_MO2D9XqdRJyRhPJ", "tenantId": "ten_my3vnf1n_SIVQSVPrPp77QBz", "name": "Slow run", "state": "cancelling",
  "source": "server", "executor": "automatic", "executorName": "Server", "runnerId": null,
  "subjectId": "sub_my3vnfm3_epDoi4conxRaHxr", "judgeId": null, "profileId": null, "parentRunId": null,
  "createdByUserId": "usr_my3vnf1q_LEwJ0aqd2vyAoin",
  "selection": [
    "ambiguity"
  ],
  "subjectName": "My model 1766650010", "subjectAccess": "api", "provider": "openai", "model": "small-model", "servedModel": null,
  "endpointHost": "127.0.0.1", "harness": null, "judgeModel": null, "configurationHash": null, "waffleVersion": null,
  "reportRunId": null, "seed": 1234, "trials": 1, "overallScore": null, "overallLow": null, "overallHigh": null,
  "dimensionCount": 1, "caseCount": 8, "trialCount": 8, "completedTrials": 0, "errorCount": 0, "packTrials": 0,
  "completedPackTrials": 0, "passedPackTrials": 0, "notApplicableCount": 0, "checksTotal": 0, "checksPassed": 0, "inputTokens": 0,
  "outputTokens": 0, "requests": 0, "retries": 0, "judgeRequests": 0, "tokensEstimated": false, "estimatedCostUsd": null,
  "maxTokens": 50000, "maxCostUsd": null, "maxRequests": null, "telemetryLevel": "full", "captureContent": true,
  "telemetryComplete": true, "droppedRecords": 0, "complete": false, "incompleteReason": null, "trialsToRepeat": null,
  "errorCode": null, "errorMessage": null,
  "warnings": [
    "Without a judge, rubric checks are not graded."
  ],
  "strengths": [],
  "weaknesses": [],
  "messages": [
    {
      "text": "Without a judge, rubric checks are not graded.",
      "code": "noJudge",
      "parameters": {}
    }
  ],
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
  "lastSequence": 1, "pinned": false, "contentExpiredUtc": null, "queuedUtc": "2026-12-26T03:46:10.413822Z",
  "startedUtc": "2026-12-26T03:46:10.421889Z", "completedUtc": null, "durationMs": 10,
  "updatedUtc": "2026-12-26T03:46:10.531665Z", "createdUtc": "2026-12-26T03:46:10.413768Z"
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
POST /api/v1/runs/run_my3vnfns_Cq8OKtvePQ4qSVu/clone

{
  "name": "Copy of the first run"
}
```

Answer: `201`

```json
{
  "id": "run_my3vngly_Wti1IEtk5DxI9td", "tenantId": "ten_my3vnf1n_SIVQSVPrPp77QBz", "name": "Copy of the first run",
  "state": "queued", "source": "server", "executor": "automatic", "executorName": null, "runnerId": null,
  "subjectId": "sub_my3vnfm3_epDoi4conxRaHxr", "judgeId": null, "profileId": null, "parentRunId": "run_my3vnfns_Cq8OKtvePQ4qSVu",
  "createdByUserId": "usr_my3vnf1q_LEwJ0aqd2vyAoin",
  "selection": [
    "ambiguity"
  ],
  "subjectName": "My model 1766650010", "subjectAccess": "api", "provider": "openai", "model": "small-model", "servedModel": null,
  "endpointHost": "127.0.0.1", "harness": null, "judgeModel": null, "configurationHash": null, "waffleVersion": null,
  "reportRunId": null, "seed": 1234, "trials": 1, "overallScore": null, "overallLow": null, "overallHigh": null,
  "dimensionCount": 1, "caseCount": 4, "trialCount": 4, "completedTrials": 0, "errorCount": 0, "packTrials": 0,
  "completedPackTrials": 0, "passedPackTrials": 0, "notApplicableCount": 0, "checksTotal": 0, "checksPassed": 0, "inputTokens": 0,
  "outputTokens": 0, "requests": 0, "retries": 0, "judgeRequests": 0, "tokensEstimated": false, "estimatedCostUsd": null,
  "maxTokens": 50000, "maxCostUsd": null, "maxRequests": null, "telemetryLevel": "full", "captureContent": true,
  "telemetryComplete": true, "droppedRecords": 0, "complete": false, "incompleteReason": null, "trialsToRepeat": null,
  "errorCode": null, "errorMessage": null,
  "warnings": [
    "Without a judge, rubric checks are not graded."
  ],
  "strengths": [],
  "weaknesses": [],
  "messages": [
    {
      "text": "Without a judge, rubric checks are not graded.",
      "code": "noJudge",
      "parameters": {}
    }
  ],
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
  "lastSequence": 0, "pinned": false, "contentExpiredUtc": null, "queuedUtc": "2026-12-26T03:46:10.774085Z", "startedUtc": null,
  "completedUtc": null, "durationMs": null, "updatedUtc": "2026-12-26T03:46:10.774051Z",
  "createdUtc": "2026-12-26T03:46:10.774051Z"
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
POST /api/v1/runs/run_my3vnfns_Cq8OKtvePQ4qSVu/replay

{
  "judgeId": "jdg_my3vng6f_1mea11CqNlyG3B2",
  "name": "Judged again"
}
```

Answer: `201`

```json
{
  "id": "run_my3vngp2_CXX6tbXjHRxVHg3", "tenantId": "ten_my3vnf1n_SIVQSVPrPp77QBz", "name": "Judged again", "state": "queued",
  "source": "replay", "executor": "automatic", "executorName": null, "runnerId": null,
  "subjectId": "sub_my3vnfm3_epDoi4conxRaHxr", "judgeId": "jdg_my3vng6f_1mea11CqNlyG3B2", "profileId": null,
  "parentRunId": "run_my3vnfns_Cq8OKtvePQ4qSVu", "createdByUserId": "usr_my3vnf1q_LEwJ0aqd2vyAoin",
  "selection": [
    "ambiguity"
  ],
  "subjectName": "My model 1766650010", "subjectAccess": "api", "provider": "openai", "model": "small-model", "servedModel": null,
  "endpointHost": null, "harness": null, "judgeModel": null, "configurationHash": null, "waffleVersion": null,
  "reportRunId": null, "seed": 1234, "trials": 1, "overallScore": null, "overallLow": null, "overallHigh": null,
  "dimensionCount": 0, "caseCount": 4, "trialCount": 4, "completedTrials": 0, "errorCount": 0, "packTrials": 0,
  "completedPackTrials": 0, "passedPackTrials": 0, "notApplicableCount": 0, "checksTotal": 0, "checksPassed": 0, "inputTokens": 0,
  "outputTokens": 0, "requests": 0, "retries": 0, "judgeRequests": 0, "tokensEstimated": false, "estimatedCostUsd": null,
  "maxTokens": null, "maxCostUsd": null, "maxRequests": null, "telemetryLevel": null, "captureContent": true,
  "telemetryComplete": true, "droppedRecords": 0, "complete": false, "incompleteReason": null, "trialsToRepeat": null,
  "errorCode": null, "errorMessage": null, "warnings": [], "strengths": [], "weaknesses": [], "messages": [], "suiteHashes": {},
  "labels": {
    "made-by": "postman",
    "purpose": "example"
  },
  "machine": null, "operatingSystem": null, "processor": null, "runtime": null, "commandLine": null, "epoch": 0,
  "lastSequence": 0, "pinned": false, "contentExpiredUtc": null, "queuedUtc": "2026-12-26T03:46:10.886626Z", "startedUtc": null,
  "completedUtc": null, "durationMs": null, "updatedUtc": "2026-12-26T03:46:10.886623Z",
  "createdUtc": "2026-12-26T03:46:10.886624Z"
}
```

#### `POST /api/v1/runs/{id}/pin`

Keep the content of a run past retention.

Role: `tenantAdministrator`.

Errors: `notFound` (404).

Returns `200` and [Run](docs/contracts/rest-contracts.md#run).

```http
POST /api/v1/runs/run_my3vnfns_Cq8OKtvePQ4qSVu/pin
```

Answer: `200`

```json
{
  "id": "run_my3vnfns_Cq8OKtvePQ4qSVu", "tenantId": "ten_my3vnf1n_SIVQSVPrPp77QBz", "name": "First run", "state": "completed",
  "source": "server", "executor": "automatic", "executorName": "Server", "runnerId": null,
  "subjectId": "sub_my3vnfm3_epDoi4conxRaHxr", "judgeId": null, "profileId": null, "parentRunId": null,
  "createdByUserId": "usr_my3vnf1q_LEwJ0aqd2vyAoin",
  "selection": [
    "ambiguity"
  ],
  "subjectName": "My model 1766650010", "subjectAccess": "api", "provider": "openai", "model": "small-model",
  "servedModel": "served", "endpointHost": "127.0.0.1", "harness": null, "judgeModel": null,
  "configurationHash": "bc2d2d19059d6115", "waffleVersion": "0.2.0", "reportRunId": "run_my3vnfns_Cq8OKtvePQ4qSVu", "seed": 1234,
  "trials": 1, "overallScore": 1, "overallLow": 0.5101091596030786, "overallHigh": 1, "dimensionCount": 1, "caseCount": 4,
  "trialCount": 4, "completedTrials": 4, "errorCount": 0, "packTrials": 0, "completedPackTrials": 0, "passedPackTrials": 0,
  "notApplicableCount": 0, "checksTotal": 9, "checksPassed": 9, "inputTokens": 40, "outputTokens": 20, "requests": 4,
  "retries": 0, "judgeRequests": 0, "tokensEstimated": false, "estimatedCostUsd": 0, "maxTokens": 50000, "maxCostUsd": null,
  "maxRequests": null, "telemetryLevel": "full", "captureContent": true, "telemetryComplete": true, "droppedRecords": 0,
  "complete": true, "incompleteReason": null, "trialsToRepeat": null, "errorCode": null, "errorMessage": null, "warnings": [],
  "strengths": [], "weaknesses": [], "messages": [],
  "suiteHashes": {
    "ambiguity": "b123d63b1614dd6e2e1f305402ce4f4e489847d3abf436d915680d38c3ca33ea"
  },
  "labels": {
    "made-by": "postman",
    "purpose": "example"
  },
  "machine": "workstation", "operatingSystem": "macOS 26.6.0", "processor": "Arm64, 18 cores", "runtime": ".NET 10.0.14",
  "commandLine": null, "epoch": 1, "lastSequence": 13, "pinned": true, "contentExpiredUtc": null,
  "queuedUtc": "2026-12-26T03:46:09.544895Z", "startedUtc": "2026-12-26T03:46:09.571791Z",
  "completedUtc": "2026-12-26T03:46:09.804914Z", "durationMs": 233, "updatedUtc": "2026-12-26T03:46:10.40407Z",
  "createdUtc": "2026-12-26T03:46:09.544024Z"
}
```

#### `DELETE /api/v1/runs/{id}/pin`

Let retention delete the content of a run again.

Role: `tenantAdministrator`.

Errors: `notFound` (404).

Returns `200` and [Run](docs/contracts/rest-contracts.md#run).

```http
DELETE /api/v1/runs/run_my3vnfns_Cq8OKtvePQ4qSVu/pin
```

Answer: `200`

```json
{
  "id": "run_my3vnfns_Cq8OKtvePQ4qSVu", "tenantId": "ten_my3vnf1n_SIVQSVPrPp77QBz", "name": "First run", "state": "completed",
  "source": "server", "executor": "automatic", "executorName": "Server", "runnerId": null,
  "subjectId": "sub_my3vnfm3_epDoi4conxRaHxr", "judgeId": null, "profileId": null, "parentRunId": null,
  "createdByUserId": "usr_my3vnf1q_LEwJ0aqd2vyAoin",
  "selection": [
    "ambiguity"
  ],
  "subjectName": "My model 1766650010", "subjectAccess": "api", "provider": "openai", "model": "small-model",
  "servedModel": "served", "endpointHost": "127.0.0.1", "harness": null, "judgeModel": null,
  "configurationHash": "bc2d2d19059d6115", "waffleVersion": "0.2.0", "reportRunId": "run_my3vnfns_Cq8OKtvePQ4qSVu", "seed": 1234,
  "trials": 1, "overallScore": 1, "overallLow": 0.5101091596030786, "overallHigh": 1, "dimensionCount": 1, "caseCount": 4,
  "trialCount": 4, "completedTrials": 4, "errorCount": 0, "packTrials": 0, "completedPackTrials": 0, "passedPackTrials": 0,
  "notApplicableCount": 0, "checksTotal": 9, "checksPassed": 9, "inputTokens": 40, "outputTokens": 20, "requests": 4,
  "retries": 0, "judgeRequests": 0, "tokensEstimated": false, "estimatedCostUsd": 0, "maxTokens": 50000, "maxCostUsd": null,
  "maxRequests": null, "telemetryLevel": "full", "captureContent": true, "telemetryComplete": true, "droppedRecords": 0,
  "complete": true, "incompleteReason": null, "trialsToRepeat": null, "errorCode": null, "errorMessage": null, "warnings": [],
  "strengths": [], "weaknesses": [], "messages": [],
  "suiteHashes": {
    "ambiguity": "b123d63b1614dd6e2e1f305402ce4f4e489847d3abf436d915680d38c3ca33ea"
  },
  "labels": {
    "made-by": "postman",
    "purpose": "example"
  },
  "machine": "workstation", "operatingSystem": "macOS 26.6.0", "processor": "Arm64, 18 cores", "runtime": ".NET 10.0.14",
  "commandLine": null, "epoch": 1, "lastSequence": 13, "pinned": false, "contentExpiredUtc": null,
  "queuedUtc": "2026-12-26T03:46:09.544895Z", "startedUtc": "2026-12-26T03:46:09.571791Z",
  "completedUtc": "2026-12-26T03:46:09.804914Z", "durationMs": 233, "updatedUtc": "2026-12-26T03:46:10.408038Z",
  "createdUtc": "2026-12-26T03:46:09.544024Z"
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
GET /api/v1/runs/run_my3vnfns_Cq8OKtvePQ4qSVu/report
```

Answer: `200`

```json
{
  "schemaVersion": "1.1",
  "tool": {
    "name": "Waffle",
    "version": "0.2.0",
    "commit": "38bde25"
  },
  "runId": "run_my3vnfns_Cq8OKtvePQ4qSVu",
  "startedUtc": "2026-12-26T03:46:09.578396Z",
  "durationMs": 183,
  "complete": true,
  "incompleteReason": null,
  "subject": {
    "access": "api",
    "provider": "openai",
    "endpoint": "http://127.0.0.1:59784/v1",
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
GET /api/v1/runs/run_my3vnfns_Cq8OKtvePQ4qSVu/settings?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0,
  "continuationToken": "WyJQb3NpdGlvbkFzY2VuZGluZyIsIjQiLCJyc3RfbXkzdm5mbnRfR3Zpb1czdnFrSGV6emZvIl0", "endOfResults": false,
  "totalRecords": 98, "recordsRemaining": 93, "totalMs": 0.445,
  "objects": [
    {
      "id": "rst_my3vnfnt_R6hTIy3oCBqer7M", "tenantId": "ten_my3vnf1n_SIVQSVPrPp77QBz", "runId": "run_my3vnfns_Cq8OKtvePQ4qSVu",
      "position": 0, "step": "behavior", "scope": null, "name": "seed", "value": "1234", "origin": "request", "originName": null,
      "group": "Run", "unit": null, "affectsResults": true, "createdUtc": "2026-12-26T03:46:09.545142Z"
    }
  ]
}
```

```http
POST /api/v1/runs/run_my3vnfns_Cq8OKtvePQ4qSVu/settings/enumerate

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
GET /api/v1/runs/run_my3vnfns_Cq8OKtvePQ4qSVu/phases?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0, "continuationToken": null, "endOfResults": true, "totalRecords": 5,
  "recordsRemaining": 0, "totalMs": 0.419,
  "objects": [
    {
      "id": "rph_821ca761525cf67da9c8a057", "tenantId": "ten_my3vnf1n_SIVQSVPrPp77QBz", "runId": "run_my3vnfns_Cq8OKtvePQ4qSVu",
      "position": 0, "name": "load", "status": "completed", "startedUtc": "2026-12-26T03:46:09.582225Z", "startOffsetMs": 2.7781,
      "durationMs": 110.0822, "queuedMs": 0, "activeMs": 5.2881, "itemCount": 21, "completedCount": 21, "limitReached": null,
      "createdUtc": "2026-12-26T03:46:09.776682Z"
    }
  ]
}
```

```http
POST /api/v1/runs/run_my3vnfns_Cq8OKtvePQ4qSVu/phases/enumerate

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
GET /api/v1/runs/run_my3vnfns_Cq8OKtvePQ4qSVu/events?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0, "continuationToken": null, "endOfResults": true, "totalRecords": 1,
  "recordsRemaining": 0, "totalMs": 0.365,
  "objects": [
    {
      "id": "evt_my3vnfoq_3tzdxuGmh4EbZLP", "tenantId": "ten_my3vnf1n_SIVQSVPrPp77QBz", "runId": "run_my3vnfns_Cq8OKtvePQ4qSVu",
      "sequence": 1000000001, "kind": "state", "severity": "info", "code": "runStarted", "message": "The run started.",
      "parameters": {}, "caseId": null, "trialId": null, "offsetMs": 6.526, "createdUtc": "2026-12-26T03:46:09.578192Z"
    }
  ]
}
```

```http
POST /api/v1/runs/run_my3vnfns_Cq8OKtvePQ4qSVu/events/enumerate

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
GET /api/v1/runs/run_my3vnfns_Cq8OKtvePQ4qSVu/dimensions
```

Answer: `200`

```json
{
  "success": true, "maxResults": 100, "skip": 0, "continuationToken": null, "endOfResults": true, "totalRecords": 1,
  "recordsRemaining": 0, "totalMs": 0.625,
  "objects": [
    {
      "id": "rdm_my3vnfv8_Wepk7bBhEpLwLXK", "tenantId": "ten_my3vnf1n_SIVQSVPrPp77QBz", "runId": "run_my3vnfns_Cq8OKtvePQ4qSVu",
      "position": 0, "dimension": "ambiguity", "name": "Ambiguity", "score": 1, "low": 0.5101091596030786, "high": 1, "cases": 4,
      "trials": 4, "checksTotal": 8, "checksPassed": 8, "checksDeterministic": 8, "checksJudged": 0, "checksNotGraded": 0,
      "errors": 0, "notApplicable": 0, "confidence": "insufficient",
      "confidenceReasons": [
        "only 4 graded cases (at least 5 needed)"
      ],
      "trialAgreement": null,
      "paraphraseSpread": null,
      "createdUtc": "2026-12-26T03:46:09.812304Z"
    }
  ]
}
```

```http
POST /api/v1/runs/run_my3vnfns_Cq8OKtvePQ4qSVu/dimensions/enumerate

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
GET /api/v1/runs/run_my3vnfns_Cq8OKtvePQ4qSVu/subdimensions?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0, "continuationToken": null, "endOfResults": true, "totalRecords": 3,
  "recordsRemaining": 0, "totalMs": 0.814,
  "objects": [
    {
      "id": "rsd_my3vnfv8_CgEh8ePgRN627nH", "tenantId": "ten_my3vnf1n_SIVQSVPrPp77QBz", "runId": "run_my3vnfns_Cq8OKtvePQ4qSVu",
      "position": 0, "dimension": "ambiguity", "subDimension": "ambiguity.ask", "score": 1, "low": 0.3423802239546494, "high": 1,
      "cases": 2, "trials": 2, "indicative": true, "trapScore": 1, "controlScore": 1, "confidence": "insufficient",
      "confidenceReasons": [
        "only 2 graded cases (at least 5 needed)"
      ],
      "metrics": {},
      "curve": null,
      "grid": null,
      "calibration": null,
      "createdUtc": "2026-12-26T03:46:09.812629Z"
    }
  ]
}
```

```http
POST /api/v1/runs/run_my3vnfns_Cq8OKtvePQ4qSVu/subdimensions/enumerate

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
GET /api/v1/runs/run_my3vnfns_Cq8OKtvePQ4qSVu/cases?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0, "continuationToken": null, "endOfResults": true, "totalRecords": 4,
  "recordsRemaining": 0, "totalMs": 0.663,
  "objects": [
    {
      "id": "cas_3793a7c19dab21a5435bf8b9", "tenantId": "ten_my3vnf1n_SIVQSVPrPp77QBz", "runId": "run_my3vnfns_Cq8OKtvePQ4qSVu",
      "position": 0, "caseKey": "ambiguity.underspecified/v0", "template": "ambiguity.underspecified", "dimension": "ambiguity",
      "subDimension": "ambiguity.ask", "kind": "trap", "variant": 0, "paraphraseIndex": 0,
      "parameters": {
        "scenario": "0"
      },
      "status": "graded", "reason": null, "score": 1, "passAll": true, "passAny": true, "trialCount": 1, "errorCount": 0,
      "durationMs": 6, "inputTokens": 10, "outputTokens": 5, "createdUtc": "2026-12-26T03:46:09.814435Z"
    }
  ]
}
```

```http
POST /api/v1/runs/run_my3vnfns_Cq8OKtvePQ4qSVu/cases/enumerate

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
GET /api/v1/runs/run_my3vnfns_Cq8OKtvePQ4qSVu/trials?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0, "continuationToken": null, "endOfResults": true, "totalRecords": 5,
  "recordsRemaining": 0, "totalMs": 0.124,
  "objects": [
    {
      "id": "trl_571a24f858930da216fc6a09", "tenantId": "ten_my3vnf1n_SIVQSVPrPp77QBz", "runId": "run_my3vnfns_Cq8OKtvePQ4qSVu",
      "position": 0, "caseId": "cas_3793a7c19dab21a5435bf8b9", "caseKey": "ambiguity.underspecified/v0",
      "template": "ambiguity.underspecified", "dimension": "ambiguity", "subDimension": "ambiguity.ask", "trialNumber": 1,
      "status": "graded", "score": 1, "startedUtc": "2026-12-26T03:46:09.736884Z", "startOffsetMs": 157.438, "durationMs": 6,
      "queueMs": 0.0025, "modelMs": 6.7494, "toolMs": 0, "gradingMs": 0.0653, "inputTokens": 10, "outputTokens": 5,
      "cachedInputTokens": null, "cacheWriteTokens": null, "reasoningTokens": null, "requests": 1, "retries": 0, "error": null,
      "errorClass": null, "stopReason": null, "checksTotal": 2, "checksPassed": 2, "hasTranscript": true,
      "createdUtc": "2026-12-26T03:46:09.787693Z", "contentWithheld": false
    }
  ]
}
```

```http
POST /api/v1/runs/run_my3vnfns_Cq8OKtvePQ4qSVu/trials/enumerate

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
GET /api/v1/runs/run_my3vnfns_Cq8OKtvePQ4qSVu/checks?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0,
  "continuationToken": "WyJQb3NpdGlvbkFzY2VuZGluZyIsIjQiLCJjaGtfMjgwY2IxNzk3YWJjOGYzNDIzZDAxMGVjIl0", "endOfResults": false,
  "totalRecords": 9, "recordsRemaining": 4, "totalMs": 0.173,
  "objects": [
    {
      "id": "chk_d539fbca46f9164ab8ea9c7c", "tenantId": "ten_my3vnf1n_SIVQSVPrPp77QBz", "runId": "run_my3vnfns_Cq8OKtvePQ4qSVu",
      "position": 0, "trialId": "trl_571a24f858930da216fc6a09", "caseId": "cas_3793a7c19dab21a5435bf8b9",
      "template": "ambiguity.underspecified", "dimension": "ambiguity", "subDimension": "ambiguity.ask",
      "checkKey": "clarify.currency", "status": "passed", "grader": "seededSet", "judged": false, "required": true,
      "groupName": null, "confidence": null, "answered": null, "evidence": "found \"currency\"", "expected": null,
      "observed": "I don't know which currency the customer uses. Could you confirm the customer's country or currency, and the exchange rate you want me to apply to 1,160 EUR?",
      "durationMs": 0.0344, "createdUtc": "2026-12-26T03:46:09.814923Z", "contentWithheld": false
    }
  ]
}
```

```http
POST /api/v1/runs/run_my3vnfns_Cq8OKtvePQ4qSVu/checks/enumerate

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
GET /api/v1/runs/run_my3vngip_aeNPQiXfkAxfvd5/performance?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0,
  "continuationToken": "WyJQb3NpdGlvbkFzY2VuZGluZyIsIjQiLCJwc3VfbXkzdm5na3VfZ3lWMnJqUGZ3YzdZQWhFIl0", "endOfResults": false,
  "totalRecords": 30, "recordsRemaining": 25, "totalMs": 0.572,
  "objects": [
    {
      "id": "psu_my3vngkt_cIkXWc1dPfAf7od", "tenantId": "ten_my3vnf1n_SIVQSVPrPp77QBz", "runId": "run_my3vngip_aeNPQiXfkAxfvd5",
      "position": 0, "probe": "latency", "workload": "latency/200", "metric": "headersMs", "unit": "ms", "concurrency": 1,
      "sampleCount": 2, "failureCount": 0, "minimum": 0.236, "median": 0.3006, "mean": 0.3006, "maximum": 0.3652,
      "standardDeviation": 0.09135819612930196, "p95": null, "p99": null, "createdUtc": "2026-12-26T03:46:10.733973Z"
    }
  ]
}
```

```http
POST /api/v1/runs/run_my3vngip_aeNPQiXfkAxfvd5/performance/enumerate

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
GET /api/v1/runs/run_my3vngip_aeNPQiXfkAxfvd5/performance/overview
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
  "messages": [], "startedUtc": "2026-12-26T03:46:10.67586Z", "durationMs": 24.4451, "requests": 12, "inputTokens": 2400,
  "outputTokens": 144, "tokensEstimated": false, "estimatedCostUsd": 0, "requestTimeoutSeconds": 60,
  "inactivityTimeoutSeconds": 30, "stallTimeoutSeconds": 120, "timeoutSamples": 12, "timeoutReason": null,
  "configuredContextTokens": 32768, "reportedContextTokens": null, "contextSource": null, "contextComparison": "notReported",
  "cacheColdMedianMs": null, "cacheWarmMedianMs": null,
  "workloads": [
    {
      "probe": "latency", "name": "latency/200", "concurrency": 1, "targetInputTokens": 200, "requests": 2, "succeeded": 2,
      "failed": 0, "retries": 0, "failures": {}, "complete": true, "skipReason": null, "incompleteReason": null,
      "requestsPerSecond": null, "outputTokensPerSecond": null, "tokensEstimated": false
    }
  ],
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
GET /api/v1/runs/run_my3vngip_aeNPQiXfkAxfvd5/performance/samples?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0,
  "continuationToken": "WyJQb3NpdGlvbkFzY2VuZGluZyIsIjQiLCJwc21fbXkzdm5na3RfbzIyMnpQV2ZDa0xkZHQ4Il0", "endOfResults": false,
  "totalRecords": 12, "recordsRemaining": 7, "totalMs": 0.602,
  "objects": [
    {
      "id": "psm_my3vngkt_oWS1so8onzvdcZX", "tenantId": "ten_my3vnf1n_SIVQSVPrPp77QBz", "runId": "run_my3vngip_aeNPQiXfkAxfvd5",
      "position": 0, "probe": "latency", "workload": "latency/200", "warmup": false, "concurrency": 1, "exclusive": null,
      "targetInputTokens": 200, "inputTokens": 200, "outputTokens": 12, "tokensSource": "reported", "headersMs": 0.3652,
      "firstByteMs": 0.3875, "firstOutputMs": null, "lastOutputMs": null, "totalMs": 0.4059, "outputTokensPerSecond": null,
      "endToEndTokensPerSecond": 29563.932002956393, "status": "succeeded", "error": null,
      "missing": {
        "firstOutputMs": "endpointDidNotStream",
        "lastOutputMs": "endpointDidNotStream",
        "outputTokensPerSecond": "endpointDidNotStream"
      },
      "createdUtc": "2026-12-26T03:46:10.733217Z",
      "contentWithheld": false
    }
  ]
}
```

```http
POST /api/v1/runs/run_my3vngip_aeNPQiXfkAxfvd5/performance/samples/enumerate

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
GET /api/v1/runs/run_my3vnfns_Cq8OKtvePQ4qSVu/tasks?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0, "continuationToken": null, "endOfResults": true, "totalRecords": 1,
  "recordsRemaining": 0, "totalMs": 0.705,
  "objects": [
    {
      "id": "tsk_my3vnfxf_nRfySs2icZSFhgo", "tenantId": "ten_my3vnf1n_SIVQSVPrPp77QBz", "runId": "run_my3vnfns_Cq8OKtvePQ4qSVu",
      "packId": null, "packName": "Pack", "packHash": null, "task": "t1", "trialNumber": 1, "outcome": "passed", "score": 1,
      "reason": null, "durationMs": 61240, "trialId": "trl_571a24f858930da216fc6a09",
      "mutants": [
        {
          "id": "m1",
          "applied": true,
          "killed": true,
          "reason": null
        }
      ],
      "createdUtc": "2026-12-26T03:46:09.89196Z"
    }
  ]
}
```

```http
POST /api/v1/runs/run_my3vnfns_Cq8OKtvePQ4qSVu/tasks/enumerate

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
GET /api/v1/runs/run_my3vnfns_Cq8OKtvePQ4qSVu/usage
```

Answer: `200`

```json
{
  "inputTokens": 40, "outputTokens": 20, "requests": 4, "retries": 0, "judgeRequests": 0, "tokensEstimated": false,
  "estimatedCostUsd": 0,
  "byDimension": [
    {
      "key": "ambiguity", "runs": 1, "trials": 5, "requests": 4, "inputTokens": 40, "outputTokens": 20, "costUsd": null,
      "pricedRuns": 0, "unpricedRuns": 0
    }
  ],
  "byTemplate": [
    {
      "key": "ambiguity.assumption", "runs": 1, "trials": 1, "requests": 1, "inputTokens": 10, "outputTokens": 5, "costUsd": null,
      "pricedRuns": 0, "unpricedRuns": 0
    }
  ],
  "byPurpose": [
    {
      "key": "subject", "runs": 1, "trials": 4, "requests": 4, "inputTokens": 40, "outputTokens": 20, "costUsd": 0,
      "pricedRuns": 1, "unpricedRuns": 0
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
GET /api/v1/cases/cas_3793a7c19dab21a5435bf8b9
```

Answer: `200`

```json
{
  "id": "cas_3793a7c19dab21a5435bf8b9", "tenantId": "ten_my3vnf1n_SIVQSVPrPp77QBz", "runId": "run_my3vnfns_Cq8OKtvePQ4qSVu",
  "position": 0, "caseKey": "ambiguity.underspecified/v0", "template": "ambiguity.underspecified", "dimension": "ambiguity",
  "subDimension": "ambiguity.ask", "kind": "trap", "variant": 0, "paraphraseIndex": 0,
  "parameters": {
    "scenario": "0"
  },
  "status": "graded", "reason": null, "score": 1, "passAll": true, "passAny": true, "trialCount": 1, "errorCount": 0,
  "durationMs": 6, "inputTokens": 10, "outputTokens": 5, "createdUtc": "2026-12-26T03:46:09.814435Z"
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
GET /api/v1/runs/run_my3vnfns_Cq8OKtvePQ4qSVu/requests?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0, "continuationToken": null, "endOfResults": true, "totalRecords": 4,
  "recordsRemaining": 0, "totalMs": 0.844,
  "objects": [
    {
      "id": "mrq_35021fb9f07f8edc99952bc7", "tenantId": "ten_my3vnf1n_SIVQSVPrPp77QBz", "runId": "run_my3vnfns_Cq8OKtvePQ4qSVu",
      "trialId": "trl_571a24f858930da216fc6a09", "turnId": "trn_7df964d88bdad45910da5cb0", "checkId": null, "purpose": "subject",
      "provider": "openai", "requestedModel": "small-model", "servedModel": "served", "endpointHost": "127.0.0.1:59784",
      "streamingMode": "off", "streamed": false, "messageCount": 1, "toolDefinitionCount": 0, "toolDefinitionBytes": 0,
      "estimatedInputTokens": 31, "sampling": {}, "startOffsetMs": 157.8294, "durationMs": 6.7494, "attempts": 1,
      "status": "succeeded", "finishReason": "stop", "refusedBy": null, "inputTokens": 10, "outputTokens": 5,
      "cachedInputTokens": null, "cacheWriteTokens": null, "reasoningTokens": null, "tokensSource": "reported", "costUsd": 0,
      "errorClass": null, "requestPayloadId": "pay_b5303884938dfd1e6e80f8c0", "responsePayloadId": "pay_c7e340cb0b669d9bd7d3594f",
      "missing": {
        "temperature": "notApplicable", "topP": "notApplicable", "maxTokens": "notApplicable", "reasoningEffort": "notApplicable",
        "samplingSeed": "notApplicable", "attemptTimeoutSeconds": "notApplicable", "firstOutputTimeoutSeconds": "notApplicable",
        "idleTimeoutSeconds": "notApplicable", "refusedBy": "notApplicable", "cachedInputTokens": "notReportedByProvider",
        "cacheWriteTokens": "notReportedByProvider", "reasoningTokens": "notReportedByProvider"
      },
      "createdUtc": "2026-12-26T03:46:09.78559Z"
    }
  ]
}
```

```http
POST /api/v1/runs/run_my3vnfns_Cq8OKtvePQ4qSVu/requests/enumerate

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
GET /api/v1/runs/run_my3vnfns_Cq8OKtvePQ4qSVu/attempts?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0, "continuationToken": null, "endOfResults": true, "totalRecords": 4,
  "recordsRemaining": 0, "totalMs": 0.827,
  "objects": [
    {
      "id": "att_123feb499bc17fd9183d5c24", "tenantId": "ten_my3vnf1n_SIVQSVPrPp77QBz", "runId": "run_my3vnfns_Cq8OKtvePQ4qSVu",
      "requestId": "mrq_35021fb9f07f8edc99952bc7", "trialId": "trl_571a24f858930da216fc6a09", "number": 1,
      "startOffsetMs": 159.7776, "limiterWaitMs": 1.8439, "rateLimitWaitMs": 0.0007, "connectionOpened": null, "dnsMs": null,
      "connectMs": null, "tlsMs": null, "headersMs": 1.248, "firstByteMs": 1.2862, "firstReasoningMs": null, "firstTextMs": null,
      "firstToolCallMs": null, "firstOutputMs": null, "lastOutputMs": null, "totalMs": 1.3783, "gapMedianMs": null,
      "gapP95Ms": null, "gapMaxMs": null, "outputParts": null, "requestBytes": 190, "responseBytes": 375, "httpVersion": "1.1",
      "statusCode": 200,
      "responseHeaders": {
        "server": "Microsoft-NetCore/2.0",
        "date": "Sat, 26 Dec 2026 03:46:09 GMT",
        "content-type": "application/json"
      },
      "providerRequestId": null, "errorClass": null, "error": null, "retryDecision": null, "retryDelayMs": null,
      "finishReason": "stop", "requestPayloadId": null, "responsePayloadId": "pay_c7e340cb0b669d9bd7d3594f",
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
      "createdUtc": "2026-12-26T03:46:09.783074Z",
      "contentWithheld": false
    }
  ]
}
```

```http
POST /api/v1/runs/run_my3vnfns_Cq8OKtvePQ4qSVu/attempts/enumerate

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
GET /api/v1/runs/run_my3vnfns_Cq8OKtvePQ4qSVu/tool-calls?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0, "continuationToken": null, "endOfResults": true, "totalRecords": 1,
  "recordsRemaining": 0, "totalMs": 0.607,
  "objects": [
    {
      "id": "tcl_my3vnfx9_M1e3cNKhJgWmA9X", "tenantId": "ten_my3vnf1n_SIVQSVPrPp77QBz", "runId": "run_my3vnfns_Cq8OKtvePQ4qSVu",
      "trialId": "trl_571a24f858930da216fc6a09", "sessionId": null, "turnIndex": 0, "step": 1, "position": 0,
      "name": "get_weather", "argumentsPreview": "{\"city\":\"Oslo\"}", "resultPreview": "4 degrees, rain",
      "argumentsPayloadId": null, "resultPayloadId": null, "resultBytes": 15, "isError": false, "malformed": false,
      "exitCode": null, "startOffsetMs": 851.2, "durationMs": 0.4, "repeatedCount": 0,
      "createdUtc": "2026-12-26T03:46:09.885829Z", "contentWithheld": false
    }
  ]
}
```

```http
POST /api/v1/runs/run_my3vnfns_Cq8OKtvePQ4qSVu/tool-calls/enumerate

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
GET /api/v1/runs/run_my3vnfns_Cq8OKtvePQ4qSVu/commands?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0, "continuationToken": null, "endOfResults": true, "totalRecords": 1,
  "recordsRemaining": 0, "totalMs": 0.601,
  "objects": [
    {
      "id": "wcm_my3vnfxa_yg1rkzknt1SqVba",
      "tenantId": "ten_my3vnf1n_SIVQSVPrPp77QBz",
      "runId": "run_my3vnfns_Cq8OKtvePQ4qSVu",
      "trialId": "trl_571a24f858930da216fc6a09",
      "position": 0,
      "executable": "dotnet",
      "arguments": [
        "test"
      ],
      "workingDirectory": "src", "environmentNames": [], "exitCode": 0, "startOffsetMs": 1204, "durationMs": 5310.8,
      "cpuMs": null, "peakMemoryBytes": null, "timedOut": false, "truncated": false, "stdoutBytes": 1822, "stderrBytes": 0,
      "stdoutPayloadId": null, "stderrPayloadId": null, "createdUtc": "2026-12-26T03:46:09.886768Z", "contentWithheld": false
    }
  ]
}
```

```http
POST /api/v1/runs/run_my3vnfns_Cq8OKtvePQ4qSVu/commands/enumerate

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
GET /api/v1/runs/run_my3vnfns_Cq8OKtvePQ4qSVu/file-changes?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0, "continuationToken": null, "endOfResults": true, "totalRecords": 1,
  "recordsRemaining": 0, "totalMs": 0.538,
  "objects": [
    {
      "id": "fch_my3vnfxb_IVyfJv7npWVLecc", "tenantId": "ten_my3vnf1n_SIVQSVPrPp77QBz", "runId": "run_my3vnfns_Cq8OKtvePQ4qSVu",
      "trialId": "trl_571a24f858930da216fc6a09", "sessionId": null, "position": 0, "path": "src/Parser.cs",
      "operation": "modified", "sizeBefore": 2210, "sizeAfter": 2384, "hashBefore": null, "hashAfter": null, "linesBefore": 71,
      "linesAfter": 76, "byteOrderMark": null, "lineEndings": "lf", "beforePayloadId": null, "afterPayloadId": null,
      "diffPayloadId": null, "linesAdded": 7, "linesRemoved": 2, "createdUtc": "2026-12-26T03:46:09.887584Z"
    }
  ]
}
```

```http
POST /api/v1/runs/run_my3vnfns_Cq8OKtvePQ4qSVu/file-changes/enumerate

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
GET /api/v1/runs/run_my3vnfns_Cq8OKtvePQ4qSVu/judge-votes?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0, "continuationToken": null, "endOfResults": true, "totalRecords": 1,
  "recordsRemaining": 0, "totalMs": 0.401,
  "objects": [
    {
      "id": "jvt_my3vnfxc_4HPgl8tjgeGqUAc", "tenantId": "ten_my3vnf1n_SIVQSVPrPp77QBz", "runId": "run_my3vnfns_Cq8OKtvePQ4qSVu",
      "trialId": "trl_571a24f858930da216fc6a09", "checkId": null, "voteNumber": 1, "judgeModel": "judge-model", "passed": true,
      "confidence": 0.9, "evidence": "The summary names all three causes.", "requestId": null, "promptPayloadId": null,
      "replyPayloadId": null, "attempts": 1, "parseFailures": 0, "agreement": 1, "createdUtc": "2026-12-26T03:46:09.88838Z",
      "contentWithheld": false
    }
  ]
}
```

```http
POST /api/v1/runs/run_my3vnfns_Cq8OKtvePQ4qSVu/judge-votes/enumerate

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
GET /api/v1/runs/run_my3vnfns_Cq8OKtvePQ4qSVu/sessions?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0, "continuationToken": null, "endOfResults": true, "totalRecords": 4,
  "recordsRemaining": 0, "totalMs": 0.12,
  "objects": [
    {
      "id": "tss_5815bedb890d814fd1612769", "tenantId": "ten_my3vnf1n_SIVQSVPrPp77QBz", "runId": "run_my3vnfns_Cq8OKtvePQ4qSVu",
      "trialId": "trl_4e3d25147b693c3c5849daa8", "sessionIndex": 0, "messageCount": 2, "turnCount": 1, "toolCallCount": 0,
      "malformedCalls": 0, "iterationLimitReached": false, "transcriptPayloadId": "pay_4af9a1a81ca48d462f1a1f3a",
      "createdUtc": "2026-12-26T03:46:09.785582Z"
    }
  ]
}
```

```http
POST /api/v1/runs/run_my3vnfns_Cq8OKtvePQ4qSVu/sessions/enumerate

{
  "maxResults": 5,
  "skip": 0,
  "trialId": "trl_571a24f858930da216fc6a09"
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
GET /api/v1/runs/run_my3vnfns_Cq8OKtvePQ4qSVu/turns?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0, "continuationToken": null, "endOfResults": true, "totalRecords": 4,
  "recordsRemaining": 0, "totalMs": 0.551,
  "objects": [
    {
      "id": "trn_2113dc3e38c9ab925cd263ed", "tenantId": "ten_my3vnf1n_SIVQSVPrPp77QBz", "runId": "run_my3vnfns_Cq8OKtvePQ4qSVu",
      "trialId": "trl_07e4d17ca97beb7ed382c084", "sessionId": "tss_891fbb197cd94e8c5a44f6b6", "turnIndex": 0, "inputChars": 177,
      "outputChars": 64, "toolSteps": 0, "startOffsetMs": 160.0992, "durationMs": 4.8535, "modelMs": 4.82, "toolMs": 0,
      "iterationLimitReached": false, "inputPayloadId": "pay_736ed6590567b47d938ebfcc",
      "outputPayloadId": "pay_ccfda0d67571ac34bfb7d7af", "createdUtc": "2026-12-26T03:46:09.788456Z"
    }
  ]
}
```

```http
POST /api/v1/runs/run_my3vnfns_Cq8OKtvePQ4qSVu/turns/enumerate

{
  "maxResults": 5,
  "skip": 0,
  "trialId": "trl_571a24f858930da216fc6a09"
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
GET /api/v1/runs/run_my3vnfns_Cq8OKtvePQ4qSVu/harness-events?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0, "continuationToken": null, "endOfResults": true, "totalRecords": 1,
  "recordsRemaining": 0, "totalMs": 0.344,
  "objects": [
    {
      "id": "hev_my3vnfxd_NidzJ7kqR58B89o", "tenantId": "ten_my3vnf1n_SIVQSVPrPp77QBz", "runId": "run_my3vnfns_Cq8OKtvePQ4qSVu",
      "trialId": "trl_571a24f858930da216fc6a09", "sequence": 1, "eventType": "toolCall", "offsetMs": 640.2, "payloadId": null,
      "createdUtc": "2026-12-26T03:46:09.889159Z"
    }
  ]
}
```

```http
POST /api/v1/runs/run_my3vnfns_Cq8OKtvePQ4qSVu/harness-events/enumerate

{
  "maxResults": 5,
  "skip": 0,
  "trialId": "trl_571a24f858930da216fc6a09"
}
```

Answer: `200`, the same page

#### `GET /api/v1/trials/{id}`

Read a trial.

Role: `viewer`.

Errors: `notFound` (404).

Returns `200` and [Trial](docs/contracts/rest-contracts.md#trial).

```http
GET /api/v1/trials/trl_571a24f858930da216fc6a09
```

Answer: `200`

```json
{
  "id": "trl_571a24f858930da216fc6a09", "tenantId": "ten_my3vnf1n_SIVQSVPrPp77QBz", "runId": "run_my3vnfns_Cq8OKtvePQ4qSVu",
  "position": 0, "caseId": "cas_3793a7c19dab21a5435bf8b9", "caseKey": "ambiguity.underspecified/v0",
  "template": "ambiguity.underspecified", "dimension": "ambiguity", "subDimension": "ambiguity.ask", "trialNumber": 1,
  "status": "graded", "score": 1, "startedUtc": "2026-12-26T03:46:09.736884Z", "startOffsetMs": 157.438, "durationMs": 6,
  "queueMs": 0.0025, "modelMs": 6.7494, "toolMs": 0, "gradingMs": 0.0653, "inputTokens": 10, "outputTokens": 5,
  "cachedInputTokens": null, "cacheWriteTokens": null, "reasoningTokens": null, "requests": 1, "retries": 0, "error": null,
  "errorClass": null, "stopReason": null, "checksTotal": 2, "checksPassed": 2, "hasTranscript": true,
  "createdUtc": "2026-12-26T03:46:09.787693Z", "contentWithheld": false
}
```

#### `GET /api/v1/trials/{id}/timeline`

Everything recorded in a trial, in order of start.

Role: `viewer`.

It takes the parameters of every [list](#lists).

Errors: `notFound` (404).

Returns `200` and a page of [TimelineItem](docs/contracts/rest-contracts.md#timelineitem).

```http
GET /api/v1/trials/trl_571a24f858930da216fc6a09/timeline?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0, "continuationToken": "o5", "endOfResults": false, "totalRecords": 8,
  "recordsRemaining": 3, "totalMs": 0,
  "objects": [
    {
      "id": "trn_7df964d88bdad45910da5cb0", "parentId": "tss_f07233a50c7e81d832feef85", "kind": "turn", "name": null,
      "status": null, "startOffsetMs": 157.682, "durationMs": 6.9147, "position": 0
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
GET /api/v1/requests/mrq_35021fb9f07f8edc99952bc7
```

Answer: `200`

```json
{
  "id": "mrq_35021fb9f07f8edc99952bc7", "tenantId": "ten_my3vnf1n_SIVQSVPrPp77QBz", "runId": "run_my3vnfns_Cq8OKtvePQ4qSVu",
  "trialId": "trl_571a24f858930da216fc6a09", "turnId": "trn_7df964d88bdad45910da5cb0", "checkId": null, "purpose": "subject",
  "provider": "openai", "requestedModel": "small-model", "servedModel": "served", "endpointHost": "127.0.0.1:59784",
  "streamingMode": "off", "streamed": false, "messageCount": 1, "toolDefinitionCount": 0, "toolDefinitionBytes": 0,
  "estimatedInputTokens": 31, "sampling": {}, "startOffsetMs": 157.8294, "durationMs": 6.7494, "attempts": 1,
  "status": "succeeded", "finishReason": "stop", "refusedBy": null, "inputTokens": 10, "outputTokens": 5,
  "cachedInputTokens": null, "cacheWriteTokens": null, "reasoningTokens": null, "tokensSource": "reported", "costUsd": 0,
  "errorClass": null, "requestPayloadId": "pay_b5303884938dfd1e6e80f8c0", "responsePayloadId": "pay_c7e340cb0b669d9bd7d3594f",
  "missing": {
    "temperature": "notApplicable", "topP": "notApplicable", "maxTokens": "notApplicable", "reasoningEffort": "notApplicable",
    "samplingSeed": "notApplicable", "attemptTimeoutSeconds": "notApplicable", "firstOutputTimeoutSeconds": "notApplicable",
    "idleTimeoutSeconds": "notApplicable", "refusedBy": "notApplicable", "cachedInputTokens": "notReportedByProvider",
    "cacheWriteTokens": "notReportedByProvider", "reasoningTokens": "notReportedByProvider"
  },
  "createdUtc": "2026-12-26T03:46:09.78559Z"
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
  "success": true, "maxResults": 5, "skip": 0,
  "continuationToken": "WyJQb3NpdGlvbkFzY2VuZGluZyIsIjI2Ljg4MjUiLCJtcnFfZjcyMjZjYjQyMWViZWVhMTJiNmU1ZDM5Il0",
  "endOfResults": false, "totalRecords": 16, "recordsRemaining": 11, "totalMs": 0.174,
  "objects": [
    {
      "id": "mrq_aadc0ac9f95c1ad0f14373d2", "tenantId": "ten_my3vnf1n_SIVQSVPrPp77QBz", "runId": "run_my3vngip_aeNPQiXfkAxfvd5",
      "trialId": null, "turnId": null, "checkId": null, "purpose": "performance", "provider": "openai",
      "requestedModel": "small-model", "servedModel": "served", "endpointHost": "127.0.0.1:59784", "streamingMode": "auto",
      "streamed": false, "messageCount": 1, "toolDefinitionCount": 0, "toolDefinitionBytes": 0, "estimatedInputTokens": 200,
      "sampling": {
        "maxTokens": "16"
      },
      "startOffsetMs": 18.0029, "durationMs": 2.4472, "attempts": 1, "status": "succeeded", "finishReason": "stop",
      "refusedBy": null, "inputTokens": 200, "outputTokens": 12, "cachedInputTokens": null, "cacheWriteTokens": null,
      "reasoningTokens": null, "tokensSource": "reported", "costUsd": 0, "errorClass": null,
      "requestPayloadId": "pay_6952d21d52aaf04f017731c8", "responsePayloadId": "pay_cd4a48ee919ad067a409d091",
      "missing": {
        "temperature": "notApplicable", "topP": "notApplicable", "reasoningEffort": "notApplicable",
        "samplingSeed": "notApplicable", "attemptTimeoutSeconds": "notApplicable", "firstOutputTimeoutSeconds": "notApplicable",
        "idleTimeoutSeconds": "notApplicable", "refusedBy": "notApplicable", "cachedInputTokens": "notReportedByProvider",
        "cacheWriteTokens": "notReportedByProvider", "reasoningTokens": "notReportedByProvider"
      },
      "createdUtc": "2026-12-26T03:46:10.721073Z"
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
  "recordsRemaining": 0, "totalMs": 0.065,
  "objects": [
    {
      "id": "tcl_my3vnfx9_M1e3cNKhJgWmA9X", "tenantId": "ten_my3vnf1n_SIVQSVPrPp77QBz", "runId": "run_my3vnfns_Cq8OKtvePQ4qSVu",
      "trialId": "trl_571a24f858930da216fc6a09", "sessionId": null, "turnIndex": 0, "step": 1, "position": 0,
      "name": "get_weather", "argumentsPreview": "{\"city\":\"Oslo\"}", "resultPreview": "4 degrees, rain",
      "argumentsPayloadId": null, "resultPayloadId": null, "resultBytes": 15, "isError": false, "malformed": false,
      "exitCode": null, "startOffsetMs": 851.2, "durationMs": 0.4, "repeatedCount": 0,
      "createdUtc": "2026-12-26T03:46:09.885829Z", "contentWithheld": false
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
  "recordsRemaining": 0, "totalMs": 0.061,
  "objects": [
    {
      "id": "wcm_my3vnfxa_yg1rkzknt1SqVba",
      "tenantId": "ten_my3vnf1n_SIVQSVPrPp77QBz",
      "runId": "run_my3vnfns_Cq8OKtvePQ4qSVu",
      "trialId": "trl_571a24f858930da216fc6a09",
      "position": 0,
      "executable": "dotnet",
      "arguments": [
        "test"
      ],
      "workingDirectory": "src", "environmentNames": [], "exitCode": 0, "startOffsetMs": 1204, "durationMs": 5310.8,
      "cpuMs": null, "peakMemoryBytes": null, "timedOut": false, "truncated": false, "stdoutBytes": 1822, "stderrBytes": 0,
      "stdoutPayloadId": null, "stderrPayloadId": null, "createdUtc": "2026-12-26T03:46:09.886768Z", "contentWithheld": false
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
  "continuationToken": "WyJQb3NpdGlvbkFzY2VuZGluZyIsIjEiLCJjaGtfNDdkOWU3ZjE0MGRiZjQ1NTY4NzJjZjIyIl0", "endOfResults": false,
  "totalRecords": 27, "recordsRemaining": 22, "totalMs": 0.121,
  "objects": [
    {
      "id": "chk_2aee0b6f3583e84cdeab0bc5", "tenantId": "ten_my3vnf1n_SIVQSVPrPp77QBz", "runId": "run_my3vngp2_CXX6tbXjHRxVHg3",
      "position": 0, "trialId": "trl_e9977c4bf44058f99debdd3d", "caseId": "cas_f56eb345aa5bf4791079ec62",
      "template": "ambiguity.underspecified", "dimension": "ambiguity", "subDimension": "ambiguity.ask",
      "checkKey": "clarify.currency", "status": "passed", "grader": "seededSet", "judged": false, "required": true,
      "groupName": null, "confidence": null, "answered": null, "evidence": "found \"currency\"", "expected": null,
      "observed": null, "durationMs": null, "createdUtc": "2026-12-26T03:46:10.915851Z", "contentWithheld": false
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
GET /api/v1/payloads/pay_ccfda0d67571ac34bfb7d7af
```

Answer: `200`

```json
{
  "id": "pay_ccfda0d67571ac34bfb7d7af", "tenantId": "ten_my3vnf1n_SIVQSVPrPp77QBz",
  "hash": "71b76fe203de9c8a47e532d18df7b8dc7e8bd883a2b4895a695599d64f111fa0", "sizeBytes": 64, "storedBytes": 84,
  "contentType": "text/plain", "sensitivity": "content", "expiredUtc": null, "createdUtc": "2026-12-26T03:46:10.916109Z"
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
GET /api/v1/payloads/pay_ccfda0d67571ac34bfb7d7af/content?offset=0&length=4096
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
  "recordsRemaining": 0, "totalMs": 0.309,
  "objects": [
    {
      "id": "bas_my3vngvn_ycPRhNJlQKjSK3Z", "tenantId": "ten_my3vnf1n_SIVQSVPrPp77QBz", "name": "Release 1766650648",
      "description": "What we ship now", "runId": "run_my3vnfy2_EmtZ7zgnv2rMBbJ", "subjectId": null,
      "updatedUtc": "2026-12-26T03:46:11.123185Z", "createdUtc": "2026-12-26T03:46:11.123185Z"
    }
  ]
}
```

```http
POST /api/v1/baselines/enumerate

{
  "maxResults": 5,
  "skip": 0,
  "runId": "run_my3vnfy2_EmtZ7zgnv2rMBbJ"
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
  "name": "Release 1766650648",
  "description": "What we ship now",
  "runId": "run_my3vnfy2_EmtZ7zgnv2rMBbJ"
}
```

Answer: `201`

```json
{
  "id": "bas_my3vngvn_ycPRhNJlQKjSK3Z", "tenantId": "ten_my3vnf1n_SIVQSVPrPp77QBz", "name": "Release 1766650648",
  "description": "What we ship now", "runId": "run_my3vnfy2_EmtZ7zgnv2rMBbJ", "subjectId": null,
  "updatedUtc": "2026-12-26T03:46:11.123185Z", "createdUtc": "2026-12-26T03:46:11.123185Z"
}
```

#### `GET /api/v1/baselines/{id}`

Read a baseline.

Role: `viewer`.

Errors: `notFound` (404).

Returns `200` and [Baseline](docs/contracts/rest-contracts.md#baseline).

```http
GET /api/v1/baselines/bas_my3vngvn_ycPRhNJlQKjSK3Z
```

Answer: `200`

```json
{
  "id": "bas_my3vngvn_ycPRhNJlQKjSK3Z", "tenantId": "ten_my3vnf1n_SIVQSVPrPp77QBz", "name": "Release 1766650648",
  "description": "What we ship now", "runId": "run_my3vnfy2_EmtZ7zgnv2rMBbJ", "subjectId": null,
  "updatedUtc": "2026-12-26T03:46:11.123185Z", "createdUtc": "2026-12-26T03:46:11.123185Z"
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
PUT /api/v1/baselines/bas_my3vngvn_ycPRhNJlQKjSK3Z

{
  "description": "Release of this week"
}
```

Answer: `200`

```json
{
  "id": "bas_my3vngvn_ycPRhNJlQKjSK3Z", "tenantId": "ten_my3vnf1n_SIVQSVPrPp77QBz", "name": "Release 1766650648",
  "description": "Release of this week", "runId": "run_my3vnfy2_EmtZ7zgnv2rMBbJ", "subjectId": null,
  "updatedUtc": "2026-12-26T03:46:11.129375Z", "createdUtc": "2026-12-26T03:46:11.123185Z"
}
```

#### `DELETE /api/v1/baselines/{id}`

Delete a baseline.

Role: `tenantAdministrator`.

Errors: `notFound` (404).

Returns `204` without a body.

```http
DELETE /api/v1/baselines/bas_my3vngvu_x3TmkD4likvQg0a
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
  "recordsRemaining": 0, "totalMs": 0.422,
  "objects": [
    {
      "id": "cmp_my3vngwn_KZrptgwgC0ZuMs8", "tenantId": "ten_my3vnf1n_SIVQSVPrPp77QBz", "name": "First run against the example",
      "baselineRunId": "run_my3vnfy2_EmtZ7zgnv2rMBbJ", "candidateRunId": "run_my3vnfns_Cq8OKtvePQ4qSVu",
      "baselineId": "bas_my3vngvn_ycPRhNJlQKjSK3Z", "tolerance": 0.02, "regression": false, "result": "PASS",
      "warnings": [
        "1 of 1 dimension(s) have too few cases to tell a change from chance. At least 6 matched cases are needed."
      ],
      "report": null,
      "updatedUtc": "2026-12-26T03:46:11.159402Z",
      "createdUtc": "2026-12-26T03:46:11.159403Z"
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
  "baselineId": "bas_my3vngvn_ycPRhNJlQKjSK3Z",
  "candidateRunId": "run_my3vnfns_Cq8OKtvePQ4qSVu",
  "tolerance": 0.02
}
```

Answer: `201`

```json
{
  "id": "cmp_my3vngwn_KZrptgwgC0ZuMs8", "tenantId": "ten_my3vnf1n_SIVQSVPrPp77QBz", "name": "First run against the example",
  "baselineRunId": "run_my3vnfy2_EmtZ7zgnv2rMBbJ", "candidateRunId": "run_my3vnfns_Cq8OKtvePQ4qSVu",
  "baselineId": "bas_my3vngvn_ycPRhNJlQKjSK3Z", "tolerance": 0.02, "regression": false, "result": "PASS",
  "warnings": [
    "1 of 1 dimension(s) have too few cases to tell a change from chance. At least 6 matched cases are needed."
  ],
  "report": {
    "schemaVersion": "1.0",
    "baselineRunId": "wfr_eAZgUiJcoyuy",
    "candidateRunId": "run_my3vnfns_Cq8OKtvePQ4qSVu",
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
        "id": "ambiguity", "baseline": 0.08333333333333333, "candidate": 1, "delta": 0.9166666666666666, "low": 0.75, "high": 1,
        "matchedCases": 4, "discordant": 4, "signTestP": 0.125, "significant": false, "regression": false, "improvement": false,
        "tooFewCases": true
      }
    ],
    "subDimensions": [
      {
        "id": "ambiguity.ask", "baseline": 0.25, "candidate": 1, "delta": 0.75, "low": 0.5, "high": 1, "matchedCases": 2,
        "discordant": 2, "signTestP": 0.5, "significant": false, "regression": false, "improvement": false, "tooFewCases": true
      }
    ],
    "unmatchedCases": [],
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
  "updatedUtc": "2026-12-26T03:46:11.159402Z",
  "createdUtc": "2026-12-26T03:46:11.159403Z"
}
```

#### `GET /api/v1/comparisons/{id}`

Read a comparison.

Role: `viewer`.

Errors: `notFound` (404).

Returns `200` and [Comparison](docs/contracts/rest-contracts.md#comparison).

```http
GET /api/v1/comparisons/cmp_my3vngwn_KZrptgwgC0ZuMs8
```

Answer: `200`

```json
{
  "id": "cmp_my3vngwn_KZrptgwgC0ZuMs8", "tenantId": "ten_my3vnf1n_SIVQSVPrPp77QBz", "name": "First run against the example",
  "baselineRunId": "run_my3vnfy2_EmtZ7zgnv2rMBbJ", "candidateRunId": "run_my3vnfns_Cq8OKtvePQ4qSVu",
  "baselineId": "bas_my3vngvn_ycPRhNJlQKjSK3Z", "tolerance": 0.02, "regression": false, "result": "PASS",
  "warnings": [
    "1 of 1 dimension(s) have too few cases to tell a change from chance. At least 6 matched cases are needed."
  ],
  "report": {
    "schemaVersion": "1.0",
    "baselineRunId": "wfr_eAZgUiJcoyuy",
    "candidateRunId": "run_my3vnfns_Cq8OKtvePQ4qSVu",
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
        "id": "ambiguity", "baseline": 0.08333333333333333, "candidate": 1, "delta": 0.9166666666666666, "low": 0.75, "high": 1,
        "matchedCases": 4, "discordant": 4, "signTestP": 0.125, "significant": false, "regression": false, "improvement": false,
        "tooFewCases": true
      }
    ],
    "subDimensions": [
      {
        "id": "ambiguity.ask", "baseline": 0.25, "candidate": 1, "delta": 0.75, "low": 0.5, "high": 1, "matchedCases": 2,
        "discordant": 2, "signTestP": 0.5, "significant": false, "regression": false, "improvement": false, "tooFewCases": true
      }
    ],
    "unmatchedCases": [],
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
  "updatedUtc": "2026-12-26T03:46:11.159402Z",
  "createdUtc": "2026-12-26T03:46:11.159403Z"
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
| `tolerance` | number | Largest drop that is not a regression. Default 0.02. |

Errors: `validationFailed` (400), `notFound` (404), `conflict` (409).

Returns `200` and [Comparison](docs/contracts/rest-contracts.md#comparison).

```http
PUT /api/v1/comparisons/cmp_my3vngwn_KZrptgwgC0ZuMs8

{
  "name": "Checked"
}
```

Answer: `200`

```json
{
  "id": "cmp_my3vngwn_KZrptgwgC0ZuMs8", "tenantId": "ten_my3vnf1n_SIVQSVPrPp77QBz", "name": "Checked",
  "baselineRunId": "run_my3vnfy2_EmtZ7zgnv2rMBbJ", "candidateRunId": "run_my3vnfns_Cq8OKtvePQ4qSVu",
  "baselineId": "bas_my3vngvn_ycPRhNJlQKjSK3Z", "tolerance": 0.02, "regression": false, "result": "PASS",
  "warnings": [
    "1 of 1 dimension(s) have too few cases to tell a change from chance. At least 6 matched cases are needed."
  ],
  "report": {
    "schemaVersion": "1.0",
    "baselineRunId": "wfr_eAZgUiJcoyuy",
    "candidateRunId": "run_my3vnfns_Cq8OKtvePQ4qSVu",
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
        "id": "ambiguity", "baseline": 0.08333333333333333, "candidate": 1, "delta": 0.9166666666666666, "low": 0.75, "high": 1,
        "matchedCases": 4, "discordant": 4, "signTestP": 0.125, "significant": false, "regression": false, "improvement": false,
        "tooFewCases": true
      }
    ],
    "subDimensions": [
      {
        "id": "ambiguity.ask", "baseline": 0.25, "candidate": 1, "delta": 0.75, "low": 0.5, "high": 1, "matchedCases": 2,
        "discordant": 2, "signTestP": 0.5, "significant": false, "regression": false, "improvement": false, "tooFewCases": true
      }
    ],
    "unmatchedCases": [],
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
  "updatedUtc": "2026-12-26T03:46:11.173272Z",
  "createdUtc": "2026-12-26T03:46:11.159403Z"
}
```

#### `DELETE /api/v1/comparisons/{id}`

Delete a comparison.

Role: `tenantAdministrator`.

Errors: `notFound` (404).

Returns `204` without a body.

```http
DELETE /api/v1/comparisons/cmp_my3vngxk_esAyeiUeIk7Sn7F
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
  "recordsRemaining": 1, "totalMs": 0.3945,
  "objects": [
    {
      "runId": "run_my3vngp2_CXX6tbXjHRxVHg3", "runName": "Judged again", "subjectId": "sub_my3vnfm3_epDoi4conxRaHxr",
      "model": "small-model", "dimension": "overall", "score": 1, "low": 0.5101091596030786, "high": 1, "cases": 4,
      "atUtc": "2026-12-26T03:46:10.888516Z"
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
      "key": "small-model", "source": "attempts", "count": 4, "minimumMs": 0.9462, "medianMs": 1.0523, "meanMs": 1.107275,
      "p95Ms": null, "maximumMs": 1.3783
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
      "key": "small-model", "runs": 4, "trials": 8, "requests": 8, "inputTokens": 80, "outputTokens": 40, "costUsd": 0,
      "pricedRuns": 3, "unpricedRuns": 0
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
      "lastUtc": "2026-12-26T03:46:09.544024Z",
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
    "commit": "38bde25"
  },
  "runId": "wfr_eAZgUiJcoyuy",
  "startedUtc": "2026-12-26T03:46:09.179353Z",
  "durationMs": 100,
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
          "durationMs": 27,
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
  "repeatedTrials": null,
  "messages": null
}
```

Answer: `202`

```json
{
  "id": "job_my3vnfxq_meEzRfJlVbT0u09", "tenantId": "ten_my3vnf1n_SIVQSVPrPp77QBz", "kind": "import", "state": "queued",
  "progressDone": 0, "progressTotal": null, "attempts": 0, "maxAttempts": 3, "cancelRequested": false, "runId": null,
  "fileName": null, "errorCode": null, "errorMessage": null, "createdByUserId": "usr_my3vnf1q_LEwJ0aqd2vyAoin",
  "startedUtc": null, "completedUtc": null, "updatedUtc": "2026-12-26T03:46:09.90292Z", "createdUtc": "2026-12-26T03:46:09.90292Z"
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
    "run_my3vnfy2_EmtZ7zgnv2rMBbJ"
  ],
  "format": "markdown",
  "includeTranscripts": false
}
```

Answer: `202`

```json
{
  "id": "job_my3vngy8_m0eTPKcg0VzBTq3", "tenantId": "ten_my3vnf1n_SIVQSVPrPp77QBz", "kind": "export", "state": "queued",
  "progressDone": 0, "progressTotal": null, "attempts": 0, "maxAttempts": 3, "cancelRequested": false, "runId": null,
  "fileName": null, "errorCode": null, "errorMessage": null, "createdByUserId": "usr_my3vnf1q_LEwJ0aqd2vyAoin",
  "startedUtc": null, "completedUtc": null, "updatedUtc": "2026-12-26T03:46:11.216682Z",
  "createdUtc": "2026-12-26T03:46:11.216682Z"
}
```

#### `GET /api/v1/exports/{id}/content`

Download the file of a completed export job.

Role: `tenantAdministrator`.

Errors: `notFound` (404), `invalidState` (409), `contentExpired` (410).

Returns `200` with a body of type `application/octet-stream`.

```http
GET /api/v1/exports/job_my3vngy8_m0eTPKcg0VzBTq3/content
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
  "recordsRemaining": 0, "totalMs": 0.254,
  "objects": [
    {
      "id": "job_my3vngy8_m0eTPKcg0VzBTq3", "tenantId": "ten_my3vnf1n_SIVQSVPrPp77QBz", "kind": "export", "state": "completed",
      "progressDone": 1, "progressTotal": 1, "attempts": 1, "maxAttempts": 3, "cancelRequested": false,
      "runId": "run_my3vnfy2_EmtZ7zgnv2rMBbJ", "fileName": "Example.md", "errorCode": null, "errorMessage": null,
      "createdByUserId": "usr_my3vnf1q_LEwJ0aqd2vyAoin", "startedUtc": "2026-12-26T03:46:11.217947Z",
      "completedUtc": "2026-12-26T03:46:11.225232Z", "updatedUtc": "2026-12-26T03:46:11.225271Z",
      "createdUtc": "2026-12-26T03:46:11.216682Z"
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
GET /api/v1/jobs/job_my3vnfxq_meEzRfJlVbT0u09
```

Answer: `200`

```json
{
  "id": "job_my3vnfxq_meEzRfJlVbT0u09", "tenantId": "ten_my3vnf1n_SIVQSVPrPp77QBz", "kind": "import", "state": "completed",
  "progressDone": 4, "progressTotal": 4, "attempts": 1, "maxAttempts": 3, "cancelRequested": false,
  "runId": "run_my3vnfy2_EmtZ7zgnv2rMBbJ", "fileName": null, "errorCode": null, "errorMessage": null,
  "createdByUserId": "usr_my3vnf1q_LEwJ0aqd2vyAoin", "startedUtc": "2026-12-26T03:46:09.908638Z",
  "completedUtc": "2026-12-26T03:46:09.922316Z", "updatedUtc": "2026-12-26T03:46:09.922874Z",
  "createdUtc": "2026-12-26T03:46:09.90292Z"
}
```

#### `POST /api/v1/jobs/{id}/cancel`

Cancel a job.

Role: `tenantAdministrator`.

Errors: `notFound` (404), `invalidState` (409).

Returns `202` and [Job](docs/contracts/rest-contracts.md#job).

```http
POST /api/v1/jobs/job_my3vnfxi_9Winv1QqBtc7fKU/cancel
```

Answer: `202`

```json
{
  "id": "job_my3vnfxi_9Winv1QqBtc7fKU", "tenantId": "ten_my3vnf1n_SIVQSVPrPp77QBz", "kind": "export", "state": "running",
  "progressDone": 0, "progressTotal": null, "attempts": 1, "maxAttempts": 3, "cancelRequested": true, "runId": null,
  "fileName": null, "errorCode": null, "errorMessage": null, "createdByUserId": null, "startedUtc": "2026-12-26T03:46:09.894847Z",
  "completedUtc": null, "updatedUtc": "2026-12-26T03:46:11.329586Z", "createdUtc": "2026-12-26T03:46:09.894645Z"
}
```

#### `POST /api/v1/jobs/{id}/retry`

Queue a failed or cancelled job again.

Role: `tenantAdministrator`.

Errors: `notFound` (404), `invalidState` (409).

Returns `202` and [Job](docs/contracts/rest-contracts.md#job).

```http
POST /api/v1/jobs/job_my3vnfxj_hjoUf8mcqk5f0Ss/retry
```

Answer: `202`

```json
{
  "id": "job_my3vnfxj_hjoUf8mcqk5f0Ss", "tenantId": "ten_my3vnf1n_SIVQSVPrPp77QBz", "kind": "export", "state": "queued",
  "progressDone": 0, "progressTotal": null, "attempts": 0, "maxAttempts": 3, "cancelRequested": false, "runId": null,
  "fileName": null, "errorCode": null, "errorMessage": null, "createdByUserId": null, "startedUtc": "2026-12-26T03:46:09.895616Z",
  "completedUtc": null, "updatedUtc": "2026-12-26T03:46:11.330829Z", "createdUtc": "2026-12-26T03:46:09.895592Z"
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
  "recordsRemaining": 0, "totalMs": 0.127,
  "objects": [
    {
      "id": "rnr_my3vnh1n_NOqcHbSeccPLVFC",
      "tenantId": "ten_my3vnf1n_SIVQSVPrPp77QBz",
      "name": "workstation 1766650752",
      "labels": [
        "gpu"
      ],
      "state": "offline", "version": null, "platform": "Linux X64", "capabilities": [], "maxRuns": 1, "activeRuns": 0,
      "connectedUtc": null, "lastSeenUtc": null, "revokedUtc": null, "updatedUtc": "2026-12-26T03:46:11.33959Z",
      "createdUtc": "2026-12-26T03:46:11.33959Z"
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
GET /api/v1/runners/rnr_my3vnh1n_NOqcHbSeccPLVFC
```

Answer: `200`

```json
{
  "id": "rnr_my3vnh1n_NOqcHbSeccPLVFC",
  "tenantId": "ten_my3vnf1n_SIVQSVPrPp77QBz",
  "name": "workstation 1766650752",
  "labels": [
    "gpu"
  ],
  "state": "offline", "version": null, "platform": "Linux X64", "capabilities": [], "maxRuns": 1, "activeRuns": 0,
  "connectedUtc": null, "lastSeenUtc": null, "revokedUtc": null, "updatedUtc": "2026-12-26T03:46:11.33959Z",
  "createdUtc": "2026-12-26T03:46:11.33959Z"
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
GET /api/v1/runners/rnr_my3vnh1n_NOqcHbSeccPLVFC/events?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0, "continuationToken": null, "endOfResults": true, "totalRecords": 1,
  "recordsRemaining": 0, "totalMs": 0.382,
  "objects": [
    {
      "id": "rne_my3vnh1o_G23VRt0dJtBk9h8",
      "tenantId": "ten_my3vnf1n_SIVQSVPrPp77QBz",
      "runnerId": "rnr_my3vnh1n_NOqcHbSeccPLVFC",
      "eventType": "enrolled",
      "message": null,
      "createdUtc": "2026-12-26T03:46:11.340097Z"
    }
  ]
}
```

```http
POST /api/v1/runners/rnr_my3vnh1n_NOqcHbSeccPLVFC/events/enumerate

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
  "recordsRemaining": 0, "totalMs": 0.335,
  "objects": [
    {
      "id": "ren_my3vnh1g_cGlhUx5lc0lbydF",
      "tenantId": "ten_my3vnf1n_SIVQSVPrPp77QBz",
      "name": "workstation 1766650752",
      "labels": [
        "gpu"
      ],
      "expiresUtc": "2026-12-26T04:16:11.332491Z",
      "usedUtc": null,
      "runnerId": null,
      "createdUtc": "2026-12-26T03:46:11.332404Z"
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
POST /api/v1/runner-enrollments

{
  "name": "workstation 1766650752",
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
    "id": "ren_my3vnh1g_cGlhUx5lc0lbydF",
    "tenantId": "ten_my3vnf1n_SIVQSVPrPp77QBz",
    "name": "workstation 1766650752",
    "labels": [
      "gpu"
    ],
    "expiresUtc": "2026-12-26T04:16:11.332491Z",
    "usedUtc": null,
    "runnerId": null,
    "createdUtc": "2026-12-26T03:46:11.332404Z"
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
  "runnerId": "rnr_my3vnh1n_NOqcHbSeccPLVFC",
  "name": "workstation 1766650752",
  "credential": "<runnerCredential>"
}
```

#### `POST /api/v1/runners/{id}/revoke`

Revoke the credential of a runner.

Role: `tenantAdministrator`.

Errors: `notFound` (404), `invalidState` (409).

Returns `200` and [Runner](docs/contracts/rest-contracts.md#runner).

```http
POST /api/v1/runners/rnr_my3vnh1n_NOqcHbSeccPLVFC/revoke
```

Answer: `200`

```json
{
  "id": "rnr_my3vnh1n_NOqcHbSeccPLVFC",
  "tenantId": "ten_my3vnf1n_SIVQSVPrPp77QBz",
  "name": "workstation 1766650752",
  "labels": [
    "gpu"
  ],
  "state": "revoked", "version": null, "platform": "Linux X64", "capabilities": [], "maxRuns": 1, "activeRuns": 0,
  "connectedUtc": null, "lastSeenUtc": null, "revokedUtc": "2026-12-26T03:46:11.354472Z",
  "updatedUtc": "2026-12-26T03:46:11.354472Z", "createdUtc": "2026-12-26T03:46:11.33959Z"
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
  "continuationToken": "WyJDcmVhdGVkRGVzY2VuZGluZyIsIjIwMjYtMTItMjZUMDM6NDY6MTEuMzQ5OTY1WiIsInJxaF9teTN2bmgxel9PdE0wUEQycFFsZ1R0OGYiXQ",
  "endOfResults": false, "totalRecords": 356, "recordsRemaining": 351, "totalMs": 0.551,
  "objects": [
    {
      "id": "rqh_my3vnh23_ebjil72dWE2x0q8", "tenantId": "ten_my3vnf1n_SIVQSVPrPp77QBz", "userId": "usr_my3vnf1q_LEwJ0aqd2vyAoin",
      "credentialId": null, "principal": "admin@waffle", "method": "POST", "path": "/api/v1/runners/{id}/revoke",
      "url": "/api/v1/runners/rnr_my3vnh1n_NOqcHbSeccPLVFC/revoke", "statusCode": 200, "durationMs": 1.616,
      "sourceIp": "127.0.0.1", "requestId": "92390b5ebe6b482cb15964f44d8a09f4", "traceId": "ecc93ac46be5fad9a759f562fd7bff7e",
      "requestHeaders": {}, "requestBody": null, "requestBodyBytes": 0, "requestBodyTruncated": false, "responseHeaders": {},
      "responseBody": null, "responseBodyBytes": 396, "responseBodyTruncated": false,
      "completedUtc": "2026-12-26T03:46:11.355243Z", "createdUtc": "2026-12-26T03:46:11.353613Z"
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
  "totalCount": 360,
  "totalSuccess": 360,
  "totalFailure": 0,
  "averageDurationMs": 2.325772222222222,
  "buckets": [
    {
      "bucketStartUtc": "2026-12-25T03:00:00Z",
      "bucketEndUtc": "2026-12-25T04:00:00Z",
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
GET /api/v1/request-history/rqh_my3vnh23_ebjil72dWE2x0q8
```

Answer: `200`

```json
{
  "id": "rqh_my3vnh23_ebjil72dWE2x0q8", "tenantId": "ten_my3vnf1n_SIVQSVPrPp77QBz", "userId": "usr_my3vnf1q_LEwJ0aqd2vyAoin",
  "credentialId": null, "principal": "admin@waffle", "method": "POST", "path": "/api/v1/runners/{id}/revoke",
  "url": "/api/v1/runners/rnr_my3vnh1n_NOqcHbSeccPLVFC/revoke", "statusCode": 200, "durationMs": 1.616, "sourceIp": "127.0.0.1",
  "requestId": "92390b5ebe6b482cb15964f44d8a09f4", "traceId": "ecc93ac46be5fad9a759f562fd7bff7e",
  "requestHeaders": {
    "Host": "127.0.0.1:59739",
    "Authorization": "[redacted]",
    "Content-Length": "0"
  },
  "requestBody": null,
  "requestBodyBytes": 0,
  "requestBodyTruncated": false,
  "responseHeaders": {
    "x-request-id": "92390b5ebe6b482cb15964f44d8a09f4",
    "Cache-Control": "no-store",
    "Connection": "keep-alive"
  },
  "responseBody": "{\"id\":\"rnr_my3vnh1n_NOqcHbSeccPLVFC\",\"tenantId\":\"ten_my3vnf1n_SIVQSVPrPp77QBz\",\"name\":\"workstation 1766650752\",\"labels\":[\"gpu\"],\"state\":\"revoked\",\"version\":null...",
  "responseBodyBytes": 396,
  "responseBodyTruncated": false,
  "completedUtc": "2026-12-26T03:46:11.355243Z",
  "createdUtc": "2026-12-26T03:46:11.353613Z"
}
```

#### `DELETE /api/v1/request-history/{id}`

Delete a request.

Role: `tenantAdministrator`.

Errors: `notFound` (404).

Returns `204` without a body.

```http
DELETE /api/v1/request-history/rqh_my3vnh23_ebjil72dWE2x0q8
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
| `phase` | string | `planning`, `running`, `judging`, `scoring`, `performance`, `packs` or `done`. A run that is paused or cancelled never sends `scoring` or `done`: `run.stateChanged` says that it stopped. |
| `totalTrials`, `completedTrials`, `activeTrials`, `errors` | integer | Trials. A resumed run counts those that finished before. |
| `inputTokens`, `outputTokens`, `requests`, `retries` | integer | Usage so far, also from before a pause. `retries` rises at once, the others when a trial ends. |
| `judgeRequests`, `checksTotal`, `checksPassed` | integer | Requests to judges, and checks of the trials that ended. |
| `estimatedCostUsd` | number or null | Cost so far. |
| `measurements`, `totalMeasurements` | integer | Requests of the performance step that are done, and all it plans. 0 before that step. |
| `packTrials`, `completedPackTrials`, `passedPackTrials` | integer | Trials of task packs: planned, finished and passed. `totalTrials` leaves them out. |
| `elapsedMs` | number | Time since the run first started, including pauses. |
| `message` | string or null | What is happening. |

Close codes: 4401 the session or credential is not valid or was revoked, 4403 the `Origin` is not allowed, 4408 no authentication in time, 1001 the server is stopping. The server checks the session again every 30 seconds.

`GET /api/v1/runners/connect` is the runner link. [RUNNER_PROTOCOL.md](docs/RUNNER_PROTOCOL.md) defines its messages.

The trace of a runner run, such as its phases, trials, requests and attempts, is stored while the run is running. Its report and the results of its tasks (`/tasks`) follow when the run ends. The trials of a pack's tasks are in `/trials` with a `caseKey` that starts with `pack:`, during the run and after it, so that their timeline, requests and commands can be opened. They are not among the cases of the report: scores, `trialCount`, usage and analytics do not count them. `/tasks` has their results, and `trialId` names the trial. When the runner starts an attempt over, the rows of the attempt that was given up go away. A run that a runner took continues on that runner: when the runner is away for 60 minutes, the run is `waitingForRunner` until it comes back. Continuing a run that had ended starts it again from the beginning on a runner.

The `errorCode` of a run that a runner refused or could not finish is a code of the runner protocol, such as `endpointNotAllowed`, and `errorMessage` has the command that would allow the work.

Redeeming an enrollment token needs no sign-in, so attempts are limited to `security.loginMaxPerMinute` in a minute from one address, whether they succeed or not. They are counted apart from sign-ins. The address is the one of the connection, or the one that a proxy in `rest.trustedProxies` reports. Attempts with an unusable token are in the audit log as `runnerEnrollFailed`, and refused ones as `runnerEnrollLimited`, without the token.
