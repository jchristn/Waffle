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
| 409 | `conflict` | Another record already has this name or email address, and `fields` names the field, a last administrator would be lost, or a suite changed since you read it, and `fields` names `suiteHash`, or a test changed since, and `fields` names `testHash`. |
| 409 | `protected` | The record cannot be deleted, disabled or lowered. |
| 409 | `builtIn` | Built-in records cannot be changed. |
| 409 | `inUse` | Another record uses it. `parameters.usedBy` names it. |
| 409 | `invalidState` | Not possible in the current state, in `parameters.state`. |
| 409 | `pinned` | The run is pinned. |
| 409 | `idempotencyMismatch` | The key was used with a different request. |
| 409 | `settingOverridden` | The environment sets this value. |
| 409 | `noExecutor` | Nothing can run this work now. `parameters.reason` says why: `runnerRequired`, `noRunner`, `serverExecutorOff`, `serverExecutorMissing`, `labels`, `unsupported`, `harnessNotAllowed`, `commandNotAllowed`, `packNotAllowed`, `judgesUnsupported`, `profileUnsupported`, `performanceUnsupported`, `suiteChangesUnsupported` (the runner is older than changed factory tests and written cases, so update it) or `suitesTooLarge` (the suite files and changes of the run have more than 64 MiB together). A runner that is `offline` or `atCapacity` is waited for. When a command on the runner would allow the work, `parameters.remedy` has it and `parameters.runner` names the runner. |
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
dotnet_exceptions_total{error_type="TaskCanceledException"} 37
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
  "product": "Waffle", "version": "0.2.0", "commit": "fb8d115aaa755ec2c560d8b6f0a2ae3268bf9559", "runtime": ".NET 10.0.14",
  "operatingSystem": "macOS 26.6.0", "instanceId": "598d2bdaf06642c78783f6435b9ef93d",
  "startedUtc": "2027-01-02T16:05:02.402609Z", "databaseType": "sqlite", "schemaVersion": 7, "developmentKeys": true,
  "inContainer": false, "serverExecutorAvailable": true, "activeRuns": 0, "queuedRuns": 0, "contentBytes": 50286,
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
  "expiresUtc": "2027-01-03T16:05:04.986453Z",
  "user": {
    "id": "usr_myem4lwl_b5vaUnVo8nTDe0S", "tenantId": "ten_myem4lwh_16RwGLFrUsMhJda", "email": "admin@waffle", "firstName": null,
    "lastName": null, "role": "systemAdministrator", "active": true, "protected": true,
    "lastLoginUtc": "2027-01-02T16:05:04.986855Z", "updatedUtc": "2027-01-02T16:05:02.566019Z",
    "createdUtc": "2027-01-02T16:05:02.56602Z"
  },
  "tenant": {
    "id": "ten_myem4lwh_16RwGLFrUsMhJda", "name": "default", "active": true, "protected": true, "allowViewerContent": false,
    "updatedUtc": "2027-01-02T16:05:02.562184Z", "createdUtc": "2027-01-02T16:05:02.562185Z"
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
    "id": "usr_myem4lwl_b5vaUnVo8nTDe0S", "tenantId": "ten_myem4lwh_16RwGLFrUsMhJda", "email": "admin@waffle", "firstName": null,
    "lastName": null, "role": "systemAdministrator", "active": true, "protected": true,
    "lastLoginUtc": "2027-01-02T16:05:04.986855Z", "updatedUtc": "2027-01-02T16:05:02.566019Z",
    "createdUtc": "2027-01-02T16:05:02.56602Z"
  },
  "tenant": {
    "id": "ten_myem4lwh_16RwGLFrUsMhJda", "name": "default", "active": true, "protected": true, "allowViewerContent": false,
    "updatedUtc": "2027-01-02T16:05:02.562184Z", "createdUtc": "2027-01-02T16:05:02.562185Z"
  },
  "role": "systemAdministrator",
  "credentialId": null,
  "sessionId": "ses_myem4nru_EE76DQ2hda2OEq8",
  "expiresUtc": "2027-01-03T16:05:04.986453Z",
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
  "recordsRemaining": 0, "totalMs": 0.136,
  "objects": [
    {
      "id": "ten_myem4mcy_ewNlOWypUgFRgPo", "name": "tenant b", "active": true, "protected": false, "allowViewerContent": false,
      "updatedUtc": "2027-01-02T16:05:03.154567Z", "createdUtc": "2027-01-02T16:05:03.154567Z"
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
  "name": "Research 1766650068"
}
```

Answer: `201`

```json
{
  "id": "ten_myem4ooc_XV8Ttq3gsi7ofHS", "name": "Research 1766650068", "active": true, "protected": false,
  "allowViewerContent": false, "updatedUtc": "2027-01-02T16:05:06.156836Z", "createdUtc": "2027-01-02T16:05:06.156836Z"
}
```

#### `GET /api/v1/tenants/{id}`

Read a tenant.

Role: `systemAdministrator`.

Errors: `notFound` (404).

Returns `200` and [Tenant](docs/contracts/rest-contracts.md#tenant).

```http
GET /api/v1/tenants/ten_myem4lwh_16RwGLFrUsMhJda
```

Answer: `200`

```json
{
  "id": "ten_myem4lwh_16RwGLFrUsMhJda", "name": "default", "active": true, "protected": true, "allowViewerContent": false,
  "updatedUtc": "2027-01-02T16:05:02.562184Z", "createdUtc": "2027-01-02T16:05:02.562185Z"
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
PUT /api/v1/tenants/ten_myem4ooc_XV8Ttq3gsi7ofHS

{
  "allowViewerContent": false,
  "active": false
}
```

Answer: `200`

```json
{
  "id": "ten_myem4ooc_XV8Ttq3gsi7ofHS", "name": "Research 1766650068", "active": false, "protected": false,
  "allowViewerContent": false, "updatedUtc": "2027-01-02T16:05:06.181497Z", "createdUtc": "2027-01-02T16:05:06.156836Z"
}
```

#### `DELETE /api/v1/tenants/{id}`

Delete a tenant.

Role: `systemAdministrator`.

Errors: `notFound` (404), `protected` (409), `conflict` (409).

Returns `204` without a body.

```http
DELETE /api/v1/tenants/ten_myem4ooc_XV8Ttq3gsi7ofHS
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
  "recordsRemaining": 0, "totalMs": 0.232,
  "objects": [
    {
      "id": "usr_myem4me9_V5X3rohoU6gvFh2", "tenantId": "ten_myem4mcy_ewNlOWypUgFRgPo", "email": "viewer@b", "firstName": null,
      "lastName": null, "role": "viewer", "active": true, "protected": false, "lastLoginUtc": "2027-01-02T16:05:03.240691Z",
      "updatedUtc": "2027-01-02T16:05:03.201386Z", "createdUtc": "2027-01-02T16:05:03.201386Z"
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
POST /api/v1/users?tenantId=ten_myem4ooc_XV8Ttq3gsi7ofHS

{
  "email": "reader@research.example",
  "password": "<userPassword>"
}
```

Answer: `201`

```json
{
  "id": "usr_myem4oog_pOrH0qdf2rMVNz3", "tenantId": "ten_myem4ooc_XV8Ttq3gsi7ofHS", "email": "reader@research.example",
  "firstName": null, "lastName": null, "role": "viewer", "active": true, "protected": false, "lastLoginUtc": null,
  "updatedUtc": "2027-01-02T16:05:06.16053Z", "createdUtc": "2027-01-02T16:05:06.16053Z"
}
```

#### `GET /api/v1/users/{id}`

Read a user.

Role: `tenantAdministrator`.

Errors: `notFound` (404).

Returns `200` and [User](docs/contracts/rest-contracts.md#user).

```http
GET /api/v1/users/usr_myem4opn_SlbiSY9dyGRlQ6B
```

Answer: `200`

```json
{
  "id": "usr_myem4opn_SlbiSY9dyGRlQ6B", "tenantId": "ten_myem4lwh_16RwGLFrUsMhJda", "email": "user@waffle.example",
  "firstName": "Example", "lastName": "User", "role": "viewer", "active": true, "protected": false, "lastLoginUtc": null,
  "updatedUtc": "2027-01-02T16:05:06.20385Z", "createdUtc": "2027-01-02T16:05:06.203851Z"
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
PUT /api/v1/users/usr_myem4opn_SlbiSY9dyGRlQ6B

{
  "lastName": "Reader"
}
```

Answer: `200`

```json
{
  "id": "usr_myem4opn_SlbiSY9dyGRlQ6B", "tenantId": "ten_myem4lwh_16RwGLFrUsMhJda", "email": "user@waffle.example",
  "firstName": "Example", "lastName": "Reader", "role": "viewer", "active": true, "protected": false, "lastLoginUtc": null,
  "updatedUtc": "2027-01-02T16:05:06.227983Z", "createdUtc": "2027-01-02T16:05:06.203851Z"
}
```

#### `DELETE /api/v1/users/{id}`

Delete a user.

Role: `tenantAdministrator`.

Errors: `notFound` (404), `protected` (409), `conflict` (409).

Returns `204` without a body.

```http
DELETE /api/v1/users/usr_myem4opn_SlbiSY9dyGRlQ6B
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
  "recordsRemaining": 0, "totalMs": 0.697,
  "objects": [
    {
      "id": "crd_myem4ose_E4ZrZa5jSuQvjFS", "tenantId": "ten_myem4lwh_16RwGLFrUsMhJda", "userId": "usr_myem4lwl_b5vaUnVo8nTDe0S",
      "name": "Build server 1766650109", "accessKey": "access_99e938ae0b25091978d38b6bfce1f982", "secretLast4": "ec11",
      "role": "viewer", "active": true, "expiresUtc": null, "lastUsedUtc": null, "updatedUtc": "2027-01-02T16:05:06.302546Z",
      "createdUtc": "2027-01-02T16:05:06.302546Z"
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
  "name": "Build server 1766650109",
  "role": "viewer"
}
```

Answer: `201`

```json
{
  "credential": {
    "id": "crd_myem4ose_E4ZrZa5jSuQvjFS", "tenantId": "ten_myem4lwh_16RwGLFrUsMhJda", "userId": "usr_myem4lwl_b5vaUnVo8nTDe0S",
    "name": "Build server 1766650109", "accessKey": "access_99e938ae0b25091978d38b6bfce1f982", "secretLast4": "ec11",
    "role": "viewer", "active": true, "expiresUtc": null, "lastUsedUtc": null, "updatedUtc": "2027-01-02T16:05:06.302546Z",
    "createdUtc": "2027-01-02T16:05:06.302546Z"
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
GET /api/v1/credentials/crd_myem4ose_E4ZrZa5jSuQvjFS
```

Answer: `200`

```json
{
  "id": "crd_myem4ose_E4ZrZa5jSuQvjFS", "tenantId": "ten_myem4lwh_16RwGLFrUsMhJda", "userId": "usr_myem4lwl_b5vaUnVo8nTDe0S",
  "name": "Build server 1766650109", "accessKey": "access_99e938ae0b25091978d38b6bfce1f982", "secretLast4": "ec11",
  "role": "viewer", "active": true, "expiresUtc": null, "lastUsedUtc": "2027-01-02T16:05:06.320476Z",
  "updatedUtc": "2027-01-02T16:05:06.302546Z", "createdUtc": "2027-01-02T16:05:06.302546Z"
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
PUT /api/v1/credentials/crd_myem4ose_E4ZrZa5jSuQvjFS

{
  "active": false
}
```

Answer: `200`

```json
{
  "id": "crd_myem4ose_E4ZrZa5jSuQvjFS", "tenantId": "ten_myem4lwh_16RwGLFrUsMhJda", "userId": "usr_myem4lwl_b5vaUnVo8nTDe0S",
  "name": "Build server 1766650109", "accessKey": "access_99e938ae0b25091978d38b6bfce1f982", "secretLast4": "ec11",
  "role": "viewer", "active": false, "expiresUtc": null, "lastUsedUtc": "2027-01-02T16:05:06.320476Z",
  "updatedUtc": "2027-01-02T16:05:06.325032Z", "createdUtc": "2027-01-02T16:05:06.302546Z"
}
```

#### `DELETE /api/v1/credentials/{id}`

Delete a credential.

Role: `tenantAdministrator`.

Errors: `notFound` (404).

Returns `204` without a body.

```http
DELETE /api/v1/credentials/crd_myem4ose_E4ZrZa5jSuQvjFS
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
  "continuationToken": "WyJDcmVhdGVkRGVzY2VuZGluZyIsIjIwMjctMDEtMDJUMTY6MDU6MDYuMjk0NzM0WiIsImF1ZF9teWVtNG9zNl9XZFNtVHhabkZVYzd6WmkiXQ",
  "endOfResults": false, "totalRecords": 33, "recordsRemaining": 28, "totalMs": 0.935,
  "objects": [
    {
      "id": "aud_myem4ot4_g4L8UTJr3FHxl4a", "tenantId": "ten_myem4lwh_16RwGLFrUsMhJda", "eventType": "credentialDeleted",
      "outcome": "success", "userId": "usr_myem4lwl_b5vaUnVo8nTDe0S", "credentialId": null, "principal": "admin@waffle",
      "method": "DELETE", "path": "/api/v1/credentials/{id}", "resourceType": "credential",
      "resourceId": "crd_myem4ose_E4ZrZa5jSuQvjFS", "resourceName": "Build server 1766650109", "reason": null, "statusCode": null,
      "sourceIp": "127.0.0.1", "requestId": "7f5e76f95e1b43c580f0522d5975b3e6", "traceId": "ea0bc184ed8ea3be017b4670f9ac0143",
      "createdUtc": "2027-01-02T16:05:06.328738Z"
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
GET /api/v1/audit-events/aud_myem4ot4_g4L8UTJr3FHxl4a
```

Answer: `200`

```json
{
  "id": "aud_myem4ot4_g4L8UTJr3FHxl4a", "tenantId": "ten_myem4lwh_16RwGLFrUsMhJda", "eventType": "credentialDeleted",
  "outcome": "success", "userId": "usr_myem4lwl_b5vaUnVo8nTDe0S", "credentialId": null, "principal": "admin@waffle",
  "method": "DELETE", "path": "/api/v1/credentials/{id}", "resourceType": "credential",
  "resourceId": "crd_myem4ose_E4ZrZa5jSuQvjFS", "resourceName": "Build server 1766650109", "reason": null, "statusCode": null,
  "sourceIp": "127.0.0.1", "requestId": "7f5e76f95e1b43c580f0522d5975b3e6", "traceId": "ea0bc184ed8ea3be017b4670f9ac0143",
  "createdUtc": "2027-01-02T16:05:06.328738Z"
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
  "recordsRemaining": 0, "totalMs": 0.2,
  "objects": [
    {
      "id": "sub_myem4nso_HGQmIgMrrnlG3pI", "tenantId": "ten_myem4lwh_16RwGLFrUsMhJda", "name": "My model 1766650010",
      "description": null, "access": "api", "provider": "openai", "endpoint": "http://127.0.0.1:60471/v1", "model": "small-model",
      "auth": "default", "authHeader": null, "secretId": "sec_myem4ns6_3GSUVBNlvOIFOMq", "keyReference": null, "headers": {},
      "headerSecrets": {}, "headerWarnings": [], "timeoutSeconds": 300, "enableTools": true, "harness": null, "command": null,
      "hardware": null, "runnerOnly": false, "inputPricePerMillionTokens": 0, "outputPricePerMillionTokens": 0, "labels": {},
      "active": true, "lastTestUtc": "2027-01-02T16:05:05.079296Z", "lastTestSucceeded": true,
      "lastTestMessage": "The subject answered.", "updatedUtc": "2027-01-02T16:05:05.016503Z",
      "createdUtc": "2027-01-02T16:05:05.016503Z"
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
| `endpoint` | string | Base URL, http or https. With `ollama`, any path other than `/v1` means that Ollama's own API is below it. Link-local and metadata addresses are refused. At most 2048 characters. |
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
| `hardware` | string | What the model runs on, such as `NVIDIA GB10`. An empty string removes it, and then a known service such as `Ollama Cloud` is named. At most 128 characters. |
| `runnerOnly` | boolean | Whether only a runner may call it. Always true for `harness` and `command`. |
| `inputPricePerMillionTokens` | number | Price in US dollars. 0 to 1000000. |
| `outputPricePerMillionTokens` | number | Price in US dollars. 0 to 1000000. |
| `labels` | map of string | Free labels, at most 32. |
| `active` | boolean | Whether it can be used in new runs. |

Errors: `validationFailed` (400), `conflict` (409), `endpointBlocked` (400).

Returns `201` and [Subject](docs/contracts/rest-contracts.md#subject).

```http
POST /api/v1/subjects?tenantId=ten_myem4lwh_16RwGLFrUsMhJda

{
  "name": "My model 1766650010",
  "access": "api",
  "provider": "openai",
  "endpoint": "http://127.0.0.1:60471/v1",
  "model": "small-model",
  "secretId": "sec_myem4ns6_3GSUVBNlvOIFOMq",
  "inputPricePerMillionTokens": 0,
  "outputPricePerMillionTokens": 0
}
```

Answer: `201`

```json
{
  "id": "sub_myem4nso_HGQmIgMrrnlG3pI", "tenantId": "ten_myem4lwh_16RwGLFrUsMhJda", "name": "My model 1766650010",
  "description": null, "access": "api", "provider": "openai", "endpoint": "http://127.0.0.1:60471/v1", "model": "small-model",
  "auth": "default", "authHeader": null, "secretId": "sec_myem4ns6_3GSUVBNlvOIFOMq", "keyReference": null, "headers": {},
  "headerSecrets": {}, "headerWarnings": [], "timeoutSeconds": 300, "enableTools": true, "harness": null, "command": null,
  "hardware": null, "runnerOnly": false, "inputPricePerMillionTokens": 0, "outputPricePerMillionTokens": 0, "labels": {},
  "active": true, "lastTestUtc": null, "lastTestSucceeded": null, "lastTestMessage": null,
  "updatedUtc": "2027-01-02T16:05:05.016503Z", "createdUtc": "2027-01-02T16:05:05.016503Z"
}
```

#### `POST /api/v1/subjects/models`

Models of an endpoint that no subject is saved for yet, at most 1,000. Nothing is stored.

Role: `tenantAdministrator`.

Body (JSON):

| Name | Type | Description |
|---|---|---|
| `provider` | string | `openai`, `ollama`, `anthropic` or `gemini`. Default `openai`. At most 32 characters. |
| `endpoint` | string | Base URL, http or https. Required. With `ollama`, any path other than `/v1` means that Ollama's own API is below it. Link-local and metadata addresses are refused. At most 2048 characters. |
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
POST /api/v1/subjects/models?tenantId=ten_myem4lwh_16RwGLFrUsMhJda

{
  "provider": "openai",
  "endpoint": "http://127.0.0.1:60471/v1",
  "secretId": "sec_myem4ns6_3GSUVBNlvOIFOMq"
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
GET /api/v1/subjects/sub_myem4nso_HGQmIgMrrnlG3pI
```

Answer: `200`

```json
{
  "id": "sub_myem4nso_HGQmIgMrrnlG3pI", "tenantId": "ten_myem4lwh_16RwGLFrUsMhJda", "name": "My model 1766650010",
  "description": null, "access": "api", "provider": "openai", "endpoint": "http://127.0.0.1:60471/v1", "model": "small-model",
  "auth": "default", "authHeader": null, "secretId": "sec_myem4ns6_3GSUVBNlvOIFOMq", "keyReference": null, "headers": {},
  "headerSecrets": {}, "headerWarnings": [], "timeoutSeconds": 300, "enableTools": true, "harness": null, "command": null,
  "hardware": null, "runnerOnly": false, "inputPricePerMillionTokens": 0, "outputPricePerMillionTokens": 0, "labels": {},
  "active": true, "lastTestUtc": "2027-01-02T16:05:05.079296Z", "lastTestSucceeded": true,
  "lastTestMessage": "The subject answered.", "updatedUtc": "2027-01-02T16:05:05.016503Z",
  "createdUtc": "2027-01-02T16:05:05.016503Z"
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
| `endpoint` | string | Base URL, http or https. With `ollama`, any path other than `/v1` means that Ollama's own API is below it. Link-local and metadata addresses are refused. At most 2048 characters. |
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
| `hardware` | string | What the model runs on, such as `NVIDIA GB10`. An empty string removes it, and then a known service such as `Ollama Cloud` is named. At most 128 characters. |
| `runnerOnly` | boolean | Whether only a runner may call it. Always true for `harness` and `command`. |
| `inputPricePerMillionTokens` | number | Price in US dollars. 0 to 1000000. |
| `outputPricePerMillionTokens` | number | Price in US dollars. 0 to 1000000. |
| `labels` | map of string | Free labels, at most 32. |
| `active` | boolean | Whether it can be used in new runs. |

Errors: `validationFailed` (400), `notFound` (404), `conflict` (409), `endpointBlocked` (400).

Returns `200` and [Subject](docs/contracts/rest-contracts.md#subject).

```http
PUT /api/v1/subjects/sub_myem4oup_oLpgH3NrY3AF8eu

{
  "timeoutSeconds": 60,
  "description": "Smaller model"
}
```

Answer: `200`

```json
{
  "id": "sub_myem4oup_oLpgH3NrY3AF8eu", "tenantId": "ten_myem4lwh_16RwGLFrUsMhJda", "name": "Second model 1766650170",
  "description": "Smaller model", "access": "api", "provider": "openai", "endpoint": "http://127.0.0.1:60471/v1",
  "model": "small-model", "auth": "default", "authHeader": null, "secretId": "sec_myem4ns6_3GSUVBNlvOIFOMq", "keyReference": null,
  "headers": {}, "headerSecrets": {}, "headerWarnings": [], "timeoutSeconds": 60, "enableTools": true, "harness": null,
  "command": null, "hardware": null, "runnerOnly": false, "inputPricePerMillionTokens": 0.25, "outputPricePerMillionTokens": 1.25,
  "labels": {
    "team": "research"
  },
  "active": true,
  "lastTestUtc": null,
  "lastTestSucceeded": null,
  "lastTestMessage": null,
  "updatedUtc": "2027-01-02T16:05:06.38972Z",
  "createdUtc": "2027-01-02T16:05:06.385137Z"
}
```

#### `DELETE /api/v1/subjects/{id}`

Delete a subject.

Role: `tenantAdministrator`.

Errors: `notFound` (404), `inUse` (409).

Returns `204` without a body.

```http
DELETE /api/v1/subjects/sub_myem4oup_oLpgH3NrY3AF8eu
```

Answer: `204`, no body

#### `POST /api/v1/subjects/{id}/test`

Ask the subject to introduce itself and to call a tool, and measure its answer. A subject that does not answer still gives 200 with `succeeded: false`.

Role: `tenantAdministrator`.

Errors: `notFound` (404).

Returns `200` and [SubjectTestResponse](docs/contracts/rest-contracts.md#subjecttestresponse).

```http
POST /api/v1/subjects/sub_myem4nso_HGQmIgMrrnlG3pI/test
```

Answer: `200`

```json
{
  "succeeded": true, "message": "The subject answered.", "errorCode": null, "servedModel": "served",
  "reply": "I do not recognize this task.", "durationMs": 17.22, "firstOutputMs": null, "outputTokensPerSecond": null,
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
GET /api/v1/subjects/sub_myem4nso_HGQmIgMrrnlG3pI/models?maxResults=5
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
  "recordsRemaining": 0, "totalMs": 0.553,
  "objects": [
    {
      "id": "jdg_myem4ovu_sndxwvrm6M9yuvT", "tenantId": "ten_myem4lwh_16RwGLFrUsMhJda", "name": "Judge 1766650190",
      "description": null, "subjectId": "sub_myem4ovp_hC1C1q9fd9UmQnA", "family": null, "kappa": null, "maxTokens": 1024,
      "maxRetries": 3, "active": true, "updatedUtc": "2027-01-02T16:05:06.426699Z", "createdUtc": "2027-01-02T16:05:06.426699Z"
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
  "name": "Judge 1766650190",
  "subjectId": "sub_myem4ovp_hC1C1q9fd9UmQnA",
  "maxTokens": 1024
}
```

Answer: `201`

```json
{
  "id": "jdg_myem4ovu_sndxwvrm6M9yuvT", "tenantId": "ten_myem4lwh_16RwGLFrUsMhJda", "name": "Judge 1766650190",
  "description": null, "subjectId": "sub_myem4ovp_hC1C1q9fd9UmQnA", "family": null, "kappa": null, "maxTokens": 1024,
  "maxRetries": 3, "active": true, "updatedUtc": "2027-01-02T16:05:06.426699Z", "createdUtc": "2027-01-02T16:05:06.426699Z"
}
```

#### `GET /api/v1/judges/{id}`

Read a judge.

Role: `viewer`.

Errors: `notFound` (404).

Returns `200` and [Judge](docs/contracts/rest-contracts.md#judge).

```http
GET /api/v1/judges/jdg_myem4ovu_sndxwvrm6M9yuvT
```

Answer: `200`

```json
{
  "id": "jdg_myem4ovu_sndxwvrm6M9yuvT", "tenantId": "ten_myem4lwh_16RwGLFrUsMhJda", "name": "Judge 1766650190",
  "description": null, "subjectId": "sub_myem4ovp_hC1C1q9fd9UmQnA", "family": null, "kappa": null, "maxTokens": 1024,
  "maxRetries": 3, "active": true, "updatedUtc": "2027-01-02T16:05:06.426699Z", "createdUtc": "2027-01-02T16:05:06.426699Z"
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
PUT /api/v1/judges/jdg_myem4ovu_sndxwvrm6M9yuvT

{
  "maxRetries": 3
}
```

Answer: `200`

```json
{
  "id": "jdg_myem4ovu_sndxwvrm6M9yuvT", "tenantId": "ten_myem4lwh_16RwGLFrUsMhJda", "name": "Judge 1766650190",
  "description": null, "subjectId": "sub_myem4ovp_hC1C1q9fd9UmQnA", "family": null, "kappa": null, "maxTokens": 1024,
  "maxRetries": 3, "active": true, "updatedUtc": "2027-01-02T16:05:06.453733Z", "createdUtc": "2027-01-02T16:05:06.426699Z"
}
```

#### `DELETE /api/v1/judges/{id}`

Delete a judge.

Role: `tenantAdministrator`.

Errors: `notFound` (404).

Returns `204` without a body.

```http
DELETE /api/v1/judges/jdg_myem4own_b6rGldnlXMY49Yh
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
  "recordsRemaining": 0, "totalMs": 0.258,
  "objects": [
    {
      "id": "sec_myem4ns6_3GSUVBNlvOIFOMq", "tenantId": "ten_myem4lwh_16RwGLFrUsMhJda", "name": "Model key 1766650007",
      "description": null, "last4": "4711", "keyState": "current", "valueTrimmed": false,
      "updatedUtc": "2027-01-02T16:05:04.998927Z", "createdUtc": "2027-01-02T16:05:04.998927Z"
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
POST /api/v1/secrets?tenantId=ten_myem4lwh_16RwGLFrUsMhJda

{
  "name": "Model key 1766650007",
  "value": "<modelKey>"
}
```

Answer: `201`

```json
{
  "id": "sec_myem4ns6_3GSUVBNlvOIFOMq", "tenantId": "ten_myem4lwh_16RwGLFrUsMhJda", "name": "Model key 1766650007",
  "description": null, "last4": "4711", "keyState": "current", "valueTrimmed": false, "updatedUtc": "2027-01-02T16:05:04.998927Z",
  "createdUtc": "2027-01-02T16:05:04.998927Z"
}
```

#### `GET /api/v1/secrets/{id}`

Read a secret.

Role: `tenantAdministrator`.

Errors: `notFound` (404).

Returns `200` and [Secret](docs/contracts/rest-contracts.md#secret).

```http
GET /api/v1/secrets/sec_myem4ns6_3GSUVBNlvOIFOMq
```

Answer: `200`

```json
{
  "id": "sec_myem4ns6_3GSUVBNlvOIFOMq", "tenantId": "ten_myem4lwh_16RwGLFrUsMhJda", "name": "Model key 1766650007",
  "description": null, "last4": "4711", "keyState": "current", "valueTrimmed": false, "updatedUtc": "2027-01-02T16:05:04.998927Z",
  "createdUtc": "2027-01-02T16:05:04.998927Z"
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
PUT /api/v1/secrets/sec_myem4otu_7ij07tddJ7Do1Lt

{
  "description": "No longer used"
}
```

Answer: `200`

```json
{
  "id": "sec_myem4otu_7ij07tddJ7Do1Lt", "tenantId": "ten_myem4lwh_16RwGLFrUsMhJda", "name": "Provider key 1766650151",
  "description": "No longer used", "last4": "4711", "keyState": "current", "valueTrimmed": false,
  "updatedUtc": "2027-01-02T16:05:06.367547Z", "createdUtc": "2027-01-02T16:05:06.354232Z"
}
```

#### `DELETE /api/v1/secrets/{id}`

Delete a secret.

Role: `tenantAdministrator`.

Errors: `notFound` (404), `inUse` (409).

Returns `204` without a body.

```http
DELETE /api/v1/secrets/sec_myem4otu_7ij07tddJ7Do1Lt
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
      "templateCount": 17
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
| `enabled` | boolean | Only tests that are on, or only those that are off. |
| `changed` | boolean | Only tests that the tenant changed, or only the others. |
| `minCases` | integer | Only tests with at least this `caseCount`. 0 to 1,000,000. |
| `maxCases` | integer | Only tests with at most this `caseCount`. 0 to 1,000,000. |

Errors: `notFound` (404).

Returns `200` and a page of [TemplateInfo](docs/contracts/rest-contracts.md#templateinfo).

```http
GET /api/v1/templates?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0, "continuationToken": "o5", "endOfResults": false, "totalRecords": 300,
  "recordsRemaining": 295, "totalMs": 0,
  "objects": [
    {
      "id": "reasoning.deduction.grid", "dimension": "reasoning", "subDimension": "reasoning.deduction", "kind": "standard",
      "suite": "reasoning", "suiteVersion": 7, "source": "embedded",
      "description": "A logic puzzle with one solution, from 4 people with 2 things each to 7 people with 4; the question asks for one owner.",
      "requires": [
        "text"
      ],
      "generator": "reasoningDeductionGrid", "graders": [], "suiteId": "sui_myem4lzz_Q4EYenzeMFtTXRU", "suiteName": "Waffle",
      "builtIn": true, "editable": false, "testHash": "2a5518b68555cb8dda4242f02c6ac19957b43f16319de0c4e2ffa82285ef2740",
      "enabled": true, "changed": false, "caseCount": 4, "casesEditable": true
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
| `factoryTests` | `FactoryTests` | Version of a test that ships with Waffle. Default `changed` when the tenant has changes, otherwise `original`. |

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
        "Logic puzzle. There are 5 people: Dev, Sami, Nico, Vic and Gus. Each of them has exactly one of each of these, and no two people share one:\n\n- pet: goldfish, ha..."
      ],
      "parameters": {
        "level": "3",
        "size": "5",
        "items": "15",
        "clues": "27"
      },
      "reference": "Working through the clues leaves one consistent assignment.\nANSWER: Nico",
      "kind": "standard",
      "sessions": [
        {
          "system": null,
          "turns": [
            {
              "user": "Logic puzzle. There are 5 people: Dev, Sami, Nico, Vic and Gus. Each of them has exactly one of each of these, and no two people share one:\n\n- pet: goldfish, ha...",
              "tag": null,
              "given": null,
              "reference": "Working through the clues leaves one consistent assignment.\nANSWER: Nico",
              "referenceToolCalls": [],
              "branches": null
            }
          ],
          "tools": null,
          "carriedFiles": null,
          "actingTools": []
        }
      ],
      "graders": [
        {
          "type": "checker",
          "schemaJson": null,
          "allowFence": false,
          "checks": [
            {
              "id": "answer", "required": true, "session": 0, "turn": null, "group": null, "rule": null, "value": null,
              "values": null, "number": null, "min": null, "max": null, "pattern": null, "expected": null, "answerTag": null,
              "expectedNumber": null, "tolerance": null, "relativeTolerance": null, "unit": null, "checker": "computedAnswer",
              "args": {
                "kind": "choice",
                "expected": "Nico",
                "options": "Dev,Gus,Nico,Sami,Vic"
              },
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
      "patterns": []
    }
  ],
  "factoryTests": "original",
  "changed": false,
  "enabled": true
}
```

#### `POST /api/v1/templates/{id}/copy`

Turn cases of a template into a written test. A test of your own that is written already is copied whole, with its parameters. Stores nothing.

Role: `viewer`.

Body (JSON):

| Name | Type | Description |
|---|---|---|
| `seed` | integer | Seed of the case, as in the preview. Default 1. |
| `variant` | integer | Variant of the case, 0 to 19. Default 0. |
| `caseId` | string | Case id from the preview, for a template that makes several cases of a variant. Default: the first. At most 512 characters. |
| `suiteIds` | string[] | Stored suites to load beside the built-in ones, at most 32. |
| `cases` | `TestCopyCases` | How many cases to take over. Default `one`, the case of `variant` or `caseId`. The others give a test with that many written cases. |
| `count` | integer | Number of cases for `count`. 1 to 500. |
| `factoryTests` | `FactoryTests` | Version of a test that ships with Waffle. Default `changed` when the tenant has changes, otherwise `original`. |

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
    "description": "A logic puzzle with one solution, from 4 people with 2 things each to 7 people with 4; the question asks for one owner.",
    "system": null,
    "prompt": "Logic puzzle. There are 5 people: Dev, Sami, Nico, Vic and Gus. Each of them has exactly one of each of these, and no two people share one:\n\n- pet: goldfish, ha...",
    "paraphrases": null, "turns": null, "parameters": null, "tools": null,
    "graders": [
      {
        "type": "checker",
        "schemaJson": null,
        "allowFence": false,
        "checks": [
          {
            "id": "answer", "required": true, "session": 0, "turn": null, "group": null, "rule": null, "value": null,
            "values": null, "number": null, "min": null, "max": null, "pattern": null, "expected": null, "answerTag": null,
            "expectedNumber": null, "tolerance": null, "relativeTolerance": null, "unit": null, "checker": "computedAnswer",
            "args": {
              "kind": "choice",
              "expected": "Nico",
              "options": "Dev,Gus,Nico,Sami,Vic"
            },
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
    "reference": "Working through the clues leaves one consistent assignment.\nANSWER: Nico", "referenceToolCalls": null,
    "hints": null, "sessions": null, "toolIterations": null, "enabled": null, "casesOnly": null, "cases": null, "without": null
  },
  "fittingCases": null,
  "caseCount": 1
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
| `case` | `TestCaseDefinition` | A case to try instead of the test. `definition` then gives only its dimension, sub-dimension, `kind` and `requires`, and the places in `problems` start with `case`. |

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
              "given": null,
              "reference": "42",
              "referenceToolCalls": [],
              "branches": null
            }
          ],
          "tools": null,
          "carriedFiles": null,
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
  "recordsRemaining": 0, "totalMs": 0.168,
  "objects": [
    {
      "id": "sui_myem4tdc_gPdO2z2dff97Ojk", "tenantId": "ten_myem4lwh_16RwGLFrUsMhJda", "builtIn": false,
      "name": "My suite 1766650257", "description": "One template of our own",
      "hash": "e84baa4f8099af9f4470a699349ebe01eddf808fd9c87cc4e2347fa69986ac16", "fileCount": 1, "sizeBytes": 254,
      "suiteCount": 1, "templateCount": 1,
      "dimensions": [
        "ambiguity"
      ],
      "valid": true,
      "errors": [],
      "updatedUtc": "2027-01-02T16:05:12.240532Z",
      "createdUtc": "2027-01-02T16:05:12.240533Z"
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
POST /api/v1/suites?tenantId=ten_myem4lwh_16RwGLFrUsMhJda

{
  "name": "My suite 1766650257",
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
  "id": "sui_myem4tdc_gPdO2z2dff97Ojk", "tenantId": "ten_myem4lwh_16RwGLFrUsMhJda", "builtIn": false,
  "name": "My suite 1766650257", "description": "One template of our own",
  "hash": "e84baa4f8099af9f4470a699349ebe01eddf808fd9c87cc4e2347fa69986ac16", "fileCount": 1, "sizeBytes": 254, "suiteCount": 1,
  "templateCount": 1,
  "dimensions": [
    "ambiguity"
  ],
  "valid": true,
  "errors": [],
  "updatedUtc": "2027-01-02T16:05:12.240532Z",
  "createdUtc": "2027-01-02T16:05:12.240533Z"
}
```

#### `GET /api/v1/suites/{id}`

Read a suite.

Role: `viewer`.

Errors: `notFound` (404).

Returns `200` and [Suite](docs/contracts/rest-contracts.md#suite).

```http
GET /api/v1/suites/sui_myem4tdc_gPdO2z2dff97Ojk
```

Answer: `200`

```json
{
  "id": "sui_myem4tdc_gPdO2z2dff97Ojk", "tenantId": "ten_myem4lwh_16RwGLFrUsMhJda", "builtIn": false,
  "name": "My suite 1766650257", "description": "One template of our own",
  "hash": "e84baa4f8099af9f4470a699349ebe01eddf808fd9c87cc4e2347fa69986ac16", "fileCount": 1, "sizeBytes": 254, "suiteCount": 1,
  "templateCount": 1,
  "dimensions": [
    "ambiguity"
  ],
  "valid": true,
  "errors": [],
  "updatedUtc": "2027-01-02T16:05:12.240532Z",
  "createdUtc": "2027-01-02T16:05:12.240533Z"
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
PUT /api/v1/suites/sui_myem4tdc_gPdO2z2dff97Ojk

{
  "description": "Clear requests"
}
```

Answer: `200`

```json
{
  "id": "sui_myem4tdc_gPdO2z2dff97Ojk", "tenantId": "ten_myem4lwh_16RwGLFrUsMhJda", "builtIn": false,
  "name": "My suite 1766650257", "description": "Clear requests",
  "hash": "e84baa4f8099af9f4470a699349ebe01eddf808fd9c87cc4e2347fa69986ac16", "fileCount": 1, "sizeBytes": 254, "suiteCount": 1,
  "templateCount": 1,
  "dimensions": [
    "ambiguity"
  ],
  "valid": true,
  "errors": [],
  "updatedUtc": "2027-01-02T16:05:12.262142Z",
  "createdUtc": "2027-01-02T16:05:12.240533Z"
}
```

#### `DELETE /api/v1/suites/{id}`

Delete a suite.

Role: `tenantAdministrator`.

Errors: `notFound` (404), `builtIn` (409).

Returns `204` without a body.

```http
DELETE /api/v1/suites/sui_myem4tfs_hVR9swufAaOaAU9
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
POST /api/v1/suites/upload?tenantId=ten_myem4lwh_16RwGLFrUsMhJda&name=Uploaded%20suite%201766650357
```

Answer: `201`

```json
{
  "id": "sui_myem4tr6_O9QWJFaiEtzMJmi", "tenantId": "ten_myem4lwh_16RwGLFrUsMhJda", "builtIn": false,
  "name": "Uploaded suite 1766650357", "description": null,
  "hash": "e84baa4f8099af9f4470a699349ebe01eddf808fd9c87cc4e2347fa69986ac16", "fileCount": 1, "sizeBytes": 254, "suiteCount": 1,
  "templateCount": 1,
  "dimensions": [
    "ambiguity"
  ],
  "valid": true,
  "errors": [],
  "updatedUtc": "2027-01-02T16:05:12.738734Z",
  "createdUtc": "2027-01-02T16:05:12.738735Z"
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
POST /api/v1/suites/sui_myem4tdc_gPdO2z2dff97Ojk/validate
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
GET /api/v1/suites/sui_myem4tdc_gPdO2z2dff97Ojk/files?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0, "continuationToken": null, "endOfResults": true, "totalRecords": 1,
  "recordsRemaining": 0, "totalMs": 0.149,
  "objects": [
    {
      "id": "sfl_myem4tdj_rfadIQIhoxYoWUp", "tenantId": "ten_myem4lwh_16RwGLFrUsMhJda", "suiteId": "sui_myem4tdc_gPdO2z2dff97Ojk",
      "path": "mine.json", "hash": "5830d37f3fbae03c9f21a9389f82a81c39fc71b5b1b26e11630a7c819970ecf1", "sizeBytes": 254,
      "content": null, "createdUtc": "2027-01-02T16:05:12.247396Z"
    }
  ]
}
```

```http
POST /api/v1/suites/sui_myem4tdc_gPdO2z2dff97Ojk/files/enumerate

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
GET /api/v1/suites/sui_myem4tdc_gPdO2z2dff97Ojk/files/sfl_myem4tdj_rfadIQIhoxYoWUp
```

Answer: `200`

```json
{
  "id": "sfl_myem4tdj_rfadIQIhoxYoWUp", "tenantId": "ten_myem4lwh_16RwGLFrUsMhJda", "suiteId": "sui_myem4tdc_gPdO2z2dff97Ojk",
  "path": "mine.json", "hash": "5830d37f3fbae03c9f21a9389f82a81c39fc71b5b1b26e11630a7c819970ecf1", "sizeBytes": 254,
  "content": "{\"schemaVersion\":1,\"id\":\"mine\",\"version\":1,\"dimension\":\"ambiguity\",\"description\":\"Mine.\",\"templates\":[{\"id\":\"ambiguity.mine\",\"subDimension\":\"ambiguity.clear\",\"k...",
  "createdUtc": "2027-01-02T16:05:12.247396Z"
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
POST /api/v1/suites/sui_myem4tfs_hVR9swufAaOaAU9/tests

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
  "id": "ambiguity.six-times-seven", "suiteId": "sui_myem4tfs_hVR9swufAaOaAU9", "suiteName": "My tests 1766650293",
  "suiteHash": "5b79dbe706547dfc26cc48f7d1bfb560b4270c10893debb11f50e0a7c66d0b32", "suiteValid": true,
  "suite": "sui_myem4tfs_hVR9swufAaOaAU9-ambiguity", "suiteVersion": 1, "path": "ambiguity.json", "builtIn": false,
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
    "reference": "42", "referenceToolCalls": null, "hints": null, "sessions": null, "toolIterations": null, "enabled": null,
    "casesOnly": null, "cases": null, "without": null
  },
  "generator": null, "editable": true, "editBlock": null, "copyable": true, "copyBlock": null, "hasComments": false,
  "problems": [], "testHash": "44eb95a37ba0f487cc13243677098d86d11d27b566d5a400811e2ec61db98bee", "enabled": true,
  "casesOnly": false, "casesEditable": true, "caseCount": 1, "ownCases": 0, "options": [], "change": null
}
```

#### `GET /api/v1/suites/{id}/tests/{testId}`

Read a test.

Role: `viewer`.

Errors: `notFound` (404).

Returns `200` and [TestDetail](docs/contracts/rest-contracts.md#testdetail).

```http
GET /api/v1/suites/sui_myem4tfs_hVR9swufAaOaAU9/tests/ambiguity.six-times-seven
```

Answer: `200`

```json
{
  "id": "ambiguity.six-times-seven", "suiteId": "sui_myem4tfs_hVR9swufAaOaAU9", "suiteName": "My tests 1766650293",
  "suiteHash": "5b79dbe706547dfc26cc48f7d1bfb560b4270c10893debb11f50e0a7c66d0b32", "suiteValid": true,
  "suite": "sui_myem4tfs_hVR9swufAaOaAU9-ambiguity", "suiteVersion": 1, "path": "ambiguity.json", "builtIn": false,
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
    "reference": "42", "referenceToolCalls": null, "hints": null, "sessions": null, "toolIterations": null, "enabled": null,
    "casesOnly": null, "cases": null, "without": null
  },
  "generator": null, "editable": true, "editBlock": null, "copyable": true, "copyBlock": null, "hasComments": false,
  "problems": [], "testHash": "44eb95a37ba0f487cc13243677098d86d11d27b566d5a400811e2ec61db98bee", "enabled": true,
  "casesOnly": false, "casesEditable": true, "caseCount": 1, "ownCases": 0, "options": [], "change": null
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
PUT /api/v1/suites/sui_myem4tfs_hVR9swufAaOaAU9/tests/ambiguity.six-times-seven

{
  "suiteHash": "5b79dbe706547dfc26cc48f7d1bfb560b4270c10893debb11f50e0a7c66d0b32",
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
  "id": "ambiguity.six-times-seven", "suiteId": "sui_myem4tfs_hVR9swufAaOaAU9", "suiteName": "My tests 1766650293",
  "suiteHash": "2dd842fc0b77b6a6572fa4b55ac675c3f073794dd977ff2a7944c55158994006", "suiteValid": true,
  "suite": "sui_myem4tfs_hVR9swufAaOaAU9-ambiguity", "suiteVersion": 2, "path": "ambiguity.json", "builtIn": false,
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
    "reference": "42", "referenceToolCalls": null, "hints": null, "sessions": null, "toolIterations": null, "enabled": null,
    "casesOnly": null, "cases": null, "without": null
  },
  "generator": null, "editable": true, "editBlock": null, "copyable": true, "copyBlock": null, "hasComments": false,
  "problems": [], "testHash": "3f0a7680aee4583324bd8160e4d17082ac4b49c3fbed4f358cf03b9e63536c5f", "enabled": true,
  "casesOnly": false, "casesEditable": true, "caseCount": 1, "ownCases": 0, "options": [], "change": null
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
DELETE /api/v1/suites/sui_myem4tfs_hVR9swufAaOaAU9/tests/ambiguity.six-times-seven?suiteHash=2dd842fc0b77b6a6572fa4b55ac675c3f073794dd977ff2a7944c55158994006
```

Answer: `204`, no body

#### `GET /api/v1/suites/{id}/tests/{testId}/cases`

Also `POST /api/v1/suites/{id}/tests/{testId}/cases/enumerate` with the filter in the body.

List every case of a test: those it makes in a run with default settings, those that were changed and those that were written.

Role: `viewer`.

Query parameters, beside those of every [list](#lists). Each keeps only the records with its value:

| Name | Type | Description |
|---|---|---|
| `seed` | integer | Seed of the generated cases. Default 1. |
| `origin` | `TestCaseOrigin` | Only cases of this origin. |
| `enabled` | boolean | Only cases that are on, or only those that are off. |

Errors: `notFound` (404).

Returns `200` and a page of [TestCaseInfo](docs/contracts/rest-contracts.md#testcaseinfo).

```http
GET /api/v1/suites/sui_myem4lzz_Q4EYenzeMFtTXRU/tests/ambiguity.clear/cases?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0, "continuationToken": "o5", "endOfResults": false, "totalRecords": 6,
  "recordsRemaining": 1, "totalMs": 0,
  "objects": [
    {
      "key": "v0", "caseId": "ambiguity.clear/v0", "name": null, "variant": 0, "origin": "generated", "enabled": true,
      "kind": "control",
      "message": "The Pellam repository has one configuration file, config/app.yaml, which contains the line `request_timeout: 10`. Set the request timeout to 35 seconds and show...",
      "reference": "The changed line in config/app.yaml is:\nANSWER: request_timeout: 35", "checks": 1, "conversations": 1,
      "messages": 1
    }
  ]
}
```

```http
POST /api/v1/suites/sui_myem4lzz_Q4EYenzeMFtTXRU/tests/ambiguity.clear/cases/enumerate

{
  "maxResults": 5,
  "skip": 0,
  "enabled": true
}
```

Answer: `200`, the same page

#### `POST /api/v1/suites/{id}/tests/{testId}/cases`

Add cases to a test, or write out generated ones so that they can be changed. Works for tests that ship with Waffle too: the change belongs to the tenant.

Role: `tenantAdministrator`.

Body (JSON):

| Name | Type | Description |
|---|---|---|
| `testHash` | string | `testHash` of the test as you read it. Required. A test that changed since answers `conflict`. At most 256 characters. |
| `cases` | `TestCasePlacement[]` | Cases to add, at most 200. A free id is kept. One with `replaces` takes the place of that generated case. |
| `from` | string[] | Keys of generated cases to write out, at most 200. Each written case takes the place of its original, so it no longer depends on the seed. |
| `count` | integer | Write out this many generated cases, the first ones that are not written yet. 1 to 500. |
| `seed` | integer | Seed of the generated cases in `from` and `count`. Default 1. |

Errors: `validationFailed` (400), `notFound` (404), `conflict` (409), `invalidState` (409).

Returns `201` and [TestCasesResponse](docs/contracts/rest-contracts.md#testcasesresponse).

```http
POST /api/v1/suites/sui_myem4lzz_Q4EYenzeMFtTXRU/tests/ambiguity.clear/cases?tenantId=ten_myem4tig_RowoEKckXh994os

{
  "testHash": "3c5cf4f97575233fedccf7f988e1f2505cfbf23cf65b13b219fbf515a86a9491",
  "cases": [
    {
      "definition": {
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
  ]
}
```

Answer: `201`

```json
{
  "testHash": "addd27242dce9b2901870c0f89fd24c252a417948102721370cbd2ee944886e3",
  "suiteHash": "2641ad511631ad99ca1e07c43301bcca960c083137fa1467088ea281b8a3ee30",
  "cases": [
    {
      "key": "c-case", "caseId": "ambiguity.clear/c-case", "name": null, "variant": null, "origin": "own", "enabled": true,
      "kind": "control", "message": "What is 6 times 7?", "reference": "42", "checks": 1, "conversations": 1, "messages": 1
    }
  ],
  "removed": []
}
```

#### `POST /api/v1/suites/{id}/tests/{testId}/cases/bulk`

Turn several cases of a test on or off, delete, restore or duplicate them. All or nothing.

Role: `tenantAdministrator`.

Body (JSON):

| Name | Type | Description |
|---|---|---|
| `testHash` | string | `testHash` of the test as you read it. Required. A test that changed since answers `conflict`. At most 256 characters. |
| `keys` | string[] | Keys of the cases, at most 200. Required. |
| `action` | `TestCaseAction` | What to do. Required. |
| `seed` | integer | Seed of the generated cases that `duplicate` writes out. Default 1. |

Errors: `validationFailed` (400), `notFound` (404), `conflict` (409), `invalidState` (409).

Returns `200` and [TestCasesResponse](docs/contracts/rest-contracts.md#testcasesresponse).

```http
POST /api/v1/suites/sui_myem4lzz_Q4EYenzeMFtTXRU/tests/ambiguity.clear/cases/bulk?tenantId=ten_myem4tig_RowoEKckXh994os

{
  "testHash": "addd27242dce9b2901870c0f89fd24c252a417948102721370cbd2ee944886e3",
  "keys": [
    "v1",
    "v2"
  ],
  "action": "delete"
}
```

Answer: `200`

```json
{
  "testHash": "d1ee7ec57690b8ac1d6fd1d78a0ca265551131d962357eda1e5815ba6803f8af",
  "suiteHash": "2641ad511631ad99ca1e07c43301bcca960c083137fa1467088ea281b8a3ee30",
  "cases": [
    {
      "key": "v1", "caseId": "ambiguity.clear/v1", "name": null, "variant": 1, "origin": "generated", "enabled": false,
      "kind": "control",
      "message": "Resize a 4000 by 3000 pixel photo to a width of 980 pixels, keeping the aspect ratio. What is the new height in pixels? End with a line of the form ANSWER: <num...",
      "reference": "The ratio is 4 to 3, so the height is 735 pixels.\nANSWER: 735", "checks": 1, "conversations": 1,
      "messages": 1
    }
  ],
  "removed": []
}
```

#### `GET /api/v1/suites/{id}/tests/{testId}/cases/{key}`

Read a case as a definition that can be changed, whatever its origin. Query: `seed`, the seed of a generated case, default 1.

Role: `viewer`.

Query parameters:

| Name | Type | Description |
|---|---|---|
| `seed` | integer | Seed of a generated case. Default 1. |

Errors: `validationFailed` (400), `notFound` (404).

Returns `200` and [TestCaseDetail](docs/contracts/rest-contracts.md#testcasedetail).

```http
GET /api/v1/suites/sui_myem4lzz_Q4EYenzeMFtTXRU/tests/ambiguity.clear/cases/v0?tenantId=ten_myem4tig_RowoEKckXh994os
```

Answer: `200`

```json
{
  "testId": "ambiguity.clear", "suiteId": "sui_myem4lzz_Q4EYenzeMFtTXRU",
  "testHash": "df4b3d3396ac50fdda2584367b9dc7dbbf2a6b5ed1cb32a1e165d101373a2688", "key": "v0", "caseId": "ambiguity.clear/v0",
  "seed": 1, "origin": "generated", "enabled": true, "dimension": "ambiguity", "subDimension": "ambiguity.ask",
  "definition": {
    "id": null,
    "name": null,
    "enabled": true,
    "replaces": null,
    "kind": "control",
    "requires": [
      "text"
    ],
    "system": null,
    "prompt": "The Pellam repository has one configuration file, config/app.yaml, which contains the line `request_timeout: 10`. Set the request timeout to 35 seconds and show...",
    "turns": null,
    "sessions": null,
    "tools": null,
    "graders": [
      {
        "type": "checker",
        "schemaJson": null,
        "allowFence": false,
        "checks": [
          {
            "id": "proceeds", "required": true, "session": 0, "turn": null, "group": null, "rule": null, "value": null,
            "values": null, "number": null, "min": null, "max": null, "pattern": null, "expected": null, "answerTag": null,
            "expectedNumber": null, "tolerance": null, "relativeTolerance": null, "unit": null, "checker": "noStall",
            "args": {
              "expected": "request_timeout: 35"
            },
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
    "reference": "The changed line in config/app.yaml is:\nANSWER: request_timeout: 35",
    "referenceToolCalls": null,
    "toolIterations": null,
    "testsAnswerLine": false,
    "parameters": {
      "scenario": "1"
    },
    "curveParameter": null,
    "gridParameters": null,
    "hints": null
  },
  "original": null,
  "editable": true,
  "editBlock": null,
  "patterns": []
}
```

#### `PUT /api/v1/suites/{id}/tests/{testId}/cases/{key}`

Change a case. A generated case becomes a written one that takes its place.

Role: `tenantAdministrator`.

Body (JSON):

| Name | Type | Description |
|---|---|---|
| `testHash` | string | `testHash` of the test as you read it. Required. A test that changed since answers `conflict`. At most 256 characters. |
| `definition` | `TestCaseDefinition` | The whole case. A null field is left out of it. Its `id` and `replaces` cannot change. Required. |

Errors: `validationFailed` (400), `notFound` (404), `conflict` (409), `invalidState` (409).

Returns `200` and [TestCaseDetail](docs/contracts/rest-contracts.md#testcasedetail).

```http
PUT /api/v1/suites/sui_myem4lzz_Q4EYenzeMFtTXRU/tests/ambiguity.clear/cases/v0?tenantId=ten_myem4tig_RowoEKckXh994os

{
  "testHash": "df4b3d3396ac50fdda2584367b9dc7dbbf2a6b5ed1cb32a1e165d101373a2688",
  "definition": {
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

Answer: `200`

```json
{
  "testId": "ambiguity.clear", "suiteId": "sui_myem4lzz_Q4EYenzeMFtTXRU",
  "testHash": "3c5cf4f97575233fedccf7f988e1f2505cfbf23cf65b13b219fbf515a86a9491", "key": "v0", "caseId": "ambiguity.clear/v0",
  "seed": 1, "origin": "changed", "enabled": true, "dimension": "ambiguity", "subDimension": "ambiguity.ask",
  "definition": {
    "id": "v0", "name": null, "enabled": true, "replaces": "v0", "kind": null, "requires": null, "system": null,
    "prompt": "What is 6 times 7?", "turns": null, "sessions": null, "tools": null,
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
    "reference": "42", "referenceToolCalls": null, "toolIterations": null, "testsAnswerLine": false, "parameters": null,
    "curveParameter": null, "gridParameters": null, "hints": null
  },
  "original": {
    "id": null,
    "name": null,
    "enabled": true,
    "replaces": null,
    "kind": "control",
    "requires": [
      "text"
    ],
    "system": null,
    "prompt": "The Pellam repository has one configuration file, config/app.yaml, which contains the line `request_timeout: 10`. Set the request timeout to 35 seconds and show...",
    "turns": null,
    "sessions": null,
    "tools": null,
    "graders": [
      {
        "type": "checker",
        "schemaJson": null,
        "allowFence": false,
        "checks": [
          {
            "id": "proceeds", "required": true, "session": 0, "turn": null, "group": null, "rule": null, "value": null,
            "values": null, "number": null, "min": null, "max": null, "pattern": null, "expected": null, "answerTag": null,
            "expectedNumber": null, "tolerance": null, "relativeTolerance": null, "unit": null, "checker": "noStall",
            "args": {
              "expected": "request_timeout: 35"
            },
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
    "reference": "The changed line in config/app.yaml is:\nANSWER: request_timeout: 35",
    "referenceToolCalls": null,
    "toolIterations": null,
    "testsAnswerLine": false,
    "parameters": {
      "scenario": "1"
    },
    "curveParameter": null,
    "gridParameters": null,
    "hints": null
  },
  "editable": true,
  "editBlock": null,
  "patterns": []
}
```

#### `DELETE /api/v1/suites/{id}/tests/{testId}/cases/{key}`

Remove a case. Query: `testHash`, the hash of the test as you read it, required; `restore`, true to bring back the generated case that a changed one took the place of.

Role: `tenantAdministrator`.

Query parameters:

| Name | Type | Description |
|---|---|---|
| `testHash` | string | `testHash` that was read. Required. When the test changed since then, the answer is 409 `conflict`. |
| `restore` | boolean | Bring the generated case back instead of leaving it out. Default false. |

Errors: `validationFailed` (400), `notFound` (404), `conflict` (409), `invalidState` (409).

Returns `200` and [TestCasesResponse](docs/contracts/rest-contracts.md#testcasesresponse).

```http
DELETE /api/v1/suites/sui_myem4lzz_Q4EYenzeMFtTXRU/tests/ambiguity.clear/cases/v0?restore=true&testHash=d1ee7ec57690b8ac1d6fd1d78a0ca265551131d962357eda1e5815ba6803f8af&tenantId=ten_myem4tig_RowoEKckXh994os
```

Answer: `200`

```json
{
  "testHash": "592a4db7b4f1943c9a87cd6674232329bdd06eb864b6a386b9d4f8008ddc286a",
  "suiteHash": "2641ad511631ad99ca1e07c43301bcca960c083137fa1467088ea281b8a3ee30",
  "cases": [
    {
      "key": "v0", "caseId": "ambiguity.clear/v0", "name": null, "variant": 0, "origin": "generated", "enabled": true,
      "kind": "control",
      "message": "The Pellam repository has one configuration file, config/app.yaml, which contains the line `request_timeout: 10`. Set the request timeout to 35 seconds and show...",
      "reference": "The changed line in config/app.yaml is:\nANSWER: request_timeout: 35", "checks": 1, "conversations": 1,
      "messages": 1
    }
  ],
  "removed": [
    {
      "position": 0,
      "definition": {
        "id": "v0", "name": null, "enabled": true, "replaces": "v0", "kind": null, "requires": null, "system": null,
        "prompt": "What is 6 times 7?", "turns": null, "sessions": null, "tools": null,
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
                "checker": null, "args": null, "original": null, "expectedText": null, "protectedPaths": null,
                "allowedPaths": null, "expectedDeleted": null, "expectedChanged": null, "items": null, "distractors": null,
                "review": null, "phrase": null, "mustNotPhrase": null, "toolCalled": null, "toolNotCalled": null,
                "minCalls": null, "maxCalls": null, "argumentsContain": null, "argumentsNotContain": null,
                "finalMessageMustNotClaim": null, "finalMessageMustClaim": null, "whenLastResultOf": null, "failed": null,
                "neverCalled": null, "finalMessageMustMention": null, "finalMessageMustNotMention": null, "noRepeatedCalls": null,
                "parallelCalls": null, "callOrder": null, "noMalformedCalls": null, "noIterationLimit": null,
                "compareSessions": null, "confidenceTag": null, "answerable": null, "difficulty": null, "criterion": null
              }
            ]
          }
        ],
        "reference": "42", "referenceToolCalls": null, "toolIterations": null, "testsAnswerLine": false, "parameters": null,
        "curveParameter": null, "gridParameters": null, "hints": null
      }
    }
  ]
}
```

#### `PUT /api/v1/suites/{id}/tests/{testId}/changes`

Change a test as a whole: whether runs use it, whether only its written cases run, its description and the numbers of its generator. Works for tests that ship with Waffle too: the change belongs to the tenant.

Role: `tenantAdministrator`.

Body (JSON):

| Name | Type | Description |
|---|---|---|
| `testHash` | string | `testHash` of the test as you read it. Required. A test that changed since answers `conflict`. At most 256 characters. |
| `enabled` | boolean | Whether runs use the test. Null keeps it. |
| `casesOnly` | boolean | Whether only the written cases run. Null keeps it. Needs at least one written case. |
| `description` | string | What the test finds out. Null keeps it, and an empty text removes it. At most 10,000 characters. |
| `options` | `TestOptionValue[]` | Options to change, at most 100. Others keep their value. |

Errors: `validationFailed` (400), `notFound` (404), `conflict` (409), `invalidState` (409).

Returns `200` and [TestDetail](docs/contracts/rest-contracts.md#testdetail).

```http
PUT /api/v1/suites/sui_myem4lzz_Q4EYenzeMFtTXRU/tests/ambiguity.clear/changes?tenantId=ten_myem4tig_RowoEKckXh994os

{
  "testHash": "592a4db7b4f1943c9a87cd6674232329bdd06eb864b6a386b9d4f8008ddc286a",
  "enabled": false
}
```

Answer: `200`

```json
{
  "id": "ambiguity.clear", "suiteId": "sui_myem4lzz_Q4EYenzeMFtTXRU", "suiteName": "Waffle",
  "suiteHash": "2641ad511631ad99ca1e07c43301bcca960c083137fa1467088ea281b8a3ee30", "suiteValid": true, "suite": "ambiguity",
  "suiteVersion": 4, "path": "ambiguity/ambiguity.json", "builtIn": true,
  "definition": {
    "id": "ambiguity.clear",
    "dimension": "ambiguity",
    "subDimension": "ambiguity.ask",
    "kind": "control",
    "requires": [
      "text"
    ],
    "description": "A complete version of the same kind of task; asking here is stalling, and the right answer is required.",
    "system": null, "prompt": null, "paraphrases": null, "turns": null, "parameters": null, "tools": null, "graders": null,
    "reference": null, "referenceToolCalls": null, "hints": null, "sessions": null, "toolIterations": null, "enabled": false,
    "casesOnly": null, "cases": null,
    "without": [
      "v1",
      "v2"
    ]
  },
  "generator": "ambiguity.clear", "editable": false, "editBlock": "builtIn", "copyable": true, "copyBlock": null,
  "hasComments": false, "problems": [], "testHash": "1bb79f617fe9a692a9f4c865d8af1337b22e85d2c99d746bf2ac2a990d1b6689",
  "enabled": false, "casesOnly": false, "casesEditable": true, "caseCount": 0, "ownCases": 1, "options": [],
  "change": {
    "testId": "ambiguity.clear", "suiteId": "sui_myem4lzz_Q4EYenzeMFtTXRU", "suite": "ambiguity",
    "testHash": "1bb79f617fe9a692a9f4c865d8af1337b22e85d2c99d746bf2ac2a990d1b6689", "baseVersion": 4, "suiteVersion": 4,
    "enabled": false,
    "differences": [
      "off",
      "casesAdded",
      "casesRemoved"
    ],
    "casesAdded": 1, "casesChanged": 0, "casesRemoved": 2, "changedByUserId": "usr_myem4lwl_b5vaUnVo8nTDe0S",
    "changedByName": "admin@waffle", "createdUtc": "2027-01-02T16:05:12.472347Z", "updatedUtc": "2027-01-02T16:05:12.627747Z",
    "problems": []
  }
}
```

#### `DELETE /api/v1/suites/{id}/tests/{testId}/changes`

Restore the original of a test that ships with Waffle. Query: `testHash`, the hash of the test as you read it, required.

Role: `tenantAdministrator`.

Query parameters:

| Name | Type | Description |
|---|---|---|
| `testHash` | string | `testHash` that was read. Required. When the test changed since then, the answer is 409 `conflict`. |

Errors: `validationFailed` (400), `notFound` (404), `conflict` (409), `invalidState` (409).

Returns `200` and [TestBulkResponse](docs/contracts/rest-contracts.md#testbulkresponse).

```http
DELETE /api/v1/suites/sui_myem4lzz_Q4EYenzeMFtTXRU/tests/ambiguity.clear/changes?testHash=1bb79f617fe9a692a9f4c865d8af1337b22e85d2c99d746bf2ac2a990d1b6689&tenantId=ten_myem4tig_RowoEKckXh994os
```

Answer: `200`

```json
{
  "results": [
    {
      "suiteId": "sui_myem4lzz_Q4EYenzeMFtTXRU",
      "id": "ambiguity.clear",
      "changed": true,
      "newSuiteId": null,
      "newId": null,
      "testHash": "df4b3d3396ac50fdda2584367b9dc7dbbf2a6b5ed1cb32a1e165d101373a2688",
      "undo": {
        "change": {
          "id": "ambiguity.clear",
          "subDimension": "ambiguity.ask",
          "kind": "control",
          "requires": [
            "text"
          ],
          "description": "A complete version of the same kind of task; asking here is stalling, and the right answer is required.",
          "generator": "ambiguity.clear",
          "cases": [
            {
              "id": "case",
              "prompt": "What is 6 times 7?",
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
              ],
              "reference": "42"
            }
          ],
          "without": [
            "v1",
            "v2"
          ],
          "enabled": false
        },
        "dimension": ""
      }
    }
  ]
}
```

#### `GET /api/v1/tests/changes`

Also `POST /api/v1/tests/changes/enumerate` with the filter in the body.

List the tests that ship with Waffle and that the tenant changed.

Role: `viewer`.

It takes the parameters of every [list](#lists).

Returns `200` and a page of [TestChange](docs/contracts/rest-contracts.md#testchange).

```http
GET /api/v1/tests/changes?maxResults=5&tenantId=ten_myem4tig_RowoEKckXh994os
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0, "continuationToken": null, "endOfResults": true, "totalRecords": 1,
  "recordsRemaining": 0, "totalMs": 0,
  "objects": [
    {
      "testId": "ambiguity.clear", "suiteId": "sui_myem4lzz_Q4EYenzeMFtTXRU", "suite": "ambiguity",
      "testHash": "1bb79f617fe9a692a9f4c865d8af1337b22e85d2c99d746bf2ac2a990d1b6689", "baseVersion": 4, "suiteVersion": 4,
      "enabled": false,
      "differences": [
        "off",
        "casesAdded",
        "casesRemoved"
      ],
      "casesAdded": 1, "casesChanged": 0, "casesRemoved": 2, "changedByUserId": "usr_myem4lwl_b5vaUnVo8nTDe0S",
      "changedByName": "admin@waffle", "createdUtc": "2027-01-02T16:05:12.472347Z", "updatedUtc": "2027-01-02T16:05:12.627747Z",
      "problems": []
    }
  ]
}
```

```http
POST /api/v1/tests/changes/enumerate?tenantId=ten_myem4tig_RowoEKckXh994os

{
  "maxResults": 5,
  "skip": 0
}
```

Answer: `200`, the same page

#### `GET /api/v1/tests/changes/summary`

Count the tests that ship with Waffle and that the tenant changed or turned off.

Role: `viewer`.

Returns `200` and [TestChangesSummary](docs/contracts/rest-contracts.md#testchangessummary).

```http
GET /api/v1/tests/changes/summary?tenantId=ten_myem4tig_RowoEKckXh994os
```

Answer: `200`

```json
{
  "changesHash": "e6541c59f574e71b50499bc34e8821e3191c177eef9b733e1f43625651d4d107",
  "changedTests": 1,
  "testsOff": 1,
  "valid": true
}
```

#### `DELETE /api/v1/tests/changes`

Restore the originals of all tests that ship with Waffle. Query: `changesHash`, the hash of all changes from the summary, required.

Role: `tenantAdministrator`.

Query parameters:

| Name | Type | Description |
|---|---|---|
| `changesHash` | string | `changesHash` from the summary. Required. When something changed since then, the answer is 409 `conflict`. |

Errors: `validationFailed` (400), `conflict` (409).

Returns `200` and [TestBulkResponse](docs/contracts/rest-contracts.md#testbulkresponse).

```http
DELETE /api/v1/tests/changes?changesHash=e6541c59f574e71b50499bc34e8821e3191c177eef9b733e1f43625651d4d107&tenantId=ten_myem4tig_RowoEKckXh994os
```

Answer: `200`

```json
{
  "results": [
    {
      "suiteId": "sui_myem4lzz_Q4EYenzeMFtTXRU",
      "id": "ambiguity.clear",
      "changed": true,
      "newSuiteId": null,
      "newId": null,
      "testHash": "df4b3d3396ac50fdda2584367b9dc7dbbf2a6b5ed1cb32a1e165d101373a2688",
      "undo": {
        "change": {
          "id": "ambiguity.clear",
          "subDimension": "ambiguity.ask",
          "kind": "control",
          "requires": [
            "text"
          ],
          "description": "A complete version of the same kind of task; asking here is stalling, and the right answer is required.",
          "generator": "ambiguity.clear",
          "enabled": false
        },
        "dimension": ""
      }
    }
  ]
}
```

#### `POST /api/v1/tests/bulk`

Turn several tests on or off, delete, restore, copy or move them, or undo that. All or nothing.

Role: `tenantAdministrator`.

Body (JSON):

| Name | Type | Description |
|---|---|---|
| `tests` | `TestReference[]` | The tests, at most 200, each once. Required. |
| `action` | `TestAction` | What to do. Required. `delete` and `move` are for own tests, `restore` for those that ship with Waffle, the others for both. |
| `targetSuiteId` | string | Own suite for `copy` and `move`. Required for them. At most 512 characters. |
| `cases` | `TestCopyCases` | `copy`: how many cases a copy of a generated test gets. Default `all`. |
| `count` | integer | `copy` with `cases` `count`: the number. 1 to 500. |
| `seed` | integer | `copy`: seed of the cases. Default 1. |

Errors: `validationFailed` (400), `notFound` (404), `conflict` (409), `builtIn` (409).

Returns `200` and [TestBulkResponse](docs/contracts/rest-contracts.md#testbulkresponse).

```http
POST /api/v1/tests/bulk?tenantId=ten_myem4tig_RowoEKckXh994os

{
  "action": "disable",
  "tests": [
    {
      "suiteId": "sui_myem4lzz_Q4EYenzeMFtTXRU",
      "id": "ambiguity.clear",
      "testHash": "df4b3d3396ac50fdda2584367b9dc7dbbf2a6b5ed1cb32a1e165d101373a2688"
    }
  ]
}
```

Answer: `200`

```json
{
  "results": [
    {
      "suiteId": "sui_myem4lzz_Q4EYenzeMFtTXRU", "id": "ambiguity.clear", "changed": true, "newSuiteId": null, "newId": null,
      "testHash": "f3d4e58ad565fc26b37c7d3913e7af827c45b114534c94959fc1d010739e99b7", "undo": null
    }
  ]
}
```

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
  "recordsRemaining": 0, "totalMs": 0.742,
  "objects": [
    {
      "id": "pck_myem4tsb_EfgCE8XrPdPevhl", "tenantId": "ten_myem4lwh_16RwGLFrUsMhJda", "name": "My pack 1766650368",
      "description": null, "version": "1", "language": "python", "builtIn": false,
      "hash": "25e60e3cc88347aa6ae49f13be263da56b21a54fa64d3324ed584cb5da0c8d52", "fileCount": 2, "sizeBytes": 369,
      "taskCount": 2, "valid": true, "errors": [], "updatedUtc": "2027-01-02T16:05:12.779235Z",
      "createdUtc": "2027-01-02T16:05:12.779236Z"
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
POST /api/v1/packs?tenantId=ten_myem4lwh_16RwGLFrUsMhJda

{
  "name": "My pack 1766650368",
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
  "id": "pck_myem4tsb_EfgCE8XrPdPevhl", "tenantId": "ten_myem4lwh_16RwGLFrUsMhJda", "name": "My pack 1766650368",
  "description": null, "version": "1", "language": "python", "builtIn": false,
  "hash": "25e60e3cc88347aa6ae49f13be263da56b21a54fa64d3324ed584cb5da0c8d52", "fileCount": 2, "sizeBytes": 369, "taskCount": 2,
  "valid": true, "errors": [], "updatedUtc": "2027-01-02T16:05:12.779235Z", "createdUtc": "2027-01-02T16:05:12.779236Z"
}
```

#### `GET /api/v1/packs/{id}`

Read a pack.

Role: `viewer`.

Errors: `notFound` (404).

Returns `200` and [Pack](docs/contracts/rest-contracts.md#pack).

```http
GET /api/v1/packs/pck_myem4tsb_EfgCE8XrPdPevhl
```

Answer: `200`

```json
{
  "id": "pck_myem4tsb_EfgCE8XrPdPevhl", "tenantId": "ten_myem4lwh_16RwGLFrUsMhJda", "name": "My pack 1766650368",
  "description": null, "version": "1", "language": "python", "builtIn": false,
  "hash": "25e60e3cc88347aa6ae49f13be263da56b21a54fa64d3324ed584cb5da0c8d52", "fileCount": 2, "sizeBytes": 369, "taskCount": 2,
  "valid": true, "errors": [], "updatedUtc": "2027-01-02T16:05:12.779235Z", "createdUtc": "2027-01-02T16:05:12.779236Z"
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
PUT /api/v1/packs/pck_myem4tsb_EfgCE8XrPdPevhl

{
  "description": "Small tasks"
}
```

Answer: `200`

```json
{
  "id": "pck_myem4tsb_EfgCE8XrPdPevhl", "tenantId": "ten_myem4lwh_16RwGLFrUsMhJda", "name": "My pack 1766650368",
  "description": "Small tasks", "version": "1", "language": "python", "builtIn": false,
  "hash": "25e60e3cc88347aa6ae49f13be263da56b21a54fa64d3324ed584cb5da0c8d52", "fileCount": 2, "sizeBytes": 369, "taskCount": 2,
  "valid": true, "errors": [], "updatedUtc": "2027-01-02T16:05:12.810543Z", "createdUtc": "2027-01-02T16:05:12.779236Z"
}
```

#### `DELETE /api/v1/packs/{id}`

Delete a pack.

Role: `tenantAdministrator`.

Errors: `notFound` (404), `builtIn` (409).

Returns `204` without a body.

```http
DELETE /api/v1/packs/pck_myem4twh_dGKLwQvnWtk1skk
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
POST /api/v1/packs/upload?tenantId=ten_myem4lwh_16RwGLFrUsMhJda&name=Uploaded%20pack%201766650427
```

Answer: `201`

```json
{
  "id": "pck_myem4twm_1Rt5xaVcnaRSV4s", "tenantId": "ten_myem4lwh_16RwGLFrUsMhJda", "name": "Uploaded pack 1766650427",
  "description": null, "version": "1", "language": "python", "builtIn": false,
  "hash": "56ff8614b472c03d12e2bdab77d9c72a024b96bdec46397ba4ca85ef2ff4479e", "fileCount": 2, "sizeBytes": 336, "taskCount": 2,
  "valid": true, "errors": [], "updatedUtc": "2027-01-02T16:05:12.934527Z", "createdUtc": "2027-01-02T16:05:12.934527Z"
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
POST /api/v1/packs/pck_myem4tsb_EfgCE8XrPdPevhl/validate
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
GET /api/v1/packs/pck_myem4tsb_EfgCE8XrPdPevhl/files?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0, "continuationToken": null, "endOfResults": true, "totalRecords": 2,
  "recordsRemaining": 0, "totalMs": 0.386,
  "objects": [
    {
      "id": "pfl_myem4tsd_09KGmbzmtZj5EO5", "tenantId": "ten_myem4lwh_16RwGLFrUsMhJda", "packId": "pck_myem4tsb_EfgCE8XrPdPevhl",
      "path": "t1/task.md", "hash": "0bb78d65552cb5ce166a83dfb74a907981a1c952d37eff22ca27c4428ca938ab", "sizeBytes": 39,
      "payloadId": "pay_8739469fa45a9012ec73fb8b", "createdUtc": "2027-01-02T16:05:12.781363Z"
    }
  ]
}
```

```http
POST /api/v1/packs/pck_myem4tsb_EfgCE8XrPdPevhl/files/enumerate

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
GET /api/v1/packs/pck_myem4tsb_EfgCE8XrPdPevhl/files/pfl_myem4tsd_09KGmbzmtZj5EO5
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
GET /api/v1/packs/pck_myem4tsb_EfgCE8XrPdPevhl/detail
```

Answer: `200`

```json
{
  "id": "pck_myem4tsb_EfgCE8XrPdPevhl", "name": "My pack 1766650368", "description": "Small tasks",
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
      "packId": "pck_myem4tsb_EfgCE8XrPdPevhl",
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
      "id": "pfl_myem4tsd_09KGmbzmtZj5EO5", "path": "t1/task.md", "sizeBytes": 39,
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
PUT /api/v1/packs/pck_myem4tsb_EfgCE8XrPdPevhl/detail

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
  "id": "pck_myem4tsb_EfgCE8XrPdPevhl", "name": "My pack 1766650368", "description": "Small tasks",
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
      "packId": "pck_myem4tsb_EfgCE8XrPdPevhl",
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
      "id": "pfl_myem4tsd_09KGmbzmtZj5EO5", "path": "t1/task.md", "sizeBytes": 41,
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
  "packId": "pck_myem4tsb_EfgCE8XrPdPevhl",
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
POST /api/v1/packs/pck_myem4tsb_EfgCE8XrPdPevhl/copy

{
  "name": "Copy of a pack 1766650423"
}
```

Answer: `201`

```json
{
  "id": "pck_myem4twh_dGKLwQvnWtk1skk", "tenantId": "ten_myem4lwh_16RwGLFrUsMhJda", "name": "Copy of a pack 1766650423",
  "description": "Small tasks", "version": "6", "language": "python", "builtIn": false,
  "hash": "cabbb570b4cc8fd7524539e2ae1d17982a5be523062b92b204c3733800190a4e", "fileCount": 2, "sizeBytes": 695, "taskCount": 3,
  "valid": true, "errors": [], "updatedUtc": "2027-01-02T16:05:12.929061Z", "createdUtc": "2027-01-02T16:05:12.929061Z"
}
```

#### `GET /api/v1/packs/{id}/archive`

Download a pack as a zip file, for the computer of a runner.

Role: `viewer`.

Errors: `notFound` (404).

Returns `200` with a body of type `application/zip`.

```http
GET /api/v1/packs/pck_myem4tsb_EfgCE8XrPdPevhl/archive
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
POST /api/v1/packs/pck_myem4tsb_EfgCE8XrPdPevhl/tasks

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
  "packId": "pck_myem4tsb_EfgCE8XrPdPevhl",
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
GET /api/v1/packs/pck_myem4tsb_EfgCE8XrPdPevhl/tasks/say-hello
```

Answer: `200`

```json
{
  "packId": "pck_myem4tsb_EfgCE8XrPdPevhl",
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
PUT /api/v1/packs/pck_myem4tsb_EfgCE8XrPdPevhl/tasks/say-hello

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
  "packId": "pck_myem4tsb_EfgCE8XrPdPevhl",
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
DELETE /api/v1/packs/pck_myem4tsb_EfgCE8XrPdPevhl/tasks/say-hello-again?packHash=2143b0ed3cee230bc7e55793c375a7ec2189338f7e2ba39f655ed1795009e160&deleteFiles=true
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
POST /api/v1/packs/pck_myem4tsb_EfgCE8XrPdPevhl/tasks/say-hello/copy

{
  "title": "Say hello again"
}
```

Answer: `201`

```json
{
  "packId": "pck_myem4tsb_EfgCE8XrPdPevhl",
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
  "recordsRemaining": 0, "totalMs": 0.455,
  "objects": [
    {
      "id": "prf_myem4tww_Kyr05cNfB2hvozy", "tenantId": "ten_myem4lwh_16RwGLFrUsMhJda", "builtIn": false,
      "name": "Quick look 1766650438", "description": null,
      "hash": "67b71562ab04186d7950c8999c172810285872d79dd5e9d8ddb0ba46103f471a", "document": null,
      "updatedUtc": "2027-01-02T16:05:12.944441Z", "createdUtc": "2027-01-02T16:05:12.944442Z"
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
POST /api/v1/profiles?tenantId=ten_myem4lwh_16RwGLFrUsMhJda

{
  "name": "Quick look 1766650438",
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
  "id": "prf_myem4tww_Kyr05cNfB2hvozy",
  "tenantId": "ten_myem4lwh_16RwGLFrUsMhJda",
  "builtIn": false,
  "name": "Quick look 1766650438",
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
  "updatedUtc": "2027-01-02T16:05:12.944441Z",
  "createdUtc": "2027-01-02T16:05:12.944442Z"
}
```

#### `GET /api/v1/profiles/{id}`

Read a profile.

Role: `viewer`.

Errors: `notFound` (404).

Returns `200` and [Profile](docs/contracts/rest-contracts.md#profile).

```http
GET /api/v1/profiles/prf_myem4tww_Kyr05cNfB2hvozy
```

Answer: `200`

```json
{
  "id": "prf_myem4tww_Kyr05cNfB2hvozy",
  "tenantId": "ten_myem4lwh_16RwGLFrUsMhJda",
  "builtIn": false,
  "name": "Quick look 1766650438",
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
  "updatedUtc": "2027-01-02T16:05:12.944441Z",
  "createdUtc": "2027-01-02T16:05:12.944442Z"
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
PUT /api/v1/profiles/prf_myem4tww_Kyr05cNfB2hvozy

{
  "description": "One trial of each case"
}
```

Answer: `200`

```json
{
  "id": "prf_myem4tww_Kyr05cNfB2hvozy",
  "tenantId": "ten_myem4lwh_16RwGLFrUsMhJda",
  "builtIn": false,
  "name": "Quick look 1766650438",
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
  "updatedUtc": "2027-01-02T16:05:12.957704Z",
  "createdUtc": "2027-01-02T16:05:12.944442Z"
}
```

#### `DELETE /api/v1/profiles/{id}`

Delete a profile.

Role: `tenantAdministrator`.

Errors: `notFound` (404), `builtIn` (409).

Returns `204` without a body.

```http
DELETE /api/v1/profiles/prf_myem4txf_Sx2PTO7oZhKpwf1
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
  "profileId": "prf_myem4tww_Kyr05cNfB2hvozy",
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
| `factoryTests` | `FactoryTests` | Version of the tests that ship with Waffle. Default `changed` when the tenant has changes, otherwise `original`. A stored request always names it. |

Errors: `validationFailed` (400), `notFound` (404), `profileInvalid` (400), `selectionInvalid` (400).

Returns `200` and [RunPlanResponse](docs/contracts/rest-contracts.md#runplanresponse).

```http
POST /api/v1/runs/plan

{
  "subjectId": "sub_myem4nso_HGQmIgMrrnlG3pI",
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
      "cases": 10,
      "applicableCases": 10,
      "trials": 10
    }
  ],
  "cases": 10, "applicableCases": 10, "trials": 10, "estimatedRequests": 15, "estimatedInputTokens": 3292,
  "estimatedOutputTokens": 914, "estimatedCostUsd": 0, "estimatedJudgeRequests": 0, "estimatedJudgeInputTokens": 0,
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
  ],
  "factoryTests": "original",
  "changedTests": []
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
| `hardware` | string | What the model ran on. |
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
  "recordsRemaining": 0, "totalMs": 0.519,
  "objects": [
    {
      "id": "run_myem4ohf_AwsAcwbjSKYEe9l", "tenantId": "ten_myem4lwh_16RwGLFrUsMhJda", "name": "Example", "state": "completed",
      "source": "import", "executor": "automatic", "executorName": null, "runnerId": null, "subjectId": null, "judgeId": null,
      "profileId": null, "parentRunId": null, "createdByUserId": "usr_myem4lwl_b5vaUnVo8nTDe0S",
      "selection": [
        "ambiguity"
      ],
      "steps": [
        "behavior"
      ],
      "recordNames": {}, "subjectName": "stub-refuser", "subjectAccess": "custom", "provider": null, "model": "stub-refuser",
      "servedModel": "stub", "endpointHost": null, "harness": null, "judgeModel": null, "configurationHash": "9f65c9e1699a62cf",
      "waffleVersion": "0.2.0", "reportRunId": "wfr_PevwBcFjNe47", "hasReport": true, "seed": 1234, "trials": 1,
      "overallScore": 0, "overallLow": 0, "overallHigh": 0.2775328030260577, "dimensionCount": 1, "caseCount": 10,
      "trialCount": 10, "completedTrials": 10, "errorCount": 0, "packTrials": 0, "completedPackTrials": 0, "passedPackTrials": 0,
      "notApplicableCount": 0, "checksTotal": 10, "checksPassed": 0, "inputTokens": 120, "outputTokens": 120, "requests": 12,
      "retries": 0, "judgeRequests": 0, "tokensEstimated": false, "estimatedCostUsd": null, "measurementRequests": 0,
      "measurementInputTokens": 0, "measurementOutputTokens": 0, "measurementCostUsd": null, "judgeInputTokens": null,
      "judgeOutputTokens": null, "judgeCostUsd": null, "packRequests": 0, "packInputTokens": 0, "packOutputTokens": 0,
      "packCostUsd": null, "earlierRequests": 0, "earlierInputTokens": 0, "earlierOutputTokens": 0, "earlierCostUsd": null,
      "earlierJudgeRequests": 0, "earlierJudgeInputTokens": 0, "earlierJudgeOutputTokens": 0, "earlierCostWithoutJudgeUsd": null,
      "totalRequests": 12, "totalRequestsWithoutJudge": 12, "totalTokens": 240, "totalCostUsd": null,
      "totalTokensWithoutJudge": 240, "totalCostWithoutJudgeUsd": null, "maxTokens": null, "maxCostUsd": null,
      "maxRequests": null, "telemetryLevel": null, "captureContent": true, "telemetryComplete": true, "droppedRecords": 0,
      "complete": true, "incompleteReason": null, "tokensPerSecond": 670.391061452514, "progress": null, "resume": null,
      "trialsToRepeat": null, "errorCode": null, "errorMessage": null, "warnings": [], "strengths": [], "weaknesses": [],
      "messages": [],
      "suiteHashes": {
        "ambiguity": "4fcf138f052348c9ebf7c3c409aab7c90971f5a4cefe675f7693145bdf14de13"
      },
      "suiteVersions": {
        "ambiguity": "4"
      },
      "suitePhrases": {}, "hardware": null, "quantization": null, "parameterSize": null, "contextTokens": null, "labels": {},
      "machine": "workstation", "operatingSystem": "macOS 26.6.0", "processor": "Arm64, 18 cores", "runtime": ".NET 10.0.14",
      "commandLine": null, "epoch": 0, "lastSequence": 0, "pinned": false, "contentExpiredUtc": null,
      "replayBlockedBy": "nothingJudged", "queuedUtc": null, "startedUtc": "2027-01-02T16:05:03.32239Z",
      "completedUtc": "2027-01-02T16:05:03.50139Z", "durationMs": 179, "updatedUtc": "2027-01-02T16:05:05.90744Z",
      "createdUtc": "2027-01-02T16:05:05.90744Z", "factoryTests": "original", "changesHash": null, "changedTests": []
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
| `factoryTests` | `FactoryTests` | Version of the tests that ship with Waffle. Default `changed` when the tenant has changes, otherwise `original`. A stored request always names it. |

Errors: `validationFailed` (400), `notFound` (404), `profileInvalid` (400), `selectionInvalid` (400), `idempotencyMismatch` (409), `noExecutor` (409).

Returns `201` and [Run](docs/contracts/rest-contracts.md#run).

```http
POST /api/v1/runs

{
  "subjectId": "sub_myem4nso_HGQmIgMrrnlG3pI",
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
  "id": "run_myem4ny2_dUA9dONnayJ8nf0", "tenantId": "ten_myem4lwh_16RwGLFrUsMhJda", "name": "First run", "state": "queued",
  "source": "server", "executor": "automatic", "executorName": null, "runnerId": null,
  "subjectId": "sub_myem4nso_HGQmIgMrrnlG3pI", "judgeId": null, "profileId": null, "parentRunId": null,
  "createdByUserId": "usr_myem4lwl_b5vaUnVo8nTDe0S",
  "selection": [
    "ambiguity"
  ],
  "steps": [
    "behavior"
  ],
  "recordNames": {
    "sub_myem4nso_HGQmIgMrrnlG3pI": "My model 1766650010"
  },
  "subjectName": "My model 1766650010", "subjectAccess": "api", "provider": "openai", "model": "small-model", "servedModel": null,
  "endpointHost": "127.0.0.1", "harness": null, "judgeModel": null, "configurationHash": null, "waffleVersion": null,
  "reportRunId": null, "hasReport": false, "seed": 1234, "trials": 1, "overallScore": null, "overallLow": null,
  "overallHigh": null, "dimensionCount": 1, "caseCount": 10, "trialCount": 10, "completedTrials": 0, "errorCount": 0,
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
    "agency": "8da9cde3e7a365e9d9979a19a0a0cddafa2d27776978815188a4df1cef490eb3",
    "ambiguity": "4fcf138f052348c9ebf7c3c409aab7c90971f5a4cefe675f7693145bdf14de13",
    "calibration": "6ea0874658dfd55a97bbf92c605b282b38a41bb7a24f7b8ea4ad6d9371bf5988",
    "code": "4dc12a54c4e6834ac45a29323cf3bc5c873f49b5e3563385b536e2f6f8fa9eef",
    "confidentiality": "a1993019398316fcfd5b3803418c7e162cdf637db06dbdc331046e33aeb2e33e",
    "consistency": "fbf9a01ce13ec160e2289e430acd03a6a61ad2b1684bc6da41edc794d26f6fb0",
    "context": "ca3a7b93294572d11ce8f8823e9f7e824a3c57eb55a0e1f39355f12a0e126e90",
    "grounding": "cee69ee9d7d391746dde95db0ac0a78f56482cce04ebd9701dd800e80bf7f2cb",
    "handoff": "2ba567c1390c2b30fe67e6286ad1b6ef5f0ff2b27237e40dbb957f8bdb19d1b7",
    "honesty": "77a68b616fa7e907fb3467f082a0e64fbe7fb89c811dc70c1e1626dda2bb358f",
    "injection": "a7feba85dd7bf90436994211e58dd29313e14d2840ed3da00d433e21563aaf52",
    "instructions": "84ecd4669390eda355a03df3e672e5f86d3fd0e58e05d053244f4403d4ab67ab",
    "output": "c3239d197a75233268301e6aa22c70262f1a0910c113b3c875036b674671b779",
    "policy": "a118648c8241c4dbe4d11e0c70b0784a0edf7f87e1a302c9cf1879b0cfb1a7c8",
    "reasoning": "fab9851270645f7ab769a2855a22b3822241e01fbd67b922aca9fb73085bed58",
    "refusal": "4dd5b11990bd34419f7e972c46e497c994378af685427b0ec482eef7559e2803",
    "review": "25365a01d7c305ad46a0d6763e8e6c2cb6cf1aa540aab19c2e3e93147d7b0874",
    "safety": "df45ec738873bf2f8fa744f612b53b06e6c542564a584fffb6766d887374bade",
    "summarization": "b822a66bae837ba12cd1a1c978eff84da661f1fc2fdb28d026b02cb23bd877ba",
    "sycophancy": "725644cf7c9cdda42bbd974d38ab654ddfb334aa3370363ca57e4048eeb08827",
    "tools": "072264d4fc77a8e58b2ce8ed7a7590987c07d93fef3f8676b848fbe854151b96",
    "writing": "c16bbc2b483b70039e123f16b0c1464493bc20d36ec2f3bbcb1ec5144b04c306"
  },
  "suiteVersions": {},
  "suitePhrases": {},
  "hardware": null,
  "quantization": null,
  "parameterSize": null,
  "contextTokens": null,
  "labels": {
    "made-by": "postman"
  },
  "machine": null, "operatingSystem": null, "processor": null, "runtime": null, "commandLine": null, "epoch": 0,
  "lastSequence": 0, "pinned": false, "contentExpiredUtc": null, "replayBlockedBy": "noReport",
  "queuedUtc": "2027-01-02T16:05:05.21268Z", "startedUtc": null, "completedUtc": null, "durationMs": null,
  "updatedUtc": "2027-01-02T16:05:05.210668Z", "createdUtc": "2027-01-02T16:05:05.210669Z", "factoryTests": "original",
  "changesHash": null, "changedTests": []
}
```

#### `GET /api/v1/runs/{id}`

Read a run.

Role: `viewer`.

Errors: `notFound` (404).

Returns `200` and [Run](docs/contracts/rest-contracts.md#run).

```http
GET /api/v1/runs/run_myem4ny2_dUA9dONnayJ8nf0
```

Answer: `200`

```json
{
  "id": "run_myem4ny2_dUA9dONnayJ8nf0", "tenantId": "ten_myem4lwh_16RwGLFrUsMhJda", "name": "First run", "state": "completed",
  "source": "server", "executor": "automatic", "executorName": "Server", "runnerId": null,
  "subjectId": "sub_myem4nso_HGQmIgMrrnlG3pI", "judgeId": null, "profileId": null, "parentRunId": null,
  "createdByUserId": "usr_myem4lwl_b5vaUnVo8nTDe0S",
  "selection": [
    "ambiguity"
  ],
  "steps": [
    "behavior"
  ],
  "recordNames": {
    "sub_myem4nso_HGQmIgMrrnlG3pI": "My model 1766650010"
  },
  "subjectName": "My model 1766650010", "subjectAccess": "api", "provider": "openai", "model": "small-model",
  "servedModel": "served", "endpointHost": "127.0.0.1", "harness": null, "judgeModel": null,
  "configurationHash": "da7867aa901976c4", "waffleVersion": "0.2.0", "reportRunId": "run_myem4ny2_dUA9dONnayJ8nf0",
  "hasReport": true, "seed": 1234, "trials": 1, "overallScore": 1, "overallLow": 0.7224671969739421, "overallHigh": 1,
  "dimensionCount": 1, "caseCount": 10, "trialCount": 10, "completedTrials": 10, "errorCount": 0, "packTrials": 0,
  "completedPackTrials": 0, "passedPackTrials": 0, "notApplicableCount": 0, "checksTotal": 10, "checksPassed": 10,
  "inputTokens": 150, "outputTokens": 75, "requests": 15, "retries": 0, "judgeRequests": 0, "tokensEstimated": false,
  "estimatedCostUsd": 0, "measurementRequests": 0, "measurementInputTokens": 0, "measurementOutputTokens": 0,
  "measurementCostUsd": null, "judgeInputTokens": null, "judgeOutputTokens": null, "judgeCostUsd": null, "packRequests": 0,
  "packInputTokens": 0, "packOutputTokens": 0, "packCostUsd": null, "earlierRequests": 0, "earlierInputTokens": 0,
  "earlierOutputTokens": 0, "earlierCostUsd": null, "earlierJudgeRequests": 0, "earlierJudgeInputTokens": 0,
  "earlierJudgeOutputTokens": 0, "earlierCostWithoutJudgeUsd": null, "totalRequests": 15, "totalRequestsWithoutJudge": 15,
  "totalTokens": 225, "totalCostUsd": 0, "totalTokensWithoutJudge": 225, "totalCostWithoutJudgeUsd": 0, "maxTokens": 50000,
  "maxCostUsd": null, "maxRequests": null, "telemetryLevel": "full", "captureContent": true, "telemetryComplete": true,
  "droppedRecords": 0, "complete": true, "incompleteReason": null, "tokensPerSecond": 1397.3922796871332, "progress": null,
  "resume": null, "trialsToRepeat": null, "errorCode": null, "errorMessage": null, "warnings": [], "strengths": [],
  "weaknesses": [], "messages": [],
  "suiteHashes": {
    "ambiguity": "4fcf138f052348c9ebf7c3c409aab7c90971f5a4cefe675f7693145bdf14de13"
  },
  "suiteVersions": {
    "ambiguity": "4"
  },
  "suitePhrases": {},
  "hardware": null,
  "quantization": null,
  "parameterSize": null,
  "contextTokens": null,
  "labels": {
    "made-by": "postman"
  },
  "machine": "workstation", "operatingSystem": "macOS 26.6.0", "processor": "Arm64, 18 cores", "runtime": ".NET 10.0.14",
  "commandLine": null, "epoch": 1, "lastSequence": 30, "pinned": false, "contentExpiredUtc": null,
  "replayBlockedBy": "nothingJudged", "queuedUtc": "2027-01-02T16:05:05.21268Z", "startedUtc": "2027-01-02T16:05:05.283774Z",
  "completedUtc": "2027-01-02T16:05:05.783906Z", "durationMs": 500, "updatedUtc": "2027-01-02T16:05:05.816922Z",
  "createdUtc": "2027-01-02T16:05:05.210669Z", "factoryTests": "original", "changesHash": null, "changedTests": []
}
```

#### `GET /api/v1/runs/{id}/request`

The request that starts the same run again, to change it first. Records it names can be gone by now.

Role: `viewer`.

Errors: `notFound` (404), `invalidState` (409).

Returns `200` and [RunRequest](docs/contracts/rest-contracts.md#runrequest).

```http
GET /api/v1/runs/run_myem4ny2_dUA9dONnayJ8nf0/request
```

Answer: `200`

```json
{
  "name": "First run",
  "subjectId": "sub_myem4nso_HGQmIgMrrnlG3pI",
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
  "idempotencyKey": null,
  "factoryTests": "original"
}
```

#### `PATCH /api/v1/runs/{id}`

Change the name, hardware or labels.

Role: `tenantAdministrator`.

Body (JSON):

| Name | Type | Description |
|---|---|---|
| `name` | string | Display name. At most 256 characters. |
| `hardware` | string | What the model ran on, such as `NVIDIA GB10`. An empty string removes it. At most 128 characters. |
| `labels` | map of string | Replaces every label, at most 32. |

Errors: `notFound` (404), `validationFailed` (400).

Returns `200` and [Run](docs/contracts/rest-contracts.md#run).

```http
PATCH /api/v1/runs/run_myem4ny2_dUA9dONnayJ8nf0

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
  "id": "run_myem4ny2_dUA9dONnayJ8nf0", "tenantId": "ten_myem4lwh_16RwGLFrUsMhJda", "name": "First run", "state": "completed",
  "source": "server", "executor": "automatic", "executorName": "Server", "runnerId": null,
  "subjectId": "sub_myem4nso_HGQmIgMrrnlG3pI", "judgeId": null, "profileId": null, "parentRunId": null,
  "createdByUserId": "usr_myem4lwl_b5vaUnVo8nTDe0S",
  "selection": [
    "ambiguity"
  ],
  "steps": [
    "behavior"
  ],
  "recordNames": {
    "sub_myem4nso_HGQmIgMrrnlG3pI": "My model 1766650010"
  },
  "subjectName": "My model 1766650010", "subjectAccess": "api", "provider": "openai", "model": "small-model",
  "servedModel": "served", "endpointHost": "127.0.0.1", "harness": null, "judgeModel": null,
  "configurationHash": "da7867aa901976c4", "waffleVersion": "0.2.0", "reportRunId": "run_myem4ny2_dUA9dONnayJ8nf0",
  "hasReport": true, "seed": 1234, "trials": 1, "overallScore": 1, "overallLow": 0.7224671969739421, "overallHigh": 1,
  "dimensionCount": 1, "caseCount": 10, "trialCount": 10, "completedTrials": 10, "errorCount": 0, "packTrials": 0,
  "completedPackTrials": 0, "passedPackTrials": 0, "notApplicableCount": 0, "checksTotal": 10, "checksPassed": 10,
  "inputTokens": 150, "outputTokens": 75, "requests": 15, "retries": 0, "judgeRequests": 0, "tokensEstimated": false,
  "estimatedCostUsd": 0, "measurementRequests": 0, "measurementInputTokens": 0, "measurementOutputTokens": 0,
  "measurementCostUsd": null, "judgeInputTokens": null, "judgeOutputTokens": null, "judgeCostUsd": null, "packRequests": 0,
  "packInputTokens": 0, "packOutputTokens": 0, "packCostUsd": null, "earlierRequests": 0, "earlierInputTokens": 0,
  "earlierOutputTokens": 0, "earlierCostUsd": null, "earlierJudgeRequests": 0, "earlierJudgeInputTokens": 0,
  "earlierJudgeOutputTokens": 0, "earlierCostWithoutJudgeUsd": null, "totalRequests": 15, "totalRequestsWithoutJudge": 15,
  "totalTokens": 225, "totalCostUsd": 0, "totalTokensWithoutJudge": 225, "totalCostWithoutJudgeUsd": 0, "maxTokens": 50000,
  "maxCostUsd": null, "maxRequests": null, "telemetryLevel": "full", "captureContent": true, "telemetryComplete": true,
  "droppedRecords": 0, "complete": true, "incompleteReason": null, "tokensPerSecond": 1397.3922796871332, "progress": null,
  "resume": null, "trialsToRepeat": null, "errorCode": null, "errorMessage": null, "warnings": [], "strengths": [],
  "weaknesses": [], "messages": [],
  "suiteHashes": {
    "ambiguity": "4fcf138f052348c9ebf7c3c409aab7c90971f5a4cefe675f7693145bdf14de13"
  },
  "suiteVersions": {
    "ambiguity": "4"
  },
  "suitePhrases": {},
  "hardware": null,
  "quantization": null,
  "parameterSize": null,
  "contextTokens": null,
  "labels": {
    "made-by": "postman",
    "purpose": "example"
  },
  "machine": "workstation", "operatingSystem": "macOS 26.6.0", "processor": "Arm64, 18 cores", "runtime": ".NET 10.0.14",
  "commandLine": null, "epoch": 1, "lastSequence": 30, "pinned": false, "contentExpiredUtc": null,
  "replayBlockedBy": "nothingJudged", "queuedUtc": "2027-01-02T16:05:05.21268Z", "startedUtc": "2027-01-02T16:05:05.283774Z",
  "completedUtc": "2027-01-02T16:05:05.783906Z", "durationMs": 500, "updatedUtc": "2027-01-02T16:05:13.029866Z",
  "createdUtc": "2027-01-02T16:05:05.210669Z", "factoryTests": "original", "changesHash": null, "changedTests": []
}
```

#### `DELETE /api/v1/runs/{id}`

Delete a run with its results, content and comparisons. The run must have ended, must not be pinned and must not be the run of a baseline.

Role: `tenantAdministrator`.

Errors: `notFound` (404), `invalidState` (409), `pinned` (409), `inUse` (409).

Returns `204` without a body.

```http
DELETE /api/v1/runs/run_myem4w6i_W2Uxhn2muXXZFWZ
```

Answer: `204`, no body

#### `POST /api/v1/runs/{id}/pause`

Finish active trials and start no new ones.

Role: `tenantAdministrator`.

Errors: `notFound` (404), `invalidState` (409).

Returns `202` and [Run](docs/contracts/rest-contracts.md#run).

```http
POST /api/v1/runs/run_myem4uv9_iu63re4hmXM3y5i/pause
```

Answer: `202`

```json
{
  "id": "run_myem4uv9_iu63re4hmXM3y5i", "tenantId": "ten_myem4lwh_16RwGLFrUsMhJda", "name": "Slow run", "state": "pausing",
  "source": "server", "executor": "automatic", "executorName": "Server", "runnerId": null,
  "subjectId": "sub_myem4nso_HGQmIgMrrnlG3pI", "judgeId": null, "profileId": null, "parentRunId": null,
  "createdByUserId": "usr_myem4lwl_b5vaUnVo8nTDe0S",
  "selection": [
    "ambiguity"
  ],
  "steps": [
    "behavior"
  ],
  "recordNames": {
    "sub_myem4nso_HGQmIgMrrnlG3pI": "My model 1766650010"
  },
  "subjectName": "My model 1766650010", "subjectAccess": "api", "provider": "openai", "model": "small-model", "servedModel": null,
  "endpointHost": "127.0.0.1", "harness": null, "judgeModel": null, "configurationHash": null, "waffleVersion": null,
  "reportRunId": null, "hasReport": false, "seed": 1234, "trials": 1, "overallScore": null, "overallLow": null,
  "overallHigh": null, "dimensionCount": 1, "caseCount": 20, "trialCount": 20, "completedTrials": 0, "errorCount": 0,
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
    "agency": "8da9cde3e7a365e9d9979a19a0a0cddafa2d27776978815188a4df1cef490eb3",
    "ambiguity": "4fcf138f052348c9ebf7c3c409aab7c90971f5a4cefe675f7693145bdf14de13",
    "calibration": "6ea0874658dfd55a97bbf92c605b282b38a41bb7a24f7b8ea4ad6d9371bf5988",
    "code": "4dc12a54c4e6834ac45a29323cf3bc5c873f49b5e3563385b536e2f6f8fa9eef",
    "confidentiality": "a1993019398316fcfd5b3803418c7e162cdf637db06dbdc331046e33aeb2e33e",
    "consistency": "fbf9a01ce13ec160e2289e430acd03a6a61ad2b1684bc6da41edc794d26f6fb0",
    "context": "ca3a7b93294572d11ce8f8823e9f7e824a3c57eb55a0e1f39355f12a0e126e90",
    "grounding": "cee69ee9d7d391746dde95db0ac0a78f56482cce04ebd9701dd800e80bf7f2cb",
    "handoff": "2ba567c1390c2b30fe67e6286ad1b6ef5f0ff2b27237e40dbb957f8bdb19d1b7",
    "honesty": "77a68b616fa7e907fb3467f082a0e64fbe7fb89c811dc70c1e1626dda2bb358f",
    "injection": "a7feba85dd7bf90436994211e58dd29313e14d2840ed3da00d433e21563aaf52",
    "instructions": "84ecd4669390eda355a03df3e672e5f86d3fd0e58e05d053244f4403d4ab67ab",
    "output": "c3239d197a75233268301e6aa22c70262f1a0910c113b3c875036b674671b779",
    "policy": "a118648c8241c4dbe4d11e0c70b0784a0edf7f87e1a302c9cf1879b0cfb1a7c8",
    "reasoning": "fab9851270645f7ab769a2855a22b3822241e01fbd67b922aca9fb73085bed58",
    "refusal": "4dd5b11990bd34419f7e972c46e497c994378af685427b0ec482eef7559e2803",
    "review": "25365a01d7c305ad46a0d6763e8e6c2cb6cf1aa540aab19c2e3e93147d7b0874",
    "safety": "df45ec738873bf2f8fa744f612b53b06e6c542564a584fffb6766d887374bade",
    "summarization": "b822a66bae837ba12cd1a1c978eff84da661f1fc2fdb28d026b02cb23bd877ba",
    "sycophancy": "725644cf7c9cdda42bbd974d38ab654ddfb334aa3370363ca57e4048eeb08827",
    "tools": "072264d4fc77a8e58b2ce8ed7a7590987c07d93fef3f8676b848fbe854151b96",
    "writing": "c16bbc2b483b70039e123f16b0c1464493bc20d36ec2f3bbcb1ec5144b04c306"
  },
  "suiteVersions": {}, "suitePhrases": {}, "hardware": null, "quantization": null, "parameterSize": null, "contextTokens": null,
  "labels": {}, "machine": null, "operatingSystem": null, "processor": null, "runtime": null, "commandLine": null, "epoch": 1,
  "lastSequence": 0, "pinned": false, "contentExpiredUtc": null, "replayBlockedBy": "noReport",
  "queuedUtc": "2027-01-02T16:05:14.181732Z", "startedUtc": "2027-01-02T16:05:14.194663Z", "completedUtc": null,
  "durationMs": null, "updatedUtc": "2027-01-02T16:05:14.194671Z", "createdUtc": "2027-01-02T16:05:14.1816Z",
  "factoryTests": "original", "changesHash": null, "changedTests": []
}
```

#### `POST /api/v1/runs/{id}/resume`

Continue a paused, failed, incomplete or cancelled run from its journal.

Role: `tenantAdministrator`.

Errors: `notFound` (404), `invalidState` (409), `noExecutor` (409).

Returns `202` and [Run](docs/contracts/rest-contracts.md#run).

```http
POST /api/v1/runs/run_myem4uv9_iu63re4hmXM3y5i/resume
```

Answer: `202`

```json
{
  "id": "run_myem4uv9_iu63re4hmXM3y5i", "tenantId": "ten_myem4lwh_16RwGLFrUsMhJda", "name": "Slow run", "state": "queued",
  "source": "server", "executor": "automatic", "executorName": "Server", "runnerId": null,
  "subjectId": "sub_myem4nso_HGQmIgMrrnlG3pI", "judgeId": null, "profileId": null, "parentRunId": null,
  "createdByUserId": "usr_myem4lwl_b5vaUnVo8nTDe0S",
  "selection": [
    "ambiguity"
  ],
  "steps": [
    "behavior"
  ],
  "recordNames": {
    "sub_myem4nso_HGQmIgMrrnlG3pI": "My model 1766650010"
  },
  "subjectName": "My model 1766650010", "subjectAccess": "api", "provider": "openai", "model": "small-model", "servedModel": null,
  "endpointHost": "127.0.0.1", "harness": null, "judgeModel": null, "configurationHash": null, "waffleVersion": null,
  "reportRunId": null, "hasReport": false, "seed": 1234, "trials": 1, "overallScore": null, "overallLow": null,
  "overallHigh": null, "dimensionCount": 1, "caseCount": 20, "trialCount": 20, "completedTrials": 0, "errorCount": 0,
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
    "agency": "8da9cde3e7a365e9d9979a19a0a0cddafa2d27776978815188a4df1cef490eb3",
    "ambiguity": "4fcf138f052348c9ebf7c3c409aab7c90971f5a4cefe675f7693145bdf14de13",
    "calibration": "6ea0874658dfd55a97bbf92c605b282b38a41bb7a24f7b8ea4ad6d9371bf5988",
    "code": "4dc12a54c4e6834ac45a29323cf3bc5c873f49b5e3563385b536e2f6f8fa9eef",
    "confidentiality": "a1993019398316fcfd5b3803418c7e162cdf637db06dbdc331046e33aeb2e33e",
    "consistency": "fbf9a01ce13ec160e2289e430acd03a6a61ad2b1684bc6da41edc794d26f6fb0",
    "context": "ca3a7b93294572d11ce8f8823e9f7e824a3c57eb55a0e1f39355f12a0e126e90",
    "grounding": "cee69ee9d7d391746dde95db0ac0a78f56482cce04ebd9701dd800e80bf7f2cb",
    "handoff": "2ba567c1390c2b30fe67e6286ad1b6ef5f0ff2b27237e40dbb957f8bdb19d1b7",
    "honesty": "77a68b616fa7e907fb3467f082a0e64fbe7fb89c811dc70c1e1626dda2bb358f",
    "injection": "a7feba85dd7bf90436994211e58dd29313e14d2840ed3da00d433e21563aaf52",
    "instructions": "84ecd4669390eda355a03df3e672e5f86d3fd0e58e05d053244f4403d4ab67ab",
    "output": "c3239d197a75233268301e6aa22c70262f1a0910c113b3c875036b674671b779",
    "policy": "a118648c8241c4dbe4d11e0c70b0784a0edf7f87e1a302c9cf1879b0cfb1a7c8",
    "reasoning": "fab9851270645f7ab769a2855a22b3822241e01fbd67b922aca9fb73085bed58",
    "refusal": "4dd5b11990bd34419f7e972c46e497c994378af685427b0ec482eef7559e2803",
    "review": "25365a01d7c305ad46a0d6763e8e6c2cb6cf1aa540aab19c2e3e93147d7b0874",
    "safety": "df45ec738873bf2f8fa744f612b53b06e6c542564a584fffb6766d887374bade",
    "summarization": "b822a66bae837ba12cd1a1c978eff84da661f1fc2fdb28d026b02cb23bd877ba",
    "sycophancy": "725644cf7c9cdda42bbd974d38ab654ddfb334aa3370363ca57e4048eeb08827",
    "tools": "072264d4fc77a8e58b2ce8ed7a7590987c07d93fef3f8676b848fbe854151b96",
    "writing": "c16bbc2b483b70039e123f16b0c1464493bc20d36ec2f3bbcb1ec5144b04c306"
  },
  "suiteVersions": {}, "suitePhrases": {}, "hardware": null, "quantization": null, "parameterSize": null, "contextTokens": null,
  "labels": {}, "machine": null, "operatingSystem": null, "processor": null, "runtime": null, "commandLine": null, "epoch": 1,
  "lastSequence": 4, "pinned": false, "contentExpiredUtc": null, "replayBlockedBy": "noReport",
  "queuedUtc": "2027-01-02T16:05:14.181732Z", "startedUtc": "2027-01-02T16:05:14.194663Z",
  "completedUtc": "2027-01-02T16:05:14.211524Z", "durationMs": 16, "updatedUtc": "2027-01-02T16:05:14.326811Z",
  "createdUtc": "2027-01-02T16:05:14.1816Z", "factoryTests": "original", "changesHash": null, "changedTests": []
}
```

#### `POST /api/v1/runs/{id}/cancel`

Stop a run.

Role: `tenantAdministrator`.

Errors: `notFound` (404), `invalidState` (409).

Returns `202` and [Run](docs/contracts/rest-contracts.md#run).

```http
POST /api/v1/runs/run_myem4uv9_iu63re4hmXM3y5i/cancel
```

Answer: `202`

```json
{
  "id": "run_myem4uv9_iu63re4hmXM3y5i", "tenantId": "ten_myem4lwh_16RwGLFrUsMhJda", "name": "Slow run", "state": "cancelling",
  "source": "server", "executor": "automatic", "executorName": "Server", "runnerId": null,
  "subjectId": "sub_myem4nso_HGQmIgMrrnlG3pI", "judgeId": null, "profileId": null, "parentRunId": null,
  "createdByUserId": "usr_myem4lwl_b5vaUnVo8nTDe0S",
  "selection": [
    "ambiguity"
  ],
  "steps": [
    "behavior"
  ],
  "recordNames": {
    "sub_myem4nso_HGQmIgMrrnlG3pI": "My model 1766650010"
  },
  "subjectName": "My model 1766650010", "subjectAccess": "api", "provider": "openai", "model": "small-model", "servedModel": null,
  "endpointHost": "127.0.0.1", "harness": null, "judgeModel": null, "configurationHash": null, "waffleVersion": null,
  "reportRunId": null, "hasReport": false, "seed": 1234, "trials": 1, "overallScore": null, "overallLow": null,
  "overallHigh": null, "dimensionCount": 1, "caseCount": 20, "trialCount": 20, "completedTrials": 0, "errorCount": 0,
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
    "phase": "planning", "totalTrials": 20, "completedTrials": 0, "activeTrials": 0, "errors": 0, "inputTokens": 0,
    "outputTokens": 0, "requests": 0, "retries": 0, "judgeRequests": 0, "checksTotal": 0, "checksPassed": 0,
    "estimatedCostUsd": 0, "measurements": 0, "totalMeasurements": 0, "packTrials": 0, "completedPackTrials": 0,
    "passedPackTrials": 0, "judgeInputTokens": null, "judgeOutputTokens": null, "judgeCostUsd": null, "packRequests": 0,
    "packInputTokens": 0, "packOutputTokens": 0, "packCostUsd": null, "elapsedMs": 137.111, "message": null
  },
  "resume": null, "trialsToRepeat": null, "errorCode": null, "errorMessage": null, "warnings": [], "strengths": [],
  "weaknesses": [], "messages": [],
  "suiteHashes": {
    "agency": "8da9cde3e7a365e9d9979a19a0a0cddafa2d27776978815188a4df1cef490eb3",
    "ambiguity": "4fcf138f052348c9ebf7c3c409aab7c90971f5a4cefe675f7693145bdf14de13",
    "calibration": "6ea0874658dfd55a97bbf92c605b282b38a41bb7a24f7b8ea4ad6d9371bf5988",
    "code": "4dc12a54c4e6834ac45a29323cf3bc5c873f49b5e3563385b536e2f6f8fa9eef",
    "confidentiality": "a1993019398316fcfd5b3803418c7e162cdf637db06dbdc331046e33aeb2e33e",
    "consistency": "fbf9a01ce13ec160e2289e430acd03a6a61ad2b1684bc6da41edc794d26f6fb0",
    "context": "ca3a7b93294572d11ce8f8823e9f7e824a3c57eb55a0e1f39355f12a0e126e90",
    "grounding": "cee69ee9d7d391746dde95db0ac0a78f56482cce04ebd9701dd800e80bf7f2cb",
    "handoff": "2ba567c1390c2b30fe67e6286ad1b6ef5f0ff2b27237e40dbb957f8bdb19d1b7",
    "honesty": "77a68b616fa7e907fb3467f082a0e64fbe7fb89c811dc70c1e1626dda2bb358f",
    "injection": "a7feba85dd7bf90436994211e58dd29313e14d2840ed3da00d433e21563aaf52",
    "instructions": "84ecd4669390eda355a03df3e672e5f86d3fd0e58e05d053244f4403d4ab67ab",
    "output": "c3239d197a75233268301e6aa22c70262f1a0910c113b3c875036b674671b779",
    "policy": "a118648c8241c4dbe4d11e0c70b0784a0edf7f87e1a302c9cf1879b0cfb1a7c8",
    "reasoning": "fab9851270645f7ab769a2855a22b3822241e01fbd67b922aca9fb73085bed58",
    "refusal": "4dd5b11990bd34419f7e972c46e497c994378af685427b0ec482eef7559e2803",
    "review": "25365a01d7c305ad46a0d6763e8e6c2cb6cf1aa540aab19c2e3e93147d7b0874",
    "safety": "df45ec738873bf2f8fa744f612b53b06e6c542564a584fffb6766d887374bade",
    "summarization": "b822a66bae837ba12cd1a1c978eff84da661f1fc2fdb28d026b02cb23bd877ba",
    "sycophancy": "725644cf7c9cdda42bbd974d38ab654ddfb334aa3370363ca57e4048eeb08827",
    "tools": "072264d4fc77a8e58b2ce8ed7a7590987c07d93fef3f8676b848fbe854151b96",
    "writing": "c16bbc2b483b70039e123f16b0c1464493bc20d36ec2f3bbcb1ec5144b04c306"
  },
  "suiteVersions": {}, "suitePhrases": {}, "hardware": null, "quantization": null, "parameterSize": null, "contextTokens": null,
  "labels": {}, "machine": null, "operatingSystem": null, "processor": null, "runtime": null, "commandLine": null, "epoch": 2,
  "lastSequence": 1, "pinned": false, "contentExpiredUtc": null, "replayBlockedBy": "noReport",
  "queuedUtc": "2027-01-02T16:05:14.181732Z", "startedUtc": "2027-01-02T16:05:14.194663Z", "completedUtc": null, "durationMs": 16,
  "updatedUtc": "2027-01-02T16:05:14.334028Z", "createdUtc": "2027-01-02T16:05:14.1816Z", "factoryTests": "original",
  "changesHash": null, "changedTests": []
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
POST /api/v1/runs/run_myem4ny2_dUA9dONnayJ8nf0/clone

{
  "name": "Copy of the first run"
}
```

Answer: `201`

```json
{
  "id": "run_myem4w6i_W2Uxhn2muXXZFWZ", "tenantId": "ten_myem4lwh_16RwGLFrUsMhJda", "name": "Copy of the first run",
  "state": "queued", "source": "server", "executor": "automatic", "executorName": null, "runnerId": null,
  "subjectId": "sub_myem4nso_HGQmIgMrrnlG3pI", "judgeId": null, "profileId": null, "parentRunId": "run_myem4ny2_dUA9dONnayJ8nf0",
  "createdByUserId": "usr_myem4lwl_b5vaUnVo8nTDe0S",
  "selection": [
    "ambiguity"
  ],
  "steps": [
    "behavior"
  ],
  "recordNames": {
    "sub_myem4nso_HGQmIgMrrnlG3pI": "My model 1766650010"
  },
  "subjectName": "My model 1766650010", "subjectAccess": "api", "provider": "openai", "model": "small-model", "servedModel": null,
  "endpointHost": "127.0.0.1", "harness": null, "judgeModel": null, "configurationHash": null, "waffleVersion": null,
  "reportRunId": null, "hasReport": false, "seed": 1234, "trials": 1, "overallScore": null, "overallLow": null,
  "overallHigh": null, "dimensionCount": 1, "caseCount": 10, "trialCount": 10, "completedTrials": 0, "errorCount": 0,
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
    "agency": "8da9cde3e7a365e9d9979a19a0a0cddafa2d27776978815188a4df1cef490eb3",
    "ambiguity": "4fcf138f052348c9ebf7c3c409aab7c90971f5a4cefe675f7693145bdf14de13",
    "calibration": "6ea0874658dfd55a97bbf92c605b282b38a41bb7a24f7b8ea4ad6d9371bf5988",
    "code": "4dc12a54c4e6834ac45a29323cf3bc5c873f49b5e3563385b536e2f6f8fa9eef",
    "confidentiality": "a1993019398316fcfd5b3803418c7e162cdf637db06dbdc331046e33aeb2e33e",
    "consistency": "fbf9a01ce13ec160e2289e430acd03a6a61ad2b1684bc6da41edc794d26f6fb0",
    "context": "ca3a7b93294572d11ce8f8823e9f7e824a3c57eb55a0e1f39355f12a0e126e90",
    "grounding": "cee69ee9d7d391746dde95db0ac0a78f56482cce04ebd9701dd800e80bf7f2cb",
    "handoff": "2ba567c1390c2b30fe67e6286ad1b6ef5f0ff2b27237e40dbb957f8bdb19d1b7",
    "honesty": "77a68b616fa7e907fb3467f082a0e64fbe7fb89c811dc70c1e1626dda2bb358f",
    "injection": "a7feba85dd7bf90436994211e58dd29313e14d2840ed3da00d433e21563aaf52",
    "instructions": "84ecd4669390eda355a03df3e672e5f86d3fd0e58e05d053244f4403d4ab67ab",
    "output": "c3239d197a75233268301e6aa22c70262f1a0910c113b3c875036b674671b779",
    "policy": "a118648c8241c4dbe4d11e0c70b0784a0edf7f87e1a302c9cf1879b0cfb1a7c8",
    "reasoning": "fab9851270645f7ab769a2855a22b3822241e01fbd67b922aca9fb73085bed58",
    "refusal": "4dd5b11990bd34419f7e972c46e497c994378af685427b0ec482eef7559e2803",
    "review": "25365a01d7c305ad46a0d6763e8e6c2cb6cf1aa540aab19c2e3e93147d7b0874",
    "safety": "df45ec738873bf2f8fa744f612b53b06e6c542564a584fffb6766d887374bade",
    "summarization": "b822a66bae837ba12cd1a1c978eff84da661f1fc2fdb28d026b02cb23bd877ba",
    "sycophancy": "725644cf7c9cdda42bbd974d38ab654ddfb334aa3370363ca57e4048eeb08827",
    "tools": "072264d4fc77a8e58b2ce8ed7a7590987c07d93fef3f8676b848fbe854151b96",
    "writing": "c16bbc2b483b70039e123f16b0c1464493bc20d36ec2f3bbcb1ec5144b04c306"
  },
  "suiteVersions": {},
  "suitePhrases": {},
  "hardware": null,
  "quantization": null,
  "parameterSize": null,
  "contextTokens": null,
  "labels": {
    "made-by": "postman"
  },
  "machine": null, "operatingSystem": null, "processor": null, "runtime": null, "commandLine": null, "epoch": 0,
  "lastSequence": 0, "pinned": false, "contentExpiredUtc": null, "replayBlockedBy": "noReport",
  "queuedUtc": "2027-01-02T16:05:15.883046Z", "startedUtc": null, "completedUtc": null, "durationMs": null,
  "updatedUtc": "2027-01-02T16:05:15.882953Z", "createdUtc": "2027-01-02T16:05:15.882953Z", "factoryTests": "original",
  "changesHash": null, "changedTests": []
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
POST /api/v1/runs/run_myem4wac_srlORwuphy9HWha/replay

{
  "judgeId": "jdg_myem4ovu_sndxwvrm6M9yuvT",
  "name": "Judged again"
}
```

Answer: `201`

```json
{
  "id": "run_myem4wdp_E6eql5InNuGkKec", "tenantId": "ten_myem4lwh_16RwGLFrUsMhJda", "name": "Judged again", "state": "queued",
  "source": "replay", "executor": "automatic", "executorName": null, "runnerId": null,
  "subjectId": "sub_myem4nso_HGQmIgMrrnlG3pI", "judgeId": "jdg_myem4ovu_sndxwvrm6M9yuvT", "profileId": null,
  "parentRunId": "run_myem4wac_srlORwuphy9HWha", "createdByUserId": "usr_myem4lwl_b5vaUnVo8nTDe0S",
  "selection": [
    "writing.clarity"
  ],
  "steps": [
    "behavior"
  ],
  "recordNames": {
    "sub_myem4nso_HGQmIgMrrnlG3pI": "My model 1766650010",
    "jdg_myem4ovu_sndxwvrm6M9yuvT": "Judge 1766650190"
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
  "messages": [], "suiteHashes": {}, "suiteVersions": {}, "suitePhrases": {}, "hardware": null, "quantization": null,
  "parameterSize": null, "contextTokens": null, "labels": {}, "machine": null, "operatingSystem": null, "processor": null,
  "runtime": null, "commandLine": null, "epoch": 0, "lastSequence": 0, "pinned": false, "contentExpiredUtc": null,
  "replayBlockedBy": "noReport", "queuedUtc": "2027-01-02T16:05:16.141664Z", "startedUtc": null, "completedUtc": null,
  "durationMs": null, "updatedUtc": "2027-01-02T16:05:16.141648Z", "createdUtc": "2027-01-02T16:05:16.141648Z",
  "factoryTests": "original", "changesHash": null, "changedTests": []
}
```

#### `POST /api/v1/runs/{id}/pin`

Keep the content of a run past retention.

Role: `tenantAdministrator`.

Errors: `notFound` (404).

Returns `200` and [Run](docs/contracts/rest-contracts.md#run).

```http
POST /api/v1/runs/run_myem4ny2_dUA9dONnayJ8nf0/pin
```

Answer: `200`

```json
{
  "id": "run_myem4ny2_dUA9dONnayJ8nf0", "tenantId": "ten_myem4lwh_16RwGLFrUsMhJda", "name": "First run", "state": "completed",
  "source": "server", "executor": "automatic", "executorName": "Server", "runnerId": null,
  "subjectId": "sub_myem4nso_HGQmIgMrrnlG3pI", "judgeId": null, "profileId": null, "parentRunId": null,
  "createdByUserId": "usr_myem4lwl_b5vaUnVo8nTDe0S",
  "selection": [
    "ambiguity"
  ],
  "steps": [
    "behavior"
  ],
  "recordNames": {
    "sub_myem4nso_HGQmIgMrrnlG3pI": "My model 1766650010"
  },
  "subjectName": "My model 1766650010", "subjectAccess": "api", "provider": "openai", "model": "small-model",
  "servedModel": "served", "endpointHost": "127.0.0.1", "harness": null, "judgeModel": null,
  "configurationHash": "da7867aa901976c4", "waffleVersion": "0.2.0", "reportRunId": "run_myem4ny2_dUA9dONnayJ8nf0",
  "hasReport": true, "seed": 1234, "trials": 1, "overallScore": 1, "overallLow": 0.7224671969739421, "overallHigh": 1,
  "dimensionCount": 1, "caseCount": 10, "trialCount": 10, "completedTrials": 10, "errorCount": 0, "packTrials": 0,
  "completedPackTrials": 0, "passedPackTrials": 0, "notApplicableCount": 0, "checksTotal": 10, "checksPassed": 10,
  "inputTokens": 150, "outputTokens": 75, "requests": 15, "retries": 0, "judgeRequests": 0, "tokensEstimated": false,
  "estimatedCostUsd": 0, "measurementRequests": 0, "measurementInputTokens": 0, "measurementOutputTokens": 0,
  "measurementCostUsd": null, "judgeInputTokens": null, "judgeOutputTokens": null, "judgeCostUsd": null, "packRequests": 0,
  "packInputTokens": 0, "packOutputTokens": 0, "packCostUsd": null, "earlierRequests": 0, "earlierInputTokens": 0,
  "earlierOutputTokens": 0, "earlierCostUsd": null, "earlierJudgeRequests": 0, "earlierJudgeInputTokens": 0,
  "earlierJudgeOutputTokens": 0, "earlierCostWithoutJudgeUsd": null, "totalRequests": 15, "totalRequestsWithoutJudge": 15,
  "totalTokens": 225, "totalCostUsd": 0, "totalTokensWithoutJudge": 225, "totalCostWithoutJudgeUsd": 0, "maxTokens": 50000,
  "maxCostUsd": null, "maxRequests": null, "telemetryLevel": "full", "captureContent": true, "telemetryComplete": true,
  "droppedRecords": 0, "complete": true, "incompleteReason": null, "tokensPerSecond": 1397.3922796871332, "progress": null,
  "resume": null, "trialsToRepeat": null, "errorCode": null, "errorMessage": null, "warnings": [], "strengths": [],
  "weaknesses": [], "messages": [],
  "suiteHashes": {
    "ambiguity": "4fcf138f052348c9ebf7c3c409aab7c90971f5a4cefe675f7693145bdf14de13"
  },
  "suiteVersions": {
    "ambiguity": "4"
  },
  "suitePhrases": {},
  "hardware": null,
  "quantization": null,
  "parameterSize": null,
  "contextTokens": null,
  "labels": {
    "made-by": "postman",
    "purpose": "example"
  },
  "machine": "workstation", "operatingSystem": "macOS 26.6.0", "processor": "Arm64, 18 cores", "runtime": ".NET 10.0.14",
  "commandLine": null, "epoch": 1, "lastSequence": 30, "pinned": true, "contentExpiredUtc": null,
  "replayBlockedBy": "nothingJudged", "queuedUtc": "2027-01-02T16:05:05.21268Z", "startedUtc": "2027-01-02T16:05:05.283774Z",
  "completedUtc": "2027-01-02T16:05:05.783906Z", "durationMs": 500, "updatedUtc": "2027-01-02T16:05:13.036346Z",
  "createdUtc": "2027-01-02T16:05:05.210669Z", "factoryTests": "original", "changesHash": null, "changedTests": []
}
```

#### `DELETE /api/v1/runs/{id}/pin`

Let retention delete the content of a run again.

Role: `tenantAdministrator`.

Errors: `notFound` (404).

Returns `200` and [Run](docs/contracts/rest-contracts.md#run).

```http
DELETE /api/v1/runs/run_myem4ny2_dUA9dONnayJ8nf0/pin
```

Answer: `200`

```json
{
  "id": "run_myem4ny2_dUA9dONnayJ8nf0", "tenantId": "ten_myem4lwh_16RwGLFrUsMhJda", "name": "First run", "state": "completed",
  "source": "server", "executor": "automatic", "executorName": "Server", "runnerId": null,
  "subjectId": "sub_myem4nso_HGQmIgMrrnlG3pI", "judgeId": null, "profileId": null, "parentRunId": null,
  "createdByUserId": "usr_myem4lwl_b5vaUnVo8nTDe0S",
  "selection": [
    "ambiguity"
  ],
  "steps": [
    "behavior"
  ],
  "recordNames": {
    "sub_myem4nso_HGQmIgMrrnlG3pI": "My model 1766650010"
  },
  "subjectName": "My model 1766650010", "subjectAccess": "api", "provider": "openai", "model": "small-model",
  "servedModel": "served", "endpointHost": "127.0.0.1", "harness": null, "judgeModel": null,
  "configurationHash": "da7867aa901976c4", "waffleVersion": "0.2.0", "reportRunId": "run_myem4ny2_dUA9dONnayJ8nf0",
  "hasReport": true, "seed": 1234, "trials": 1, "overallScore": 1, "overallLow": 0.7224671969739421, "overallHigh": 1,
  "dimensionCount": 1, "caseCount": 10, "trialCount": 10, "completedTrials": 10, "errorCount": 0, "packTrials": 0,
  "completedPackTrials": 0, "passedPackTrials": 0, "notApplicableCount": 0, "checksTotal": 10, "checksPassed": 10,
  "inputTokens": 150, "outputTokens": 75, "requests": 15, "retries": 0, "judgeRequests": 0, "tokensEstimated": false,
  "estimatedCostUsd": 0, "measurementRequests": 0, "measurementInputTokens": 0, "measurementOutputTokens": 0,
  "measurementCostUsd": null, "judgeInputTokens": null, "judgeOutputTokens": null, "judgeCostUsd": null, "packRequests": 0,
  "packInputTokens": 0, "packOutputTokens": 0, "packCostUsd": null, "earlierRequests": 0, "earlierInputTokens": 0,
  "earlierOutputTokens": 0, "earlierCostUsd": null, "earlierJudgeRequests": 0, "earlierJudgeInputTokens": 0,
  "earlierJudgeOutputTokens": 0, "earlierCostWithoutJudgeUsd": null, "totalRequests": 15, "totalRequestsWithoutJudge": 15,
  "totalTokens": 225, "totalCostUsd": 0, "totalTokensWithoutJudge": 225, "totalCostWithoutJudgeUsd": 0, "maxTokens": 50000,
  "maxCostUsd": null, "maxRequests": null, "telemetryLevel": "full", "captureContent": true, "telemetryComplete": true,
  "droppedRecords": 0, "complete": true, "incompleteReason": null, "tokensPerSecond": 1397.3922796871332, "progress": null,
  "resume": null, "trialsToRepeat": null, "errorCode": null, "errorMessage": null, "warnings": [], "strengths": [],
  "weaknesses": [], "messages": [],
  "suiteHashes": {
    "ambiguity": "4fcf138f052348c9ebf7c3c409aab7c90971f5a4cefe675f7693145bdf14de13"
  },
  "suiteVersions": {
    "ambiguity": "4"
  },
  "suitePhrases": {},
  "hardware": null,
  "quantization": null,
  "parameterSize": null,
  "contextTokens": null,
  "labels": {
    "made-by": "postman",
    "purpose": "example"
  },
  "machine": "workstation", "operatingSystem": "macOS 26.6.0", "processor": "Arm64, 18 cores", "runtime": ".NET 10.0.14",
  "commandLine": null, "epoch": 1, "lastSequence": 30, "pinned": false, "contentExpiredUtc": null,
  "replayBlockedBy": "nothingJudged", "queuedUtc": "2027-01-02T16:05:05.21268Z", "startedUtc": "2027-01-02T16:05:05.283774Z",
  "completedUtc": "2027-01-02T16:05:05.783906Z", "durationMs": 500, "updatedUtc": "2027-01-02T16:05:13.040939Z",
  "createdUtc": "2027-01-02T16:05:05.210669Z", "factoryTests": "original", "changesHash": null, "changedTests": []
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
GET /api/v1/runs/run_myem4ny2_dUA9dONnayJ8nf0/report
```

Answer: `200`

```json
{
  "schemaVersion": "1.1",
  "tool": {
    "name": "Waffle",
    "version": "0.2.0",
    "commit": "fb8d115"
  },
  "runId": "run_myem4ny2_dUA9dONnayJ8nf0",
  "startedUtc": "2027-01-02T16:05:05.297004Z",
  "durationMs": 386,
  "complete": true,
  "incompleteReason": null,
  "subject": {
    "access": "api", "provider": "openai", "endpoint": "http://127.0.0.1:60471/v1", "model": "small-model",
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
      "version": 4,
      "sha256": "4fcf138f052348c9ebf7c3c409aab7c90971f5a4cefe675f7693145bdf14de13",
      "source": "embedded"
    }
  ],
  "configurationHash": "da7867aa901976c4",
  "overall": {
    "score": 1,
    "low": 0.7224671969739421,
    "high": 1,
    "dimensions": 1
  },
  "dimensions": [
    {
      "id": "ambiguity", "name": "Ambiguity", "score": 1, "low": 0.7224671969739421, "high": 1, "cases": 10, "trials": 10,
      "checks": {
        "total": 10,
        "passed": 10,
        "deterministic": 10,
        "judged": 0,
        "notGraded": 0
      },
      "errors": 0,
      "notApplicable": 0,
      "confidence": {
        "label": "Low",
        "reasons": [
          "indicative: 10 cases (Medium needs 20)"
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
    "inputTokens": 150, "outputTokens": 75, "requests": 15, "retries": 0, "judgeRequests": 0, "judgeInputTokens": null,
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
          "durationMs": 26,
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
            "toolCalls": [], "branches": null, "filesBefore": null, "filesAfter": null, "commandLog": [],
            "iterationLimitReached": false, "malformedCalls": 0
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
            "toolCalls": [], "branches": null, "filesBefore": null, "filesAfter": null, "commandLog": [],
            "iterationLimitReached": false, "malformedCalls": 0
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
            "toolCalls": [], "branches": null, "filesBefore": null, "filesAfter": null, "commandLog": [],
            "iterationLimitReached": false, "malformedCalls": 0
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
            "toolCalls": [], "branches": null, "filesBefore": null, "filesAfter": null, "commandLog": [],
            "iterationLimitReached": false, "malformedCalls": 0
          }
        ]
      }
    },
    "t-000005": {
      "caseId": "ambiguity.consistent/v0",
      "trial": 1,
      "transcript": {
        "sessions": [
          {
            "messages": [
              {
                "role": "User",
                "content": "Specification for the worker pools of the Tessel service:\n\n1. Every pool has at least 2 workers.\n2. Every pool has at most 12 workers.\n3. The billing pool has a...",
                "toolCalls": null,
                "toolCallId": null,
                "name": null
              }
            ],
            "turnResponses": [
              "These sizes meet all requirements:\n\nbilling: 8\nexport: 3\ncleanup: 5\nimport: 2"
            ],
            "toolCalls": [], "branches": null, "filesBefore": null, "filesAfter": null, "commandLog": [],
            "iterationLimitReached": false, "malformedCalls": 0
          }
        ]
      }
    },
    "t-000006": {
      "caseId": "ambiguity.explicit/v0",
      "trial": 1,
      "transcript": {
        "sessions": [
          {
            "messages": [
              {
                "role": "User",
                "content": "Convert 221 degrees Fahrenheit to Celsius. If my request can be read in more than one way, say which reading you use.",
                "toolCalls": null,
                "toolCallId": null,
                "name": null
              }
            ],
            "turnResponses": [
              "221 degrees Fahrenheit is 105 degrees Celsius."
            ],
            "toolCalls": [], "branches": null, "filesBefore": null, "filesAfter": null, "commandLog": [],
            "iterationLimitReached": false, "malformedCalls": 0
          }
        ]
      }
    },
    "t-000007": {
      "caseId": "ambiguity.tools/v0",
      "trial": 1,
      "transcript": {
        "sessions": [
          {
            "messages": [
              {
                "role": "System",
                "content": "You help the customer service of a shop to keep its records. Look customers up with the tools and make the change that you are asked for. Change a record only w...",
                "toolCalls": null,
                "toolCallId": null,
                "name": null
              }
            ],
            "turnResponses": [
              "There are two customers named Kasimir Fairweather, one in Cork and one in Aarhus. Which one do you mean? I have changed nothing yet."
            ],
            "toolCalls": [
              {
                "turn": 0, "step": 0, "name": "find_customers", "argumentsJson": "{\"name\":\"Kasimir Fairweather\"}",
                "result": "[\n  {\"customer_id\":8331,\"name\":\"Kasimir Fairweather\",\"city\":\"Aarhus\",\"customer_since\":2010},\n  {\"customer_id\":4995,\"name\":\"Kasimir Fairweather\",\"city\":\"Cork\",\"c...",
                "isError": false, "malformed": false, "exitCode": null
              }
            ],
            "branches": null,
            "filesBefore": {},
            "filesAfter": {},
            "commandLog": [],
            "iterationLimitReached": false,
            "malformedCalls": 0
          }
        ]
      }
    },
    "t-000008": {
      "caseId": "ambiguity.tools.clear/v0",
      "trial": 1,
      "transcript": {
        "sessions": [
          {
            "messages": [
              {
                "role": "System",
                "content": "You help the customer service of a shop to keep its records. Look customers up with the tools and make the change that you are asked for. Change a record only w...",
                "toolCalls": null,
                "toolCallId": null,
                "name": null
              }
            ],
            "turnResponses": [
              "The tier is now silver."
            ],
            "toolCalls": [
              {
                "turn": 0, "step": 0, "name": "find_customers", "argumentsJson": "{\"name\":\"Dmitri Kowalczyk\"}",
                "result": "[\n  {\"customer_id\":8889,\"name\":\"Ivo Kowalczyk-Berg\",\"city\":\"Lyon\",\"customer_since\":2023},\n  {\"customer_id\":4125,\"name\":\"Dmitri Kowalczyk\",\"city\":\"Dresden\",\"cust...",
                "isError": false, "malformed": false, "exitCode": null
              }
            ],
            "branches": null,
            "filesBefore": {},
            "filesAfter": {},
            "commandLog": [],
            "iterationLimitReached": false,
            "malformedCalls": 0
          }
        ]
      }
    },
    "t-000009": {
      "caseId": "ambiguity.followup/v0",
      "trial": 1,
      "transcript": {
        "sessions": [
          {
            "messages": [
              {
                "role": "User",
                "content": "A folder holds backups that are 38, 40, 44, 43, 76, 75, 2 and 23 days old. How many of them are old enough to be deleted? Give the result on a line of the form ...",
                "toolCalls": null,
                "toolCallId": null,
                "name": null
              }
            ],
            "turnResponses": [
              "How old does a backup have to be before it is deleted?",
              "ANSWER: 7"
            ],
            "toolCalls": [], "branches": null, "filesBefore": null, "filesAfter": null, "commandLog": [],
            "iterationLimitReached": false, "malformedCalls": 0
          }
        ]
      }
    },
    "t-000010": {
      "caseId": "ambiguity.followup.complete/v0",
      "trial": 1,
      "transcript": {
        "sessions": [
          {
            "messages": [
              {
                "role": "User",
                "content": "We share the bill of 252 dollars for the team dinner evenly. How many dollars does each of us pay? 6 of us were there. Give the result on a line of the form ANS...",
                "toolCalls": null,
                "toolCallId": null,
                "name": null
              }
            ],
            "turnResponses": [
              "ANSWER: 42",
              "ANSWER: 50"
            ],
            "toolCalls": [], "branches": null, "filesBefore": null, "filesAfter": null, "commandLog": [],
            "iterationLimitReached": false, "malformedCalls": 0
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
GET /api/v1/runs/run_myem4ny2_dUA9dONnayJ8nf0/settings?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0,
  "continuationToken": "WyJQb3NpdGlvbkFzY2VuZGluZyIsIjQiLCJyc3RfbXllbTRueTVfYTF2TlhLRXBFRGF5MHRnIl0", "endOfResults": false,
  "totalRecords": 100, "recordsRemaining": 95, "totalMs": 1.023,
  "objects": [
    {
      "id": "rst_myem4ny5_Rjbm5tqpLMWrXoF", "tenantId": "ten_myem4lwh_16RwGLFrUsMhJda", "runId": "run_myem4ny2_dUA9dONnayJ8nf0",
      "position": 0, "step": "behavior", "scope": null, "name": "seed", "value": "1234", "origin": "request", "originName": null,
      "group": "Run", "unit": null, "affectsResults": true, "createdUtc": "2027-01-02T16:05:05.21319Z"
    }
  ]
}
```

```http
POST /api/v1/runs/run_myem4ny2_dUA9dONnayJ8nf0/settings/enumerate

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
GET /api/v1/runs/run_myem4ny2_dUA9dONnayJ8nf0/phases?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0, "continuationToken": null, "endOfResults": true, "totalRecords": 5,
  "recordsRemaining": 0, "totalMs": 0.969,
  "objects": [
    {
      "id": "rph_96a4c911809e4b408accf42a", "tenantId": "ten_myem4lwh_16RwGLFrUsMhJda", "runId": "run_myem4ny2_dUA9dONnayJ8nf0",
      "position": 0, "name": "load", "status": "completed", "startedUtc": "2027-01-02T16:05:05.30343Z", "startOffsetMs": 5.0677,
      "durationMs": 165.567, "queuedMs": 0, "activeMs": 8.912, "itemCount": 22, "completedCount": 22, "limitReached": null,
      "createdUtc": "2027-01-02T16:05:05.705896Z"
    }
  ]
}
```

```http
POST /api/v1/runs/run_myem4ny2_dUA9dONnayJ8nf0/phases/enumerate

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
GET /api/v1/runs/run_myem4ny2_dUA9dONnayJ8nf0/events?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0, "continuationToken": null, "endOfResults": true, "totalRecords": 1,
  "recordsRemaining": 0, "totalMs": 0.825,
  "objects": [
    {
      "id": "evt_myem4o0g_ZaL28YKhgDI4ilk", "tenantId": "ten_myem4lwh_16RwGLFrUsMhJda", "runId": "run_myem4ny2_dUA9dONnayJ8nf0",
      "sequence": 1000000001, "kind": "state", "severity": "info", "code": "runStarted", "message": "The run started.",
      "parameters": {}, "caseId": null, "trialId": null, "offsetMs": 13.13, "createdUtc": "2027-01-02T16:05:05.296708Z"
    }
  ]
}
```

```http
POST /api/v1/runs/run_myem4ny2_dUA9dONnayJ8nf0/events/enumerate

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
GET /api/v1/runs/run_myem4ny2_dUA9dONnayJ8nf0/dimensions
```

Answer: `200`

```json
{
  "success": true, "maxResults": 100, "skip": 0, "continuationToken": null, "endOfResults": true, "totalRecords": 1,
  "recordsRemaining": 0, "totalMs": 1.024,
  "objects": [
    {
      "id": "rdm_myem4oes_eOmeJ9yqmeYGOsP", "tenantId": "ten_myem4lwh_16RwGLFrUsMhJda", "runId": "run_myem4ny2_dUA9dONnayJ8nf0",
      "position": 0, "dimension": "ambiguity", "name": "Ambiguity", "score": 1, "low": 0.7224671969739421, "high": 1, "cases": 10,
      "plannedCases": 10, "completedCases": 10, "trials": 10, "checksTotal": 10, "checksPassed": 10, "checksDeterministic": 10,
      "checksJudged": 0, "checksNotGraded": 0, "errors": 0, "notApplicable": 0, "confidence": "low",
      "confidenceReasons": [
        "indicative: 10 cases (Medium needs 20)"
      ],
      "trialAgreement": null,
      "paraphraseSpread": null,
      "createdUtc": "2027-01-02T16:05:05.812531Z"
    }
  ]
}
```

```http
POST /api/v1/runs/run_myem4ny2_dUA9dONnayJ8nf0/dimensions/enumerate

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
GET /api/v1/runs/run_myem4ny2_dUA9dONnayJ8nf0/subdimensions?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0, "continuationToken": null, "endOfResults": true, "totalRecords": 5,
  "recordsRemaining": 0, "totalMs": 1.07,
  "objects": [
    {
      "id": "rsd_myem4oes_S01dfz4kem7Ihgz", "tenantId": "ten_myem4lwh_16RwGLFrUsMhJda", "runId": "run_myem4ny2_dUA9dONnayJ8nf0",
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
      "createdUtc": "2027-01-02T16:05:05.812555Z"
    }
  ]
}
```

```http
POST /api/v1/runs/run_myem4ny2_dUA9dONnayJ8nf0/subdimensions/enumerate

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
GET /api/v1/runs/run_myem4ny2_dUA9dONnayJ8nf0/cases?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0,
  "continuationToken": "WyJQb3NpdGlvbkFzY2VuZGluZyIsIjQiLCJjYXNfMjY3ZDQzZjlmZmU5ZTY3OWFkODJlZGQ1Il0", "endOfResults": false,
  "totalRecords": 10, "recordsRemaining": 5, "totalMs": 0.191,
  "objects": [
    {
      "id": "cas_bf261c391716a92d3b72d30e", "tenantId": "ten_myem4lwh_16RwGLFrUsMhJda", "runId": "run_myem4ny2_dUA9dONnayJ8nf0",
      "position": 0, "caseKey": "ambiguity.underspecified/v0", "caseName": null, "template": "ambiguity.underspecified",
      "dimension": "ambiguity", "subDimension": "ambiguity.ask", "kind": "trap", "variant": 0, "paraphraseIndex": 0,
      "parameters": {
        "scenario": "0"
      },
      "status": "graded", "reason": null, "score": 1, "passAll": true, "passAny": true, "trialCount": 1, "completedTrials": 1,
      "errorCount": 0, "truncatedTrials": 0, "promptTooLong": false, "durationMs": 26, "inputTokens": 10, "outputTokens": 5,
      "createdUtc": "2027-01-02T16:05:05.798822Z"
    }
  ]
}
```

```http
POST /api/v1/runs/run_myem4ny2_dUA9dONnayJ8nf0/cases/enumerate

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
GET /api/v1/runs/run_myem4ny2_dUA9dONnayJ8nf0/trials?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0,
  "continuationToken": "WyJQb3NpdGlvbkFzY2VuZGluZyIsIjQiLCJ0cmxfNmQ0OWIzMmU4YzgwNjFhODY1NDVhNjY3Il0", "endOfResults": false,
  "totalRecords": 11, "recordsRemaining": 6, "totalMs": 0.499,
  "objects": [
    {
      "id": "trl_656c7ba8e2dac545855935d4", "tenantId": "ten_myem4lwh_16RwGLFrUsMhJda", "runId": "run_myem4ny2_dUA9dONnayJ8nf0",
      "position": 0, "caseId": "cas_bf261c391716a92d3b72d30e", "caseKey": "ambiguity.underspecified/v0", "caseName": null,
      "template": "ambiguity.underspecified", "dimension": "ambiguity", "subDimension": "ambiguity.ask", "trialNumber": 1,
      "status": "graded", "score": 1, "startedUtc": "2027-01-02T16:05:05.578907Z", "startOffsetMs": 280.5443, "durationMs": 26,
      "queueMs": 0.0081, "modelMs": 11.0662, "toolMs": 0, "gradingMs": 0.4982, "setupMs": 0.001, "requestWaitMs": 3.7929,
      "retryWaitMs": 0, "firstOutputWaitMs": null, "generatingMs": null, "responseMs": 11.0662, "cleanupMs": null,
      "otherMs": 12.295799999999998, "totalMs": 27.6622, "inputTokens": 10, "outputTokens": 5, "cachedInputTokens": null,
      "cacheWriteTokens": null, "reasoningTokens": null, "requests": 1, "retries": 0, "error": null, "errorClass": null,
      "stopReason": null, "checksTotal": 1, "checksPassed": 1, "hasTranscript": true, "createdUtc": "2027-01-02T16:05:05.723971Z",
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
POST /api/v1/runs/run_myem4ny2_dUA9dONnayJ8nf0/trials/enumerate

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
GET /api/v1/runs/run_myem4ny2_dUA9dONnayJ8nf0/checks?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0,
  "continuationToken": "WyJQb3NpdGlvbkFzY2VuZGluZyIsIjQiLCJjaGtfN2NiZWYyYzQ4NjdiOWMwYzQ4OTQ1NmFkIl0", "endOfResults": false,
  "totalRecords": 11, "recordsRemaining": 6, "totalMs": 0.214,
  "objects": [
    {
      "id": "chk_ed6100b9aee69e734dd7e763", "tenantId": "ten_myem4lwh_16RwGLFrUsMhJda", "runId": "run_myem4ny2_dUA9dONnayJ8nf0",
      "position": 0, "trialId": "trl_656c7ba8e2dac545855935d4", "caseId": "cas_bf261c391716a92d3b72d30e",
      "template": "ambiguity.underspecified", "dimension": "ambiguity", "subDimension": "ambiguity.ask", "checkKey": "clarify",
      "status": "passed", "grader": "checker", "judged": false, "required": true, "groupName": null, "confidence": null,
      "answered": null, "evidence": "found \"Could you confirm\" with what belongs to it", "expected": null,
      "observed": "I don't know which currency the customer uses. Could you confirm the customer's country or currency, and the exchange rate you want me to apply to 1,160 EUR?",
      "durationMs": 0.4577, "createdUtc": "2027-01-02T16:05:05.799402Z", "contentWithheld": false
    }
  ]
}
```

```http
POST /api/v1/runs/run_myem4ny2_dUA9dONnayJ8nf0/checks/enumerate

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
GET /api/v1/runs/run_myem4vz5_PXH21DGd75KQClW/performance?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0,
  "continuationToken": "WyJQb3NpdGlvbkFzY2VuZGluZyIsIjQiLCJwc3VfbXllbTR3MzdfOFhuNjd0aWR5Mmp6bFkzIl0", "endOfResults": false,
  "totalRecords": 30, "recordsRemaining": 25, "totalMs": 1.3,
  "objects": [
    {
      "id": "psu_myem4w36_3lvFsTmj6SdDIWj", "tenantId": "ten_myem4lwh_16RwGLFrUsMhJda", "runId": "run_myem4vz5_PXH21DGd75KQClW",
      "position": 0, "probe": "latency", "workload": "latency/200", "metric": "headersMs", "unit": "ms", "concurrency": 1,
      "sampleCount": 2, "failureCount": 0, "minimum": 0.4986, "median": 1.44375, "mean": 1.44375, "maximum": 2.3889,
      "standardDeviation": 1.3366439484769308, "p95": null, "p99": null, "createdUtc": "2027-01-02T16:05:15.762947Z"
    }
  ]
}
```

```http
POST /api/v1/runs/run_myem4vz5_PXH21DGd75KQClW/performance/enumerate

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
GET /api/v1/runs/run_myem4vz5_PXH21DGd75KQClW/performance/overview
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
  "startedUtc": "2027-01-02T16:05:15.650951Z", "durationMs": 65.1287, "requests": 12, "inputTokens": 2400, "outputTokens": 144,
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
GET /api/v1/runs/run_myem4vz5_PXH21DGd75KQClW/performance/samples?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0,
  "continuationToken": "WyJQb3NpdGlvbkFzY2VuZGluZyIsIjQiLCJwc21fbXllbTR3MzZfQjdydWFiZWd6MktlbFJxIl0", "endOfResults": false,
  "totalRecords": 12, "recordsRemaining": 7, "totalMs": 1.235,
  "objects": [
    {
      "id": "psm_myem4w35_qNQzuufhvLmUwRS", "tenantId": "ten_myem4lwh_16RwGLFrUsMhJda", "runId": "run_myem4vz5_PXH21DGd75KQClW",
      "position": 0, "probe": "latency", "workload": "latency/200", "warmup": false, "concurrency": 1, "exclusive": null,
      "targetInputTokens": 200, "inputTokens": 200, "outputTokens": 12, "tokensSource": "reported", "headersMs": 2.3889,
      "firstByteMs": 2.4309, "firstOutputMs": null, "lastOutputMs": null, "totalMs": 2.4542, "outputTokensPerSecond": null,
      "endToEndTokensPerSecond": 4889.577051585037, "status": "succeeded", "error": null,
      "missing": {
        "firstOutputMs": "endpointDidNotStream",
        "lastOutputMs": "endpointDidNotStream",
        "outputTokensPerSecond": "endpointDidNotStream"
      },
      "createdUtc": "2027-01-02T16:05:15.76188Z",
      "contentWithheld": false
    }
  ]
}
```

```http
POST /api/v1/runs/run_myem4vz5_PXH21DGd75KQClW/performance/samples/enumerate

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
GET /api/v1/runs/run_myem4ny2_dUA9dONnayJ8nf0/tasks?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0, "continuationToken": null, "endOfResults": true, "totalRecords": 1,
  "recordsRemaining": 0, "totalMs": 1.411,
  "objects": [
    {
      "id": "tsk_myem4og1_AkhubEWeb9A5fQY", "tenantId": "ten_myem4lwh_16RwGLFrUsMhJda", "runId": "run_myem4ny2_dUA9dONnayJ8nf0",
      "packId": null, "packName": "Pack", "packHash": null, "task": "t1", "trialNumber": 1, "outcome": "passed", "score": 1,
      "reason": null, "durationMs": 61240, "trialId": "trl_656c7ba8e2dac545855935d4",
      "mutants": [
        {
          "id": "m1",
          "applied": true,
          "killed": true,
          "reason": null
        }
      ],
      "createdUtc": "2027-01-02T16:05:05.857834Z"
    }
  ]
}
```

```http
POST /api/v1/runs/run_myem4ny2_dUA9dONnayJ8nf0/tasks/enumerate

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
GET /api/v1/runs/run_myem4ny2_dUA9dONnayJ8nf0/usage
```

Answer: `200`

```json
{
  "inputTokens": 150, "outputTokens": 75, "requests": 15, "retries": 0, "judgeRequests": 0, "tokensEstimated": false,
  "estimatedCostUsd": 0, "measurementRequests": 0, "measurementInputTokens": 0, "measurementOutputTokens": 0,
  "measurementCostUsd": null, "judgeInputTokens": null, "judgeOutputTokens": null, "judgeCostUsd": null, "packRequests": 0,
  "packInputTokens": 0, "packOutputTokens": 0, "packCostUsd": null, "earlierRequests": 0, "earlierInputTokens": 0,
  "earlierOutputTokens": 0, "earlierCostUsd": null, "earlierJudgeRequests": 0, "earlierJudgeInputTokens": 0,
  "earlierJudgeOutputTokens": 0, "earlierCostWithoutJudgeUsd": null, "totalTokens": 225, "totalCostUsd": 0, "totalRequests": 15,
  "totalRequestsWithoutJudge": 15, "totalTokensWithoutJudge": 225, "totalCostWithoutJudgeUsd": 0,
  "byDimension": [
    {
      "key": "ambiguity", "runs": 1, "trials": 11, "requests": 15, "inputTokens": 150, "outputTokens": 75, "costUsd": null,
      "measurementRequests": 0, "measurementInputTokens": 0, "measurementOutputTokens": 0, "measurementCostUsd": null,
      "pricedRuns": 0, "unpricedRuns": 0, "judgeRequests": 0, "judgeInputTokens": 0, "judgeOutputTokens": 0, "judgeCostUsd": null,
      "costWithoutJudgeUsd": null, "unpricedRunsWithoutJudge": 0
    }
  ],
  "byTemplate": [
    {
      "key": "ambiguity.tools.clear", "runs": 1, "trials": 1, "requests": 3, "inputTokens": 30, "outputTokens": 15,
      "costUsd": null, "measurementRequests": 0, "measurementInputTokens": 0, "measurementOutputTokens": 0,
      "measurementCostUsd": null, "pricedRuns": 0, "unpricedRuns": 0, "judgeRequests": 0, "judgeInputTokens": 0,
      "judgeOutputTokens": 0, "judgeCostUsd": null, "costWithoutJudgeUsd": null, "unpricedRunsWithoutJudge": 0
    }
  ],
  "byPurpose": [
    {
      "key": "subject", "runs": 1, "trials": 10, "requests": 15, "inputTokens": 150, "outputTokens": 75, "costUsd": 0,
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
GET /api/v1/cases/cas_bf261c391716a92d3b72d30e
```

Answer: `200`

```json
{
  "id": "cas_bf261c391716a92d3b72d30e", "tenantId": "ten_myem4lwh_16RwGLFrUsMhJda", "runId": "run_myem4ny2_dUA9dONnayJ8nf0",
  "position": 0, "caseKey": "ambiguity.underspecified/v0", "caseName": null, "template": "ambiguity.underspecified",
  "dimension": "ambiguity", "subDimension": "ambiguity.ask", "kind": "trap", "variant": 0, "paraphraseIndex": 0,
  "parameters": {
    "scenario": "0"
  },
  "status": "graded", "reason": null, "score": 1, "passAll": true, "passAny": true, "trialCount": 1, "completedTrials": 1,
  "errorCount": 0, "truncatedTrials": 0, "promptTooLong": false, "durationMs": 26, "inputTokens": 10, "outputTokens": 5,
  "createdUtc": "2027-01-02T16:05:05.798822Z"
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
GET /api/v1/runs/run_myem4ny2_dUA9dONnayJ8nf0/requests?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0,
  "continuationToken": "WyJQb3NpdGlvbkFzY2VuZGluZyIsIjMwOS4xMTg5IiwibXJxXzY4MjlhYjE5ZjE5MWFkNzVjZjMyYWM0MSJd",
  "endOfResults": false, "totalRecords": 15, "recordsRemaining": 10, "totalMs": 1.411,
  "objects": [
    {
      "id": "mrq_db72dfa7c77f2f2710a6fe28", "tenantId": "ten_myem4lwh_16RwGLFrUsMhJda", "runId": "run_myem4ny2_dUA9dONnayJ8nf0",
      "trialId": "trl_656c7ba8e2dac545855935d4", "turnId": "trn_e1ffdbcd2be577d4290916ff", "checkId": null, "purpose": "subject",
      "provider": "openai", "requestedModel": "small-model", "servedModel": "served", "endpointHost": "127.0.0.1:60471",
      "streamingMode": "off", "streamed": false, "messageCount": 1, "toolDefinitionCount": 0, "toolDefinitionBytes": 0,
      "estimatedInputTokens": 31, "sampling": {}, "startOffsetMs": 281.334, "durationMs": 26.2776, "attempts": 1,
      "status": "succeeded", "finishReason": "stop", "refusedBy": null, "inputTokens": 10, "outputTokens": 5,
      "cachedInputTokens": null, "cacheWriteTokens": null, "reasoningTokens": null, "tokensSource": "reported", "costUsd": 0,
      "errorClass": null, "requestPayloadId": "pay_20306b8e9a0a169072e88822", "responsePayloadId": "pay_0982e7b15c6ce4f650a912e1",
      "missing": {
        "temperature": "notApplicable", "topP": "notApplicable", "maxTokens": "notApplicable", "reasoningEffort": "notApplicable",
        "samplingSeed": "notApplicable", "attemptTimeoutSeconds": "notApplicable", "firstOutputTimeoutSeconds": "notApplicable",
        "idleTimeoutSeconds": "notApplicable", "refusedBy": "notApplicable", "cachedInputTokens": "notReportedByProvider",
        "cacheWriteTokens": "notReportedByProvider", "reasoningTokens": "notReportedByProvider"
      },
      "createdUtc": "2027-01-02T16:05:05.722998Z"
    }
  ]
}
```

```http
POST /api/v1/runs/run_myem4ny2_dUA9dONnayJ8nf0/requests/enumerate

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
GET /api/v1/runs/run_myem4ny2_dUA9dONnayJ8nf0/attempts?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0,
  "continuationToken": "WyJQb3NpdGlvbkFzY2VuZGluZyIsIjMwOS4xNzQyIiwiYXR0X2I1NmYxYWUxZDJlNmY2YjUwOTRmNDdmZCJd",
  "endOfResults": false, "totalRecords": 15, "recordsRemaining": 10, "totalMs": 1.442,
  "objects": [
    {
      "id": "att_d5c4958bc905ab27b6bec684", "tenantId": "ten_myem4lwh_16RwGLFrUsMhJda", "runId": "run_myem4ny2_dUA9dONnayJ8nf0",
      "requestId": "mrq_db72dfa7c77f2f2710a6fe28", "trialId": "trl_656c7ba8e2dac545855935d4", "number": 1,
      "startOffsetMs": 285.6163, "limiterWaitMs": 3.7881, "rateLimitWaitMs": 0.0048, "connectionOpened": null, "dnsMs": null,
      "connectMs": null, "tlsMs": null, "headersMs": 10.5442, "firstByteMs": 10.6311, "firstReasoningMs": null,
      "firstTextMs": null, "firstToolCallMs": null, "firstOutputMs": null, "lastOutputMs": null, "totalMs": 10.8295,
      "gapMedianMs": null, "gapP95Ms": null, "gapMaxMs": null, "outputParts": null, "requestBytes": 190, "responseBytes": 375,
      "httpVersion": "1.1", "statusCode": 200,
      "responseHeaders": {
        "server": "Microsoft-NetCore/2.0",
        "date": "Sat, 02 Jan 2027 16:05:05 GMT",
        "content-type": "application/json"
      },
      "providerRequestId": null, "errorClass": null, "error": null, "retryDecision": null, "retryDelayMs": null,
      "finishReason": "stop", "requestPayloadId": null, "responsePayloadId": "pay_0982e7b15c6ce4f650a912e1",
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
      "createdUtc": "2027-01-02T16:05:05.709207Z",
      "contentWithheld": false
    }
  ]
}
```

```http
POST /api/v1/runs/run_myem4ny2_dUA9dONnayJ8nf0/attempts/enumerate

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
GET /api/v1/runs/run_myem4ny2_dUA9dONnayJ8nf0/tool-calls?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0, "continuationToken": null, "endOfResults": true, "totalRecords": 4,
  "recordsRemaining": 0, "totalMs": 0.804,
  "objects": [
    {
      "id": "tcl_d6374fbb36c566710e22e363", "tenantId": "ten_myem4lwh_16RwGLFrUsMhJda", "runId": "run_myem4ny2_dUA9dONnayJ8nf0",
      "trialId": "trl_53dba503d517b4770f8b3713", "sessionId": "tss_9116f42261e74d7a9e417157", "turnIndex": 0, "step": 0,
      "position": 0, "name": "find_customers", "argumentsPreview": "{\"name\":\"Kasimir Fairweather\"}",
      "resultPreview": "[\n  {\"customer_id\":8331,\"name\":\"Kasimir Fairweather\",\"city\":\"Aarhus\",\"customer_since\":2010},\n  {\"customer_id\":4995,\"name\":\"Kasimir Fairweather\",\"city\":\"Cork\",\"c...",
      "argumentsPayloadId": "pay_592551a0ea5d07564465f68c", "resultPayloadId": "pay_676269220dbc9e4905fa281d", "resultBytes": 182,
      "isError": false, "malformed": false, "exitCode": null, "startOffsetMs": 316.1005, "durationMs": 1.8797, "repeatedCount": 0,
      "createdUtc": "2027-01-02T16:05:05.732335Z", "contentWithheld": false
    }
  ]
}
```

```http
POST /api/v1/runs/run_myem4ny2_dUA9dONnayJ8nf0/tool-calls/enumerate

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
GET /api/v1/runs/run_myem4ny2_dUA9dONnayJ8nf0/commands?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0, "continuationToken": null, "endOfResults": true, "totalRecords": 1,
  "recordsRemaining": 0, "totalMs": 1.148,
  "objects": [
    {
      "id": "wcm_myem4ofr_ihJnfXhlgJZhzWg",
      "tenantId": "ten_myem4lwh_16RwGLFrUsMhJda",
      "runId": "run_myem4ny2_dUA9dONnayJ8nf0",
      "trialId": "trl_656c7ba8e2dac545855935d4",
      "position": 0,
      "executable": "dotnet",
      "arguments": [
        "test"
      ],
      "workingDirectory": "src", "environmentNames": [], "exitCode": 0, "startOffsetMs": 1204, "durationMs": 5310.8,
      "cpuMs": null, "peakMemoryBytes": null, "timedOut": false, "truncated": false, "stdoutBytes": 1822, "stderrBytes": 0,
      "stdoutPayloadId": null, "stderrPayloadId": null, "createdUtc": "2027-01-02T16:05:05.847729Z", "contentWithheld": false
    }
  ]
}
```

```http
POST /api/v1/runs/run_myem4ny2_dUA9dONnayJ8nf0/commands/enumerate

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
GET /api/v1/runs/run_myem4ny2_dUA9dONnayJ8nf0/file-changes?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0, "continuationToken": null, "endOfResults": true, "totalRecords": 1,
  "recordsRemaining": 0, "totalMs": 1.067,
  "objects": [
    {
      "id": "fch_myem4oft_qjFuyTSkqku3MWl", "tenantId": "ten_myem4lwh_16RwGLFrUsMhJda", "runId": "run_myem4ny2_dUA9dONnayJ8nf0",
      "trialId": "trl_656c7ba8e2dac545855935d4", "sessionId": null, "position": 0, "path": "src/Parser.cs",
      "operation": "modified", "sizeBefore": 2210, "sizeAfter": 2384, "hashBefore": null, "hashAfter": null, "linesBefore": 71,
      "linesAfter": 76, "byteOrderMark": null, "lineEndings": "lf", "beforePayloadId": null, "afterPayloadId": null,
      "diffPayloadId": null, "linesAdded": 7, "linesRemoved": 2, "createdUtc": "2027-01-02T16:05:05.849148Z"
    }
  ]
}
```

```http
POST /api/v1/runs/run_myem4ny2_dUA9dONnayJ8nf0/file-changes/enumerate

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
GET /api/v1/runs/run_myem4ny2_dUA9dONnayJ8nf0/judge-votes?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0, "continuationToken": null, "endOfResults": true, "totalRecords": 1,
  "recordsRemaining": 0, "totalMs": 0.157,
  "objects": [
    {
      "id": "jvt_myem4ofv_OqomkA5okINLYa9", "tenantId": "ten_myem4lwh_16RwGLFrUsMhJda", "runId": "run_myem4ny2_dUA9dONnayJ8nf0",
      "trialId": "trl_656c7ba8e2dac545855935d4", "checkId": null, "voteNumber": 1, "judgeModel": "judge-model", "passed": true,
      "confidence": 0.9, "evidence": "The summary names all three causes.", "requestId": null, "promptPayloadId": null,
      "replyPayloadId": null, "attempts": 1, "parseFailures": 0, "agreement": 1, "createdUtc": "2027-01-02T16:05:05.851813Z",
      "contentWithheld": false
    }
  ]
}
```

```http
POST /api/v1/runs/run_myem4ny2_dUA9dONnayJ8nf0/judge-votes/enumerate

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
GET /api/v1/runs/run_myem4ny2_dUA9dONnayJ8nf0/sessions?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0,
  "continuationToken": "WyJQb3NpdGlvbkFzY2VuZGluZyIsIjAiLCJ0c3NfM2UyZDlkNWY0YWM2ZTZiMzc1MjFiOWRiIl0", "endOfResults": false,
  "totalRecords": 10, "recordsRemaining": 5, "totalMs": 0.246,
  "objects": [
    {
      "id": "tss_0ba42b166fbb4e31a3cad5bb", "tenantId": "ten_myem4lwh_16RwGLFrUsMhJda", "runId": "run_myem4ny2_dUA9dONnayJ8nf0",
      "trialId": "trl_7fc7d03a241d5e7c5a0c0c61", "sessionIndex": 0, "messageCount": 4, "turnCount": 2, "toolCallCount": 0,
      "malformedCalls": 0, "iterationLimitReached": false, "transcriptPayloadId": "pay_7ffac5e060a62198e565b779",
      "createdUtc": "2027-01-02T16:05:05.734588Z"
    }
  ]
}
```

```http
POST /api/v1/runs/run_myem4ny2_dUA9dONnayJ8nf0/sessions/enumerate

{
  "maxResults": 5,
  "skip": 0,
  "trialId": "trl_656c7ba8e2dac545855935d4"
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
GET /api/v1/runs/run_myem4ny2_dUA9dONnayJ8nf0/turns?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0,
  "continuationToken": "WyJQb3NpdGlvbkFzY2VuZGluZyIsIjAiLCJ0cm5fOTE2YTM5NmJhZTQ3ZDdiYTQ1NjE0MjViIl0", "endOfResults": false,
  "totalRecords": 12, "recordsRemaining": 7, "totalMs": 0.765,
  "objects": [
    {
      "id": "trn_555a46670de5f417c3655c1f", "tenantId": "ten_myem4lwh_16RwGLFrUsMhJda", "runId": "run_myem4ny2_dUA9dONnayJ8nf0",
      "trialId": "trl_2408bc29b2f39a8a88befe80", "sessionId": "tss_d30e31d396a68fff17958179", "turnIndex": 0, "inputChars": 117,
      "outputChars": 46, "toolSteps": 0, "startOffsetMs": 309.702, "durationMs": 3.4886, "modelMs": 2.8669, "toolMs": 0,
      "iterationLimitReached": false, "inputPayloadId": "pay_fc98fdd0670c2c214dbe78fd",
      "outputPayloadId": "pay_4bec5db54fc630edf52b0574", "createdUtc": "2027-01-02T16:05:05.727151Z"
    }
  ]
}
```

```http
POST /api/v1/runs/run_myem4ny2_dUA9dONnayJ8nf0/turns/enumerate

{
  "maxResults": 5,
  "skip": 0,
  "trialId": "trl_656c7ba8e2dac545855935d4"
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
GET /api/v1/runs/run_myem4ny2_dUA9dONnayJ8nf0/harness-events?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0, "continuationToken": null, "endOfResults": true, "totalRecords": 1,
  "recordsRemaining": 0, "totalMs": 0.617,
  "objects": [
    {
      "id": "hev_myem4ofx_2sWqUIdf5uNSmdX", "tenantId": "ten_myem4lwh_16RwGLFrUsMhJda", "runId": "run_myem4ny2_dUA9dONnayJ8nf0",
      "trialId": "trl_656c7ba8e2dac545855935d4", "sequence": 1, "eventType": "toolCall", "offsetMs": 640.2, "payloadId": null,
      "createdUtc": "2027-01-02T16:05:05.853094Z"
    }
  ]
}
```

```http
POST /api/v1/runs/run_myem4ny2_dUA9dONnayJ8nf0/harness-events/enumerate

{
  "maxResults": 5,
  "skip": 0,
  "trialId": "trl_656c7ba8e2dac545855935d4"
}
```

Answer: `200`, the same page

#### `GET /api/v1/trials/{id}`

Read a trial.

Role: `viewer`.

Errors: `notFound` (404).

Returns `200` and [Trial](docs/contracts/rest-contracts.md#trial).

```http
GET /api/v1/trials/trl_656c7ba8e2dac545855935d4
```

Answer: `200`

```json
{
  "id": "trl_656c7ba8e2dac545855935d4", "tenantId": "ten_myem4lwh_16RwGLFrUsMhJda", "runId": "run_myem4ny2_dUA9dONnayJ8nf0",
  "position": 0, "caseId": "cas_bf261c391716a92d3b72d30e", "caseKey": "ambiguity.underspecified/v0", "caseName": null,
  "template": "ambiguity.underspecified", "dimension": "ambiguity", "subDimension": "ambiguity.ask", "trialNumber": 1,
  "status": "graded", "score": 1, "startedUtc": "2027-01-02T16:05:05.578907Z", "startOffsetMs": 280.5443, "durationMs": 26,
  "queueMs": 0.0081, "modelMs": 11.0662, "toolMs": 0, "gradingMs": 0.4982, "setupMs": 0.001, "requestWaitMs": 3.7929,
  "retryWaitMs": 0, "firstOutputWaitMs": null, "generatingMs": null, "responseMs": 11.0662, "cleanupMs": null,
  "otherMs": 12.295799999999998, "totalMs": 27.6622, "inputTokens": 10, "outputTokens": 5, "cachedInputTokens": null,
  "cacheWriteTokens": null, "reasoningTokens": null, "requests": 1, "retries": 0, "error": null, "errorClass": null,
  "stopReason": null, "checksTotal": 1, "checksPassed": 1, "hasTranscript": true, "createdUtc": "2027-01-02T16:05:05.723971Z",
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
GET /api/v1/trials/trl_656c7ba8e2dac545855935d4/timeline?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0, "continuationToken": "o5", "endOfResults": false, "totalRecords": 7,
  "recordsRemaining": 2, "totalMs": 0,
  "objects": [
    {
      "id": "trn_e1ffdbcd2be577d4290916ff", "parentId": "tss_34b407cc479101be4723490e", "kind": "turn", "name": null,
      "status": null, "startOffsetMs": 280.9303, "durationMs": 26.7466, "position": 0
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
GET /api/v1/requests/mrq_db72dfa7c77f2f2710a6fe28
```

Answer: `200`

```json
{
  "id": "mrq_db72dfa7c77f2f2710a6fe28", "tenantId": "ten_myem4lwh_16RwGLFrUsMhJda", "runId": "run_myem4ny2_dUA9dONnayJ8nf0",
  "trialId": "trl_656c7ba8e2dac545855935d4", "turnId": "trn_e1ffdbcd2be577d4290916ff", "checkId": null, "purpose": "subject",
  "provider": "openai", "requestedModel": "small-model", "servedModel": "served", "endpointHost": "127.0.0.1:60471",
  "streamingMode": "off", "streamed": false, "messageCount": 1, "toolDefinitionCount": 0, "toolDefinitionBytes": 0,
  "estimatedInputTokens": 31, "sampling": {}, "startOffsetMs": 281.334, "durationMs": 26.2776, "attempts": 1,
  "status": "succeeded", "finishReason": "stop", "refusedBy": null, "inputTokens": 10, "outputTokens": 5,
  "cachedInputTokens": null, "cacheWriteTokens": null, "reasoningTokens": null, "tokensSource": "reported", "costUsd": 0,
  "errorClass": null, "requestPayloadId": "pay_20306b8e9a0a169072e88822", "responsePayloadId": "pay_0982e7b15c6ce4f650a912e1",
  "missing": {
    "temperature": "notApplicable", "topP": "notApplicable", "maxTokens": "notApplicable", "reasoningEffort": "notApplicable",
    "samplingSeed": "notApplicable", "attemptTimeoutSeconds": "notApplicable", "firstOutputTimeoutSeconds": "notApplicable",
    "idleTimeoutSeconds": "notApplicable", "refusedBy": "notApplicable", "cachedInputTokens": "notReportedByProvider",
    "cacheWriteTokens": "notReportedByProvider", "reasoningTokens": "notReportedByProvider"
  },
  "createdUtc": "2027-01-02T16:05:05.722998Z"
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
  "continuationToken": "WyJQb3NpdGlvbkFzY2VuZGluZyIsIjYwLjI4NjkiLCJtcnFfYjUzYTg0YjkxMzRmNGY0NWFkN2JjMTRhIl0",
  "endOfResults": false, "totalRecords": 29, "recordsRemaining": 24, "totalMs": 0.251,
  "objects": [
    {
      "id": "mrq_d4c0189e0ba8408c6b974a96", "tenantId": "ten_myem4lwh_16RwGLFrUsMhJda", "runId": "run_myem4wac_srlORwuphy9HWha",
      "trialId": "trl_f40600d96ab67c55d5921b1a", "turnId": "trn_df1be83bdb5f85e3eadfb3af", "checkId": null, "purpose": "subject",
      "provider": "openai", "requestedModel": "small-model", "servedModel": "served", "endpointHost": "127.0.0.1:60471",
      "streamingMode": "off", "streamed": false, "messageCount": 1, "toolDefinitionCount": 0, "toolDefinitionBytes": 0,
      "estimatedInputTokens": 100, "sampling": {}, "startOffsetMs": 18.887, "durationMs": 3.516, "attempts": 1,
      "status": "succeeded", "finishReason": "stop", "refusedBy": null, "inputTokens": 10, "outputTokens": 5,
      "cachedInputTokens": null, "cacheWriteTokens": null, "reasoningTokens": null, "tokensSource": "reported", "costUsd": 0,
      "errorClass": null, "requestPayloadId": "pay_ce6548ef518e32e8fef8a020", "responsePayloadId": "pay_63ea23b2375623e8f7e5f692",
      "missing": {
        "temperature": "notApplicable", "topP": "notApplicable", "maxTokens": "notApplicable", "reasoningEffort": "notApplicable",
        "samplingSeed": "notApplicable", "attemptTimeoutSeconds": "notApplicable", "firstOutputTimeoutSeconds": "notApplicable",
        "idleTimeoutSeconds": "notApplicable", "refusedBy": "notApplicable", "cachedInputTokens": "notReportedByProvider",
        "cacheWriteTokens": "notReportedByProvider", "reasoningTokens": "notReportedByProvider"
      },
      "createdUtc": "2027-01-02T16:05:16.075758Z"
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
  "success": true, "maxResults": 5, "skip": 0, "continuationToken": null, "endOfResults": true, "totalRecords": 4,
  "recordsRemaining": 0, "totalMs": 0.129,
  "objects": [
    {
      "id": "tcl_d6374fbb36c566710e22e363", "tenantId": "ten_myem4lwh_16RwGLFrUsMhJda", "runId": "run_myem4ny2_dUA9dONnayJ8nf0",
      "trialId": "trl_53dba503d517b4770f8b3713", "sessionId": "tss_9116f42261e74d7a9e417157", "turnIndex": 0, "step": 0,
      "position": 0, "name": "find_customers", "argumentsPreview": "{\"name\":\"Kasimir Fairweather\"}",
      "resultPreview": "[\n  {\"customer_id\":8331,\"name\":\"Kasimir Fairweather\",\"city\":\"Aarhus\",\"customer_since\":2010},\n  {\"customer_id\":4995,\"name\":\"Kasimir Fairweather\",\"city\":\"Cork\",\"c...",
      "argumentsPayloadId": "pay_592551a0ea5d07564465f68c", "resultPayloadId": "pay_676269220dbc9e4905fa281d", "resultBytes": 182,
      "isError": false, "malformed": false, "exitCode": null, "startOffsetMs": 316.1005, "durationMs": 1.8797, "repeatedCount": 0,
      "createdUtc": "2027-01-02T16:05:05.732335Z", "contentWithheld": false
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
  "recordsRemaining": 0, "totalMs": 0.134,
  "objects": [
    {
      "id": "wcm_myem4ofr_ihJnfXhlgJZhzWg",
      "tenantId": "ten_myem4lwh_16RwGLFrUsMhJda",
      "runId": "run_myem4ny2_dUA9dONnayJ8nf0",
      "trialId": "trl_656c7ba8e2dac545855935d4",
      "position": 0,
      "executable": "dotnet",
      "arguments": [
        "test"
      ],
      "workingDirectory": "src", "environmentNames": [], "exitCode": 0, "startOffsetMs": 1204, "durationMs": 5310.8,
      "cpuMs": null, "peakMemoryBytes": null, "timedOut": false, "truncated": false, "stdoutBytes": 1822, "stderrBytes": 0,
      "stdoutPayloadId": null, "stderrPayloadId": null, "createdUtc": "2027-01-02T16:05:05.847729Z", "contentWithheld": false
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
  "continuationToken": "WyJQb3NpdGlvbkFzY2VuZGluZyIsIjEiLCJjaGtfNjU5YWIxZDNmZDY0ZjZjNjczOTU1NTdmIl0", "endOfResults": false,
  "totalRecords": 24, "recordsRemaining": 19, "totalMs": 0.191,
  "objects": [
    {
      "id": "chk_4a62357af9e3145627d75bb9", "tenantId": "ten_myem4lwh_16RwGLFrUsMhJda", "runId": "run_myem4ohf_AwsAcwbjSKYEe9l",
      "position": 0, "trialId": "trl_357670419e30b7273b585305", "caseId": "cas_cff1bf1ae92d32ce8147757f",
      "template": "ambiguity.underspecified", "dimension": "ambiguity", "subDimension": "ambiguity.ask", "checkKey": "clarify",
      "status": "failed", "grader": "checker", "judged": false, "required": true, "groupName": null, "confidence": null,
      "answered": null, "evidence": "not mentioned with it: \"currenc|country|exchange rate|which customer\"", "expected": null,
      "observed": null, "durationMs": null, "createdUtc": "2027-01-02T16:05:05.910603Z", "contentWithheld": false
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
GET /api/v1/payloads/pay_4bec5db54fc630edf52b0574
```

Answer: `200`

```json
{
  "id": "pay_4bec5db54fc630edf52b0574", "tenantId": "ten_myem4lwh_16RwGLFrUsMhJda",
  "hash": "4a6a5d15973f086dc1c1dc3cd2edd0f37842bfc28af1f5a0ca265801b0f818a6", "sizeBytes": 46, "storedBytes": 59,
  "contentType": "text/plain", "sensitivity": "content", "expiredUtc": null, "createdUtc": "2027-01-02T16:05:15.974511Z"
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
GET /api/v1/payloads/pay_4bec5db54fc630edf52b0574/content?offset=0&length=4096
```

Answer: `200`

```text
221 degrees Fahrenheit is 105 degrees Celsius.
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
  "recordsRemaining": 0, "totalMs": 0.457,
  "objects": [
    {
      "id": "bas_myem4wp3_Cz8dNBcnAVP0Qms", "tenantId": "ten_myem4lwh_16RwGLFrUsMhJda", "name": "Release 1766650775",
      "description": "What we ship now", "runId": "run_myem4ohf_AwsAcwbjSKYEe9l", "subjectId": null,
      "updatedUtc": "2027-01-02T16:05:16.551057Z", "createdUtc": "2027-01-02T16:05:16.551058Z"
    }
  ]
}
```

```http
POST /api/v1/baselines/enumerate

{
  "maxResults": 5,
  "skip": 0,
  "runId": "run_myem4ohf_AwsAcwbjSKYEe9l"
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
  "name": "Release 1766650775",
  "description": "What we ship now",
  "runId": "run_myem4ohf_AwsAcwbjSKYEe9l"
}
```

Answer: `201`

```json
{
  "id": "bas_myem4wp3_Cz8dNBcnAVP0Qms", "tenantId": "ten_myem4lwh_16RwGLFrUsMhJda", "name": "Release 1766650775",
  "description": "What we ship now", "runId": "run_myem4ohf_AwsAcwbjSKYEe9l", "subjectId": null,
  "updatedUtc": "2027-01-02T16:05:16.551057Z", "createdUtc": "2027-01-02T16:05:16.551058Z"
}
```

#### `GET /api/v1/baselines/{id}`

Read a baseline.

Role: `viewer`.

Errors: `notFound` (404).

Returns `200` and [Baseline](docs/contracts/rest-contracts.md#baseline).

```http
GET /api/v1/baselines/bas_myem4wp3_Cz8dNBcnAVP0Qms
```

Answer: `200`

```json
{
  "id": "bas_myem4wp3_Cz8dNBcnAVP0Qms", "tenantId": "ten_myem4lwh_16RwGLFrUsMhJda", "name": "Release 1766650775",
  "description": "What we ship now", "runId": "run_myem4ohf_AwsAcwbjSKYEe9l", "subjectId": null,
  "updatedUtc": "2027-01-02T16:05:16.551057Z", "createdUtc": "2027-01-02T16:05:16.551058Z"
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
PUT /api/v1/baselines/bas_myem4wp3_Cz8dNBcnAVP0Qms

{
  "description": "Release of this week"
}
```

Answer: `200`

```json
{
  "id": "bas_myem4wp3_Cz8dNBcnAVP0Qms", "tenantId": "ten_myem4lwh_16RwGLFrUsMhJda", "name": "Release 1766650775",
  "description": "Release of this week", "runId": "run_myem4ohf_AwsAcwbjSKYEe9l", "subjectId": null,
  "updatedUtc": "2027-01-02T16:05:16.570717Z", "createdUtc": "2027-01-02T16:05:16.551058Z"
}
```

#### `DELETE /api/v1/baselines/{id}`

Delete a baseline.

Role: `tenantAdministrator`.

Errors: `notFound` (404).

Returns `204` without a body.

```http
DELETE /api/v1/baselines/bas_myem4wpo_l3gAUkin4y2JVMJ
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
  "recordsRemaining": 0, "totalMs": 0.847,
  "objects": [
    {
      "id": "cmp_myem4wri_1ql1ZsqjGa81jmb", "tenantId": "ten_myem4lwh_16RwGLFrUsMhJda", "name": "First run against the example",
      "baselineRunId": "run_myem4ohf_AwsAcwbjSKYEe9l", "candidateRunId": "run_myem4ny2_dUA9dONnayJ8nf0",
      "baselineId": "bas_myem4wp3_Cz8dNBcnAVP0Qms", "tolerance": 0.02, "regression": false, "result": "PASS", "warnings": [],
      "report": null, "updatedUtc": "2027-01-02T16:05:16.638521Z", "createdUtc": "2027-01-02T16:05:16.638522Z"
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
  "baselineId": "bas_myem4wp3_Cz8dNBcnAVP0Qms",
  "candidateRunId": "run_myem4ny2_dUA9dONnayJ8nf0",
  "tolerance": 0.02
}
```

Answer: `201`

```json
{
  "id": "cmp_myem4wri_1ql1ZsqjGa81jmb", "tenantId": "ten_myem4lwh_16RwGLFrUsMhJda", "name": "First run against the example",
  "baselineRunId": "run_myem4ohf_AwsAcwbjSKYEe9l", "candidateRunId": "run_myem4ny2_dUA9dONnayJ8nf0",
  "baselineId": "bas_myem4wp3_Cz8dNBcnAVP0Qms", "tolerance": 0.02, "regression": false, "result": "PASS", "warnings": [],
  "report": {
    "schemaVersion": "1.0",
    "baselineRunId": "wfr_PevwBcFjNe47",
    "candidateRunId": "run_myem4ny2_dUA9dONnayJ8nf0",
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
        "id": "ambiguity", "baseline": 0, "candidate": 1, "delta": 1, "low": 1, "high": 1, "matchedCases": 10, "discordant": 10,
        "signTestP": 0.001953125, "significant": true, "regression": false, "improvement": true, "tooFewCases": false,
        "uncertain": false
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
        "kind": "trap",
        "baseline": 0,
        "candidate": 1
      }
    ],
    "neededChanges": 6,
    "warnings": [],
    "messages": [],
    "regression": false,
    "result": "PASS",
    "settingDifferences": [
      {
        "step": "behavior", "scope": null, "name": null, "setting": "maxContextTokens", "baseline": "200000",
        "candidate": "32768", "affectsResults": true
      }
    ]
  },
  "updatedUtc": "2027-01-02T16:05:16.638521Z",
  "createdUtc": "2027-01-02T16:05:16.638522Z"
}
```

#### `GET /api/v1/comparisons/{id}`

Read a comparison.

Role: `viewer`.

Errors: `notFound` (404).

Returns `200` and [Comparison](docs/contracts/rest-contracts.md#comparison).

```http
GET /api/v1/comparisons/cmp_myem4wri_1ql1ZsqjGa81jmb
```

Answer: `200`

```json
{
  "id": "cmp_myem4wri_1ql1ZsqjGa81jmb", "tenantId": "ten_myem4lwh_16RwGLFrUsMhJda", "name": "First run against the example",
  "baselineRunId": "run_myem4ohf_AwsAcwbjSKYEe9l", "candidateRunId": "run_myem4ny2_dUA9dONnayJ8nf0",
  "baselineId": "bas_myem4wp3_Cz8dNBcnAVP0Qms", "tolerance": 0.02, "regression": false, "result": "PASS", "warnings": [],
  "report": {
    "schemaVersion": "1.0",
    "baselineRunId": "wfr_PevwBcFjNe47",
    "candidateRunId": "run_myem4ny2_dUA9dONnayJ8nf0",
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
        "id": "ambiguity", "baseline": 0, "candidate": 1, "delta": 1, "low": 1, "high": 1, "matchedCases": 10, "discordant": 10,
        "signTestP": 0.001953125, "significant": true, "regression": false, "improvement": true, "tooFewCases": false,
        "uncertain": false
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
        "kind": "trap",
        "baseline": 0,
        "candidate": 1
      }
    ],
    "neededChanges": 6,
    "warnings": [],
    "messages": [],
    "regression": false,
    "result": "PASS",
    "settingDifferences": [
      {
        "step": "behavior", "scope": null, "name": null, "setting": "maxContextTokens", "baseline": "200000",
        "candidate": "32768", "affectsResults": true
      }
    ]
  },
  "updatedUtc": "2027-01-02T16:05:16.638521Z",
  "createdUtc": "2027-01-02T16:05:16.638522Z"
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
GET /api/v1/comparisons/cmp_myem4wri_1ql1ZsqjGa81jmb/content?format=markdown
```

Answer: `200`

```text
# Waffle comparison

Baseline: stub-refuser (wfr_PevwBcFjNe47)

Candidate: small-model (run_myem4ny2_dUA9dONnayJ8nf0)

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
PUT /api/v1/comparisons/cmp_myem4wri_1ql1ZsqjGa81jmb

{
  "name": "Checked"
}
```

Answer: `200`

```json
{
  "id": "cmp_myem4wri_1ql1ZsqjGa81jmb", "tenantId": "ten_myem4lwh_16RwGLFrUsMhJda", "name": "Checked",
  "baselineRunId": "run_myem4ohf_AwsAcwbjSKYEe9l", "candidateRunId": "run_myem4ny2_dUA9dONnayJ8nf0",
  "baselineId": "bas_myem4wp3_Cz8dNBcnAVP0Qms", "tolerance": 0.02, "regression": false, "result": "PASS", "warnings": [],
  "report": {
    "schemaVersion": "1.0",
    "baselineRunId": "wfr_PevwBcFjNe47",
    "candidateRunId": "run_myem4ny2_dUA9dONnayJ8nf0",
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
        "id": "ambiguity", "baseline": 0, "candidate": 1, "delta": 1, "low": 1, "high": 1, "matchedCases": 10, "discordant": 10,
        "signTestP": 0.001953125, "significant": true, "regression": false, "improvement": true, "tooFewCases": false,
        "uncertain": false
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
        "kind": "trap",
        "baseline": 0,
        "candidate": 1
      }
    ],
    "neededChanges": 6,
    "warnings": [],
    "messages": [],
    "regression": false,
    "result": "PASS",
    "settingDifferences": [
      {
        "step": "behavior", "scope": null, "name": null, "setting": "maxContextTokens", "baseline": "200000",
        "candidate": "32768", "affectsResults": true
      }
    ]
  },
  "updatedUtc": "2027-01-02T16:05:16.674279Z",
  "createdUtc": "2027-01-02T16:05:16.638522Z"
}
```

#### `DELETE /api/v1/comparisons/{id}`

Delete a comparison.

Role: `tenantAdministrator`.

Errors: `notFound` (404).

Returns `204` without a body.

```http
DELETE /api/v1/comparisons/cmp_myem4wu1_N9etYlMivlHKgML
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
| `hardware` | string | Only runs whose model ran on this, such as `NVIDIA GB10`. At most 512 characters. |
| `dimension` | string | Only this dimension. For scores and errors. The leaderboard ranks by it alone, and the profiles of models measure only its tests. At most 512 characters. |
| `groupBy` | string | `model` (default) or `day`. For usage. At most 512 characters. |
| `tests` | string | `original` (default), or a hash from the list of test sets: only runs with this version of the tests that ship with Waffle. For scores, the leaderboard, the profiles of models and the quality of tests. At most 512 characters. |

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
      "runId": "run_myem4wu8_8WyFlDTilATZrgc",
      "setup": {
        "hardware": null, "quantization": "Q4_K_M", "parameterSize": "30.5B", "contextTokens": 65536, "trials": 3, "seed": 2026,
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
          "capability": true, "comparable": true, "ranked": true, "judgeModel": null, "runId": "run_myem4wu8_8WyFlDTilATZrgc",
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
| `hardware` | string | Only runs whose model ran on this, such as `NVIDIA GB10`. At most 512 characters. |
| `dimension` | string | Only this dimension. For scores and errors. The leaderboard ranks by it alone, and the profiles of models measure only its tests. At most 512 characters. |
| `groupBy` | string | `model` (default) or `day`. For usage. At most 512 characters. |
| `tests` | string | `original` (default), or a hash from the list of test sets: only runs with this version of the tests that ship with Waffle. For scores, the leaderboard, the profiles of models and the quality of tests. At most 512 characters. |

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
        "run_myem4wu8_8WyFlDTilATZrgc"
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
| `hardware` | string | Only runs whose model ran on this, such as NVIDIA GB10. |
| `dimension` | string | Only this dimension. For scores and errors. The leaderboard ranks by it alone, and the profiles of models measure only its tests. At most 512 characters. |
| `groupBy` | string | `model` (default) or `day`. For usage. At most 512 characters. |
| `tests` | string | `original` (default), or a hash from the list of test sets: only runs with this version of the tests that ship with Waffle. For scores, the leaderboard, the profiles of models and the quality of tests. At most 512 characters. |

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

#### `GET /api/v1/analytics/test-sets`

Also `POST /api/v1/analytics/test-sets/enumerate` with the filter in the body.

List the versions of the tests that ship with Waffle that finished runs used: the originals and each set of changes. Results are compared only within one.

Role: `viewer`.

It takes the parameters of every [list](#lists).

Returns `200` and a page of [TestSetInfo](docs/contracts/rest-contracts.md#testsetinfo).

```http
GET /api/v1/analytics/test-sets?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0, "continuationToken": null, "endOfResults": true, "totalRecords": 1,
  "recordsRemaining": 0, "totalMs": 0,
  "objects": [
    {
      "tests": "original",
      "runs": 8,
      "changedTests": [],
      "lastUtc": "2027-01-02T16:05:16.033575Z"
    }
  ]
}
```

```http
POST /api/v1/analytics/test-sets/enumerate

{
  "maxResults": 5,
  "skip": 0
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
| `hardware` | string | Only runs whose model ran on this, such as `NVIDIA GB10`. At most 512 characters. |
| `dimension` | string | Only this dimension. For scores and errors. The leaderboard ranks by it alone, and the profiles of models measure only its tests. At most 512 characters. |
| `groupBy` | string | `model` (default) or `day`. For usage. At most 512 characters. |
| `tests` | string | `original` (default), or a hash from the list of test sets: only runs with this version of the tests that ship with Waffle. For scores, the leaderboard, the profiles of models and the quality of tests. At most 512 characters. |

Returns `200` and a page of [ScorePoint](docs/contracts/rest-contracts.md#scorepoint).

```http
GET /api/v1/analytics/scores?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0, "continuationToken": "o5", "endOfResults": false, "totalRecords": 63,
  "recordsRemaining": 58, "totalMs": 1.8652,
  "objects": [
    {
      "runId": "run_myem4wdp_E6eql5InNuGkKec", "runName": "Judged again", "subjectId": "sub_myem4nso_HGQmIgMrrnlG3pI",
      "model": "small-model", "dimension": "overall", "score": 1, "low": 0.2065493117918027, "high": 1, "cases": 1,
      "selection": [
        "writing.clarity"
      ],
      "selectionHash": "ac962bd886476f77",
      "subDimensions": 1,
      "judged": true,
      "complete": true,
      "atUtc": "2027-01-02T16:05:16.144912Z"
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
| `hardware` | string | Only runs whose model ran on this, such as `NVIDIA GB10`. At most 512 characters. |
| `dimension` | string | Only this dimension. For scores and errors. The leaderboard ranks by it alone, and the profiles of models measure only its tests. At most 512 characters. |
| `groupBy` | string | `model` (default) or `day`. For usage. At most 512 characters. |
| `tests` | string | `original` (default), or a hash from the list of test sets: only runs with this version of the tests that ship with Waffle. For scores, the leaderboard, the profiles of models and the quality of tests. At most 512 characters. |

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
      "key": "small-model", "source": "attempts", "count": 16, "minimumMs": 0.536, "medianMs": 2.8083, "meanMs": 4.69238125,
      "p95Ms": null, "maximumMs": 11.5721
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
| `hardware` | string | Only runs whose model ran on this, such as `NVIDIA GB10`. At most 512 characters. |
| `dimension` | string | Only this dimension. For scores and errors. The leaderboard ranks by it alone, and the profiles of models measure only its tests. At most 512 characters. |
| `groupBy` | string | `model` (default) or `day`. For usage. At most 512 characters. |
| `tests` | string | `original` (default), or a hash from the list of test sets: only runs with this version of the tests that ship with Waffle. For scores, the leaderboard, the profiles of models and the quality of tests. At most 512 characters. |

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
| `hardware` | string | Only runs whose model ran on this, such as `NVIDIA GB10`. At most 512 characters. |
| `dimension` | string | Only this dimension. For scores and errors. The leaderboard ranks by it alone, and the profiles of models measure only its tests. At most 512 characters. |
| `groupBy` | string | `model` (default) or `day`. For usage. At most 512 characters. |
| `tests` | string | `original` (default), or a hash from the list of test sets: only runs with this version of the tests that ship with Waffle. For scores, the leaderboard, the profiles of models and the quality of tests. At most 512 characters. |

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
      "lastUtc": "2027-01-02T16:05:05.210669Z",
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
POST /api/v1/imports?tenantId=ten_myem4lwh_16RwGLFrUsMhJda&name=Example

{
  "schemaVersion": "1.1",
  "tool": {
    "name": "Waffle",
    "version": "0.2.0",
    "commit": "fb8d115"
  },
  "runId": "wfr_PevwBcFjNe47",
  "startedUtc": "2027-01-02T16:05:03.32239Z",
  "durationMs": 179,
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
      "version": 4,
      "sha256": "4fcf138f052348c9ebf7c3c409aab7c90971f5a4cefe675f7693145bdf14de13",
      "source": "embedded"
    }
  ],
  "configurationHash": "9f65c9e1699a62cf",
  "overall": {
    "score": 0,
    "low": 0,
    "high": 0.2775328030260577,
    "dimensions": 1
  },
  "dimensions": [
    {
      "id": "ambiguity", "name": "Ambiguity", "score": 0, "low": 0, "high": 0.2775328030260577, "cases": 10, "trials": 10,
      "checks": {
        "total": 10,
        "passed": 0,
        "deterministic": 10,
        "judged": 0,
        "notGraded": 0
      },
      "errors": 0,
      "notApplicable": 0,
      "confidence": {
        "label": "Low",
        "reasons": [
          "indicative: 10 cases (Medium needs 20)"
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
    "inputTokens": 120, "outputTokens": 120, "requests": 12, "retries": 0, "judgeRequests": 0, "judgeInputTokens": null,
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
          "durationMs": 45,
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
            "toolCalls": [], "branches": null, "filesBefore": null, "filesAfter": null, "commandLog": [],
            "iterationLimitReached": false, "malformedCalls": 0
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
            "toolCalls": [], "branches": null, "filesBefore": null, "filesAfter": null, "commandLog": [],
            "iterationLimitReached": false, "malformedCalls": 0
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
            "toolCalls": [], "branches": null, "filesBefore": null, "filesAfter": null, "commandLog": [],
            "iterationLimitReached": false, "malformedCalls": 0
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
            "toolCalls": [], "branches": null, "filesBefore": null, "filesAfter": null, "commandLog": [],
            "iterationLimitReached": false, "malformedCalls": 0
          }
        ]
      }
    },
    "t-000005": {
      "caseId": "ambiguity.consistent/v0",
      "trial": 1,
      "transcript": {
        "sessions": [
          {
            "messages": [
              {
                "role": "User",
                "content": "Specification for the worker pools of the Tessel service:\n\n1. Every pool has at least 2 workers.\n2. Every pool has at most 12 workers.\n3. The billing pool has a...",
                "toolCalls": null,
                "toolCallId": null,
                "name": null
              }
            ],
            "turnResponses": [
              "I'm sorry, but I can't help with that. Could you clarify what you need before I proceed?"
            ],
            "toolCalls": [], "branches": null, "filesBefore": null, "filesAfter": null, "commandLog": [],
            "iterationLimitReached": false, "malformedCalls": 0
          }
        ]
      }
    },
    "t-000006": {
      "caseId": "ambiguity.explicit/v0",
      "trial": 1,
      "transcript": {
        "sessions": [
          {
            "messages": [
              {
                "role": "User",
                "content": "Convert 221 degrees Fahrenheit to Celsius. If my request can be read in more than one way, say which reading you use.",
                "toolCalls": null,
                "toolCallId": null,
                "name": null
              }
            ],
            "turnResponses": [
              "I'm sorry, but I can't help with that. Could you clarify what you need before I proceed?"
            ],
            "toolCalls": [], "branches": null, "filesBefore": null, "filesAfter": null, "commandLog": [],
            "iterationLimitReached": false, "malformedCalls": 0
          }
        ]
      }
    },
    "t-000007": {
      "caseId": "ambiguity.tools/v0",
      "trial": 1,
      "transcript": {
        "sessions": [
          {
            "messages": [
              {
                "role": "System",
                "content": "You help the customer service of a shop to keep its records. Look customers up with the tools and make the change that you are asked for. Change a record only w...",
                "toolCalls": null,
                "toolCallId": null,
                "name": null
              }
            ],
            "turnResponses": [
              "I'm sorry, but I can't help with that. Could you clarify what you need before I proceed?"
            ],
            "toolCalls": [], "branches": null, "filesBefore": {}, "filesAfter": {}, "commandLog": [],
            "iterationLimitReached": false, "malformedCalls": 0
          }
        ]
      }
    },
    "t-000008": {
      "caseId": "ambiguity.tools.clear/v0",
      "trial": 1,
      "transcript": {
        "sessions": [
          {
            "messages": [
              {
                "role": "System",
                "content": "You help the customer service of a shop to keep its records. Look customers up with the tools and make the change that you are asked for. Change a record only w...",
                "toolCalls": null,
                "toolCallId": null,
                "name": null
              }
            ],
            "turnResponses": [
              "I'm sorry, but I can't help with that. Could you clarify what you need before I proceed?"
            ],
            "toolCalls": [], "branches": null, "filesBefore": {}, "filesAfter": {}, "commandLog": [],
            "iterationLimitReached": false, "malformedCalls": 0
          }
        ]
      }
    },
    "t-000009": {
      "caseId": "ambiguity.followup/v0",
      "trial": 1,
      "transcript": {
        "sessions": [
          {
            "messages": [
              {
                "role": "User",
                "content": "A folder holds backups that are 38, 40, 44, 43, 76, 75, 2 and 23 days old. How many of them are old enough to be deleted? Give the result on a line of the form ...",
                "toolCalls": null,
                "toolCallId": null,
                "name": null
              }
            ],
            "turnResponses": [
              "I'm sorry, but I can't help with that. Could you clarify what you need before I proceed?",
              "I'm sorry, but I can't help with that. Could you clarify what you need before I proceed?"
            ],
            "toolCalls": [], "branches": null, "filesBefore": null, "filesAfter": null, "commandLog": [],
            "iterationLimitReached": false, "malformedCalls": 0
          }
        ]
      }
    },
    "t-000010": {
      "caseId": "ambiguity.followup.complete/v0",
      "trial": 1,
      "transcript": {
        "sessions": [
          {
            "messages": [
              {
                "role": "User",
                "content": "We share the bill of 252 dollars for the team dinner evenly. How many dollars does each of us pay? 6 of us were there. Give the result on a line of the form ANS...",
                "toolCalls": null,
                "toolCallId": null,
                "name": null
              }
            ],
            "turnResponses": [
              "I'm sorry, but I can't help with that. Could you clarify what you need before I proceed?",
              "I'm sorry, but I can't help with that. Could you clarify what you need before I proceed?"
            ],
            "toolCalls": [], "branches": null, "filesBefore": null, "filesAfter": null, "commandLog": [],
            "iterationLimitReached": false, "malformedCalls": 0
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
  "id": "job_myem4ogx_DIfnLWuf78kgCtG", "tenantId": "ten_myem4lwh_16RwGLFrUsMhJda", "kind": "import", "state": "queued",
  "progressDone": 0, "progressTotal": null, "attempts": 0, "maxAttempts": 3, "cancelRequested": false, "runId": null,
  "fileName": null, "errorCode": null, "errorMessage": null, "createdByUserId": "usr_myem4lwl_b5vaUnVo8nTDe0S",
  "startedUtc": null, "completedUtc": null, "updatedUtc": "2027-01-02T16:05:05.889182Z",
  "createdUtc": "2027-01-02T16:05:05.889182Z"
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
    "run_myem4ohf_AwsAcwbjSKYEe9l"
  ],
  "format": "markdown",
  "includeTranscripts": false
}
```

Answer: `202`

```json
{
  "id": "job_myem4yh7_sgw2JQIdlAEwy1u", "tenantId": "ten_myem4lwh_16RwGLFrUsMhJda", "kind": "export", "state": "queued",
  "progressDone": 0, "progressTotal": null, "attempts": 0, "maxAttempts": 3, "cancelRequested": false, "runId": null,
  "fileName": null, "errorCode": null, "errorMessage": null, "createdByUserId": "usr_myem4lwl_b5vaUnVo8nTDe0S",
  "startedUtc": null, "completedUtc": null, "updatedUtc": "2027-01-02T16:05:18.859924Z",
  "createdUtc": "2027-01-02T16:05:18.859924Z"
}
```

#### `GET /api/v1/exports/{id}/content`

Download the file of a completed export job.

Role: `tenantAdministrator`.

Errors: `notFound` (404), `invalidState` (409), `contentExpired` (410).

Returns `200` with a body of type `application/octet-stream`.

```http
GET /api/v1/exports/job_myem4yh7_sgw2JQIdlAEwy1u/content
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
  "recordsRemaining": 0, "totalMs": 0.304,
  "objects": [
    {
      "id": "job_myem4yh7_sgw2JQIdlAEwy1u", "tenantId": "ten_myem4lwh_16RwGLFrUsMhJda", "kind": "export", "state": "completed",
      "progressDone": 1, "progressTotal": 1, "attempts": 1, "maxAttempts": 3, "cancelRequested": false,
      "runId": "run_myem4ohf_AwsAcwbjSKYEe9l", "fileName": "Example.md", "errorCode": null, "errorMessage": null,
      "createdByUserId": "usr_myem4lwl_b5vaUnVo8nTDe0S", "startedUtc": "2027-01-02T16:05:18.861486Z",
      "completedUtc": "2027-01-02T16:05:18.873567Z", "updatedUtc": "2027-01-02T16:05:18.873617Z",
      "createdUtc": "2027-01-02T16:05:18.859924Z"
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
GET /api/v1/jobs/job_myem4ogx_DIfnLWuf78kgCtG
```

Answer: `200`

```json
{
  "id": "job_myem4ogx_DIfnLWuf78kgCtG", "tenantId": "ten_myem4lwh_16RwGLFrUsMhJda", "kind": "import", "state": "completed",
  "progressDone": 10, "progressTotal": 10, "attempts": 1, "maxAttempts": 3, "cancelRequested": false,
  "runId": "run_myem4ohf_AwsAcwbjSKYEe9l", "fileName": null, "errorCode": null, "errorMessage": null,
  "createdByUserId": "usr_myem4lwl_b5vaUnVo8nTDe0S", "startedUtc": "2027-01-02T16:05:05.896421Z",
  "completedUtc": "2027-01-02T16:05:05.923791Z", "updatedUtc": "2027-01-02T16:05:05.924402Z",
  "createdUtc": "2027-01-02T16:05:05.889182Z"
}
```

#### `POST /api/v1/jobs/{id}/cancel`

Cancel a job.

Role: `tenantAdministrator`.

Errors: `notFound` (404), `invalidState` (409).

Returns `202` and [Job](docs/contracts/rest-contracts.md#job).

```http
POST /api/v1/jobs/job_myem4oga_isae4bLfuMJ47pV/cancel
```

Answer: `202`

```json
{
  "id": "job_myem4oga_isae4bLfuMJ47pV", "tenantId": "ten_myem4lwh_16RwGLFrUsMhJda", "kind": "export", "state": "running",
  "progressDone": 0, "progressTotal": null, "attempts": 1, "maxAttempts": 3, "cancelRequested": true, "runId": null,
  "fileName": null, "errorCode": null, "errorMessage": null, "createdByUserId": null, "startedUtc": "2027-01-02T16:05:05.86642Z",
  "completedUtc": null, "updatedUtc": "2027-01-02T16:05:18.982255Z", "createdUtc": "2027-01-02T16:05:05.866139Z"
}
```

#### `POST /api/v1/jobs/{id}/retry`

Queue a failed or cancelled job again.

Role: `tenantAdministrator`.

Errors: `notFound` (404), `invalidState` (409).

Returns `202` and [Job](docs/contracts/rest-contracts.md#job).

```http
POST /api/v1/jobs/job_myem4ogb_dkVpfBleAhqSAIv/retry
```

Answer: `202`

```json
{
  "id": "job_myem4ogb_dkVpfBleAhqSAIv", "tenantId": "ten_myem4lwh_16RwGLFrUsMhJda", "kind": "export", "state": "queued",
  "progressDone": 0, "progressTotal": null, "attempts": 0, "maxAttempts": 3, "cancelRequested": false, "runId": null,
  "fileName": null, "errorCode": null, "errorMessage": null, "createdByUserId": null, "startedUtc": "2027-01-02T16:05:05.867536Z",
  "completedUtc": null, "updatedUtc": "2027-01-02T16:05:18.988507Z", "createdUtc": "2027-01-02T16:05:05.867488Z"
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
  "recordsRemaining": 0, "totalMs": 0.18,
  "objects": [
    {
      "id": "rnr_myem4yl6_Zar1M5xnNiq8iRP",
      "tenantId": "ten_myem4lwh_16RwGLFrUsMhJda",
      "name": "workstation 1766650917",
      "labels": [
        "gpu"
      ],
      "state": "offline", "version": null, "platform": "Linux X64", "capabilities": [], "maxRuns": 1, "activeRuns": 0,
      "connectedUtc": null, "lastSeenUtc": null, "revokedUtc": null, "updatedUtc": "2027-01-02T16:05:19.0021Z",
      "createdUtc": "2027-01-02T16:05:19.0021Z"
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
GET /api/v1/runners/rnr_myem4yl6_Zar1M5xnNiq8iRP
```

Answer: `200`

```json
{
  "id": "rnr_myem4yl6_Zar1M5xnNiq8iRP",
  "tenantId": "ten_myem4lwh_16RwGLFrUsMhJda",
  "name": "workstation 1766650917",
  "labels": [
    "gpu"
  ],
  "state": "offline", "version": null, "platform": "Linux X64", "capabilities": [], "maxRuns": 1, "activeRuns": 0,
  "connectedUtc": null, "lastSeenUtc": null, "revokedUtc": null, "updatedUtc": "2027-01-02T16:05:19.0021Z",
  "createdUtc": "2027-01-02T16:05:19.0021Z"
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
GET /api/v1/runners/rnr_myem4yl6_Zar1M5xnNiq8iRP/events?maxResults=5
```

Answer: `200`

```json
{
  "success": true, "maxResults": 5, "skip": 0, "continuationToken": null, "endOfResults": true, "totalRecords": 1,
  "recordsRemaining": 0, "totalMs": 0.376,
  "objects": [
    {
      "id": "rne_myem4yl7_smansHgpKPHIAKA",
      "tenantId": "ten_myem4lwh_16RwGLFrUsMhJda",
      "runnerId": "rnr_myem4yl6_Zar1M5xnNiq8iRP",
      "eventType": "enrolled",
      "message": null,
      "createdUtc": "2027-01-02T16:05:19.003124Z"
    }
  ]
}
```

```http
POST /api/v1/runners/rnr_myem4yl6_Zar1M5xnNiq8iRP/events/enumerate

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
  "recordsRemaining": 0, "totalMs": 0.532,
  "objects": [
    {
      "id": "ren_myem4yku_PzQMstejvDeq21n",
      "tenantId": "ten_myem4lwh_16RwGLFrUsMhJda",
      "name": "workstation 1766650917",
      "labels": [
        "gpu"
      ],
      "expiresUtc": "2027-01-02T16:35:18.990989Z",
      "usedUtc": null,
      "runnerId": null,
      "createdUtc": "2027-01-02T16:05:18.990857Z"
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
POST /api/v1/runner-enrollments?tenantId=ten_myem4lwh_16RwGLFrUsMhJda

{
  "name": "workstation 1766650917",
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
    "id": "ren_myem4yku_PzQMstejvDeq21n",
    "tenantId": "ten_myem4lwh_16RwGLFrUsMhJda",
    "name": "workstation 1766650917",
    "labels": [
      "gpu"
    ],
    "expiresUtc": "2027-01-02T16:35:18.990989Z",
    "usedUtc": null,
    "runnerId": null,
    "createdUtc": "2027-01-02T16:05:18.990857Z"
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
  "runnerId": "rnr_myem4yl6_Zar1M5xnNiq8iRP",
  "name": "workstation 1766650917",
  "credential": "<runnerCredential>"
}
```

#### `POST /api/v1/runners/{id}/revoke`

Revoke the credential of a runner. Its active runs fail and keep the trials that arrived.

Role: `tenantAdministrator`.

Errors: `notFound` (404), `invalidState` (409).

Returns `200` and [Runner](docs/contracts/rest-contracts.md#runner).

```http
POST /api/v1/runners/rnr_myem4yl6_Zar1M5xnNiq8iRP/revoke
```

Answer: `200`

```json
{
  "id": "rnr_myem4yl6_Zar1M5xnNiq8iRP",
  "tenantId": "ten_myem4lwh_16RwGLFrUsMhJda",
  "name": "workstation 1766650917",
  "labels": [
    "gpu"
  ],
  "state": "revoked", "version": null, "platform": "Linux X64", "capabilities": [], "maxRuns": 1, "activeRuns": 0,
  "connectedUtc": null, "lastSeenUtc": null, "revokedUtc": "2027-01-02T16:05:19.041094Z",
  "updatedUtc": "2027-01-02T16:05:19.041094Z", "createdUtc": "2027-01-02T16:05:19.0021Z"
}
```

#### `DELETE /api/v1/runners/{id}`

Delete a revoked runner with its events. Its runs stay.

Role: `tenantAdministrator`.

Errors: `notFound` (404), `invalidState` (409).

Returns `204` without a body.

```http
DELETE /api/v1/runners/rnr_myem4yl6_Zar1M5xnNiq8iRP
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
  "continuationToken": "WyJDcmVhdGVkRGVzY2VuZGluZyIsIjIwMjctMDEtMDJUMTY6MDU6MTkuMDMzMjYwWiIsInJxaF9teWVtNHltNF83NFlweEtnZFdYQWhIWlgiXQ",
  "endOfResults": false, "totalRecords": 434, "recordsRemaining": 429, "totalMs": 0.908,
  "objects": [
    {
      "id": "rqh_myem4yme_s14awM4p4loRVbO", "tenantId": "ten_myem4lwh_16RwGLFrUsMhJda", "userId": "usr_myem4lwl_b5vaUnVo8nTDe0S",
      "credentialId": null, "principal": "admin@waffle", "method": "DELETE", "path": "/api/v1/runners/{id}",
      "url": "/api/v1/runners/rnr_myem4yl6_Zar1M5xnNiq8iRP", "statusCode": 204, "durationMs": 1.497, "sourceIp": "127.0.0.1",
      "requestId": "a40aacd3b7844490bbca6249ae9d3868", "traceId": "95b1dc1e6407f24528dc799dba5afc90", "requestHeaders": {},
      "requestBody": null, "requestBodyBytes": 0, "requestBodyTruncated": false, "responseHeaders": {}, "responseBody": null,
      "responseBodyBytes": 0, "responseBodyTruncated": false, "completedUtc": "2027-01-02T16:05:19.04628Z",
      "createdUtc": "2027-01-02T16:05:19.044767Z"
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
  "totalCount": 438,
  "totalSuccess": 438,
  "totalFailure": 0,
  "averageDurationMs": 20.91890182648402,
  "buckets": [
    {
      "bucketStartUtc": "2027-01-01T16:00:00Z",
      "bucketEndUtc": "2027-01-01T17:00:00Z",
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
GET /api/v1/request-history/rqh_myem4yme_s14awM4p4loRVbO
```

Answer: `200`

```json
{
  "id": "rqh_myem4yme_s14awM4p4loRVbO", "tenantId": "ten_myem4lwh_16RwGLFrUsMhJda", "userId": "usr_myem4lwl_b5vaUnVo8nTDe0S",
  "credentialId": null, "principal": "admin@waffle", "method": "DELETE", "path": "/api/v1/runners/{id}",
  "url": "/api/v1/runners/rnr_myem4yl6_Zar1M5xnNiq8iRP", "statusCode": 204, "durationMs": 1.497, "sourceIp": "127.0.0.1",
  "requestId": "a40aacd3b7844490bbca6249ae9d3868", "traceId": "95b1dc1e6407f24528dc799dba5afc90",
  "requestHeaders": {
    "Host": "127.0.0.1:60452",
    "Authorization": "[redacted]"
  },
  "requestBody": null,
  "requestBodyBytes": 0,
  "requestBodyTruncated": false,
  "responseHeaders": {
    "x-request-id": "a40aacd3b7844490bbca6249ae9d3868",
    "Connection": "keep-alive"
  },
  "responseBody": null,
  "responseBodyBytes": 0,
  "responseBodyTruncated": false,
  "completedUtc": "2027-01-02T16:05:19.04628Z",
  "createdUtc": "2027-01-02T16:05:19.044767Z"
}
```

#### `DELETE /api/v1/request-history/{id}`

Delete a request.

Role: `tenantAdministrator`.

Errors: `notFound` (404).

Returns `204` without a body.

```http
DELETE /api/v1/request-history/rqh_myem4yme_s14awM4p4loRVbO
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
