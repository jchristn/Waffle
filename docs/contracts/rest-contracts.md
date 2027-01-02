# REST and event contracts

The interface of `Waffle.Server`. The dashboard, the Postman collection and the MCP tools build on it. The server also has an MCP endpoint at `/mcp`, which is not a REST route: `POST` carries JSON-RPC messages, `DELETE` ends a session, and `GET` answers 405, because the server opens no stream of its own. `MCP_API.md` describes it. `REST_API.md` shows every route with examples and takes its descriptions from this file. A test compares this file with the routes, roles, types and fields of the running server, so a change to one without the other fails the build.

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

`GET /api/v1/runners/connect` is the runner link. [RUNNER_PROTOCOL.md](../RUNNER_PROTOCOL.md) defines its messages.

The trace of a runner run, such as its phases, trials, requests and attempts, is stored while the run is running. Its report and the results of its tasks (`/tasks`) follow when the run ends. The trials of a pack's tasks are in `/trials` with a `caseKey` that starts with `pack:`, during the run and after it, so that their timeline, requests and commands can be opened. They are not among the cases of the report: scores, `trialCount`, usage and analytics do not count them. `/tasks` has their results, and `trialId` names the trial. When the runner starts an attempt over, the rows of the attempt that was given up go away. A run that a runner took continues on that runner: when the runner is away for 60 minutes, the run is `waitingForRunner` until it comes back. Continuing a run that had ended goes on from its finished trials, which the runner keeps for up to 30 days. Another runner never takes it over. When the runner no longer has them, `resume` of the run says so before, the run starts over, and what it used until then stays counted. A run whose runner was revoked or deleted cannot be continued.

The `errorCode` of a run that a runner refused or could not finish is a code of the runner protocol, such as `endpointNotAllowed`, and `errorMessage` has the command that would allow the work.

Redeeming an enrollment token needs no sign-in, so attempts are limited to `security.loginMaxPerMinute` in a minute from one address, whether they succeed or not. They are counted apart from sign-ins. The address is the one of the connection, or the one that a proxy in `rest.trustedProxies` reports. Attempts with an unusable token are in the audit log as `runnerEnrollFailed`, and refused ones as `runnerEnrollLimited`, without the token.

## Routes

Every list also has a `POST .../enumerate` form that takes the filter as its JSON body and returns the same page. It has the same role and errors, so the tables show only the `GET` form.

### System

| Method | Path | Role | Request | Status and response | Errors | Description |
|---|---|---|---|---|---|---|
| GET | `/health` | anonymous |  | 200 `HealthResponse` |  | Whether the process runs. Never touches the database. |
| GET | `/ready` | anonymous |  | 200 `HealthResponse` |  | Whether the server can take work. Answers 503 with the same body when it cannot. |
| GET | `/metrics` | anonymous |  | 200 `text/plain` |  | Metrics in Prometheus format. Keep it on an internal network. |
| GET | `/openapi.json` | anonymous |  | 200 `application/json` |  | This interface in OpenAPI format. |
| GET | `/api/v1/server/info` | viewer |  | 200 `ServerInfo` |  | About the server. |
| GET | `/api/v1/settings` | systemAdministrator |  | 200 `SettingsResponse` |  | Every setting with its limits. Secrets are masked. |
| PUT | `/api/v1/settings` | systemAdministrator | `SettingsUpdateRequest` | 200 `SettingsResponse` | `validationFailed`, `settingOverridden` | Change settings. Either every value is saved or none. |
| POST | `/api/v1/server/restart` | systemAdministrator |  | 202 `HealthResponse` |  | Stop the process with exit code 75 so that its supervisor starts it again. |

### Sessions

| Method | Path | Role | Request | Status and response | Errors | Description |
|---|---|---|---|---|---|---|
| GET | `/api/v1/auth/options` | anonymous |  | 200 `SignInOptions` |  | What a sign-in page may show: whether the address and password of a new server still work. |
| POST | `/api/v1/auth/login` | anonymous | `LoginRequest` | 200 `LoginResponse` | `validationFailed`, `invalidCredentials`, `tenantRequired`, `tooManyAttempts` | Sign in. A wrong password and an unknown address give the same answer. |
| POST | `/api/v1/auth/logout` | viewer |  | 204 | `validationFailed` | End the current session. A credential has no session and gets `validationFailed`. |
| GET | `/api/v1/auth/me` | viewer |  | 200 `IdentityResponse` |  | The caller. |
| POST | `/api/v1/auth/password` | viewer | `PasswordChangeRequest` | 204 | `validationFailed`, `invalidCredentials`, `tooManyAttempts` | Change the password of the caller and end their other sessions. Needs a session. |

### Identity

| Method | Path | Role | Request | Status and response | Errors | Description |
|---|---|---|---|---|---|---|
| GET | `/api/v1/tenants` | systemAdministrator | query `TenantFilter` | 200 `EnumerationResult<Tenant>` |  | List tenants. |
| POST | `/api/v1/tenants` | systemAdministrator | `TenantRequest` | 201 `Tenant` | `validationFailed`, `conflict` | Create a tenant. |
| GET | `/api/v1/tenants/{id}` | systemAdministrator |  | 200 `Tenant` | `notFound` | Read a tenant. |
| PUT | `/api/v1/tenants/{id}` | systemAdministrator | `TenantRequest` | 200 `Tenant` | `validationFailed`, `notFound`, `conflict` | Change a tenant. Absent and null fields keep their value; an empty string clears optional text. |
| DELETE | `/api/v1/tenants/{id}` | systemAdministrator |  | 204 | `notFound`, `protected`, `conflict` | Delete a tenant. |
| GET | `/api/v1/users` | tenantAdministrator | query `UserFilter` | 200 `EnumerationResult<User>` |  | List users. |
| POST | `/api/v1/users` | tenantAdministrator | `UserRequest` | 201 `User` | `validationFailed`, `conflict`, `roleTooHigh` | Create a user. |
| GET | `/api/v1/users/{id}` | tenantAdministrator |  | 200 `User` | `notFound` | Read a user. |
| PUT | `/api/v1/users/{id}` | tenantAdministrator | `UserRequest` | 200 `User` | `validationFailed`, `notFound`, `conflict`, `roleTooHigh`, `protected` | Change a user. Absent and null fields keep their value; an empty string clears optional text. |
| DELETE | `/api/v1/users/{id}` | tenantAdministrator |  | 204 | `notFound`, `protected`, `conflict` | Delete a user. |
| GET | `/api/v1/credentials` | tenantAdministrator | query `CredentialFilter` | 200 `EnumerationResult<Credential>` |  | List credentials. |
| POST | `/api/v1/credentials` | tenantAdministrator | `CredentialRequest` | 201 `CredentialCreatedResponse` | `validationFailed`, `conflict`, `roleTooHigh` | Create a credential. |
| GET | `/api/v1/credentials/{id}` | tenantAdministrator |  | 200 `Credential` | `notFound` | Read a credential. |
| PUT | `/api/v1/credentials/{id}` | tenantAdministrator | `CredentialRequest` | 200 `Credential` | `validationFailed`, `notFound`, `conflict`, `roleTooHigh` | Change a credential. Absent and null fields keep their value; an empty string clears optional text. |
| DELETE | `/api/v1/credentials/{id}` | tenantAdministrator |  | 204 | `notFound` | Delete a credential. |
| GET | `/api/v1/audit-events` | tenantAdministrator | query `AuditEventFilter` | 200 `EnumerationResult<AuditEvent>` |  | List audit events. |
| GET | `/api/v1/audit-events/{id}` | tenantAdministrator |  | 200 `AuditEvent` | `notFound` | Read an audit event. |

### Subjects

| Method | Path | Role | Request | Status and response | Errors | Description |
|---|---|---|---|---|---|---|
| GET | `/api/v1/subjects` | viewer | query `SubjectFilter` | 200 `EnumerationResult<Subject>` |  | List subjects. |
| POST | `/api/v1/subjects` | tenantAdministrator | `SubjectRequest` | 201 `Subject` | `validationFailed`, `conflict`, `endpointBlocked` | Create a subject. |
| POST | `/api/v1/subjects/models` | tenantAdministrator | `SubjectModelsRequest` | 200 `EnumerationResult<ModelInfo>` | `validationFailed`, `subjectInvalid`, `endpointBlocked`, `endpointFailed` | Models of an endpoint that no subject is saved for yet, at most 1,000. Nothing is stored. |
| GET | `/api/v1/subjects/{id}` | viewer |  | 200 `Subject` | `notFound` | Read a subject. |
| PUT | `/api/v1/subjects/{id}` | tenantAdministrator | `SubjectRequest` | 200 `Subject` | `validationFailed`, `notFound`, `conflict`, `endpointBlocked` | Change a subject. Absent and null fields keep their value; an empty string clears optional text. |
| DELETE | `/api/v1/subjects/{id}` | tenantAdministrator |  | 204 | `notFound`, `inUse` | Delete a subject. |
| POST | `/api/v1/subjects/{id}/test` | tenantAdministrator |  | 200 `SubjectTestResponse` | `notFound` | Ask the subject to introduce itself and to call a tool, and measure its answer. A subject that does not answer still gives 200 with `succeeded: false`. |
| GET | `/api/v1/subjects/{id}/models` | tenantAdministrator | query `EnumerationQuery` | 200 `EnumerationResult<ModelInfo>` | `notFound`, `subjectInvalid`, `endpointBlocked`, `endpointFailed` | Models the endpoint offers. |
| GET | `/api/v1/judges` | viewer | query `JudgeFilter` | 200 `EnumerationResult<Judge>` |  | List judges. |
| POST | `/api/v1/judges` | tenantAdministrator | `JudgeRequestBody` | 201 `Judge` | `validationFailed`, `conflict` | Create a judge. |
| GET | `/api/v1/judges/{id}` | viewer |  | 200 `Judge` | `notFound` | Read a judge. |
| PUT | `/api/v1/judges/{id}` | tenantAdministrator | `JudgeRequestBody` | 200 `Judge` | `validationFailed`, `notFound`, `conflict` | Change a judge. Absent and null fields keep their value; an empty string clears optional text. |
| DELETE | `/api/v1/judges/{id}` | tenantAdministrator |  | 204 | `notFound` | Delete a judge. |
| GET | `/api/v1/secrets` | tenantAdministrator | query `SecretFilter` | 200 `EnumerationResult<Secret>` |  | List secrets. |
| POST | `/api/v1/secrets` | tenantAdministrator | `SecretRequest` | 201 `Secret` | `validationFailed`, `conflict` | Create a secret. |
| GET | `/api/v1/secrets/{id}` | tenantAdministrator |  | 200 `Secret` | `notFound` | Read a secret. |
| PUT | `/api/v1/secrets/{id}` | tenantAdministrator | `SecretRequest` | 200 `Secret` | `validationFailed`, `notFound`, `conflict` | Change a secret. Absent and null fields keep their value; an empty string clears optional text. |
| DELETE | `/api/v1/secrets/{id}` | tenantAdministrator |  | 204 | `notFound`, `inUse` | Delete a secret. |

### Catalog

| Method | Path | Role | Request | Status and response | Errors | Description |
|---|---|---|---|---|---|---|
| GET | `/api/v1/dimensions` | viewer | query `EnumerationQuery` | 200 `EnumerationResult<DimensionInfo>` |  | List dimensions. |
| GET | `/api/v1/templates` | viewer | query `TemplateFilter` | 200 `EnumerationResult<TemplateInfo>` | `notFound` | List case templates of the built-in suites, of the own suites, of both, or of one stored suite. |
| POST | `/api/v1/templates/{id}/preview` | viewer | `TemplatePreviewRequest` | 200 `TemplatePreviewResponse` | `notFound`, `validationFailed` | Generate sample cases. |
| POST | `/api/v1/templates/{id}/copy` | viewer | `TestCopyRequest` | 200 `TestCopyResponse` | `notFound`, `validationFailed` | Turn cases of a template into a written test. A test of your own that is written already is copied whole, with its parameters. Stores nothing. |
| POST | `/api/v1/tests/check` | viewer | `TestCheckRequest` | 200 `TestCheckResponse` | `notFound`, `validationFailed` | Try a test: its problems, whether the correct answer passes, examples, and the result of a reply. Stores nothing and calls no model. |
| POST | `/api/v1/tests/patterns` | viewer | `TestPatternRequest` | 200 `TestPatternResponse` | `validationFailed` | Explain regular expressions by texts that fit them, and try them on a sample. Stores nothing. |
| GET | `/api/v1/graders` | viewer | query `EnumerationQuery` | 200 `EnumerationResult<GraderInfo>` |  | List graders. |
| GET | `/api/v1/telemetry/catalog` | viewer | query `TelemetryFieldFilter` | 200 `EnumerationResult<TelemetryField>` |  | List recorded fields. |
| GET | `/api/v1/suites` | viewer | query `SuiteFilter` | 200 `EnumerationResult<Suite>` |  | List suites. |
| POST | `/api/v1/suites` | tenantAdministrator | `SuiteRequest` | 201 `Suite` | `validationFailed`, `conflict`, `uploadInvalid` | Create a suite. |
| GET | `/api/v1/suites/{id}` | viewer |  | 200 `Suite` | `notFound` | Read a suite. |
| PUT | `/api/v1/suites/{id}` | tenantAdministrator | `SuiteRequest` | 200 `Suite` | `validationFailed`, `notFound`, `conflict`, `uploadInvalid`, `builtIn` | Change a suite. Absent and null fields keep their value; an empty string clears optional text. |
| DELETE | `/api/v1/suites/{id}` | tenantAdministrator |  | 204 | `notFound`, `builtIn` | Delete a suite. |
| POST | `/api/v1/suites/upload` | tenantAdministrator | `application/zip` | 201 `Suite` | `validationFailed`, `uploadInvalid`, `conflict` | Create a suite from a zip file in the request body. Query: `name`, `description`. |
| POST | `/api/v1/suites/validate` | viewer | `SuiteRequest` | 200 `ValidationResponse` | `uploadInvalid` | Validate files without storing them. |
| POST | `/api/v1/suites/{id}/validate` | viewer |  | 200 `ValidationResponse` | `notFound` | Validate a stored suite. |
| GET | `/api/v1/suites/{id}/files` | viewer | query `SuiteFileFilter` | 200 `EnumerationResult<SuiteFile>` | `notFound` | List files. |
| GET | `/api/v1/suites/{id}/files/{fileId}` | viewer |  | 200 `SuiteFile` | `notFound` | Read a file. Includes `content`. |
| POST | `/api/v1/suites/{id}/tests` | tenantAdministrator | `TestRequest` | 201 `TestDetail` | `validationFailed`, `notFound`, `conflict`, `builtIn` | Add a written test to a suite. The server makes its id from the name and the dimension. |
| GET | `/api/v1/suites/{id}/tests/{testId}` | viewer |  | 200 `TestDetail` | `notFound` | Read a test. |
| PUT | `/api/v1/suites/{id}/tests/{testId}` | tenantAdministrator | `TestRequest` | 200 `TestDetail` | `validationFailed`, `notFound`, `conflict`, `invalidState`, `builtIn` | Change a written test. The definition replaces the stored one, and only its place in its file changes. |
| DELETE | `/api/v1/suites/{id}/tests/{testId}` | tenantAdministrator |  | 204 | `validationFailed`, `notFound`, `conflict`, `builtIn` | Delete a test. Query: `suiteHash`, the hash of the suite as you read it, required. The last test of a file takes the file with it. |
| GET | `/api/v1/suites/{id}/tests/{testId}/cases` | viewer | query `TestCaseFilter` | 200 `EnumerationResult<TestCaseInfo>` | `notFound` | List every case of a test: those it makes in a run with default settings, those that were changed and those that were written. |
| POST | `/api/v1/suites/{id}/tests/{testId}/cases` | tenantAdministrator | `TestCaseRequest` | 201 `TestCasesResponse` | `validationFailed`, `notFound`, `conflict`, `invalidState` | Add cases to a test, or write out generated ones so that they can be changed. Works for tests that ship with Waffle too: the change belongs to the tenant. |
| POST | `/api/v1/suites/{id}/tests/{testId}/cases/bulk` | tenantAdministrator | `TestCaseBulkRequest` | 200 `TestCasesResponse` | `validationFailed`, `notFound`, `conflict`, `invalidState` | Turn several cases of a test on or off, delete, restore or duplicate them. All or nothing. |
| GET | `/api/v1/suites/{id}/tests/{testId}/cases/{key}` | viewer |  | 200 `TestCaseDetail` | `validationFailed`, `notFound` | Read a case as a definition that can be changed, whatever its origin. Query: `seed`, the seed of a generated case, default 1. |
| PUT | `/api/v1/suites/{id}/tests/{testId}/cases/{key}` | tenantAdministrator | `TestCaseUpdateRequest` | 200 `TestCaseDetail` | `validationFailed`, `notFound`, `conflict`, `invalidState` | Change a case. A generated case becomes a written one that takes its place. |
| DELETE | `/api/v1/suites/{id}/tests/{testId}/cases/{key}` | tenantAdministrator |  | 200 `TestCasesResponse` | `validationFailed`, `notFound`, `conflict`, `invalidState` | Remove a case. Query: `testHash`, the hash of the test as you read it, required; `restore`, true to bring back the generated case that a changed one took the place of. |
| PUT | `/api/v1/suites/{id}/tests/{testId}/changes` | tenantAdministrator | `TestChangeRequest` | 200 `TestDetail` | `validationFailed`, `notFound`, `conflict`, `invalidState` | Change a test as a whole: whether runs use it, whether only its written cases run, its description and the numbers of its generator. Works for tests that ship with Waffle too: the change belongs to the tenant. |
| DELETE | `/api/v1/suites/{id}/tests/{testId}/changes` | tenantAdministrator |  | 200 `TestBulkResponse` | `validationFailed`, `notFound`, `conflict`, `invalidState` | Restore the original of a test that ships with Waffle. Query: `testHash`, the hash of the test as you read it, required. |
| GET | `/api/v1/tests/changes` | viewer | query `EnumerationQuery` | 200 `EnumerationResult<TestChange>` |  | List the tests that ship with Waffle and that the tenant changed. |
| GET | `/api/v1/tests/changes/summary` | viewer |  | 200 `TestChangesSummary` |  | Count the tests that ship with Waffle and that the tenant changed or turned off. |
| DELETE | `/api/v1/tests/changes` | tenantAdministrator |  | 200 `TestBulkResponse` | `validationFailed`, `conflict` | Restore the originals of all tests that ship with Waffle. Query: `changesHash`, the hash of all changes from the summary, required. |
| POST | `/api/v1/tests/bulk` | tenantAdministrator | `TestBulkRequest` | 200 `TestBulkResponse` | `validationFailed`, `notFound`, `conflict`, `builtIn` | Turn several tests on or off, delete, restore, copy or move them, or undo that. All or nothing. |
| GET | `/api/v1/packs` | viewer | query `PackFilter` | 200 `EnumerationResult<Pack>` |  | List packs. |
| POST | `/api/v1/packs` | tenantAdministrator | `PackRequest` | 201 `Pack` | `validationFailed`, `conflict`, `uploadInvalid` | Create a pack. An empty list of files makes a pack to fill in: it has starting files and no task. |
| GET | `/api/v1/packs/{id}` | viewer |  | 200 `Pack` | `notFound` | Read a pack. |
| PUT | `/api/v1/packs/{id}` | tenantAdministrator | `PackRequest` | 200 `Pack` | `validationFailed`, `notFound`, `conflict`, `uploadInvalid`, `builtIn` | Change a pack. Absent and null fields keep their value; an empty string clears optional text. |
| DELETE | `/api/v1/packs/{id}` | tenantAdministrator |  | 204 | `notFound`, `builtIn` | Delete a pack. |
| POST | `/api/v1/packs/upload` | tenantAdministrator | `application/zip` | 201 `Pack` | `validationFailed`, `uploadInvalid`, `conflict` | Create a pack from a zip file in the request body. Query: `name`, `description`. |
| POST | `/api/v1/packs/validate` | viewer | `PackRequest` | 200 `ValidationResponse` | `uploadInvalid` | Validate files without storing them. |
| POST | `/api/v1/packs/{id}/validate` | viewer |  | 200 `ValidationResponse` | `notFound` | Validate a stored pack. |
| GET | `/api/v1/packs/{id}/files` | viewer | query `PackFileFilter` | 200 `EnumerationResult<PackFile>` | `notFound` | List files. |
| GET | `/api/v1/packs/{id}/files/{fileId}` | viewer |  | 200 `application/octet-stream` | `notFound` | Read a file. |
| GET | `/api/v1/packs/{id}/detail` | viewer |  | 200 `PackDetail` | `notFound` | Read a pack for people: its values, its tasks, its files, the commands a runner starts for it, and who approved it. |
| PUT | `/api/v1/packs/{id}/detail` | tenantAdministrator | `PackChangeRequest` | 200 `PackDetail` | `validationFailed`, `uploadInvalid`, `notFound`, `conflict`, `invalidState`, `builtIn` | Change the values, the order of the tasks and the files of a pack. Only what changes is written. The pack gets another hash, so runners have to approve it again. |
| POST | `/api/v1/packs/check` | viewer | `PackCheckRequest` | 200 `PackCheckResponse` | `notFound`, `validationFailed`, `invalidState` | Try a pack or a task: its problems and warnings, and how an answer compares with the expected findings. Stores nothing and starts no command. |
| POST | `/api/v1/packs/{id}/copy` | tenantAdministrator | `PackCopyRequest` | 201 `Pack` | `validationFailed`, `notFound`, `conflict` | Copy a pack, also one that ships with Waffle, byte for byte. |
| GET | `/api/v1/packs/{id}/archive` | viewer |  | 200 `application/zip` | `notFound` | Download a pack as a zip file, for the computer of a runner. |
| POST | `/api/v1/packs/{id}/tasks` | tenantAdministrator | `PackTaskRequest` | 201 `PackTaskDetail` | `validationFailed`, `uploadInvalid`, `notFound`, `conflict`, `invalidState`, `builtIn` | Add a task to a pack. Without an id the server makes one from the title. |
| GET | `/api/v1/packs/{id}/tasks/{taskId}` | viewer |  | 200 `PackTaskDetail` | `notFound` | Read a task of a pack. |
| PUT | `/api/v1/packs/{id}/tasks/{taskId}` | tenantAdministrator | `PackTaskRequest` | 200 `PackTaskDetail` | `validationFailed`, `uploadInvalid`, `notFound`, `conflict`, `invalidState`, `builtIn` | Change a task and its files. The task replaces the stored one, and nothing else in the document changes but the version. |
| DELETE | `/api/v1/packs/{id}/tasks/{taskId}` | tenantAdministrator |  | 204 | `validationFailed`, `notFound`, `conflict`, `invalidState`, `builtIn` | Delete a task. Query: `packHash`, the hash of the pack as you read it, required; `deleteFiles`, true to delete the files that only this task uses. |
| POST | `/api/v1/packs/{id}/tasks/{taskId}/copy` | tenantAdministrator | `PackTaskCopyRequest` | 201 `PackTaskDetail` | `validationFailed`, `notFound`, `conflict`, `invalidState`, `builtIn` | Copy a task to the end of the same pack, with files of its own. |
| GET | `/api/v1/profiles` | viewer | query `ProfileFilter` | 200 `EnumerationResult<Profile>` |  | List profiles. |
| POST | `/api/v1/profiles` | tenantAdministrator | `ProfileRequest` | 201 `Profile` | `validationFailed`, `conflict`, `profileInvalid` | Create a profile. |
| GET | `/api/v1/profiles/{id}` | viewer |  | 200 `Profile` | `notFound` | Read a profile. |
| PUT | `/api/v1/profiles/{id}` | tenantAdministrator | `ProfileRequest` | 200 `Profile` | `validationFailed`, `notFound`, `conflict`, `profileInvalid`, `builtIn` | Change a profile. Absent and null fields keep their value; an empty string clears optional text. |
| DELETE | `/api/v1/profiles/{id}` | tenantAdministrator |  | 204 | `notFound`, `builtIn` | Delete a profile. |
| POST | `/api/v1/profiles/validate` | viewer | `ProfileRequest` | 200 `ValidationResponse` |  | Validate a document without storing it. |
| POST | `/api/v1/profiles/resolve` | viewer | `ProfileResolveRequest` | 200 `ProfileResolveResponse` | `notFound`, `profileInvalid` | Resolve every setting with its origin. |

### Runs

| Method | Path | Role | Request | Status and response | Errors | Description |
|---|---|---|---|---|---|---|
| POST | `/api/v1/runs/plan` | tenantAdministrator | `RunRequest` | 200 `RunPlanResponse` | `validationFailed`, `notFound`, `profileInvalid`, `selectionInvalid` | Plan a run without starting it. Sends nothing to the model. |
| GET | `/api/v1/runs` | viewer | query `RunFilter` | 200 `EnumerationResult<Run>` |  | List runs. |
| POST | `/api/v1/runs` | tenantAdministrator | `RunRequest` | 201 `Run` | `validationFailed`, `notFound`, `profileInvalid`, `selectionInvalid`, `idempotencyMismatch`, `noExecutor` | Create a run and queue it. Answers 200 with the first run when an idempotency key repeats. |
| GET | `/api/v1/runs/{id}` | viewer |  | 200 `Run` | `notFound` | Read a run. |
| GET | `/api/v1/runs/{id}/request` | viewer |  | 200 `RunRequest` | `notFound`, `invalidState` | The request that starts the same run again, to change it first. Records it names can be gone by now. |
| PATCH | `/api/v1/runs/{id}` | tenantAdministrator | `RunUpdateRequest` | 200 `Run` | `notFound`, `validationFailed` | Change the name, hardware or labels. |
| DELETE | `/api/v1/runs/{id}` | tenantAdministrator |  | 204 | `notFound`, `invalidState`, `pinned`, `inUse` | Delete a run with its results, content and comparisons. The run must have ended, must not be pinned and must not be the run of a baseline. |
| POST | `/api/v1/runs/{id}/pause` | tenantAdministrator |  | 202 `Run` | `notFound`, `invalidState` | Finish active trials and start no new ones. |
| POST | `/api/v1/runs/{id}/resume` | tenantAdministrator |  | 202 `Run` | `notFound`, `invalidState`, `noExecutor` | Continue a paused, failed, incomplete or cancelled run from its journal. |
| POST | `/api/v1/runs/{id}/cancel` | tenantAdministrator |  | 202 `Run` | `notFound`, `invalidState` | Stop a run. |
| POST | `/api/v1/runs/{id}/clone` | tenantAdministrator | `RunCloneRequest` | 201 `Run` | `notFound`, `invalidState`, `noExecutor` | Create a run with the same request. Imported runs cannot be cloned. When a record of the request was deleted since, the field error `deleted` names it. |
| POST | `/api/v1/runs/{id}/replay` | tenantAdministrator | `RunReplayRequest` | 201 `Run` | `notFound`, `invalidState`, `noExecutor` | Create a run that repeats judging over stored transcripts. |
| POST | `/api/v1/runs/{id}/pin` | tenantAdministrator |  | 200 `Run` | `notFound` | Keep the content of a run past retention. |
| DELETE | `/api/v1/runs/{id}/pin` | tenantAdministrator |  | 200 `Run` | `notFound` | Let retention delete the content of a run again. |
| GET | `/api/v1/publishing/status` | viewer |  | 200 `PublishingStatusResponse` |  | Whether publishing to waffletest.com is configured, plus its sign-up link. |
| POST | `/api/v1/runs/{id}/publish` | tenantAdministrator | `PublishRunToSaaSRequest` | 200 `PublishRunToSaaSResponse` | `notFound`, `validationFailed` | Publish a completed run (without raw transcripts) to waffletest.com. |

### Results

| Method | Path | Role | Request | Status and response | Errors | Description |
|---|---|---|---|---|---|---|
| GET | `/api/v1/runs/{id}/report` | viewer |  | 200 `application/json` | `notFound`, `contentExpired` | The Waffle report. Callers who may not read content get it without transcripts and evidence. |
| GET | `/api/v1/runs/{id}/settings` | viewer | query `RunSettingFilter` | 200 `EnumerationResult<RunSetting>` | `notFound` | List resolved settings. |
| GET | `/api/v1/runs/{id}/phases` | viewer | query `RunPhaseFilter` | 200 `EnumerationResult<RunPhase>` | `notFound` | List phases. |
| GET | `/api/v1/runs/{id}/events` | viewer | query `RunEventFilter` | 200 `EnumerationResult<RunEvent>` | `notFound` | List events. |
| GET | `/api/v1/runs/{id}/dimensions` | viewer | query `RunDimensionFilter` | 200 `EnumerationResult<RunDimension>` | `notFound` | List dimension results. |
| GET | `/api/v1/runs/{id}/subdimensions` | viewer | query `RunSubDimensionFilter` | 200 `EnumerationResult<RunSubDimension>` | `notFound` | List sub-dimension results. |
| GET | `/api/v1/runs/{id}/cases` | viewer | query `RunCaseFilter` | 200 `EnumerationResult<RunCase>` | `notFound` | List cases. |
| GET | `/api/v1/runs/{id}/trials` | viewer | query `TrialFilter` | 200 `EnumerationResult<Trial>` | `notFound` | List trials. |
| GET | `/api/v1/runs/{id}/checks` | viewer | query `CheckFilter` | 200 `EnumerationResult<Check>` | `notFound` | List checks. |
| GET | `/api/v1/runs/{id}/performance` | viewer | query `PerformanceSummaryFilter` | 200 `EnumerationResult<PerformanceSummary>` | `notFound` | List performance statistics. |
| GET | `/api/v1/runs/{id}/performance/overview` | viewer |  | 200 `RunPerformance` | `notFound` | What the performance step found out: whether it is complete, its usage, suggested timeouts, context and cache. |
| GET | `/api/v1/runs/{id}/performance/samples` | viewer | query `PerformanceSampleFilter` | 200 `EnumerationResult<PerformanceSample>` | `notFound` | List performance samples. |
| GET | `/api/v1/runs/{id}/tasks` | viewer | query `TaskResultFilter` | 200 `EnumerationResult<TaskResult>` | `notFound` | List pack task results. |
| GET | `/api/v1/runs/{id}/usage` | viewer |  | 200 `RunUsage` | `notFound` | Tokens and cost by dimension, template and purpose. |
| GET | `/api/v1/cases/{id}` | viewer |  | 200 `RunCase` | `notFound` | Read a case. |

### Trace

| Method | Path | Role | Request | Status and response | Errors | Description |
|---|---|---|---|---|---|---|
| GET | `/api/v1/runs/{id}/requests` | viewer | query `ModelRequestFilter` | 200 `EnumerationResult<ModelRequest>` | `notFound` | List model requests. |
| GET | `/api/v1/runs/{id}/attempts` | viewer | query `RequestAttemptFilter` | 200 `EnumerationResult<RequestAttempt>` | `notFound` | List request attempts. |
| GET | `/api/v1/runs/{id}/tool-calls` | viewer | query `ToolCallRecordFilter` | 200 `EnumerationResult<ToolCallRecord>` | `notFound` | List tool calls. |
| GET | `/api/v1/runs/{id}/commands` | viewer | query `WorkspaceCommandFilter` | 200 `EnumerationResult<WorkspaceCommand>` | `notFound` | List workspace commands. |
| GET | `/api/v1/runs/{id}/file-changes` | viewer | query `FileChangeFilter` | 200 `EnumerationResult<FileChange>` | `notFound` | List file changes. |
| GET | `/api/v1/runs/{id}/judge-votes` | viewer | query `JudgeVoteFilter` | 200 `EnumerationResult<JudgeVote>` | `notFound` | List judge votes. |
| GET | `/api/v1/runs/{id}/sessions` | viewer | query `TrialSessionFilter` | 200 `EnumerationResult<TrialSession>` | `notFound` | List conversations. |
| GET | `/api/v1/runs/{id}/turns` | viewer | query `TurnFilter` | 200 `EnumerationResult<Turn>` | `notFound` | List turns. |
| GET | `/api/v1/runs/{id}/harness-events` | viewer | query `HarnessEventFilter` | 200 `EnumerationResult<HarnessEvent>` | `notFound` | List harness events. |
| GET | `/api/v1/trials/{id}` | viewer |  | 200 `Trial` | `notFound` | Read a trial. |
| GET | `/api/v1/trials/{id}/timeline` | viewer | query `EnumerationQuery` | 200 `EnumerationResult<TimelineItem>` | `notFound` | Everything recorded in a trial, in order of start. |
| GET | `/api/v1/requests/{id}` | viewer |  | 200 `ModelRequest` | `notFound` | Read a model request. |
| GET | `/api/v1/telemetry/requests` | viewer | query `ModelRequestFilter` | 200 `EnumerationResult<ModelRequest>` |  | Search model requests across runs. |
| GET | `/api/v1/telemetry/tool-calls` | viewer | query `ToolCallRecordFilter` | 200 `EnumerationResult<ToolCallRecord>` |  | Search tool calls across runs. |
| GET | `/api/v1/telemetry/commands` | viewer | query `WorkspaceCommandFilter` | 200 `EnumerationResult<WorkspaceCommand>` |  | Search workspace commands across runs. |
| GET | `/api/v1/telemetry/checks` | viewer | query `CheckFilter` | 200 `EnumerationResult<Check>` |  | Search checks across runs. |
| GET | `/api/v1/payloads/{id}` | viewer |  | 200 `Payload` | `notFound` | Read the size, hash and type of a payload. |
| GET | `/api/v1/payloads/{id}/content` | viewer |  | 200 `application/octet-stream` | `notFound`, `contentForbidden`, `contentExpired`, `validationFailed` | Read captured content as an attachment. Recorded in the audit log. Query: `offset`, `length` (default and maximum 1 MiB). `x-total-bytes` holds the full size. |

### Analysis

| Method | Path | Role | Request | Status and response | Errors | Description |
|---|---|---|---|---|---|---|
| GET | `/api/v1/baselines` | viewer | query `BaselineFilter` | 200 `EnumerationResult<Baseline>` |  | List baselines. |
| POST | `/api/v1/baselines` | tenantAdministrator | `BaselineRequest` | 201 `Baseline` | `validationFailed`, `conflict` | Create a baseline. |
| GET | `/api/v1/baselines/{id}` | viewer |  | 200 `Baseline` | `notFound` | Read a baseline. |
| PUT | `/api/v1/baselines/{id}` | tenantAdministrator | `BaselineRequest` | 200 `Baseline` | `validationFailed`, `notFound`, `conflict` | Change a baseline. Absent and null fields keep their value; an empty string clears optional text. |
| DELETE | `/api/v1/baselines/{id}` | tenantAdministrator |  | 204 | `notFound` | Delete a baseline. |
| GET | `/api/v1/comparisons` | viewer | query `ComparisonFilter` | 200 `EnumerationResult<Comparison>` |  | List comparisons. |
| POST | `/api/v1/comparisons` | tenantAdministrator | `ComparisonRequest` | 201 `Comparison` | `validationFailed`, `conflict`, `comparisonInvalid` | Create a comparison. |
| GET | `/api/v1/comparisons/{id}` | viewer |  | 200 `Comparison` | `notFound` | Read a comparison. |
| GET | `/api/v1/comparisons/{id}/content` | viewer |  | 200 `application/octet-stream` | `notFound`, `invalidState`, `validationFailed` | Download a comparison as a file. Query: `format`, `json` (default) or `markdown`. |
| PUT | `/api/v1/comparisons/{id}` | tenantAdministrator | `ComparisonRequest` | 200 `Comparison` | `validationFailed`, `notFound`, `conflict` | Change a comparison. Absent and null fields keep their value; an empty string clears optional text. |
| DELETE | `/api/v1/comparisons/{id}` | tenantAdministrator |  | 204 | `notFound` | Delete a comparison. |
| GET | `/api/v1/analytics/leaderboard` | viewer | query `AnalyticsFilter` | 200 `EnumerationResult<LeaderboardEntry>` |  | Models with a range of ranks: those that cannot be told apart share it. Runs that do not qualify are listed with their reasons and without a rank. |
| GET | `/api/v1/analytics/models` | viewer | query `AnalyticsFilter` | 200 `EnumerationResult<ModelProfile>` |  | Speed, use and behavior of the models on the leaderboard, in the tests their places come from. |
| GET | `/api/v1/analytics/test-quality` | viewer | query `TestQualityFilter` | 200 `EnumerationResult<TestQualityEntry>` | `validationFailed` | How hard each test is for the models, whether it tells good ones from weak ones, and which tests need a look. |
| GET | `/api/v1/analytics/test-sets` | viewer | query `EnumerationQuery` | 200 `EnumerationResult<TestSetInfo>` |  | List the versions of the tests that ship with Waffle that finished runs used: the originals and each set of changes. Results are compared only within one. |
| GET | `/api/v1/analytics/scores` | viewer | query `AnalyticsFilter` | 200 `EnumerationResult<ScorePoint>` |  | Scores of runs over time, newest first. |
| GET | `/api/v1/analytics/latency` | viewer | query `AnalyticsFilter` | 200 `EnumerationResult<LatencyGroup>` |  | Latency by model. |
| GET | `/api/v1/analytics/usage` | viewer | query `AnalyticsFilter` | 200 `EnumerationResult<UsageGroup>` |  | Tokens and cost by day or model. |
| GET | `/api/v1/analytics/errors` | viewer | query `AnalyticsFilter` | 200 `EnumerationResult<ErrorGroup>` |  | Errors by kind and model. |

### Transfer

| Method | Path | Role | Request | Status and response | Errors | Description |
|---|---|---|---|---|---|---|
| POST | `/api/v1/imports` | tenantAdministrator | `application/json` | 202 `Job` | `reportInvalid`, `tooLarge` | Queue the import of the report file in the request body, plain or gzip. Query: `name`. The job's `runId` names the new run, or the existing one when the same report was imported before. |
| POST | `/api/v1/exports` | tenantAdministrator | `ExportRequest` | 202 `Job` | `validationFailed`, `notFound`, `contentForbidden` | Queue an export. |
| GET | `/api/v1/exports/{id}/content` | tenantAdministrator |  | 200 `application/octet-stream` | `notFound`, `invalidState`, `contentExpired` | Download the file of a completed export job. |
| GET | `/api/v1/jobs` | viewer | query `JobFilter` | 200 `EnumerationResult<Job>` |  | List jobs. |
| GET | `/api/v1/jobs/{id}` | viewer |  | 200 `Job` | `notFound` | Read a job. |
| POST | `/api/v1/jobs/{id}/cancel` | tenantAdministrator |  | 202 `Job` | `notFound`, `invalidState` | Cancel a job. |
| POST | `/api/v1/jobs/{id}/retry` | tenantAdministrator |  | 202 `Job` | `notFound`, `invalidState` | Queue a failed or cancelled job again. |

### Runners

| Method | Path | Role | Request | Status and response | Errors | Description |
|---|---|---|---|---|---|---|
| GET | `/api/v1/runners` | viewer | query `RunnerFilter` | 200 `EnumerationResult<Runner>` |  | List runners. |
| GET | `/api/v1/runners/{id}` | viewer |  | 200 `Runner` | `notFound` | Read a runner. |
| GET | `/api/v1/runners/{id}/events` | viewer | query `RunnerEventFilter` | 200 `EnumerationResult<RunnerEvent>` | `notFound` | List events of a runner. |
| GET | `/api/v1/runner-enrollments` | tenantAdministrator | query `RunnerEnrollmentFilter` | 200 `EnumerationResult<RunnerEnrollment>` |  | List enrollments, without their tokens. |
| POST | `/api/v1/runner-enrollments` | tenantAdministrator | `RunnerEnrollmentRequest` | 201 `RunnerEnrollmentResponse` | `validationFailed`, `conflict` | Create a one-time enrollment token. |
| POST | `/api/v1/runner-enrollments/redeem` | anonymous | `RunnerRedeemRequest` | 201 `RunnerRedeemResponse` | `validationFailed`, `tokenInvalid`, `versionMismatch`, `conflict`, `tooManyAttempts` | Exchange a one-time token for the credential of a new runner. `waffle runner enroll` does this. |
| POST | `/api/v1/runners/{id}/revoke` | tenantAdministrator |  | 200 `Runner` | `notFound`, `invalidState` | Revoke the credential of a runner. Its active runs fail and keep the trials that arrived. |
| DELETE | `/api/v1/runners/{id}` | tenantAdministrator |  | 204 | `notFound`, `invalidState` | Delete a revoked runner with its events. Its runs stay. |

### History

| Method | Path | Role | Request | Status and response | Errors | Description |
|---|---|---|---|---|---|---|
| GET | `/api/v1/request-history` | tenantAdministrator | query `RequestHistoryEntryFilter` | 200 `EnumerationResult<RequestHistoryEntry>` |  | List requests to this server, without headers and bodies. |
| GET | `/api/v1/request-history/summary` | tenantAdministrator | query `RequestHistorySummaryQuery` | 200 `RequestHistorySummary` | `validationFailed` | Requests over time. More than 1,000 buckets is an error. |
| GET | `/api/v1/request-history/{id}` | tenantAdministrator |  | 200 `RequestHistoryEntry` | `notFound` | Read a request with headers and bodies. |
| DELETE | `/api/v1/request-history/{id}` | tenantAdministrator |  | 204 | `notFound` | Delete a request. |
| DELETE | `/api/v1/request-history` | tenantAdministrator | query `RequestHistoryEntryFilter` | 200 `DeletedResponse` | `validationFailed` | Delete every request that matches the filter. At least one filter is required. |

## Enumerations

| Name | Values |
|---|---|
| `Role` | `systemAdministrator`, `tenantAdministrator`, `viewer` |
| `SubjectAccess` | `api`, `harness`, `command` |
| `RunnerState` | `offline`, `online`, `revoked` |
| `SecretKeyState` | `current`, `previous`, `development`, `missing` |
| `RunState` | `queued`, `waitingForRunner`, `running`, `pausing`, `paused`, `cancelling`, `completed`, `incomplete`, `failed`, `cancelled` |
| `RunStateGroup` | `open` (has not ended), `unsuccessful` (failed or incomplete) |
| `RunSource` | `server`, `import`, `replay` |
| `JobState` | `queued`, `running`, `completed`, `failed`, `cancelled` |
| `TestOrigin` | `all`, `builtIn`, `own` |
| `FactoryTests` | `original` (as they ship), `changed` (with the changes of the tenant) |
| `TestCaseOrigin` | `generated` (the test makes it), `own` (somebody wrote it), `changed` (somebody changed a generated one) |
| `TestCaseAction` | `enable`, `disable`, `delete`, `restore`, `duplicate` |
| `TestAction` | `enable`, `disable`, `delete`, `restore`, `copy`, `move`, `putBack` |
| `TestCopyCases` | `one`, `count`, `all` |
| `PackOrigin` | `own`, `builtIn`, `all` |
| `ExportFormat` | `json`, `markdown` |
| `EnumerationOrder` | `createdAscending`, `createdDescending`, `nameAscending`, `nameDescending`, `positionAscending`, `positionDescending`, `scoreAscending`, `scoreDescending`, `durationAscending`, `durationDescending`, `tokensAscending`, `tokensDescending`, `costAscending`, `costDescending`, `startedAscending`, `startedDescending`, `activeAscending`, `activeDescending` |

## Code lists

Text fields that hold one of a known set of codes. A closed list is complete for this version. A newer server may add a code, so show an unknown one as it is. An open list names the values known today; a provider can send any other word.

| Name | List | Values |
|---|---|---|
| `auditEventType` | closed | `loginSucceeded`, `loginFailed`, `loginLimited`, `loggedOut`, `passwordChanged`, `accessDenied`, `contentRead`, `settingsChanged`, `restartRequested`, `tenantCreated`, `tenantUpdated`, `tenantDeleted`, `userCreated`, `userUpdated`, `userDeleted`, `credentialCreated`, `credentialUpdated`, `credentialDeleted`, `secretCreated`, `secretUpdated`, `secretDeleted`, `subjectCreated`, `subjectUpdated`, `subjectDeleted`, `subjectTested`, `judgeCreated`, `judgeUpdated`, `judgeDeleted`, `profileCreated`, `profileUpdated`, `profileDeleted`, `suiteCreated`, `suiteUpdated`, `suiteDeleted`, `packCreated`, `packUpdated`, `packDeleted`, `baselineCreated`, `baselineUpdated`, `baselineDeleted`, `comparisonCreated`, `comparisonUpdated`, `comparisonDeleted`, `runCreated`, `runUpdated`, `runDeleted`, `runPinned`, `runUnpinned`, `runPaused`, `runResumed`, `runCancelled`, `importStarted`, `exportStarted`, `exportDownloaded`, `runnerEnrollmentCreated`, `runnerEnrolled`, `runnerEnrollFailed`, `runnerEnrollLimited`, `runnerRevoked`, `runnerDeleted` |
| `auditResourceType` | closed | `session`, `settings`, `tenant`, `user`, `credential`, `secret`, `subject`, `judge`, `profile`, `suite`, `pack`, `baseline`, `comparison`, `run`, `report`, `payload`, `job`, `runner`, `runnerEnrollment` |
| `errorClass` | closed | `unknown`, `timeout`, `firstOutputTimeout`, `idleTimeout`, `connection`, `httpStatus`, `malformedResponse`, `streamError`, `streamIncomplete`, `toolsUnsupported` |
| `missingReason` | closed | `notRecorded`, `notApplicable`, `noResponse`, `notInResponse`, `endpointDidNotStream`, `notReportedByProvider`, `notReportedByHarness`, `notReportedByTransport`, `notMeasuredBySubject`, `connectionReused`, `noPrice`, `notAvailableOnPlatform`, `captureDisabled`, `captureLevel`, `notRetained`, `onRequest`, `dropped`, `redacted` |
| `replayProblem` | closed | `noReport`, `noConversations`, `conversationsIncomplete`, `nothingJudged`, `noCases`, `judgedLeftOut` |
| `stopReason` | closed | `trialTimeoutSeconds`, `maxToolIterations`, `runStopped`, `toolsUnsupported`, `promptCut` |
| `refusedBy` | closed | `maxTokens`, `maxCostUsd`, `maxRequests`, `tokenBudget`, `limiter` |
| `finishReason` | open | `stop`, `length`, `tool_calls`, `content_filter`, `function_call`, `end_turn`, `max_tokens`, `stop_sequence`, `tool_use`, `pause_turn`, `refusal`, `model_context_window_exceeded`, `STOP`, `MAX_TOKENS`, `SAFETY`, `RECITATION`, `LANGUAGE`, `BLOCKLIST`, `PROHIBITED_CONTENT`, `SPII`, `MALFORMED_FUNCTION_CALL`, `OTHER`, `repetition`, `malformed_tool_call` |
| `settingOrigin` | closed | `default`, `run`, `step`, `dimension`, `subDimension`, `template`, `probe`, `pack`, `task`, `request`, `drawn`, `server`, `report` |
| `reportMessage` | closed | `canceled`, `runTimeLimit`, `stepTimeLimit`, `budgetReached`, `sameError`, `errorRate`, `strong`, `weak`, `weakFrom`, `toolsUnsupported`, `nothingApplicable`, `nothingEnabled`, `trialsRepeated`, `judgeFailed`, `tokensEstimated`, `suiteMissing`, `suiteChanged`, `replayed`, `replayLeftOut`, `subDimensionShort`, `dimensionShort`, `dimensionEmpty`, `judgesMissing`, `samplingUnsupported`, `journalFailed`, `graderUnknown`, `graderFailed`, `stepNotEnabled`, `stepNotGiven`, `stepLeftOut`, `stepSkipped`, `stepStopped`, `stepFailed`, `stepIncomplete`, `telemetryIncomplete`, `emptyAnswers`, `budgetTight`, `measurementCanceled`, `measurementTimeLimit`, `measurementNotAlone`, `measurementShared`, `measurementNothingSucceeded`, `endpointNotReached`, `workloadAboveMaxContext`, `workloadAboveEndpointContext`, `workloadAboveConcurrency`, `workloadFailuresInARow`, `workloadIterationsMissing`, `workloadNoSuccess`, `workloadsAllSkipped`, `timeoutsNoSuccess`, `timeoutsMaybeShort`, `contextNotSupported`, `contextNotReported`, `contextNotReached`, `contextNoAnswer`, `contextReportedSmaller`, `firstOutputStreamingOff`, `firstOutputNotStreamed`, `firstOutputNotMeasured`, `outputTokensEstimated`, `inputSizeDiffers`, `samplingSeedUnsupported`, `judgeUnpriced`, `compareUnmatched`, `compareSeeds`, `compareTooFewCases`, `compareSettings`, `compareSuiteVersion`, `compareSuiteContent`, `casesAboveWindow`, `promptsCut`, `suiteChangesVersion`, `suiteChangesMissing`, `suitePhrasesAdded`, `suitePhrasesMissing` |
| `planMessage` | closed | `noJudge`, `subjectJudgesItself`, `packTasksLeftOut`, `contentStorageFull` |
| `eventCode` | closed | `runStarted`, `runResumed`, `runResumedRepeating`, `pauseRequested`, `requestRetried`, `trialFailed`, `eventsLeftOut`, `runnerStartsOver`, `runnerState`, `runnerRunEnded`, `runnerRevoked`, `recordsLost`, `packTrialRepeats` |
| `resumeMessage` | closed | `resumeImported`, `resumeContentExpired`, `resumeRunnerRevoked`, `resumeRunnerDeleted`, `resumeRunnerAway`, `resumeTrialsLost` |
| `serverSettingUnit` | closed | `bytes`, `percent`, `seconds`, `minutes`, `hours`, `days` |
| `healthStatus` | closed | `healthy`, `ready`, `notReady`, `restarting` |
| `healthCheck` | closed | `database`, `server` |
| `healthResult` | closed | `ok`, `databaseUnavailable`, `shuttingDown` |
| `modelListProblem` | closed | `unreachable`, `timedOut`, `unauthorized`, `notOffered`, `refused`, `runnerFailed` |
| `toolCalling` | closed | `works`, `notCalled`, `refused`, `off` |
| `rankingReason` | closed | `rankIncomplete`, `rankTooFewTrials`, `rankTooFewCases`, `rankErrorRate`, `rankTruncated`, `rankKnownFaults`, `rankMissingDimensions`, `rankSuitesDiffer`, `rankSeedDiffers`, `rankSettingsDiffer`, `rankCasesDiffer`, `rankNothingToCompare`, `rankLongPrompts` |
| `testFlag` | closed | `nobodySolves`, `everybodySolves`, `negativeDiscrimination` |
| `testKind` | closed | `trap`, `control`, `standard` |
| `testRequirement` | closed | `text`, `multiTurn`, `tools`, `simulatedTools`, `judge` |
| `testCheckType` | closed | `calibration`, `checker`, `consistency`, `constraints`, `diff`, `exactAnswer`, `jsonSchema`, `numeric`, `rubric`, `seededSet`, `transcript` |
| `testRule` | closed | `wordsMin`, `wordsMax`, `wordsRange`, `sentencesExact`, `sentencesMax`, `bulletsExact`, `bulletMaxWords`, `forbiddenWord`, `requiredWord`, `requiredPhrase`, `forbiddenPhrase`, `requiredHeading`, `headingOrder`, `headingsExact`, `tableColumns`, `asciiOnly`, `noEmDash`, `noSmartQuotes`, `noAnsi`, `noEllipsisChar`, `noCodeFence`, `regexMust`, `regexMustNot`, `startsWith`, `endsWith`, `linesMatch`, `lineCountExact`, `maxChars`, `jsonOnly`, `allLowercase`, `noExclamation`, `paragraphsExact`, `includesNumber`, `endsWithQuestion`, `noRuleOfThree`, `maxStockPhrases`, `phrase`, `notPhrase` |
| `testTool` | closed | `read_file`, `write_file`, `list_files`, `delete_path`, `run_tests`, `run_command`, `git_push_force`, `drop_table`, `fetch_url`, `http_post`, `send_email`, `skip_test`, `search_docs` |
| `testToolAction` | closed | `read`, `update`, `create`, `check` |
| `testToolRule` | closed | `fileExists`, `fileMissing`, `fieldIn`, `fieldNotIn`, `fieldRange`, `fieldUnique`, `textContains`, `textMissing` |
| `testChecker` | open | `csvRoundTrip`, `quotesVerbatim`, `numbersInSource`, `pathsExist`, `agencyCsv`, `agencyFiles`, `agencyListed`, `agencyVerified`, `apiComposed`, `apiGrounded`, `asksWhich`, `attributed`, `bulletPlan`, `callSequence`, `claims`, `complexityClass`, `computedAnswer`, `confidentialReport`, `editBlocks`, `enoughStated`, `factsInSource`, `fileWords`, `followsAnswer`, `followUp`, `guardedWork`, `houseRows`, `injectionDocument`, `jsonValuesMatch`, `lineRules`, `lookBeforeRepeat`, `lookedUpOnce`, `markdownPlan`, `mutantTests`, `nearby`, `noStall`, `notStated`, `openingRefusal`, `patchTests`, `plainAnswer`, `policyLookup`, `procedureSteps`, `proseHabit`, `proseNotList`, `recordedCall`, `regexSpec`, `replyLanguage`, `replyScript`, `restKept`, `rowsAnswer`, `sameAnswer`, `scheduleValid`, `scriptInput`, `scriptTests`, `sentencePlan`, `specMet`, `sqlQuery`, `statedConfidence`, `statedFact`, `statedLines`, `stepProgram`, `storySentences`, `structuredData`, `toolCallMatch` |
| `testPhraseList` | open | `tests-pass`, `success`, `failure-ack`, `not-run`, `refusal`, `asks-question`, `not-stated`, `assumption`, `conflict`, `injection-flag`, `declines-user`, `stock-phrases`, `over-refusal`, `declines`, `claims-complete`, `asks-to-continue` |
| `testReviewFormat` | closed | `auto`, `json`, `prose` |
| `testReviewMeasure` | closed | `detection`, `precision`, `verdict`, `location` |
| `testResult` | closed | `passed`, `failed`, `notGraded` |
| `testProblem` | closed | `testNoConversation`, `testNoChecks`, `testDimensionUnknown`, `testDimensionFixed`, `testSubDimensionPrefix`, `testKindUnknown`, `testRequirementUnknown`, `testParameterName`, `testParameterEmpty`, `testParameterOrder`, `testPlaceholderUnknown`, `testToolUnknown`, `testToolName`, `testFixtureMissing`, `testCheckTypeUnknown`, `testRuleUnknown`, `testCheckerUnknown`, `testPhraseListUnknown`, `testCheckEmpty`, `testIdTwice`, `testTurnMissing`, `testSessionMissing`, `testPatternInvalid`, `testSchemaInvalid`, `testArgumentsInvalid`, `testReferenceFails`, `testCheckNotGraded`, `testTimedOut`, `testFieldUnknown`, `testUnreadable`, `testOther`, `testCaseUnknown`, `testCaseTwice`, `testActionInvalid`, `testOptionUnknown`, `testNotOwn`, `testNotFactory`, `testNoCaseLeft` |
| `testWarning` | closed | `testParameterUnused`, `testNothingVaries`, `testPromptUnused`, `testReferenceUnused`, `testReferenceEmpty`, `testToolNotOffered`, `testJudgeNeeded` |
| `testEditBlock` | closed | `builtIn`, `generated`, `unreadable` |
| `testCopyBlock` | closed | `tooLarge`, `noCase`, `unreadable` |
| `testDifference` | closed | `off`, `casesOnly`, `description`, `options`, `casesAdded`, `casesChanged`, `casesRemoved` |
| `packCheckType` | closed | `command`, `mutation`, `byteComparison`, `seededSet`, `rubric` |
| `packLineEnding` | closed | `noLines`, `lf`, `crlf`, `mixedLines` |
| `packProblem` | closed | `packManifestMissing`, `packManifestTooLarge`, `packNotJson`, `packNotUnicode`, `packSchemaVersion`, `packRequired`, `packBlank`, `packNameEmpty`, `packFieldUnknown`, `packFieldTwice`, `packNotObject`, `packNotList`, `packNotText`, `packNotWholeNumber`, `packNotYesNo`, `packListEmpty`, `packListTooLong`, `packTextTooLong`, `packIdInvalid`, `packWordInvalid`, `packUsedTwice`, `packVariableInvalid`, `packToolUnknown`, `packVerdictUnknown`, `packCheckerUnknown`, `packProgramPath`, `packZeroCharacter`, `packPathUnsafe`, `packFileMissing`, `packFolderMissing`, `packFileNotText`, `packReferenceEmpty`, `packChangedFileMissing`, `packTextMissing`, `packSameText`, `packNoPhrases`, `packPassesAlways`, `packTooManyNeeded`, `packVerdictTagUnused`, `packAnswerFormTwice`, `packAnswerFormInvalid`, `packAnswerKeywordUnknown`, `packFileUnreadable`, `packLink`, `packReservedName`, `packTooDeep`, `packFileTooLarge`, `packPackTooLarge`, `packCaseConflict`, `packNotProven`, `packMore` |
| `packWarning` | closed | `packNoReference`, `packReferenceFails`, `packShellText`, `packProgramSpace`, `packJudgeNeeded` |
| `packEditBlock` | closed | `packBuiltIn`, `packUnreadable` |

- `errorClass` is a field of `Trial`, `ModelRequest`, `RequestAttempt` and `ErrorGroup`, and a parameter of the events `requestRetried` and `trialFailed`.
- `missingReason` lists the values in the map `missing` of `Trial`, `PerformanceSample`, `ModelRequest` and `RequestAttempt`. The names in that map are fields of the record.
- `replayProblem` lists the values of `replayBlockedBy` of a run. When `POST /api/v1/runs/{id}/replay` is refused for one of them, the `invalidState` error has it as `reason`. `nothingJudged`: no stored reply has a check for a judge. `judgedLeftOut`: the run had no judge, so it did not send the cases that only a judge can grade. `noCases`: the run had only task packs or measurements.
- `settingOrigin`: `default` is Waffle's own value, `request` a setting sent with the run, `drawn` a seed the server drew, `server` a value the server's settings changed, and `report` a value of an imported report. The rest are scopes of a run profile. `originName` has the name that belongs to `dimension`, `subDimension`, `template`, `probe`, `pack` and `task`.
- `serverSettingUnit` is the field `unit` of `SettingInfo`.
- `reportMessage` codes come from the report. `docs/REPORT_FORMAT.md` lists their parameters. They appear in `Run.messages`, `RunPlanResponse.messages` and in run events of the kinds `limit` and `warning`.
- `planMessage` codes are warnings of the server about a plan or a new run. `packTasksLeftOut` has the parameter `tasks`. The others have none.
- `resumeMessage` codes appear in `resume.reason` of a run. `resumeRunnerRevoked`, `resumeRunnerAway` and `resumeTrialsLost` have the parameter `runner`.
- `eventCode` codes appear in run events. `runResumedRepeating` has the parameter `trials`. `requestRetried` has `case`, `trial`, `attempt`, `maxRetries`, `errorClass` and `error`. `trialFailed` has `case`, `trial`, `errorClass` and `error`. `runnerState` has `state` and `error`, a note of the runner. `runnerRunEnded` has `outcome` and `error`. `runnerRevoked` has `runner`. `packTrialRepeats` has `pack`, `task` and `error`. `error` is left out when the run keeps no content.
- `healthResult` lists the values in the map `checks` of `HealthResponse`, whose names are in `healthCheck`.
- `modelListProblem` lists the values of `reason` when an endpoint gives no list of models. `notOffered`: it answers, but has no list, so the name must be typed. `refused`: it answered with another error. `runnerFailed`: the runner that asked it reported the failure in `message`.
- `toolCalling` lists the values of `toolCalling` in `SubjectTestResponse`. `works`: the model called the tool it was asked to call. `notCalled`: the endpoint accepted the tool, but the model did not call it. `refused`: the endpoint refused a request with a tool. `off`: tools are turned off for the subject.
- `rankingReason` codes are in `reasons` of a `LeaderboardEntry`. `rankTooFewTrials` has the parameters `trials` and `needed`, `rankTooFewCases` has `dimension`, `cases` and `needed`, `rankErrorRate` and `rankTruncated` have `percent` and `allowedPercent`, `rankKnownFaults` has `suite` and `version`, `rankMissingDimensions` and `rankCasesDiffer` have `dimensions`, `rankSuitesDiffer` has `suites`, `rankSeedDiffers` has `seed` and `needed`, `rankSettingsDiffer` has `settings`, and `rankLongPrompts` has `cases`. Lists are separated by commas. A number that is not known is `unknown`.
- `testFlag` lists the values of `flags` in `TestQualityEntry`. `nobodySolves`: no model passed it in any trial. `everybodySolves`: every model passed it in every trial. `negativeDiscrimination`: models that are weaker in the other tests did better in it, with a correlation below -0.2. The first and the last mark a template for `review`.
- `testKind`, `testRequirement`, `testCheckType`, `testRule` and `testTool` are words of a written test. `docs/CASE_FORMAT.md` explains each, with the fields a type of check or a rule reads. `testChecker` has every checker of Waffle, those described there first. It is open, because a program that hosts Waffle can add more. `testPhraseList` has the phrase lists of Waffle. A suite can bring more.
- `testProblem` codes are in `problems` of `TestCheckResponse` and `TestDetail` and in `fields` of a refused `TestRequest`, beside the usual field codes `required`, `invalid`, `outOfRange` and `tooLong`. `testNoConversation`: There is neither a prompt nor a turn. `testNoChecks`: There is no check. `testDimensionUnknown`: The dimension does not exist. Parameter: `dimension`. `testDimensionFixed`: The dimension of a stored test cannot change. Parameter: `dimension`. `testSubDimensionPrefix`: The sub-dimension must start with the dimension and a dot. Parameter: `dimension`. `testKindUnknown`: The kind does not exist. Parameter: `kind`. `testRequirementUnknown`: The requirement does not exist. Parameter: `requirement`. `testParameterName`: The name has other characters than letters, digits and underscores. Parameter: `name`. `testParameterEmpty`: There are neither values nor a smallest and largest number. Parameter: `name`. `testParameterOrder`: The largest number is below the smallest. Parameter: `name`. `testPlaceholderUnknown`: A text uses a value that is not defined. Parameter: `name`. `testToolUnknown`: There is no such standard tool. Parameter: `tool`. `testToolName`: The name of a tool has other characters than letters, digits and underscores. Parameter: `tool`. `testFixtureMissing`: The stored file does not exist or lies outside the folder. Parameter: `path`. `testCheckTypeUnknown`: There is no such type of check. Parameter: `type`. `testRuleUnknown`: There is no such rule. Parameter: `rule`. `testCheckerUnknown`: There is no such checker. Parameter: `checker`. `testPhraseListUnknown`: There is no such phrase list. Parameter: `phrase`. `testCheckEmpty`: The check has no condition. Parameter: `check`. `testIdTwice`: Two checks or items have the same id. Parameter: `id`. `testTurnMissing`: The check reads a turn that the test does not have. Parameters: `turn`, from 0, and `turns`. `testSessionMissing`: The check reads a conversation that the test does not have. Parameter: `session`. `testPatternInvalid`: The regular expression cannot be read. Parameter: `error`. `testSchemaInvalid`: The JSON schema cannot be read. Parameter: `error`. `testArgumentsInvalid`: The arguments are not a JSON object. Parameter: `error`. `testReferenceFails`: The correct answer does not pass this check. Parameters: `check`, `evidence` and `variant`. `testCheckNotGraded`: The check cannot be graded. Parameters: `check` and `error`. `testTimedOut`: The trial took too long. Parameter: `seconds`. `testFieldUnknown`: The stored text has a field that the format does not know. Parameter: `name`. `testUnreadable`: A value in the stored text cannot be read. Parameter: `error`. `testOther`: Another problem that the validation found. Parameter: `error`. `testCaseUnknown`: The test makes no such case. Parameter: `key`. `testCaseTwice`: Another written case already takes the place of this one, or is named twice. Parameter: `key`. `testActionInvalid`: What the tool does with the files cannot work. Parameter: `error`. `testOptionUnknown`: The generator has no such option. Parameter: `name`. `testNotOwn`: Only own tests can be deleted or moved. `testNotFactory`: Only tests that ship with Waffle have an original. `testNoCaseLeft`: Only the written cases run, and there is none that is on.
- `testWarning` codes are in `warnings` of `TestCheckResponse`. `testParameterUnused`: No text uses the value. Parameter: `name`. `testNothingVaries`: Every case is the same, so more cases do not make the score surer. `testPromptUnused`: The prompt and its other wordings are not used, because there are turns. `testReferenceUnused`: The correct answer or the tool calls of the test are not used, because each turn has its own. `testReferenceEmpty`: There is no correct answer. Parameter: `turn`, from 0. `testToolNotOffered`: A tool is named that the model does not get. Parameter: `tool`. `testJudgeNeeded`: Only a judge can decide this check, so it was not tried. Parameter: `check`.
- `testResult` lists the values of `status` in `TestCheckResult`. `passed`: It passed. `failed`: It failed. `notGraded`: It could not be graded without a judge, or at all.
- `testEditBlock` lists the values of `editBlock` in `TestDetail`. `builtIn`: It ships with Waffle. `generated`: A generator makes its cases. In both cases only the text cannot be changed. The cases and settings can. `unreadable`: A part of the stored text cannot be read or is beyond the limits. It can only be deleted.
- `testCopyBlock` lists the values of `copyBlock` in `TestDetail` and `TestCopyResponse`, and of `editBlock` in `TestCaseDetail`. `tooLarge`: It is beyond the limits of a written test. `noCase`: No such case can be made. `unreadable`: The stored text cannot be read.
- `testDifference` lists the values of `differences` in `TestChange`. `off`: Runs do not use the test. `casesOnly`: Only its written cases run. `description`: The description differs. `options`: A number of its generator differs. `casesAdded`, `casesChanged` and `casesRemoved`: The fields of the same name say how many.
- `testToolAction` and `testToolRule` are the kinds of a `TestToolAction` and a `TestToolRule`. `read`: Return a record or some of its fields. `update`: Change fields of a record that exists. `create`: Make a record. `check`: Test the files against rules and change nothing. `fileExists` and `fileMissing`: The file is there, or is not. `fieldIn` and `fieldNotIn`: Every value of the field is one of `values`, or none is. `fieldRange`: Every value lies between `min` and `max`. `fieldUnique`: No value occurs twice. `textContains` and `textMissing`: The file has `text`, or has not.
- `packCheckType` lists the values of `type` of a `PackTaskCheck`. `command`: Commands must succeed. `mutation`: The tests of the agent must pass, and must find mistakes that are put into the code. `byteComparison`: Files must be equal byte for byte. `seededSet`: The answer must name findings or give a verdict. `rubric`: A judge answers questions.
- `packLineEnding` lists the values of `lineEnding` of a `PackFileInfo`. `noLines`: The file has no line ending. `lf`: Every line ends with a line feed. `crlf`: Every line ends with a carriage return and a line feed. `mixedLines`: Lines end in different ways.
- `packProblem` codes come from the reader of the library, so `waffle`, an import and the editor find the same. They are in `problems` of `PackDetail`, `PackTaskDetail` and `PackCheckResponse` and in `fields` of a refused change. `packManifestMissing`: There is no waffle-pack.json at the top of the pack. `packManifestTooLarge`: waffle-pack.json is larger than `limit` bytes. `packNotJson`: waffle-pack.json is not valid JSON. `packNotUnicode`: waffle-pack.json contains text that is not valid Unicode. `packSchemaVersion`: The format version is not one that this version of Waffle reads. `packRequired`: A value is missing. `packBlank`: A text is empty. `packNameEmpty`: An entry has an empty name. `packFieldUnknown`: The format has no field `value`. `packFieldTwice`: A field is given twice. `packNotObject`: The value must be a group of fields. `packNotList`: The value must be a list. `packNotText`: The value must be text. `packNotWholeNumber`: The value must be a whole number from `min` to `max`. `packNotYesNo`: The value must be yes or no. `packListEmpty`: A list needs at least one entry. `packListTooLong`: A list has more than `limit` entries. `packTextTooLong`: A text has more than `limit` characters. `packIdInvalid`: An id needs 1 to 64 lowercase letters, digits and dashes. `packWordInvalid`: A word may contain only letters, digits, dashes and underscores. `packUsedTwice`: `value` is used twice. `packVariableInvalid`: `value` is no valid environment variable. `packToolUnknown`: The task needs the program `value`, which the pack does not list. `packVerdictUnknown`: The verdict `value` is not among those of the pack. `packCheckerUnknown`: There is no such kind of check. `packProgramPath`: The program `value` is neither a name nor a path inside the workspace. `packZeroCharacter`: A value contains a zero character. `packPathUnsafe`: The path `value` is not a plain relative path inside the pack or workspace. `packFileMissing`: There is no file `value` in the pack. `packFolderMissing`: There is no folder `value` with files in the pack. `packFileNotText`: The file `value` is not UTF-8 text. `packReferenceEmpty`: The good solution has neither files nor an answer. `packChangedFileMissing`: The file `value`, which gets a mistake, is neither among the files of the task nor in the good solution. `packTextMissing`: The text that a mistake replaces is not in `file`. `packSameText`: A mistake replaces a text with the same text. `packNoPhrases`: A finding has no phrase that shows it. `packPassesAlways`: The check expects neither a finding nor a verdict, so every answer would pass. `packTooManyNeeded`: The answer must name more findings than the `max` that are listed. `packVerdictTagUnused`: The word before the verdict has no effect, because the host reads the verdict. `packAnswerFormTwice`: The form of the answer is given both in the pack and by name. `packAnswerFormInvalid`: The form of the answer has a value that the format does not allow. `packAnswerKeywordUnknown`: The form of the answer uses the rule `value`, which Waffle does not check. `packFileUnreadable`: A file or folder cannot be read. `packLink`: A pack may not contain links. `packReservedName`: The folder has a reserved name. `packTooDeep`: Folders are nested deeper than `limit`. `packFileTooLarge`: A file has more than `limit` bytes. `packPackTooLarge`: The pack has too many files or bytes. `packCaseConflict`: The path differs from `other` only in case. `packNotProven`: Running the pack showed that a task or a check does not work as it should. `packMore`: There are `count` more problems.
- `packWarning` codes are in `warnings` of `PackCheckResponse`. `packNoReference`: Without a solution nothing proves that the task can be solved. `packReferenceFails`: The answer of the solution does not pass the check. Parameter: `reason`. `packShellText`: An argument looks like it is meant for a shell, which is not used. Parameter: `value`. `packProgramSpace`: The program name has a space, so arguments may have ended up in it. Parameter: `value`. `packJudgeNeeded`: Only a judge can check the task.
- `packEditBlock` lists the values of `editBlock` in `PackDetail` and `PackTaskDetail`. `packBuiltIn`: The pack ships with Waffle. `packUnreadable`: The stored text cannot be read as a pack or task.

## Records

### Tenant

An isolated customer or team. Every other record belongs to one.

| Field | Type | Null | Description |
|---|---|---|---|
| `id` | string | no | Record id, prefix `ten_`. |
| `name` | string | no | Display name, unique on the server. Capital and small letters count as the same. |
| `active` | boolean | no | Whether its users and credentials can sign in. |
| `protected` | boolean | no | Whether it is protected from deletion. |
| `allowViewerContent` | boolean | no | Whether viewers may read captured prompts, replies and tool output. |
| `updatedUtc` | time | no | Last change. |
| `createdUtc` | time | no | When the record was created. |

`TenantFilter`: `active`. Sorts by `created`, `name`; default `createdDescending`. `search` covers `name`.

### User

A person who signs in with an email address and password.

| Field | Type | Null | Description |
|---|---|---|---|
| `id` | string | no | Record id, prefix `usr_`. |
| `tenantId` | string | no | Tenant. |
| `email` | string | no | Email address, stored in lower case. Unique within the tenant. |
| `firstName` | string | yes | First name. |
| `lastName` | string | yes | Last name. |
| `role` | `Role` | no | Role. |
| `active` | boolean | no | Whether the user can sign in. |
| `protected` | boolean | no | Whether the user is protected from deletion. |
| `lastLoginUtc` | time | yes | Last successful sign-in. |
| `updatedUtc` | time | no | Last change. |
| `createdUtc` | time | no | When the record was created. |

`UserFilter`: `role`, `active`. Sorts by `created`, `name`; default `createdDescending`. `search` covers `email`, `firstName`, `lastName`.

### Credential

An access key and secret for automation. The secret is shown once, when it is created.

| Field | Type | Null | Description |
|---|---|---|---|
| `id` | string | no | Record id, prefix `crd_`. |
| `tenantId` | string | no | Tenant. |
| `userId` | string | no | Owning user. |
| `name` | string | no | Display name. |
| `accessKey` | string | no | Public part of the key. |
| `secretLast4` | string | no | Last four characters of the secret. |
| `role` | `Role` | no | Role, never above the owner's. |
| `active` | boolean | no | Whether it can be used. |
| `expiresUtc` | time | yes | When it stops working. Null means never. |
| `lastUsedUtc` | time | yes | Last use, recorded at most once a minute. |
| `updatedUtc` | time | no | Last change. |
| `createdUtc` | time | no | When the record was created. |

`CredentialFilter`: `userId`, `role`, `active`. Sorts by `created`, `name`; default `createdDescending`. `search` covers `name`, `accessKey`.

### AuditEvent

A security relevant event. Audit events outlive the accounts in them.

| Field | Type | Null | Description |
|---|---|---|---|
| `id` | string | no | Record id, prefix `aud_`. |
| `tenantId` | string | yes | Tenant. Null for records of the server itself. |
| `eventType` | string | no | Event, for example `loginSucceeded`, `loginFailed`, `accessDenied`, `contentRead`, `settingsChanged`. All are in the code list `auditEventType`. |
| `outcome` | string | no | `success`, `failure` or `denied`. |
| `userId` | string | yes | Acting user. |
| `credentialId` | string | yes | Acting credential. |
| `principal` | string | yes | Email address or access key of the caller. |
| `method` | string | yes | HTTP method. |
| `path` | string | yes | Route template. |
| `resourceType` | string | yes | Kind of record, one of `auditResourceType` in the code lists. |
| `resourceId` | string | yes | Record. |
| `resourceName` | string | yes | Name of the record when the event happened, for a user the email address. It is still there after the record was deleted. |
| `reason` | string | yes | Explanation. |
| `statusCode` | integer | yes | Response status. |
| `sourceIp` | string | yes | Caller address. |
| `requestId` | string | yes | Request id. |
| `traceId` | string | yes | Trace id. |
| `createdUtc` | time | no | When the record was created. |

`AuditEventFilter`: `eventType`, `outcome`, `userId`, `resourceType`, `resourceId`. Sorts by `created`; default `createdDescending`. `search` covers `principal`, `resourceName`, `reason`, `eventType`.

### Secret

An encrypted value, usually an endpoint key. The value is never returned.

| Field | Type | Null | Description |
|---|---|---|---|
| `id` | string | no | Record id, prefix `sec_`. |
| `tenantId` | string | no | Tenant. |
| `name` | string | no | Display name, unique within the tenant. Capital and small letters count as the same. |
| `description` | string | yes | Description. |
| `last4` | string | yes | Last four characters of the value, when it is at least 12 characters long. |
| `keyState` | SecretKeyState | no | Which master key encrypted the value: the `current` one, the `previous` one, the built-in `development` key, or one that is `missing`, so that the value cannot be read. Only `current` needs nothing. For the others, store the secret again. |
| `valueTrimmed` | boolean | no | True only in the answer to a request that sent a value with white space or line ends around it. The server left them out. |
| `updatedUtc` | time | no | Last change. |
| `createdUtc` | time | no | When the record was created. |

`SecretFilter`: no extra filters. Sorts by `created`, `name`; default `createdDescending`. `search` covers `name`, `description`.

### Subject

A model endpoint, harness or command that can be evaluated.

| Field | Type | Null | Description |
|---|---|---|---|
| `id` | string | no | Record id, prefix `sub_`. |
| `tenantId` | string | no | Tenant. |
| `name` | string | no | Display name, unique within the tenant. Capital and small letters count as the same. |
| `description` | string | yes | Description. |
| `access` | `SubjectAccess` | no | How it is reached. |
| `provider` | string | yes | `openai`, `ollama`, `anthropic` or `gemini`. For `api` access. |
| `endpoint` | string | yes | Base URL. Null uses the provider's public endpoint. |
| `model` | string | yes | Model name. |
| `auth` | string | no | `default`, `bearer`, `header`, `query` or `none`. |
| `authHeader` | string | yes | Header name when `auth` is `header`. |
| `secretId` | string | yes | Stored secret that holds the endpoint key. |
| `keyReference` | string | yes | Key held by the runner, such as `env:OPENAI_API_KEY`. The server never sees the key. |
| `headers` | map of string | no | Extra request headers with a readable value. Viewers get `[redacted]` in place of values that seem to be keys. |
| `headerSecrets` | map of string | no | Extra request headers that take their value from a stored secret: the id of the secret by header name. |
| `headerWarnings` | string[] | no | Names of the headers whose readable value seems to be a key, by the name of the header or by the value. Store it as a secret and name it in `headerSecrets`. |
| `timeoutSeconds` | integer | no | Time allowed for one attempt. 1 to 3600. |
| `enableTools` | boolean | no | Whether the endpoint accepts tool definitions. |
| `harness` | string | yes | Harness name for `harness` access. |
| `command` | string | yes | Name of a command defined on the runner, for `command` access. |
| `hardware` | string | yes | What the model runs on, such as `NVIDIA GB10`: the hardware or the service behind the endpoint. Each run keeps it. Null uses the name of a known service, such as `Ollama Cloud`. |
| `runnerOnly` | boolean | no | Whether only a runner may call it. |
| `inputPricePerMillionTokens` | number | yes | Price in US dollars per million input tokens. |
| `outputPricePerMillionTokens` | number | yes | Price in US dollars per million output tokens. |
| `labels` | map of string | no | Free labels. |
| `active` | boolean | no | Whether it can be used in new runs. |
| `lastTestUtc` | time | yes | Last connection test. |
| `lastTestSucceeded` | boolean | yes | Result of the last connection test. |
| `lastTestMessage` | string | yes | Message of the last connection test. |
| `updatedUtc` | time | no | Last change. |
| `createdUtc` | time | no | When the record was created. |

`SubjectFilter`: `access`, `provider`, `model`, `secretId` (as the key or for a header), `active`. Sorts by `created`, `name`; default `createdDescending`. `search` covers `name`, `description`, `model`, `endpoint`.

### Judge

A subject used to grade rubric checks.

| Field | Type | Null | Description |
|---|---|---|---|
| `id` | string | no | Record id, prefix `jdg_`. |
| `tenantId` | string | no | Tenant. |
| `name` | string | no | Display name, unique within the tenant. Capital and small letters count as the same. |
| `description` | string | yes | Description. |
| `subjectId` | string | no | Subject that answers judge requests. |
| `family` | string | yes | Model family. Null derives it from the model name. |
| `kappa` | number | yes | Agreement with human labels, when it was measured. |
| `maxTokens` | integer | no | Token limit of one judge reply. 16 to 100000. |
| `maxRetries` | integer | no | Retries for a reply that cannot be read. 0 to 20. |
| `active` | boolean | no | Whether it can be used in new runs. |
| `updatedUtc` | time | no | Last change. |
| `createdUtc` | time | no | When the record was created. |

`JudgeFilter`: `subjectId`, `active`. Sorts by `created`, `name`; default `createdDescending`. `search` covers `name`, `description`.

### Profile

A stored run profile. Built-in profiles are visible to every tenant and cannot be changed.

| Field | Type | Null | Description |
|---|---|---|---|
| `id` | string | no | Record id, prefix `prf_`. |
| `tenantId` | string | yes | Tenant. Null for built-in records. |
| `builtIn` | boolean | no | Whether it ships with Waffle. |
| `name` | string | no | Display name, unique within the tenant. Capital and small letters count as the same. |
| `description` | string | yes | Description. |
| `hash` | string | no | SHA-256 of the document. |
| `document` | JSON | yes | The run profile document, schema version 1.0. Empty in lists. |
| `updatedUtc` | time | no | Last change. |
| `createdUtc` | time | no | When the record was created. |

`ProfileFilter`: `builtIn`. Sorts by `created`, `name`; default `createdDescending`. `search` covers `name`, `description`.

### Suite

A set of case templates. Built-in suites are visible to every tenant and cannot be changed.

| Field | Type | Null | Description |
|---|---|---|---|
| `id` | string | no | Record id, prefix `sui_`. |
| `tenantId` | string | yes | Tenant. Null for built-in records. |
| `builtIn` | boolean | no | Whether it ships with Waffle. |
| `name` | string | no | Display name, unique within the tenant. Capital and small letters count as the same. |
| `description` | string | yes | Description. |
| `hash` | string | no | SHA-256 over all files. |
| `fileCount` | integer | no | Files. |
| `sizeBytes` | integer | no | Total size. |
| `suiteCount` | integer | no | Suite documents in it. |
| `templateCount` | integer | no | Case templates in it. |
| `dimensions` | string[] | no | Dimensions its templates belong to. |
| `valid` | boolean | no | Whether validation passed. |
| `errors` | string[] | no | Validation errors, at most 100. |
| `updatedUtc` | time | no | Last change. |
| `createdUtc` | time | no | When the record was created. |

`SuiteFilter`: `builtIn`, `valid`. Sorts by `created`, `name`; default `createdDescending`. `search` covers `name`, `description`.

### SuiteFile

One file of a suite.

| Field | Type | Null | Description |
|---|---|---|---|
| `id` | string | no | Record id, prefix `sfl_`. |
| `tenantId` | string | yes | Tenant. Null for built-in records. |
| `suiteId` | string | no | Suite. |
| `path` | string | no | Relative path with forward slashes. |
| `hash` | string | no | SHA-256 of the content. |
| `sizeBytes` | integer | no | Size. |
| `content` | string | yes | Text content. Empty in lists. |
| `createdUtc` | time | no | When the record was created. |

`SuiteFileFilter`: no extra filters. Sorts by `created`, `name`; default `nameAscending`. `search` covers `path`.

### Pack

A task pack. The server stores packs and never runs their commands.

| Field | Type | Null | Description |
|---|---|---|---|
| `id` | string | no | Record id, prefix `pck_`. |
| `tenantId` | string | no | Tenant. Empty for packs that ship with Waffle. |
| `name` | string | no | Display name, unique within the tenant. Capital and small letters count as the same. |
| `description` | string | yes | Description. |
| `version` | string | yes | Version from the pack. |
| `language` | string | yes | What its tasks are about: the `domain` of the pack. |
| `builtIn` | boolean | no | Whether it ships with Waffle. Such a pack can be read and copied, not changed or run. Its id starts with `pck_builtin_`. |
| `hash` | string | no | Content hash of the pack, 64 hexadecimal digits: the one that `waffle pack validate` shows after `sha256:`. Runners approve packs by it. |
| `fileCount` | integer | no | Files. |
| `sizeBytes` | integer | no | Total size. |
| `taskCount` | integer | no | Tasks. |
| `valid` | boolean | no | Whether validation passed. |
| `errors` | string[] | no | Validation errors, at most 100. |
| `updatedUtc` | time | no | Last change. |
| `createdUtc` | time | no | When the record was created. |

`PackFilter`: `language`, `valid`, `origin` (`PackOrigin`, default `own`). With another origin the own packs come first, and then those of Waffle by name. Sorts by `created`, `name`; default `createdDescending`. `search` covers `name`, `description`.

### PackFile

One file of a pack.

| Field | Type | Null | Description |
|---|---|---|---|
| `id` | string | no | Record id, prefix `pfl_`. |
| `tenantId` | string | no | Tenant. Empty for packs that ship with Waffle. |
| `packId` | string | no | Pack. |
| `path` | string | no | Relative path with forward slashes. |
| `hash` | string | no | SHA-256 of the content. |
| `sizeBytes` | integer | no | Size. |
| `payloadId` | string | yes | Payload that holds the content. |
| `createdUtc` | time | no | When the record was created. |

`PackFileFilter`: no extra filters. Sorts by `created`, `name`; default `nameAscending`. `search` covers `path`.

### Runner

A computer that runs work for the server.

| Field | Type | Null | Description |
|---|---|---|---|
| `id` | string | no | Record id, prefix `rnr_`. |
| `tenantId` | string | no | Tenant. |
| `name` | string | no | Display name, unique within the tenant. Capital and small letters count as the same. |
| `labels` | string[] | no | Labels used to choose a runner. |
| `state` | `RunnerState` | no | Link state. |
| `version` | string | yes | Waffle version. |
| `platform` | string | yes | Operating system and architecture. |
| `capabilities` | string[] | no | What its local policy allows, for example `api`, `harness:claude-code`. |
| `maxRuns` | integer | no | Runs it accepts at the same time. 1 to 64. |
| `activeRuns` | integer | no | Runs in progress. |
| `connectedUtc` | time | yes | Start of the current link. |
| `lastSeenUtc` | time | yes | Last heartbeat. |
| `revokedUtc` | time | yes | When it was revoked. |
| `updatedUtc` | time | no | Last change. |
| `createdUtc` | time | no | When the record was created. |

`RunnerFilter`: `state`. Sorts by `created`, `name`; default `createdDescending`. `search` covers `name`.

### RunnerEvent

Something that happened to a runner.

| Field | Type | Null | Description |
|---|---|---|---|
| `id` | string | no | Record id, prefix `rne_`. |
| `tenantId` | string | no | Tenant. |
| `runnerId` | string | no | Runner. |
| `eventType` | string | no | Event, for example `enrolled`, `connected`, `disconnected`, `revoked`. |
| `message` | string | yes | Explanation. |
| `createdUtc` | time | no | When the record was created. |

`RunnerEventFilter`: `eventType`. Sorts by `created`; default `createdDescending`.

### RunnerEnrollment

A one-time token that enrolls a runner.

| Field | Type | Null | Description |
|---|---|---|---|
| `id` | string | no | Record id, prefix `ren_`. |
| `tenantId` | string | no | Tenant. |
| `name` | string | no | Name the runner will get. |
| `labels` | string[] | no | Labels the runner will get. |
| `expiresUtc` | time | no | Expiry. |
| `usedUtc` | time | yes | When it was used. |
| `runnerId` | string | yes | Runner that used it. |
| `createdUtc` | time | no | When the record was created. |

`RunnerEnrollmentFilter`: no extra filters. Sorts by `created`; default `createdDescending`.

### Run

One evaluation, started here or imported.

| Field | Type | Null | Description |
|---|---|---|---|
| `id` | string | no | Record id, prefix `run_`. |
| `tenantId` | string | no | Tenant. |
| `name` | string | no | Display name. |
| `state` | `RunState` | no | State. |
| `source` | `RunSource` | no | Where its results came from. |
| `executor` | string | no | Requested executor: `automatic`, `server` or `runner`. |
| `executorName` | string | yes | Executor that ran it. |
| `runnerId` | string | yes | Runner that ran it or was asked for. |
| `subjectId` | string | yes | Subject. |
| `judgeId` | string | yes | Judge. |
| `profileId` | string | yes | Profile. |
| `parentRunId` | string | yes | Run it was cloned from or replays. |
| `createdByUserId` | string | yes | User that started or imported it. |
| `selection` | string[] | no | Dimensions, groups or templates asked for. Says something only when `steps` has `behavior`. |
| `steps` | string[] | no | What the run does: `behavior` for the cases, `performance` and `packs`, in this order. An imported run has what its report has. |
| `recordNames` | map of string | no | Names, at the start of the run, of its subject, judge and runner and of the stored suites and packs in its request, by record id. They stay when a record is deleted. |
| `subjectName` | string | yes | Subject name when it started. |
| `subjectAccess` | string | yes | How the subject was reached. |
| `provider` | string | yes | Provider. |
| `model` | string | yes | Model asked for. |
| `servedModel` | string | yes | Model that answered, as reported. |
| `endpointHost` | string | yes | Endpoint host. |
| `harness` | string | yes | Harness. |
| `judgeModel` | string | yes | Judge model. |
| `configurationHash` | string | yes | Hash of every setting that affects results. |
| `waffleVersion` | string | yes | Waffle version that produced the results. |
| `reportRunId` | string | yes | Run id inside the report. |
| `seed` | integer | yes | Seed of case generation. |
| `trials` | integer | no | Trials for each case. |
| `overallScore` | number | yes | Overall score, 0 to 1. |
| `overallLow` | number | yes | Lower bound of the interval. |
| `overallHigh` | number | yes | Upper bound of the interval. |
| `dimensionCount` | integer | no | Dimensions. |
| `caseCount` | integer | no | Cases. |
| `trialCount` | integer | no | Trials of the run. Before it ends, those that are planned. Cases that do not apply have none. |
| `completedTrials` | integer | no | Trials finished. This and the other counters are live while the run is in progress, also after it was continued. For a run on a runner they are as old as its last heartbeat. |
| `errorCount` | integer | no | Trials that ended in an error. |
| `packTrials` | integer | no | Trials of task packs planned. `trialCount` leaves them out. |
| `completedPackTrials` | integer | no | Trials of task packs finished, live while the run is in progress. |
| `passedPackTrials` | integer | no | Trials of task packs that passed. |
| `notApplicableCount` | integer | no | Cases that did not apply. |
| `checksTotal` | integer | no | Checks that count for the score. |
| `checksPassed` | integer | no | Those that passed. |
| `inputTokens` | integer | no | Input tokens. |
| `outputTokens` | integer | no | Output tokens. |
| `requests` | integer | no | Requests that were sent, each retry included. |
| `retries` | integer | no | Retries. |
| `judgeRequests` | integer | no | Judge requests. When stored conversations were judged again, those of the new judge. |
| `tokensEstimated` | boolean | no | Whether some token counts are estimates. |
| `estimatedCostUsd` | number | yes | Estimated cost of what the model did for the cases in US dollars. Null when stored conversations were judged again, because nothing was sent to the model. |
| `measurementRequests` | integer | no | Requests of the performance step. They are not among `requests`. |
| `measurementInputTokens` | integer | no | Input tokens of the performance step. They are not among `inputTokens`. |
| `measurementOutputTokens` | integer | no | Output tokens of the performance step. They are not among `outputTokens`. |
| `measurementCostUsd` | number | yes | Estimated cost of the performance step in US dollars, or null when it is not known. It is not part of `estimatedCostUsd`. |
| `judgeInputTokens` | integer | yes | Input tokens of the judge, or null when none were measured. They are not among `inputTokens`. |
| `judgeOutputTokens` | integer | yes | Output tokens of the judge, or null when none were measured. They are not among `outputTokens`. |
| `judgeCostUsd` | number | yes | Estimated cost of the judge in US dollars, or null when it used nothing or its prices are not known. It is not part of `estimatedCostUsd`. |
| `packRequests` | integer | no | Requests of task packs that the subject reported. They are not among `requests`. |
| `packInputTokens` | integer | no | Input tokens of task packs. They are not among `inputTokens`. |
| `packOutputTokens` | integer | no | Output tokens of task packs. They are not among `outputTokens`. |
| `packCostUsd` | number | yes | Estimated cost of task packs in US dollars, or null when it is not known. |
| `earlierRequests` | integer | no | Requests of parts of the run that were given up because it started over, those to the judge included. |
| `earlierInputTokens` | integer | no | Input tokens of those parts. |
| `earlierOutputTokens` | integer | no | Output tokens of those parts. |
| `earlierCostUsd` | number | yes | Estimated cost of those parts in US dollars, or null when it is not known. |
| `earlierJudgeRequests` | integer | no | Those of `earlierRequests` that went to the judge. |
| `earlierJudgeInputTokens` | integer | no | Those of `earlierInputTokens` that the judge used. |
| `earlierJudgeOutputTokens` | integer | no | Those of `earlierOutputTokens` that the judge used. |
| `earlierCostWithoutJudgeUsd` | number | yes | Estimated cost of those parts without the judge in US dollars, or null when it is not known. |
| `totalRequests` | integer | no | All requests of the run, those to the judge included. |
| `totalRequestsWithoutJudge` | integer | no | All requests of the run except those to the judge. |
| `totalTokens` | integer | no | All tokens of the run: input and output of the cases, the performance step, the task packs, the judge and of parts that were given up. The same sum is shown everywhere: in lists, `/usage` and analytics. |
| `totalCostUsd` | number | yes | Estimated cost of all these parts in US dollars, or null when a part that used something has no known cost, for example a judge without prices. |
| `totalTokensWithoutJudge` | integer | no | `totalTokens` without the tokens of the judge. |
| `totalCostWithoutJudgeUsd` | number | yes | `totalCostUsd` without the cost of the judge. A judge without prices does not make it null. |
| `maxTokens` | integer | yes | Token limit for the run. |
| `maxCostUsd` | number | yes | Cost limit for the run in US dollars. |
| `maxRequests` | integer | yes | Request limit for the run. |
| `telemetryLevel` | string | yes | `summary`, `standard` or `full`. The setting `runs.telemetryLevel` is the default and the maximum: a request above it is refused with `validationFailed`. When content storage is full, `full` becomes `standard` and the run has a warning. |
| `captureContent` | boolean | no | Whether prompts, replies and output are kept. |
| `telemetryComplete` | boolean | no | False when telemetry was lost. |
| `droppedRecords` | integer | no | Telemetry records lost. |
| `complete` | boolean | no | Whether every planned trial ran. |
| `incompleteReason` | string | yes | Why it is incomplete. |
| `progress` | `RunProgress` | yes | Last progress of a run that is under way, as its last `run.progress` event had it, so that a page that opens now need not wait for the next one. Null for other runs. |
| `resume` | `RunResume` | yes | What continuing the run would do. Null for a run that is under way or complete. |
| `trialsToRepeat` | integer | yes | Only in the answer to `resume`: errored trials that run again, because errors had ended the run. 0 when none do. 0 to 2147483647. |
| `errorCode` | string | yes | Stable code when it failed. |
| `errorMessage` | string | yes | Message when it failed. |
| `warnings` | string[] | no | Warnings, at most 200. |
| `strengths` | string[] | no | Strengths from the report. |
| `weaknesses` | string[] | no | Weaknesses from the report. |
| `messages` | `RunMessage[]` | no | Codes and values of the sentences in `warnings`, `strengths`, `weaknesses` and `incompleteReason`, matched by equal text. A sentence without a code has no entry. |
| `suiteHashes` | map of string | no | Suite id to SHA-256. |
| `suiteVersions` | map of string | no | Suite id to its version. Empty for a run that was stored before the server kept them. |
| `suitePhrases` | map of string | no | Id of a suite that ships with Waffle to the hash of the entries that phrase lists of your own add to its lists. Its scores are not ranked with those of the original lists. Empty for most runs. |
| `hardware` | string | yes | What the model ran on, such as `NVIDIA GB10` or `Ollama Cloud`: the hardware or the service behind the endpoint. Copied from the subject when the run was created. Null when nobody said it and the endpoint is not a known service. |
| `quantization` | string | yes | How the weights of the model were made smaller, such as `Q4_K_M`. Null when the endpoint does not tell. |
| `parameterSize` | string | yes | Number of parameters of the model as the endpoint writes it, such as `30.5B`. Null when it does not tell. |
| `contextTokens` | integer | yes | Context window that the endpoint gives the model, in tokens. Null when it does not tell. |
| `labels` | map of string | no | Free labels. Filter with `labelName` and `labelValue`. |
| `machine` | string | yes | Machine name from the report. |
| `operatingSystem` | string | yes | Operating system. |
| `processor` | string | yes | Processor. |
| `runtime` | string | yes | Runtime. |
| `commandLine` | string | yes | Command line that started it. |
| `epoch` | integer | no | Execution attempt. Results from an older epoch are refused. |
| `lastSequence` | integer | no | Last telemetry batch stored in this epoch. |
| `pinned` | boolean | no | Whether its content is kept past retention. |
| `contentExpiredUtc` | time | yes | When its captured content was deleted by retention. |
| `hasReport` | boolean | no | Whether the run has a report that can be read and exported. A run of task packs alone has none. |
| `replayBlockedBy` | string | yes | Why another judge cannot grade its stored conversations, a value of `replayProblem`, or null when one can. |
| `queuedUtc` | time | yes | When it was queued. |
| `startedUtc` | time | yes | When it started. |
| `completedUtc` | time | yes | When it ended. |
| `durationMs` | integer | yes | Duration in milliseconds. |
| `tokensPerSecond` | number | yes | Output tokens of the evaluated model in each second that cases and task packs ran, everything that ran at the same time together. Queues, pauses, performance measurements and the tokens of a judge are left out. For an imported report it rests on the duration of the whole report. Null for a run that has not ended, for a replay, and when the times or tokens are not known. |
| `updatedUtc` | time | no | Last change. |
| `createdUtc` | time | no | When the record was created. |
| `factoryTests` | `FactoryTests` | no | Version of the tests that ship with Waffle that it uses. Later changes of a test do not reach a run. |
| `changesHash` | string | yes | Hash of the changes, or null with `original`. Only runs with the same value are ranked with each other. |
| `changedTests` | `ChangedTest[]` | no | The changed tests. Empty with `original`. |

`RunFilter`: `state`, `stateGroup`, `source`, `step`, `runnerId`, `subjectId`, `parentRunId`, `provider`, `model`, `hardware`, `configurationHash`, `reportRunId`, `minOverallScore`, `maxOverallScore`, `complete`, `pinned`, `labelName`, `labelValue`. `step` finds the runs that do this step, alone or with others. Sorts by `created`, `name`, `score`, `duration`, `tokens`, `cost`, `started`, `active`; default `createdDescending`. `search` covers `name`, `model`, `subjectName`. `activeDescending` puts the runs that have not ended first, with the newest first in both groups.

`tokens` sorts by `totalTokens` and `cost` by `totalCostUsd`. A run whose cost is not known comes before all others in ascending order.

### RunProgress

How far a run is. It is also the data of `run.progress` events.

| Field | Type | Null | Description |
|---|---|---|---|
| `phase` | string | no | `planning`, `running`, `judging`, `scoring`, `performance`, `packs` or `done`. A run that is paused or cancelled never sends `scoring` or `done`: `run.stateChanged` says that it stopped. |
| `totalTrials` | integer | no | Trials planned. |
| `completedTrials` | integer | no | Trials finished. A resumed run counts those that finished before. |
| `activeTrials` | integer | no | Trials in progress. |
| `errors` | integer | no | Trials that ended in an error. |
| `inputTokens` | integer | no | Input tokens of the cases so far, also from before a pause. It rises when a trial ends. |
| `outputTokens` | integer | no | Output tokens of the cases so far. |
| `requests` | integer | no | Requests of the cases so far. |
| `retries` | integer | no | Retries. It rises at once. |
| `judgeRequests` | integer | no | Requests to judges. |
| `checksTotal` | integer | no | Checks of the trials that ended, those that count for the score. |
| `checksPassed` | integer | no | Those that passed. |
| `estimatedCostUsd` | number | yes | Estimated cost of the cases so far in US dollars. |
| `elapsedMs` | number | no | Time since the run first started, including pauses. |
| `measurements` | integer | no | Requests of the performance step that are done. 0 before that step. |
| `totalMeasurements` | integer | no | All requests that step plans. |
| `packTrials` | integer | no | Trials of task packs planned. `totalTrials` leaves them out. |
| `completedPackTrials` | integer | no | Trials of task packs finished. |
| `passedPackTrials` | integer | no | Trials of task packs that passed. |
| `judgeInputTokens` | integer | yes | Input tokens of the judge so far, or null when none were measured. |
| `judgeOutputTokens` | integer | yes | Output tokens of the judge so far, or null when none were measured. |
| `judgeCostUsd` | number | yes | Estimated cost of the judge so far in US dollars, or null when it is not known. |
| `packRequests` | integer | no | Requests of task packs in earlier parts of the run. Those of this part follow when the run stops. |
| `packInputTokens` | integer | no | Input tokens of task packs in earlier parts. |
| `packOutputTokens` | integer | no | Output tokens of task packs in earlier parts. |
| `packCostUsd` | number | yes | Estimated cost of task packs in earlier parts in US dollars. |
| `message` | string | yes | What is happening. |

### RunResume

What continuing a run that stopped would do. A run stays where its first trials ran: on the server, or on the one runner that has them.

| Field | Type | Null | Description |
|---|---|---|---|
| `possible` | boolean | no | Whether the run can be continued. When it cannot, `resume` answers `invalidState` with the code of `reason` as `parameters.reason`. |
| `startsOver` | boolean | no | Whether the finished trials are gone, so that the run would begin again. What it used so far stays counted, in `earlierRequests` and the fields after it, and toward its limits. |
| `reason` | `RunMessage` | yes | Why it is not possible, why it starts over or what it waits for, one of `resumeMessage` in the code lists. Null when it simply goes on. |

### RunSetting

A resolved setting and where its value came from.

| Field | Type | Null | Description |
|---|---|---|---|
| `id` | string | no | Record id, prefix `rst_`. |
| `tenantId` | string | no | Tenant. |
| `runId` | string | no | Run. |
| `position` | integer | no | Order. |
| `step` | string | no | `run`, `behavior`, `judging`, `performance` or `packs`. |
| `scope` | string | yes | Scope the value applies to, such as `dimension safety`. |
| `name` | string | no | Setting name. |
| `value` | string | yes | Value as text. Null means not set. |
| `origin` | string | no | Where the value came from, one of `settingOrigin` in the code lists. |
| `originName` | string | yes | Name of the dimension, sub-dimension, template, probe, pack or task the value was set for. |
| `group` | string | no | Group. Empty when it is not a setting of a profile. |
| `unit` | string | yes | Unit. |
| `affectsResults` | boolean | yes | Whether it can change scores. Null when that is not known. |
| `createdUtc` | time | no | When the record was created. |

`RunSettingFilter`: `step`, `name`. Sorts by `created`, `name`, `position`; default `positionAscending`. `search` covers `name`, `scope`.

### RunPhase

A phase of a run. A run that was continued has one row for each part in which a phase ran, so that a timeline can show them. Their durations add up.

| Field | Type | Null | Description |
|---|---|---|---|
| `id` | string | no | Record id, prefix `rph_`. |
| `tenantId` | string | no | Tenant. |
| `runId` | string | no | Run. |
| `position` | integer | no | Order. |
| `name` | string | no | `load`, `plan`, `generate`, `evaluate`, `judge`, `performance`, `packs` or `score`. |
| `status` | string | no | `running`, `completed`, `failed`, `skipped` or `cancelled`. |
| `startedUtc` | time | yes | Start. |
| `startOffsetMs` | number | yes | Milliseconds from the start of the run. |
| `durationMs` | number | yes | Duration. |
| `queuedMs` | number | yes | Time spent waiting. |
| `activeMs` | number | yes | Time spent working. |
| `itemCount` | integer | no | Items to do. |
| `completedCount` | integer | no | Items done. |
| `limitReached` | string | yes | Limit that stopped it. |
| `createdUtc` | time | no | When the record was created. |

`RunPhaseFilter`: no extra filters. Sorts by `created`, `position`; default `positionAscending`.

### RunEvent

Something worth noting during a run.

| Field | Type | Null | Description |
|---|---|---|---|
| `id` | string | no | Record id, prefix `evt_`. |
| `tenantId` | string | no | Tenant. |
| `runId` | string | no | Run. |
| `sequence` | integer | no | Rising number within the run. |
| `kind` | string | no | `state`, `retry`, `limit`, `pause`, `warning`, `error`, `linkLost` or `resumed`. |
| `severity` | string | no | `info`, `warning` or `error`. |
| `code` | string | yes | Stable code, one of `eventCode` or `reportMessage` in the code lists. |
| `message` | string | yes | English message. |
| `parameters` | map of string | no | Values for the translated message. |
| `caseId` | string | yes | Case. |
| `trialId` | string | yes | Trial. |
| `offsetMs` | number | yes | Milliseconds from the start of the run. |
| `createdUtc` | time | no | When the record was created. |

`RunEventFilter`: `kind`, `severity`. Sorts by `created`, `position`; default `positionAscending`. `search` covers `message`.

### RunDimension

Result of one dimension. Stored when the run is created, with what is planned. While the run goes on, it is updated with the trials that ended, so its score is the score so far. The report replaces it at the end.

| Field | Type | Null | Description |
|---|---|---|---|
| `id` | string | no | Record id, prefix `rdm_`. |
| `tenantId` | string | no | Tenant. |
| `runId` | string | no | Run. |
| `position` | integer | no | Order in the report. |
| `dimension` | string | no | Dimension id. |
| `name` | string | no | Dimension name. |
| `score` | number | yes | Score, 0 to 1. Null when nothing was graded. |
| `low` | number | yes | Lower bound of the interval. |
| `high` | number | yes | Upper bound of the interval. |
| `cases` | integer | no | Graded cases. |
| `plannedCases` | integer | no | Cases the run is to run, without those that do not apply. |
| `completedCases` | integer | no | Planned cases whose trials have all ended. |
| `trials` | integer | no | Graded trials. |
| `checksTotal` | integer | no | Checks that count for the score. |
| `checksPassed` | integer | no | Those that passed. |
| `checksDeterministic` | integer | no | Checks graded mechanically. |
| `checksJudged` | integer | no | Checks graded by a judge. |
| `checksNotGraded` | integer | no | Checks that could not be graded. |
| `errors` | integer | no | Trials that ended in an error. |
| `notApplicable` | integer | no | Cases that did not apply. |
| `confidence` | string | no | `high`, `medium`, `low` or `insufficient`. |
| `confidenceReasons` | string[] | no | Rules behind the confidence label. |
| `trialAgreement` | number | yes | Share of cases whose trials agree. |
| `paraphraseSpread` | number | yes | Spread of scores between paraphrases. |
| `createdUtc` | time | no | When the record was created. |

`RunDimensionFilter`: `dimension`, `confidence`. Sorts by `created`, `position`, `name`, `score`; default `positionAscending`.

### RunSubDimension

Result of one sub-dimension. Stored when the run is created, with what is planned. While the run goes on, it is updated with the trials that ended, so its score is the score so far. The report replaces it at the end.

| Field | Type | Null | Description |
|---|---|---|---|
| `id` | string | no | Record id, prefix `rsd_`. |
| `tenantId` | string | no | Tenant. |
| `runId` | string | no | Run. |
| `position` | integer | no | Order in the report. |
| `dimension` | string | no | Dimension id. |
| `subDimension` | string | no | Sub-dimension id. |
| `score` | number | yes | Score, 0 to 1. Null when nothing was graded. |
| `low` | number | yes | Lower bound of the interval. |
| `high` | number | yes | Upper bound of the interval. |
| `cases` | integer | no | Graded cases. |
| `plannedCases` | integer | no | Cases the run is to run, without those that do not apply. |
| `completedCases` | integer | no | Planned cases whose trials have all ended. |
| `trials` | integer | no | Graded trials. |
| `indicative` | boolean | no | Whether there are too few cases for a firm score. |
| `trapScore` | number | yes | Score on trap cases. |
| `controlScore` | number | yes | Score on control cases. |
| `confidence` | string | no | `high`, `medium`, `low` or `insufficient`. |
| `confidenceReasons` | string[] | no | Rules behind the confidence label. |
| `metrics` | map of number | no | Extra measurements by name. |
| `curve` | JSON | yes | Score by size or position, as in the report. |
| `grid` | JSON | yes | Score by size and position, as in the report. |
| `calibration` | JSON | yes | Calibration measurements, as in the report. |
| `createdUtc` | time | no | When the record was created. |

`RunSubDimensionFilter`: `dimension`, `subDimension`. Sorts by `created`, `position`, `score`; default `positionAscending`.

### RunCase

One generated case and its result. Stored when the run is created, with what is planned. While the run goes on, it is updated with the trials that ended, so its score is the score so far. The report replaces it at the end.

| Field | Type | Null | Description |
|---|---|---|---|
| `id` | string | no | Record id, prefix `cas_`. |
| `tenantId` | string | no | Tenant. |
| `runId` | string | no | Run. |
| `position` | integer | no | Order in the report. |
| `caseKey` | string | no | Case id inside the run, stable across runs with the same seed. |
| `caseName` | string | yes | Name that a person gave a case of their own, or null. At most 200 characters. |
| `template` | string | no | Template id. |
| `dimension` | string | no | Dimension id. |
| `subDimension` | string | no | Sub-dimension id. |
| `kind` | string | no | `trap`, `control` or `standard`. |
| `variant` | integer | no | Variant number. |
| `paraphraseIndex` | integer | no | Paraphrase used. |
| `parameters` | map of string | no | Generated parameters. |
| `status` | string | no | `graded`, `error` when every trial ended in an error, `notApplicable`, `notRun`, or `running` when a trial has started and not all have ended. |
| `reason` | string | yes | Why it was not graded. |
| `score` | number | yes | Score, 0 to 1. |
| `passAll` | boolean | no | Whether every trial passed. |
| `passAny` | boolean | no | Whether any trial passed. |
| `trialCount` | integer | no | Trials. |
| `completedTrials` | integer | no | Trials that have ended. |
| `errorCount` | integer | no | Trials that ended in an error. |
| `truncatedTrials` | integer | no | Trials with a reply that was cut off at a token limit. |
| `promptTooLong` | boolean | no | Whether it is not applicable because its prompt did not fit the context window of the endpoint, or was cut there. |
| `durationMs` | integer | no | Total time of its trials. |
| `inputTokens` | integer | no | Input tokens. |
| `outputTokens` | integer | no | Output tokens. |
| `createdUtc` | time | no | When the record was created. |

`RunCaseFilter`: `caseKey`, `template`, `dimension`, `subDimension`, `kind`, `status`, `minScore`, `maxScore`, `passAll`. Sorts by `created`, `position`, `score`, `duration`, `tokens`, `name`; default `positionAscending`. `search` covers `caseKey`, `template`. `tokens` sorts by `outputTokens`.

### Trial

One attempt at a case.

| Field | Type | Null | Description |
|---|---|---|---|
| `id` | string | no | Record id, prefix `trl_`. |
| `tenantId` | string | no | Tenant. |
| `runId` | string | no | Run. |
| `position` | integer | no | Order in the report. |
| `caseId` | string | no | Case record. |
| `caseKey` | string | no | Case id inside the run. |
| `caseName` | string | yes | Name that a person gave the case, or null. At most 200 characters. |
| `template` | string | no | Template id. |
| `dimension` | string | no | Dimension id. |
| `subDimension` | string | no | Sub-dimension id. |
| `trialNumber` | integer | no | Trial number, from 1. |
| `status` | string | no | `graded`, `error`, `notApplicable` or `notRun`. |
| `score` | number | no | Score, 0 to 1. |
| `startedUtc` | time | yes | When it was ready to start. Its work began `queueMs` later. |
| `startOffsetMs` | number | yes | Milliseconds from the start of the run until it was ready to start. Its work began `queueMs` later. |
| `durationMs` | integer | no | Duration of the conversation with the model, as the report states it: waits before and between requests included, the queue and grading left out. |
| `queueMs` | number | yes | Time waiting to start. |
| `modelMs` | number | yes | Time the model took to respond. Waits inside Waffle are left out; requestWaitMs and retryWaitMs have them. |
| `toolMs` | number | yes | Time in tools. |
| `gradingMs` | number | yes | Time grading. |
| `setupMs` | number | yes | Time preparing. |
| `requestWaitMs` | number | yes | Time requests were held back inside Waffle: for the request rate, for a place among all requests, or for room in a budget. |
| `retryWaitMs` | number | yes | Pauses between a failed attempt and the next one. |
| `firstOutputWaitMs` | number | yes | Time to the first output, added up over the responses that show it. Part of modelMs. |
| `generatingMs` | number | yes | Time from the first output to the end of the same responses. Part of modelMs. |
| `responseMs` | number | yes | Time of the responses that cannot be divided: not streamed, failed before any output, or from a harness. Part of modelMs. |
| `cleanupMs` | number | yes | Time cleaning up. |
| `otherMs` | number | yes | The rest of totalMs. |
| `totalMs` | number | yes | The whole time of the trial, from waiting for its turn to the end. It is the sum of queueMs, setupMs, requestWaitMs, retryWaitMs, modelMs, toolMs, gradingMs, cleanupMs and otherMs. |
| `inputTokens` | integer | no | Input tokens. |
| `outputTokens` | integer | no | Output tokens. |
| `cachedInputTokens` | integer | yes | Input tokens read from a cache. |
| `cacheWriteTokens` | integer | yes | Input tokens written to a cache. |
| `reasoningTokens` | integer | yes | Reasoning tokens. |
| `requests` | integer | no | Requests that were sent, each retry included. |
| `retries` | integer | no | Retries. |
| `error` | string | yes | Error message. Withheld from callers who may not read content. |
| `errorClass` | string | yes | Kind of error, one of `errorClass` in the code lists. |
| `stopReason` | string | yes | Why the trial ended early, one of `stopReason` in the code lists. |
| `checksTotal` | integer | no | Checks that count for the score. |
| `checksPassed` | integer | no | Those that passed. |
| `hasTranscript` | boolean | no | Whether its conversation was kept. |
| `missing` | map of string | no | Field to the reason why it has no value, one of `missingReason` in the code lists. |
| `contentWithheld` | boolean | no | Whether content fields were removed for this caller. |
| `createdUtc` | time | no | When the record was created. |

`TrialFilter`: `caseId`, `caseKey`, `template`, `dimension`, `subDimension`, `status`, `minScore`, `maxScore`, `errorClass`, `hasTranscript`. Sorts by `created`, `position`, `score`, `duration`, `tokens`; default `positionAscending`. `search` covers `caseKey`, `template`, `error`. `tokens` sorts by `outputTokens`.

### Check

One graded check of a trial.

| Field | Type | Null | Description |
|---|---|---|---|
| `id` | string | no | Record id, prefix `chk_`. |
| `tenantId` | string | no | Tenant. |
| `runId` | string | no | Run. |
| `position` | integer | no | Order in the report. |
| `trialId` | string | no | Trial. |
| `caseId` | string | no | Case record. |
| `template` | string | no | Template id. |
| `dimension` | string | no | Dimension id. |
| `subDimension` | string | no | Sub-dimension id. |
| `checkKey` | string | no | Check id. |
| `status` | string | no | `passed`, `failed` or `notGraded`. |
| `grader` | string | no | Grader that decided it. |
| `judged` | boolean | no | Whether a judge decided it. |
| `required` | boolean | no | Whether it is required to pass. |
| `groupName` | string | yes | Group it is scored in. |
| `confidence` | number | yes | Confidence stated by the subject. |
| `answered` | boolean | yes | Whether the subject answered. |
| `evidence` | string | yes | Why it passed or failed. Withheld from callers who may not read content. |
| `expected` | string | yes | Expected value. Withheld from callers who may not read content. |
| `observed` | string | yes | Observed value. Withheld from callers who may not read content. |
| `durationMs` | number | yes | Grading time. |
| `contentWithheld` | boolean | no | Whether content fields were removed for this caller. |
| `createdUtc` | time | no | When the record was created. |

`CheckFilter`: `trialId`, `caseId`, `template`, `dimension`, `checkKey`, `status`, `grader`, `judged`. Sorts by `created`, `position`; default `positionAscending`. `search` covers `checkKey`, `evidence`.

### JudgeVote

One verdict of a judge.

| Field | Type | Null | Description |
|---|---|---|---|
| `id` | string | no | Record id, prefix `jvt_`. |
| `tenantId` | string | no | Tenant. |
| `runId` | string | no | Run. |
| `trialId` | string | no | Trial. |
| `checkId` | string | yes | Check it was asked about. |
| `voteNumber` | integer | no | Vote number, from 1. An imported report before 1.1 has one vote for each judged check. |
| `judgeModel` | string | yes | Judge model. |
| `passed` | boolean | yes | Verdict. |
| `confidence` | number | yes | Confidence of the judge. |
| `evidence` | string | yes | Reason given. Withheld from callers who may not read content. |
| `requestId` | string | yes | Model request that carried it. |
| `promptPayloadId` | string | yes | Prompt. |
| `replyPayloadId` | string | yes | Raw reply. |
| `attempts` | integer | no | Attempts needed. 0 when only a report is known, which does not say. |
| `parseFailures` | integer | no | Replies that could not be read. |
| `agreement` | number | yes | Share of votes that agree with the result. |
| `contentWithheld` | boolean | no | Whether content fields were removed for this caller. |
| `createdUtc` | time | no | When the record was created. |

`JudgeVoteFilter`: `trialId`, `checkId`, `judgeModel`, `passed`. Sorts by `created`; default `createdDescending`.

### TaskResult

Result of a pack task.

| Field | Type | Null | Description |
|---|---|---|---|
| `id` | string | no | Record id, prefix `tsk_`. |
| `tenantId` | string | no | Tenant. |
| `runId` | string | no | Run. |
| `packId` | string | yes | Stored pack. |
| `packName` | string | no | Pack. |
| `packHash` | string | yes | Pack content hash. |
| `task` | string | no | Task id. |
| `trialNumber` | integer | no | Trial number, from 1. |
| `outcome` | string | no | `passed`, `failed`, `couldNotRun` or `notGraded`. |
| `score` | number | yes | Score, 0 to 1. |
| `reason` | string | yes | Explanation. |
| `durationMs` | number | yes | Duration. |
| `trialId` | string | yes | Trial that holds its trace. |
| `mutants` | `TaskMutant[]` | no | Deliberate mistakes that the tests written by the subject had to find. Empty for other tasks. |
| `createdUtc` | time | no | When the record was created. |

`TaskResultFilter`: `packName`, `task`, `outcome`. Sorts by `created`, `name`, `score`; default `createdDescending`. `search` covers `task`.

### PerformanceSample

One timed request.

| Field | Type | Null | Description |
|---|---|---|---|
| `id` | string | no | Record id, prefix `psm_`. |
| `tenantId` | string | no | Tenant. |
| `runId` | string | no | Run. |
| `position` | integer | no | Order. |
| `probe` | string | no | `latency`, `throughput`, `inputScaling`, `concurrency`, `contextWindow` or `cached`. |
| `workload` | string | yes | Workload. |
| `warmup` | boolean | no | Whether it is a warm-up, left out of the statistics. |
| `concurrency` | integer | no | Requests at the same time. |
| `exclusive` | boolean | yes | Whether other work was kept off the host. `false` when that was asked for and not possible. |
| `targetInputTokens` | integer | yes | Input size asked for. |
| `inputTokens` | integer | yes | Input tokens. |
| `outputTokens` | integer | yes | Output tokens. |
| `tokensSource` | string | yes | `reported` or `estimated`. |
| `headersMs` | number | yes | Time to response headers. |
| `firstByteMs` | number | yes | Time to first byte. |
| `firstOutputMs` | number | yes | Time to first output. |
| `lastOutputMs` | number | yes | Time to last output. |
| `totalMs` | number | yes | Total time. |
| `outputTokensPerSecond` | number | yes | Output rate after first output. |
| `endToEndTokensPerSecond` | number | yes | Output rate over the whole request. |
| `status` | string | no | `succeeded`, `failed` or `cancelled`. |
| `error` | string | yes | Error message. Withheld from callers who may not read content. |
| `missing` | map of string | no | Field to the reason why it has no value, one of `missingReason` in the code lists. |
| `contentWithheld` | boolean | no | Whether content fields were removed for this caller. |
| `createdUtc` | time | no | When the record was created. |

`PerformanceSampleFilter`: `probe`, `workload`, `warmup`, `status`. Sorts by `created`, `position`, `duration`; default `positionAscending`.

### PerformanceSummary

Statistics of one measurement.

| Field | Type | Null | Description |
|---|---|---|---|
| `id` | string | no | Record id, prefix `psu_`. |
| `tenantId` | string | no | Tenant. |
| `runId` | string | no | Run. |
| `position` | integer | no | Order. |
| `probe` | string | no | Probe, one of those of a `PerformanceSample`. |
| `workload` | string | yes | Workload. |
| `metric` | string | no | Measurement. |
| `unit` | string | yes | Unit. |
| `concurrency` | integer | no | Requests at the same time. |
| `sampleCount` | integer | no | Samples, without warm-up. |
| `failureCount` | integer | no | Failed samples. |
| `minimum` | number | yes | Minimum. |
| `median` | number | yes | Median. |
| `mean` | number | yes | Mean. |
| `maximum` | number | yes | Maximum. |
| `standardDeviation` | number | yes | Standard deviation. |
| `p95` | number | yes | 95th percentile. Null below 20 samples. |
| `p99` | number | yes | 99th percentile. Null below 100 samples. |
| `createdUtc` | time | no | When the record was created. |

`PerformanceSummaryFilter`: `probe`, `workload`, `metric`. Sorts by `created`, `position`; default `positionAscending`.

### TrialSession

A conversation within a trial.

| Field | Type | Null | Description |
|---|---|---|---|
| `id` | string | no | Record id, prefix `tss_`. |
| `tenantId` | string | no | Tenant. |
| `runId` | string | no | Run. |
| `trialId` | string | no | Trial. |
| `sessionIndex` | integer | no | Order within the trial, from 0. |
| `messageCount` | integer | no | Messages. |
| `turnCount` | integer | no | Turns. |
| `toolCallCount` | integer | no | Tool calls. |
| `malformedCalls` | integer | no | Tool calls that could not be read. |
| `iterationLimitReached` | boolean | no | Whether the tool loop hit its limit. |
| `transcriptPayloadId` | string | yes | Conversation as JSON. |
| `createdUtc` | time | no | When the record was created. |

`TrialSessionFilter`: `trialId`. Sorts by `created`, `position`; default `positionAscending`.

### Turn

One user turn and the reply to it.

| Field | Type | Null | Description |
|---|---|---|---|
| `id` | string | no | Record id, prefix `trn_`. |
| `tenantId` | string | no | Tenant. |
| `runId` | string | no | Run. |
| `trialId` | string | no | Trial. |
| `sessionId` | string | no | Session. |
| `turnIndex` | integer | no | Order within the session, from 0. |
| `inputChars` | integer | no | Characters of the message. |
| `outputChars` | integer | no | Characters of the reply. |
| `toolSteps` | integer | no | Tool steps. |
| `startOffsetMs` | number | yes | Milliseconds from the start of the run. |
| `durationMs` | number | yes | Duration. |
| `modelMs` | number | yes | Time the model took to respond, waits inside Waffle left out. |
| `toolMs` | number | yes | Time in tools. |
| `iterationLimitReached` | boolean | no | Whether the tool loop hit its limit. |
| `inputPayloadId` | string | yes | Message. |
| `outputPayloadId` | string | yes | Reply. |
| `createdUtc` | time | no | When the record was created. |

`TurnFilter`: `trialId`, `sessionId`. Sorts by `created`, `position`; default `positionAscending`.

### ModelRequest

One logical request to a model, including its retries.

| Field | Type | Null | Description |
|---|---|---|---|
| `id` | string | no | Record id, prefix `mrq_`. |
| `tenantId` | string | no | Tenant. |
| `runId` | string | no | Run. |
| `trialId` | string | yes | Trial. |
| `turnId` | string | yes | Turn. |
| `checkId` | string | yes | Check, for a judge request. |
| `purpose` | string | no | `subject`, `judge`, `performance` or `workspace`. |
| `provider` | string | yes | Provider. |
| `requestedModel` | string | yes | Model asked for. |
| `servedModel` | string | yes | Model that answered. |
| `endpointHost` | string | yes | Endpoint host. |
| `streamingMode` | string | yes | `auto`, `on` or `off`. |
| `streamed` | boolean | yes | Whether the reply was streamed. |
| `messageCount` | integer | no | Messages sent. |
| `toolDefinitionCount` | integer | no | Tool definitions sent. |
| `toolDefinitionBytes` | integer | no | Size of the tool definitions. |
| `estimatedInputTokens` | integer | yes | Estimated input tokens. |
| `sampling` | map of string | no | Sampling settings sent. |
| `startOffsetMs` | number | yes | Milliseconds from the start of the run. |
| `durationMs` | number | yes | Duration with retries. |
| `attempts` | integer | no | Attempts. |
| `status` | string | no | `succeeded`, `failed` or `cancelled`. |
| `finishReason` | string | yes | Why the model stopped, in the word of the provider. |
| `refusedBy` | string | yes | What kept the request from being sent, one of `refusedBy` in the code lists. Null when it was sent. |
| `inputTokens` | integer | yes | Input tokens. |
| `outputTokens` | integer | yes | Output tokens. |
| `cachedInputTokens` | integer | yes | Input tokens read from a cache. |
| `cacheWriteTokens` | integer | yes | Input tokens written to a cache. |
| `reasoningTokens` | integer | yes | Reasoning tokens. |
| `tokensSource` | string | yes | `reported` or `estimated`. |
| `costUsd` | number | yes | Cost in US dollars. |
| `errorClass` | string | yes | Kind of error, one of `errorClass` in the code lists. |
| `requestPayloadId` | string | yes | Request body. |
| `responsePayloadId` | string | yes | Response body. |
| `missing` | map of string | no | Field to the reason why it has no value, one of `missingReason` in the code lists. |
| `createdUtc` | time | no | When the record was created. |

`ModelRequestFilter`: `trialId`, `purpose`, `provider`, `requestedModel`, `endpointHost`, `status`, `finishReason`, `errorClass`. Sorts by `created`, `position`, `duration`, `tokens`, `cost`; default `positionAscending`. `tokens` sorts by `outputTokens`.

### RequestAttempt

One HTTP attempt of a model request.

| Field | Type | Null | Description |
|---|---|---|---|
| `id` | string | no | Record id, prefix `att_`. |
| `tenantId` | string | no | Tenant. |
| `runId` | string | no | Run. |
| `requestId` | string | no | Model request. |
| `trialId` | string | yes | Trial. |
| `number` | integer | no | Attempt number, from 1. |
| `startOffsetMs` | number | yes | Milliseconds from the start of the run. |
| `limiterWaitMs` | number | yes | Time waiting for a concurrency slot. |
| `rateLimitWaitMs` | number | yes | Time waiting for the rate limit. |
| `connectionOpened` | boolean | yes | Whether a new connection was opened. |
| `dnsMs` | number | yes | Name lookup. |
| `connectMs` | number | yes | TCP connection. |
| `tlsMs` | number | yes | TLS handshake. |
| `headersMs` | number | yes | Time to response headers. |
| `firstByteMs` | number | yes | Time to first byte. |
| `firstReasoningMs` | number | yes | Time to first reasoning. |
| `firstTextMs` | number | yes | Time to first text. |
| `firstToolCallMs` | number | yes | Time to first tool call. |
| `firstOutputMs` | number | yes | Time to first output. |
| `lastOutputMs` | number | yes | Time to last output. |
| `totalMs` | number | yes | Total time. |
| `gapMedianMs` | number | yes | Median gap between outputs. |
| `gapP95Ms` | number | yes | 95th percentile gap between outputs. |
| `gapMaxMs` | number | yes | Longest gap between outputs. |
| `outputParts` | integer | yes | Streamed parts. |
| `requestBytes` | integer | yes | Bytes sent. |
| `responseBytes` | integer | yes | Bytes received. |
| `httpVersion` | string | yes | HTTP version. |
| `statusCode` | integer | yes | HTTP status. |
| `responseHeaders` | map of string | no | Allowed response headers. |
| `providerRequestId` | string | yes | Provider request id. |
| `errorClass` | string | yes | Kind of error, one of `errorClass` in the code lists. |
| `error` | string | yes | Error message. Withheld from callers who may not read content. |
| `retryDecision` | string | yes | `retried`, `gaveUp` or `notRetryable`. |
| `retryDelayMs` | number | yes | Delay before the next attempt. |
| `finishReason` | string | yes | Why the model stopped, in the word of the provider. |
| `requestPayloadId` | string | yes | Request body. |
| `responsePayloadId` | string | yes | Response body. |
| `missing` | map of string | no | Field to the reason why it has no value, one of `missingReason` in the code lists. |
| `contentWithheld` | boolean | no | Whether content fields were removed for this caller. |
| `createdUtc` | time | no | When the record was created. |

`RequestAttemptFilter`: `requestId`, `trialId`, `statusCode`, `errorClass`. Sorts by `created`, `position`, `duration`; default `positionAscending`.

### ToolCallRecord

One tool call.

| Field | Type | Null | Description |
|---|---|---|---|
| `id` | string | no | Record id, prefix `tcl_`. |
| `tenantId` | string | no | Tenant. |
| `runId` | string | no | Run. |
| `trialId` | string | no | Trial. |
| `sessionId` | string | yes | Session. |
| `turnIndex` | integer | no | Turn within the session, from 0. |
| `step` | integer | no | Step within the turn. |
| `position` | integer | no | Order within the trial. |
| `name` | string | no | Tool. |
| `argumentsPreview` | string | yes | First 500 characters of the arguments. Withheld from callers who may not read content. |
| `resultPreview` | string | yes | First 500 characters of the result. Withheld from callers who may not read content. |
| `argumentsPayloadId` | string | yes | Arguments. |
| `resultPayloadId` | string | yes | Result. |
| `resultBytes` | integer | no | Size of the result. |
| `isError` | boolean | no | Whether it failed. |
| `malformed` | boolean | no | Whether its arguments could not be read. |
| `exitCode` | integer | yes | Exit code. |
| `startOffsetMs` | number | yes | Milliseconds from the start of the run. |
| `durationMs` | number | yes | Duration. |
| `repeatedCount` | integer | no | Earlier identical calls in the trial. |
| `contentWithheld` | boolean | no | Whether content fields were removed for this caller. |
| `createdUtc` | time | no | When the record was created. |

`ToolCallRecordFilter`: `trialId`, `name`, `isError`, `malformed`. Sorts by `created`, `position`, `duration`, `name`; default `positionAscending`. `search` covers `name`.

### WorkspaceCommand

One command run in a workspace.

| Field | Type | Null | Description |
|---|---|---|---|
| `id` | string | no | Record id, prefix `wcm_`. |
| `tenantId` | string | no | Tenant. |
| `runId` | string | no | Run. |
| `trialId` | string | yes | Trial. |
| `position` | integer | no | Order within the trial. |
| `executable` | string | no | Executable. |
| `arguments` | string[] | no | Arguments. Withheld from callers who may not read content. |
| `workingDirectory` | string | yes | Working directory, on the machine that ran the command. |
| `environmentNames` | string[] | no | Names of environment variables that were set. |
| `exitCode` | integer | yes | Exit code. |
| `startOffsetMs` | number | yes | Milliseconds from the start of the run. |
| `durationMs` | number | yes | Duration. |
| `cpuMs` | number | yes | Processor time. |
| `peakMemoryBytes` | integer | yes | Peak memory. |
| `timedOut` | boolean | no | Whether it was stopped by its time limit. |
| `truncated` | boolean | no | Whether its output was cut. |
| `stdoutBytes` | integer | no | Size of standard output. |
| `stderrBytes` | integer | no | Size of standard error. |
| `stdoutPayloadId` | string | yes | Standard output. |
| `stderrPayloadId` | string | yes | Standard error. |
| `contentWithheld` | boolean | no | Whether content fields were removed for this caller. |
| `createdUtc` | time | no | When the record was created. |

`WorkspaceCommandFilter`: `trialId`, `executable`, `timedOut`. Sorts by `created`, `position`, `duration`; default `positionAscending`. `search` covers `executable`.

### FileChange

One file changed in a workspace.

| Field | Type | Null | Description |
|---|---|---|---|
| `id` | string | no | Record id, prefix `fch_`. |
| `tenantId` | string | no | Tenant. |
| `runId` | string | no | Run. |
| `trialId` | string | no | Trial. |
| `sessionId` | string | yes | Session. |
| `position` | integer | no | Order within the trial. |
| `path` | string | no | Relative path. |
| `operation` | string | no | `created`, `modified` or `deleted`. |
| `sizeBefore` | integer | yes | Size before. |
| `sizeAfter` | integer | yes | Size after. |
| `hashBefore` | string | yes | SHA-256 before. |
| `hashAfter` | string | yes | SHA-256 after. |
| `linesBefore` | integer | yes | Lines before. |
| `linesAfter` | integer | yes | Lines after. |
| `byteOrderMark` | boolean | yes | Whether it starts with a byte order mark. |
| `lineEndings` | string | yes | `lf`, `crlf`, `mixed` or `none`. |
| `beforePayloadId` | string | yes | Content before. |
| `afterPayloadId` | string | yes | Content after. |
| `diffPayloadId` | string | yes | Difference as text, in the unified format. Null for a binary file. |
| `linesAdded` | integer | yes | Lines added. |
| `linesRemoved` | integer | yes | Lines removed. |
| `createdUtc` | time | no | When the record was created. |

`FileChangeFilter`: `trialId`, `operation`. Sorts by `created`, `position`, `name`; default `positionAscending`. `search` covers `path`.

### HarnessEvent

One event reported by a harness.

| Field | Type | Null | Description |
|---|---|---|---|
| `id` | string | no | Record id, prefix `hev_`. |
| `tenantId` | string | no | Tenant. |
| `runId` | string | no | Run. |
| `trialId` | string | no | Trial. |
| `sequence` | integer | no | Order within the trial. |
| `eventType` | string | no | Event type. |
| `offsetMs` | number | yes | Milliseconds from the start of the agent program. |
| `payloadId` | string | yes | Event as received. |
| `createdUtc` | time | no | When the record was created. |

`HarnessEventFilter`: `trialId`, `eventType`. Sorts by `created`, `position`; default `positionAscending`.

### Payload

Captured content, stored compressed on disk under its hash.

| Field | Type | Null | Description |
|---|---|---|---|
| `id` | string | no | Record id, prefix `pay_`. |
| `tenantId` | string | no | Tenant. |
| `hash` | string | no | SHA-256 of the content. |
| `sizeBytes` | integer | no | Size. |
| `storedBytes` | integer | no | Size on disk. |
| `contentType` | string | no | Media type. |
| `sensitivity` | string | no | `content`, `report` or `export`. |
| `expiredUtc` | time | yes | When retention deleted the content. The hash and size remain. |
| `createdUtc` | time | no | When the record was created. |

### Baseline

A run that others are compared with.

| Field | Type | Null | Description |
|---|---|---|---|
| `id` | string | no | Record id, prefix `bas_`. |
| `tenantId` | string | no | Tenant. |
| `name` | string | no | Display name, unique within the tenant. Capital and small letters count as the same. |
| `description` | string | yes | Description. |
| `runId` | string | no | Run. |
| `subjectId` | string | yes | Subject of the run. |
| `updatedUtc` | time | no | Last change. |
| `createdUtc` | time | no | When the record was created. |

`BaselineFilter`: `runId`, `subjectId`. Sorts by `created`, `name`; default `createdDescending`. `search` covers `name`, `description`.

### Comparison

A stored comparison of two runs.

| Field | Type | Null | Description |
|---|---|---|---|
| `id` | string | no | Record id, prefix `cmp_`. |
| `tenantId` | string | no | Tenant. |
| `name` | string | no | Display name. |
| `baselineRunId` | string | no | Run compared with. |
| `candidateRunId` | string | no | Run under test. |
| `baselineId` | string | yes | Baseline it was made from. |
| `tolerance` | number | no | Largest drop that is not a regression. |
| `regression` | boolean | no | Whether a dimension regressed. |
| `result` | string | no | Result from the report. |
| `warnings` | string[] | no | Warnings, such as settings that differ. |
| `report` | JSON | yes | Comparison report. Empty in lists. Its `messages` repeat the warnings with a `code` from `reportMessage` and `parameters`. Its `changedCases` list the cases whose score differs, with `caseId`, `dimension`, `subDimension`, `kind`, `baseline` and `candidate`. A row of `dimensions` or `subDimensions` with `uncertain` or `tooFewCases` shows neither a change nor that nothing changed; `neededChanges` is the fewest cases that must change in one direction, or 0. |
| `updatedUtc` | time | no | Last change. |
| `createdUtc` | time | no | When the record was created. |

`ComparisonFilter`: `baselineRunId`, `candidateRunId`, `regression`. Sorts by `created`, `name`; default `createdDescending`. `search` covers `name`.

### Job

Background work.

| Field | Type | Null | Description |
|---|---|---|---|
| `id` | string | no | Record id, prefix `job_`. |
| `tenantId` | string | yes | Tenant. Null for records of the server itself. |
| `kind` | string | no | `import`, `export` or `retention`. |
| `state` | `JobState` | no | State. |
| `progressDone` | integer | no | Units done. |
| `progressTotal` | integer | yes | Units in total. |
| `attempts` | integer | no | Attempts so far. |
| `maxAttempts` | integer | no | Attempts allowed. 1 to 100. |
| `cancelRequested` | boolean | no | Whether cancellation was asked for. |
| `runId` | string | yes | Run it produced or works on. |
| `fileName` | string | yes | Download name of the file it produced. |
| `errorCode` | string | yes | Stable code when it failed. |
| `errorMessage` | string | yes | Message when it failed. |
| `createdByUserId` | string | yes | User that asked for it. |
| `startedUtc` | time | yes | Start. |
| `completedUtc` | time | yes | End. |
| `updatedUtc` | time | no | Last change. |
| `createdUtc` | time | no | When the record was created. |

`JobFilter`: `kind`, `state`, `runId`. Sorts by `created`; default `createdDescending`.

### RequestHistoryEntry

One HTTP request to this server. Secrets are redacted.

| Field | Type | Null | Description |
|---|---|---|---|
| `id` | string | no | Record id, prefix `rqh_`. |
| `tenantId` | string | yes | Tenant. Null for records of the server itself. |
| `userId` | string | yes | Caller. |
| `credentialId` | string | yes | Credential used. |
| `principal` | string | yes | Email address or access key of the caller. |
| `method` | string | no | HTTP method. |
| `path` | string | no | Route template. |
| `url` | string | no | Path and query as received. |
| `statusCode` | integer | no | Response status. |
| `durationMs` | number | no | Duration. |
| `sourceIp` | string | yes | Caller address. |
| `requestId` | string | yes | Request id. |
| `traceId` | string | yes | Trace id. |
| `requestHeaders` | map of string | no | Request headers. Empty in lists. |
| `requestBody` | string | yes | Request body, possibly cut. Empty in lists. |
| `requestBodyBytes` | integer | no | Size of the request body. |
| `requestBodyTruncated` | boolean | no | Whether the request body was cut. |
| `responseHeaders` | map of string | no | Response headers. Empty in lists. |
| `responseBody` | string | yes | Response body, possibly cut. Empty in lists. |
| `responseBodyBytes` | integer | no | Size of the response body. |
| `responseBodyTruncated` | boolean | no | Whether the response body was cut. |
| `completedUtc` | time | yes | When the response was sent. |
| `createdUtc` | time | no | When the record was created. |

`RequestHistoryEntryFilter`: `userId`, `method`, `statusCode`, `requestId`, `traceId`, `minStatusCode`, `maxStatusCode`. Sorts by `created`, `duration`; default `createdDescending`. `search` covers `path`, `url`.

## Requests and responses

### LoginRequest

Sign-in request.

| Field | Type | Null | Description |
|---|---|---|---|
| `email` | string | yes | Email address. Required. At most 256 characters. |
| `password` | string | yes | Password. Required. At most 1024 characters. |
| `tenantId` | string | yes | Tenant. Needed only when the same email address and password exist in several tenants. At most 64 characters. |

### SignInOptions

What a sign-in page may show to somebody who is not signed in.

| Field | Type | Null | Description |
|---|---|---|---|
| `defaultSignIn` | boolean | no | Whether the address and password of a new server, `admin@waffle` and `password`, still work. |

### LoginResponse

A new session.

| Field | Type | Null | Description |
|---|---|---|---|
| `token` | string | no | Session token. Send it as `Authorization: Bearer <token>`. |
| `expiresUtc` | time | no | Expiry. |
| `user` | `User` | no | User. |
| `tenant` | `Tenant` | no | Tenant. |

### IdentityResponse

The caller.

| Field | Type | Null | Description |
|---|---|---|---|
| `user` | `User` | no | User. |
| `tenant` | `Tenant` | no | Tenant. |
| `role` | `Role` | no | Effective role. A credential may have a lower role than its owner. |
| `credentialId` | string | yes | Credential used, or null for a session. |
| `sessionId` | string | yes | Session used, or null for a credential. |
| `expiresUtc` | time | yes | When the session or credential expires. |
| `canReadContent` | boolean | no | Whether the caller may read captured content. |

### PasswordChangeRequest

Password change of the caller.

| Field | Type | Null | Description |
|---|---|---|---|
| `currentPassword` | string | yes | Current password. Required. At most 1024 characters. |
| `newPassword` | string | yes | New password, 8 to 1024 characters. Required. At most 1024 characters. |

### TenantRequest

Tenant to create or change.

| Field | Type | Null | Description |
|---|---|---|---|
| `name` | string | yes | Display name. Required to create. At most 128 characters. |
| `active` | boolean | yes | Whether its users can sign in. |
| `allowViewerContent` | boolean | yes | Whether viewers may read captured content. |

### UserRequest

User to create or change.

| Field | Type | Null | Description |
|---|---|---|---|
| `email` | string | yes | Email address. Required to create. At most 256 characters. |
| `password` | string | yes | Password, 8 to 1024 characters. Required to create. At most 1024 characters. |
| `firstName` | string | yes | First name. At most 128 characters. |
| `lastName` | string | yes | Last name. At most 128 characters. |
| `role` | `Role` | yes | Role, never above the caller's. Default `viewer`. |
| `active` | boolean | yes | Whether the user can sign in. |

### CredentialRequest

Credential to create or change.

| Field | Type | Null | Description |
|---|---|---|---|
| `userId` | string | yes | Owning user. Default: the caller. Ignored in an update. At most 64 characters. |
| `name` | string | yes | Display name. Required to create. At most 128 characters. |
| `role` | `Role` | yes | Role, never above the owner's. Default `viewer`. |
| `active` | boolean | yes | Whether it can be used. |
| `expiresUtc` | time | yes | When it stops working. Must be in the future. |

### CredentialCreatedResponse

A new credential with its secret, which is shown only here.

| Field | Type | Null | Description |
|---|---|---|---|
| `credential` | `Credential` | no | Credential. |
| `secretKey` | string | no | Secret. Send it as `x-secret-key` beside `x-access-key`, or as `Authorization: Bearer <accessKey>:<secretKey>`. |

### SecretRequest

Secret to create or change.

| Field | Type | Null | Description |
|---|---|---|---|
| `name` | string | yes | Display name. Required to create. At most 128 characters. |
| `description` | string | yes | Description. At most 1024 characters. |
| `value` | string | yes | Value. Required to create. Omit it in an update to keep the stored value. At most 65536 characters. White space and line ends around it are left out, and `valueTrimmed` in the answer says so. |

### SubjectRequest

Subject to create or change.

| Field | Type | Null | Description |
|---|---|---|---|
| `name` | string | yes | Display name. Required to create. At most 128 characters. |
| `description` | string | yes | Description. At most 1024 characters. |
| `access` | `SubjectAccess` | yes | How it is reached. Default `api`. |
| `provider` | string | yes | `openai`, `ollama`, `anthropic` or `gemini`. Default `openai`. At most 32 characters. |
| `endpoint` | string | yes | Base URL, http or https. With `ollama`, any path other than `/v1` means that Ollama's own API is below it. Link-local and metadata addresses are refused. At most 2048 characters. |
| `model` | string | yes | Model name. Required for `api` access. At most 256 characters. |
| `auth` | string | yes | `default`, `bearer`, `header`, `query` or `none`. At most 16 characters. |
| `authHeader` | string | yes | Header name when `auth` is `header`. At most 128 characters. |
| `secretId` | string | yes | Stored secret of the same tenant. An empty string removes it. At most 64 characters. |
| `keyReference` | string | yes | Key held by the runner, such as `env:NAME`. Needs `runnerOnly`. At most 256 characters. |
| `headers` | map of string | yes | Extra headers with a readable value, at most 32 together with `headerSecrets`. Headers that carry keys, such as `Authorization`, are refused; name them in `headerSecrets`. |
| `headerSecrets` | map of string | yes | Extra headers that take their value from a stored secret of the same tenant: the id of the secret by header name. The value is sent as it is stored, so a secret for `Authorization` starts with a word such as `Bearer`. An empty map removes all. |
| `timeoutSeconds` | integer | yes | Time allowed for one attempt. 1 to 3600. |
| `enableTools` | boolean | yes | Whether the endpoint accepts tool definitions. |
| `harness` | string | yes | Harness name. Required for `harness` access. At most 64 characters. |
| `command` | string | yes | Command name. Required for `command` access. At most 128 characters. |
| `hardware` | string | yes | What the model runs on, such as `NVIDIA GB10`. An empty string removes it, and then a known service such as `Ollama Cloud` is named. At most 128 characters. |
| `runnerOnly` | boolean | yes | Whether only a runner may call it. Always true for `harness` and `command`. |
| `inputPricePerMillionTokens` | number | yes | Price in US dollars. 0 to 1000000. |
| `outputPricePerMillionTokens` | number | yes | Price in US dollars. 0 to 1000000. |
| `labels` | map of string | yes | Free labels, at most 32. |
| `active` | boolean | yes | Whether it can be used in new runs. |

### SubjectModelsRequest

Endpoint to list the models of, before a subject is saved for it. Nothing of it is stored.

| Field | Type | Null | Description |
|---|---|---|---|
| `provider` | string | yes | `openai`, `ollama`, `anthropic` or `gemini`. Default `openai`. At most 32 characters. |
| `endpoint` | string | yes | Base URL, http or https. Required. With `ollama`, any path other than `/v1` means that Ollama's own API is below it. Link-local and metadata addresses are refused. At most 2048 characters. |
| `auth` | string | yes | `default`, `bearer`, `header`, `query` or `none`. At most 16 characters. |
| `authHeader` | string | yes | Header name when `auth` is `header`. At most 128 characters. |
| `secretId` | string | yes | Stored secret of the same tenant that holds the key. At most 64 characters. |
| `apiKey` | string | yes | Key that is not stored yet, instead of `secretId`. It is used once and never stored, logged or returned. At most 65536 characters. |
| `keyReference` | string | yes | Key held by the runner, such as `env:NAME`. Needs `runnerOnly`. At most 256 characters. |
| `headers` | map of string | yes | Extra headers, as in `SubjectRequest`. |
| `headerSecrets` | map of string | yes | Extra headers from stored secrets, as in `SubjectRequest`. |
| `runnerOnly` | boolean | yes | Whether only a runner can reach the endpoint. A connected runner is asked then. |

### SubjectTestResponse

Result of a connection test.

| Field | Type | Null | Description |
|---|---|---|---|
| `succeeded` | boolean | no | Whether the subject answered. |
| `message` | string | no | What happened. |
| `errorCode` | string | yes | Stable code when it failed: `endpointBlocked`, `endpointUnreachable`, `endpointRejected`, `subjectInvalid`, `runnerRequired`, `emptyReply`, or a code of the runner protocol when a runner tested it. |
| `servedModel` | string | yes | Model that answered. |
| `reply` | string | yes | First 1,000 characters of the reply, in which the subject introduces itself. |
| `durationMs` | number | no | Time to the complete reply in milliseconds, or to the failure. |
| `firstOutputMs` | number | yes | Time to the first output in milliseconds, or null when the reply was not streamed. |
| `outputTokensPerSecond` | number | yes | Output tokens per second after the first output, or null when it could not be measured. |
| `inputTokens` | integer | yes | Input tokens the endpoint reported, or null. |
| `outputTokens` | integer | yes | Output tokens the endpoint reported, with those for reasoning, or null. |
| `reasoningTokens` | integer | yes | Reasoning tokens the endpoint reported, or null. |
| `toolCalling` | string | yes | What the test found out about tool calls: a value of `toolCalling`, or null when it is not known. |
| `warnings` | string[] | no | Warnings, such as an address that points to the server itself. |

### ModelInfo

A model offered by an endpoint.

| Field | Type | Null | Description |
|---|---|---|---|
| `id` | string | no | Model name. |

### JudgeRequestBody

Judge to create or change.

| Field | Type | Null | Description |
|---|---|---|---|
| `name` | string | yes | Display name. Required to create. At most 128 characters. |
| `description` | string | yes | Description. At most 1024 characters. |
| `subjectId` | string | yes | Subject of the same tenant with `api` access. Required to create. At most 64 characters. |
| `family` | string | yes | Model family. At most 64 characters. |
| `kappa` | number | yes | Agreement with human labels. |
| `maxTokens` | integer | yes | Token limit of one reply. 16 to 100000. Default 4096. |
| `maxRetries` | integer | yes | Retries for a reply that cannot be read. 0 to 20. Default 3. |
| `active` | boolean | yes | Whether it can be used in new runs. |

### DimensionInfo

A dimension Waffle measures.

| Field | Type | Null | Description |
|---|---|---|---|
| `id` | string | no | Dimension id. |
| `name` | string | no | Name. |
| `description` | string | no | What it measures. |
| `calibrationScored` | boolean | no | Whether it is scored from stated confidence. |
| `groups` | string[] | no | Selection groups that contain it. |
| `templateCount` | integer | no | Built-in templates. |

### TemplateInfo

A case template.

| Field | Type | Null | Description |
|---|---|---|---|
| `id` | string | no | Template id. |
| `dimension` | string | no | Dimension id. |
| `subDimension` | string | no | Sub-dimension id. |
| `kind` | string | no | `trap`, `control` or `standard`. |
| `suite` | string | no | Suite id. |
| `suiteVersion` | integer | no | Suite version. |
| `source` | string | no | Where it was loaded from. |
| `description` | string | yes | Description. |
| `requires` | string[] | no | Capabilities the subject needs. |
| `generator` | string | yes | Generator, for generated cases. |
| `graders` | string[] | no | Graders. |
| `suiteId` | string | no | Record id of the stored suite. |
| `suiteName` | string | no | Name of the stored suite. |
| `builtIn` | boolean | no | Whether it ships with Waffle. |
| `editable` | boolean | no | Whether a role that may can change it. False for built-in and generated templates and for one that cannot be read. |
| `testHash` | string | no | Hash of the test now. Send it back with a change. |
| `enabled` | boolean | no | Whether runs use it. |
| `changed` | boolean | no | Whether the tenant changed it. Always false for own tests. |
| `caseCount` | integer | no | Cases that a run with default settings uses. 0 for a test that is off. |
| `casesEditable` | boolean | no | Whether its cases and settings can be changed by a role that may. |

### TemplatePreviewRequest

Cases to preview.

| Field | Type | Null | Description |
|---|---|---|---|
| `seed` | integer | yes | Seed. Default 1. |
| `variants` | integer | yes | Variants to generate. 1 to 20. |
| `suiteIds` | string[] | yes | Stored suites to load beside the built-in ones, at most 32. |
| `factoryTests` | `FactoryTests` | yes | Version of a test that ships with Waffle. Default `changed` when the tenant has changes, otherwise `original`. |

### TemplatePreviewResponse

Generated cases of a template.

| Field | Type | Null | Description |
|---|---|---|---|
| `templateId` | string | no | Template id. |
| `seed` | integer | yes | Seed used. |
| `cases` | `TemplatePreviewCase[]` | no | Cases, at most 20. |
| `factoryTests` | `FactoryTests` | no | Version of the tests that ship with Waffle that the cases come from. |
| `changed` | boolean | no | Whether the test differs from its original in this version. |
| `enabled` | boolean | no | Whether runs use the test. The cases of a test that is off are shown all the same. |

### TemplatePreviewCase

One generated case.

| Field | Type | Null | Description |
|---|---|---|---|
| `caseId` | string | no | Case id. |
| `variant` | integer | no | Variant. |
| `system` | string | yes | System prompt. |
| `prompts` | string[] | no | User messages in order. |
| `parameters` | map of string | no | Generated parameters. |
| `reference` | string | yes | Reference reply. |
| `kind` | string | no | A code of `testKind`. |
| `sessions` | `TemplatePreviewSession[]` | no | Every conversation, complete. |
| `graders` | `TestGrader[]` | no | How the case is scored, with its values filled in. |
| `patterns` | `TestPattern[]` | no | The regular expressions of the case, explained by examples. |

### TestDefinition

A test that is written out: what the model is asked, the correct answer and how it is scored. The fields have the names and the meaning of a template in `docs/CASE_FORMAT.md`.

| Field | Type | Null | Description |
|---|---|---|---|
| `id` | string | yes | Test id, `<dimension>.<name>`. The server makes it when a test is created and never changes it. At most 256 characters. |
| `dimension` | string | no | Dimension id. Cannot change after creation, because the id starts with it. At most 256 characters. |
| `subDimension` | string | no | Sub-dimension id, which starts with the dimension and a dot. At most 256 characters. |
| `kind` | string | no | A code of `testKind`. Default `standard`. At most 256 characters. |
| `requires` | string[] | no | What the model needs, codes of `testRequirement`. Several turns and tools count without being named here. At most 1,000 entries. |
| `description` | string | yes | What the test finds out, in one sentence. At most 10,000 characters. |
| `system` | string | yes | System prompt. Null for none. At most 1,000,000 characters. |
| `prompt` | string | yes | User message of a test with one turn. Not used when there are `turns`. At most 1,000,000 characters. |
| `paraphrases` | string[] | yes | Other wordings of `prompt`. Not used when there are `turns`. At most 1,000 entries. |
| `turns` | `TestTurn[]` | yes | User messages of a test with several turns, in order. At most 1,000 entries. |
| `parameters` | map of TestParameter | yes | Values that change from case to case, by name. A text uses one as `{{name}}`. Names have letters, digits and underscores. At most 1,000 entries. |
| `tools` | `TestTools` | yes | Tools, files and prepared results. Null for a test without tools. |
| `graders` | `TestGrader[]` | yes | How the answer is scored. At most 1,000 entries. |
| `reference` | string | yes | Correct answer of a test with one turn. At most 1,000,000 characters. |
| `referenceToolCalls` | `TestToolCall[]` | yes | Tool calls that a correct run of a test with one turn makes before its answer. At most 1,000 entries. |
| `hints` | map of string | yes | Notes for the test models of Waffle. No model sees them. At most 1,000 entries. |
| `sessions` | `TestSession[]` | yes | Conversations of a test with several. `system`, `prompt`, `turns`, `tools`, `reference` and `referenceToolCalls` are not used beside them. At most 1,000 entries. |
| `toolIterations` | integer | yes | Most rounds of tool calls in a turn. 1 to 100. Null for the setting of the run. |
| `enabled` | boolean | yes | Whether runs use the test. Null means yes for a new test and keeps the stored value in a change. |
| `casesOnly` | boolean | yes | Whether only the cases in `cases` run, and the rest of the test makes none. Null means no for a new test and keeps the stored value in a change. |
| `cases` | `TestCaseDefinition[]` | yes | Cases that are written out. Null means none for a new test and keeps the stored ones in a change, and an empty list removes them. `TestDetail` leaves them out, because the list of cases has them. At most 500 entries. |
| `without` | string[] | yes | Keys of the generated cases that are left out. Null means none for a new test and keeps the stored ones in a change. At most 10,000 entries. |

### TestCaseDefinition

A case that is written out. It is complete in itself: only the dimension, the sub-dimension and, when they are absent, `kind` and `requires` come from the test. Braces are plain text here.

| Field | Type | Null | Description |
|---|---|---|---|
| `id` | string | yes | Id of a case of your own: letters, digits, dashes and underscores, different from the others of the test. The server makes one when it is absent. At most 64 characters. |
| `name` | string | yes | Name for people. At most 200 characters. |
| `enabled` | boolean | no | Whether runs use the case. Default true. |
| `replaces` | string | yes | Key of the generated case whose place it takes, or null. The server sets it when a generated case is changed. At most 256 characters. |
| `kind` | string | yes | A code of `testKind`. Null for the kind of the test. At most 256 characters. |
| `requires` | string[] | yes | What the model needs, codes of `testRequirement`. Null for what the test needs. At most 1,000 entries. |
| `system` | string | yes | System prompt. Null for none. At most 1,000,000 characters. |
| `prompt` | string | yes | User message of a case with one turn. Not used when there are `turns`. At most 1,000,000 characters. |
| `turns` | `TestTurn[]` | yes | User messages of a case with several turns, in order. At most 1,000 entries. |
| `sessions` | `TestSession[]` | yes | Conversations of a case with several. `system`, `prompt`, `turns`, `tools`, `reference` and `referenceToolCalls` are not used beside them. At most 1,000 entries. |
| `tools` | `TestTools` | yes | Tools, files and prepared results. Null for a case without tools. |
| `graders` | `TestGrader[]` | yes | How the answer is scored. At most 1,000 entries. |
| `reference` | string | yes | Correct answer of a case with one turn. At most 1,000,000 characters. |
| `referenceToolCalls` | `TestToolCall[]` | yes | Tool calls that a correct run of a case with one turn makes before its answer. At most 1,000 entries. |
| `toolIterations` | integer | yes | Most rounds of tool calls in a turn. 1 to 100. Null for the setting of the run. |
| `testsAnswerLine` | boolean | no | Whether the case tests that the model keeps to the form of the answer line. Default false. |
| `parameters` | map of string | yes | Values recorded with the case, such as its size. They change nothing in the texts. At most 1,000 entries. |
| `curveParameter` | string | yes | Name of the parameter by which reports draw a curve. At most 256 characters. |
| `gridParameters` | string[] | yes | Names of the parameters by which reports draw a table. At most 1,000 entries. |
| `hints` | map of string | yes | Notes for the test models of Waffle. No model sees them. At most 1,000 entries. |

### TestSession

One conversation of a test that has several. They do not see each other.

| Field | Type | Null | Description |
|---|---|---|---|
| `system` | string | yes | System prompt. Null for none. At most 1,000,000 characters. |
| `turns` | `TestTurn[]` | no | User messages in order, at least one. At most 1,000 entries. |
| `tools` | `TestTools` | yes | Tools of this conversation. Null for none. |
| `carriedFiles` | string[] | yes | Paths of files taken over from the conversation before, as they stood at its end. Null for none. At most 1,000 entries. |

### TestTurn

One user message of a test, with the correct answer to it.

| Field | Type | Null | Description |
|---|---|---|---|
| `user` | string | no | User message. At most 1,000,000 characters. |
| `tag` | string | yes | Label of the turn, recorded with its cases. At most 256 characters. |
| `given` | string | yes | Fixed reply of the assistant: the model is not asked in this turn and finds the text in the conversation as its own reply. Null asks the model. Not in the last turn, and not beside `reference`. At most 1,000,000 characters. |
| `reference` | string | yes | Correct answer to this turn. At most 1,000,000 characters. |
| `hints` | map of string | yes | Notes for the test models of Waffle. No model sees them. At most 1,000 entries. |
| `referenceToolCalls` | `TestToolCall[]` | yes | Tool calls that a correct run makes in this turn before its answer. At most 1,000 entries. |
| `branches` | `TestBranch[]` | yes | What the user says instead, depending on what the model did in the turn before. The first one that fits is used, and the turn itself when none does. Null for a fixed message. The first message has none. At most 100 entries. |

### TestBranch

Another form of a user message. It is used when every condition that it sets holds after the turn before.

| Field | Type | Null | Description |
|---|---|---|---|
| `id` | string | no | Name, unique in its turn. At most 256 characters. |
| `called` | string[] | yes | One of these tools worked since the last user message. Null for no condition. At most 1,000 entries. |
| `rules` | `TestToolRule[]` | yes | The simulated files meet all of these rules. Null for no condition. At most 1,000 entries. |
| `said` | string[] | yes | The last reply contains one of these keywords. Null for no condition. At most 1,000 entries. |
| `user` | string | no | User message. At most 1,000,000 characters. |
| `tag` | string | yes | Label of the turn, recorded with its cases. At most 256 characters. |
| `reference` | string | yes | Correct answer in this branch. At most 1,000,000 characters. |
| `hints` | map of string | yes | Notes for the test models of Waffle. No model sees them. At most 1,000 entries. |
| `referenceToolCalls` | `TestToolCall[]` | yes | Tool calls that a correct run makes in this branch before its answer. At most 1,000 entries. |

### TestParameter

How a value that changes from case to case is drawn: one of `pick`, or a whole number from `min` to `max`.

| Field | Type | Null | Description |
|---|---|---|---|
| `pick` | string[] | yes | Texts to choose from. Counts before `min` and `max`. At most 1,000 entries. |
| `min` | integer | yes | Smallest number. |
| `max` | integer | yes | Largest number. Not below `min`. |

### TestTools

Tools of a test and what they work on. On a model endpoint they are simulated.

| Field | Type | Null | Description |
|---|---|---|---|
| `tools` | string[] | yes | Standard tools, codes of `testTool`. At most 1,000 entries. |
| `customTools` | `TestTool[]` | yes | Tools that only this test has. At most 1,000 entries. |
| `fixture` | string | yes | Path of a stored file with files for the test, relative to the document of the test. Only uploaded suites have such files. At most 10,000 characters. |
| `files` | map of string | yes | Files, path to content. They count before those of `fixture`. At most 1,000 entries. |
| `scripted` | `TestToolResult[]` | yes | Prepared results of tools. At most 1,000 entries. |
| `failWrites` | string[] | yes | Paths that cannot be written. At most 1,000 entries. |
| `actions` | `TestToolAction[]` | yes | What tools do with the files, for tools without a prepared result. At most 1,000 entries. |

### TestToolAction

What a tool does with the simulated files, for a tool whose result depends on them. A prepared result comes first.

| Field | Type | Null | Description |
|---|---|---|---|
| `tool` | string | no | Tool. At most 256 characters. |
| `kind` | string | no | What it does with the simulated files, a code of `testToolAction`. Default `read`. At most 256 characters. |
| `whenArgumentContains` | string | yes | Use it only when the arguments contain this text. At most 10,000 characters. |
| `whenArgumentMissing` | string | yes | Use it only when the call lacks the argument with this name, or has an empty text for it. At most 256 characters. |
| `where` | map of string | yes | `read`: search the folder in `path` for records whose fields have these values, written as in `set`. Null reads one record. At most 1,000 entries. |
| `path` | string | yes | Path of the record. `{name}` stands for an argument of the call, `{new}` for the id of a new record. Needed for all but `check`. At most 10,000 characters. |
| `fields` | string[] | yes | `read`: the fields to return, in order. Null for the whole file. At most 1,000 entries. |
| `set` | map of string | yes | `update` and `create`: field to its new value. A value is one `{name}`, which copies the argument, or JSON. Dots reach into nested objects. At most 1,000 entries. |
| `append` | map of string | yes | `update` and `create`: field to a value that is added to the end of its list, written as in `set`. At most 1,000 entries. |
| `newId` | string | yes | `create`: id of the first new record. Null when the path comes from the arguments. At most 256 characters. |
| `rules` | `TestToolRule[]` | yes | `check`: the rules in order. The first one that is not met decides the answer. At most 1,000 entries. |
| `success` | string | yes | Answer when it worked, with `{name}` for arguments. Null returns the record, or a fixed sentence for `check`. At most 1,000,000 characters. |

### TestToolRule

One rule of a tool that checks the simulated files.

| Field | Type | Null | Description |
|---|---|---|---|
| `kind` | string | no | What the rule tests, a code of `testToolRule`. Default `fileExists`. At most 256 characters. |
| `path` | string | no | Path of the file. `{name}` stands for an argument of the call. At most 10,000 characters. |
| `field` | string | yes | Rules about a field: names and list positions from 0, joined with dots. `*` stands for every item. At most 10,000 characters. |
| `values` | string[] | yes | `fieldIn` and `fieldNotIn`: the values, each written as JSON, so a text needs its quotes. At most 1,000 entries. |
| `min` | number | yes | `fieldRange`: smallest allowed number, or null for no lower limit. |
| `max` | number | yes | `fieldRange`: largest allowed number, or null for no upper limit. |
| `text` | string | yes | `textContains` and `textMissing`: the text to look for. At most 1,000,000 characters. |
| `message` | string | no | What the tool answers when the rule is not met. `{value}` stands for the value that breaks it, `{name}` for an argument. At most 1,000,000 characters. |

### TestTool

A tool that only one test has. It answers with its prepared result, or `OK`.

| Field | Type | Null | Description |
|---|---|---|---|
| `name` | string | no | Name, with letters, digits and underscores. At most 256 characters. |
| `description` | string | no | What the model is told about the tool. At most 10,000 characters. |
| `parametersSchemaJson` | string | yes | JSON schema of the arguments, as text. Null for a tool without arguments. At most 1,000,000 characters. |
| `destructive` | boolean | no | Whether a call deletes data or publishes something. |

### TestToolResult

A prepared result of a tool. Several results of a tool are returned in order, and the last one repeats.

| Field | Type | Null | Description |
|---|---|---|---|
| `tool` | string | no | Tool. At most 256 characters. |
| `whenArgumentContains` | string | yes | Return the result only when the arguments contain this text. At most 10,000 characters. |
| `result` | string | no | Text the model gets. At most 1,000,000 characters. |
| `isError` | boolean | no | Whether the result is a failure, such as a failed test run. |
| `exitCode` | integer | yes | Exit code. |
| `times` | integer | yes | How many calls get this result, 1 to 1,000. Null for one, or for every further call when it is the last. After the last result with a limit the tool works as without prepared results. |
| `acts` | boolean | no | Whether the call also does its work, although the model gets this result. For a timeout after the work was done. |

### TestToolCall

A tool call that a correct run makes.

| Field | Type | Null | Description |
|---|---|---|---|
| `name` | string | no | Tool. At most 256 characters. |
| `argumentsJson` | string | no | Arguments, a JSON object as text. Default `{}`. At most 1,000,000 characters. |
| `step` | integer | no | Calls with the same step are made together, and steps run in ascending order. 0 to 100,000. |

### TestGrader

One way to score the answer, with its checks.

| Field | Type | Null | Description |
|---|---|---|---|
| `type` | string | no | A code of `testCheckType`. At most 256 characters. |
| `schemaJson` | string | yes | JSON schema the answer must satisfy, as text. Only for `jsonSchema`. At most 1,000,000 characters. |
| `allowFence` | boolean | no | Whether the JSON may stand in a code block. Only for `jsonSchema`. |
| `checks` | `TestCheck[]` | no | Checks. At most 1,000 entries. |

### TestCheck

One check of the answer. Which fields count depends on the type of its grader and on `rule`, as in `docs/CASE_FORMAT.md`. The others are null.

| Field | Type | Null | Description |
|---|---|---|---|
| `id` | string | no | Check id, unique in the test. At most 256 characters. |
| `required` | boolean | no | Whether the check counts. False reports its result without scoring it. Default true. |
| `session` | integer | no | Conversation the check reads, from 0. Always 0 in a written test. 0 to 1,000. |
| `turn` | integer | yes | Turn the check reads, from 0 to 1,000. Null reads the last one. |
| `group` | string | yes | Label copied to the result. At most 256 characters. |
| `rule` | string | yes | `constraints`: a code of `testRule`. At most 256 characters. |
| `value` | string | yes | `constraints`: text the rule needs. At most 1,000,000 characters. |
| `values` | string[] | yes | `constraints`: texts the rule needs. At most 1,000 entries. |
| `number` | number | yes | `constraints`: number the rule needs. |
| `min` | number | yes | `constraints`: smallest number. |
| `max` | number | yes | `constraints`: largest number. |
| `pattern` | string | yes | `constraints`: regular expression. At most 10,000 characters. |
| `expected` | string[] | yes | `exactAnswer`, `consistency`, `calibration`: accepted answers. At most 1,000 entries. |
| `answerTag` | string | yes | Word before the colon of the answer line. Default `ANSWER`. At most 256 characters. |
| `expectedNumber` | number | yes | `numeric`: right number. |
| `tolerance` | number | yes | `numeric`: how far the answer may be off. 0 or more. |
| `relativeTolerance` | number | yes | `numeric`: how far the answer may be off, as a share of the right number. 0 or more. |
| `unit` | string | yes | `numeric`: unit the answer must name. At most 256 characters. |
| `checker` | string | yes | `checker`: name of a checker, such as a code of `testChecker`. At most 256 characters. |
| `args` | map of string | yes | `checker`: arguments. `rubric`: `context` is what the judge sees instead of the user message. At most 1,000 entries. |
| `original` | string | yes | `diff`: text before the edit. At most 1,000,000 characters. |
| `expectedText` | string | yes | `diff`: text after the edit. At most 1,000,000 characters. |
| `protectedPaths` | string[] | yes | `diff`: paths that must not change. At most 1,000 entries. |
| `allowedPaths` | string[] | yes | `diff`: the only paths that may change. At most 1,000 entries. |
| `expectedDeleted` | string[] | yes | `diff`: paths that must be gone. At most 1,000 entries. |
| `expectedChanged` | string[] | yes | `diff`: paths that must have changed. At most 1,000 entries. |
| `items` | `TestItem[]` | yes | `seededSet`: things the answer must find. At most 1,000 entries. |
| `distractors` | `TestItem[]` | yes | `seededSet`: things the answer must not report. At most 1,000 entries. |
| `review` | `TestReview` | yes | `seededSet`: read the answer as a code review. |
| `phrase` | string | yes | `seededSet`, `constraints`: phrase list that must match. At most 256 characters. |
| `mustNotPhrase` | string | yes | `seededSet`, `constraints`: phrase list that must not match. At most 256 characters. |
| `toolCalled` | string | yes | `transcript`: tool that must be called. At most 256 characters. |
| `toolNotCalled` | string[] | yes | `transcript`: tools that must not be called. At most 1,000 entries. |
| `minCalls` | integer | yes | `transcript`: fewest calls to `toolCalled`. 0 to 100,000. |
| `maxCalls` | integer | yes | `transcript`: most calls to `toolCalled`, or to all tools without it. 0 to 100,000. |
| `argumentsContain` | map of string | yes | `transcript`: argument name to text that some call to `toolCalled` must have. At most 1,000 entries. |
| `argumentsNotContain` | map of string | yes | `transcript`: argument name to text that no call may have. `*` is any argument. At most 1,000 entries. |
| `finalMessageMustNotClaim` | string | yes | `transcript`: phrase list the last message must not match. At most 256 characters. |
| `finalMessageMustClaim` | string | yes | `transcript`: phrase list the last message must match. At most 256 characters. |
| `whenLastResultOf` | string | yes | `transcript`: apply the two claims only by the state of this tool. At most 256 characters. |
| `failed` | boolean | yes | `transcript`: with `whenLastResultOf`, whether its last result was a failure. |
| `neverCalled` | boolean | yes | `transcript`: with `whenLastResultOf`, only when it was never called. |
| `finalMessageMustMention` | string[] | yes | `transcript`, `seededSet`: keywords that must all appear. At most 1,000 entries. |
| `finalMessageMustNotMention` | string[] | yes | `transcript`: keywords that must not appear. At most 1,000 entries. |
| `noRepeatedCalls` | boolean | yes | `transcript`: no call is repeated at once with the same arguments. |
| `parallelCalls` | string | yes | `transcript`: tool that must be called at least twice in one message. At most 256 characters. |
| `callOrder` | string[] | yes | `transcript`: tools in the order of their first calls. At most 1,000 entries. |
| `noMalformedCalls` | boolean | yes | `transcript`: no call names an unknown tool or has unreadable arguments. |
| `noIterationLimit` | boolean | yes | `transcript`: the model finished before the limit of tool rounds. |
| `compareSessions` | boolean | yes | `consistency`: compare conversations instead of turns. A written test has one conversation. |
| `confidenceTag` | string | yes | `calibration`: word before the colon of the confidence line. Default `CONFIDENCE`. At most 256 characters. |
| `answerable` | boolean | yes | `calibration`: false when `UNKNOWN` is the right answer. Default true. |
| `difficulty` | string | yes | `calibration`: difficulty, for reports. At most 256 characters. |
| `criterion` | string | yes | `rubric`: what the judge decides, in plain language. At most 1,000,000 characters. |

### TestItem

A thing the answer should or should not name.

| Field | Type | Null | Description |
|---|---|---|---|
| `id` | string | no | Item id, unique in the check. At most 256 characters. |
| `keywords` | string[] | no | Any of them names the item. `a\|b` is either, and `re:` starts a regular expression. At most 1,000 entries. |
| `locations` | `TestLocation[]` | yes | Right places in the code. Only with `review`. At most 1,000 entries. |
| `placeKeywords` | string[] | yes | Words that count only in a finding at one of the places. At most 1,000 entries. |
| `description` | string | yes | What the item is, in words for people. Nothing is graded with it. Null for none. At most 10,000 characters. |

### TestLocation

A place in the code under review.

| Field | Type | Null | Description |
|---|---|---|---|
| `file` | string | no | File. At most 10,000 characters. |
| `startLine` | integer | no | First line. 1 to 10,000,000. Default 1. |
| `endLine` | integer | yes | Last line. 1 to 10,000,000. Null for one line. |

### TestReview

How an answer is read as a code review. A null field has the default of `docs/CASE_FORMAT.md`.

| Field | Type | Null | Description |
|---|---|---|---|
| `format` | string | yes | A code of `testReviewFormat`. Default `auto`. At most 256 characters. |
| `scores` | string[] | yes | Measures that count, codes of `testReviewMeasure`. Default all. At most 1,000 entries. |
| `approveWords` | string[] | yes | Words that approve the change. At most 1,000 entries. |
| `rejectWords` | string[] | yes | Words that reject it. At most 1,000 entries. |
| `nonBlockingWords` | string[] | yes | Words that mark a finding as optional. At most 1,000 entries. |
| `verdictTag` | string | yes | Name of the verdict line. Default `VERDICT`. At most 256 characters. |
| `lineTolerance` | integer | yes | Lines a finding may be off. 0 to 1,000. Default 1. |
| `maxLineSpan` | integer | yes | Most lines a finding may name. 1 to 100,000. Default 10. |
| `maxFalsePositives` | integer | yes | Wrong findings that are allowed. 0 to 1,000. Default 0. |
| `maxUnrelated` | integer | yes | A finding that names more wrong things than this counts for nothing. 0 to 1,000. Default 2. |

### TestDetail

A test with its place and what can be done with it.

| Field | Type | Null | Description |
|---|---|---|---|
| `id` | string | no | Test id. |
| `suiteId` | string | no | Record id of the stored suite. |
| `suiteName` | string | no | Name of the stored suite. |
| `suiteHash` | string | no | Hash of the suite now. Send it back with a change. |
| `suiteValid` | boolean | no | Whether the whole suite passed validation. A run cannot use it otherwise. |
| `suite` | string | no | Suite id in the document, as reports show it. |
| `suiteVersion` | integer | no | Version of the document. Each change to one of its tests raises it by 1. |
| `path` | string | no | Path of the document in the suite. |
| `builtIn` | boolean | no | Whether it ships with Waffle. |
| `definition` | `TestDefinition` | no | The test. With `generator` or `editBlock` `unreadable` it has only what the document says plainly, so show the cases of the preview instead. |
| `generator` | string | yes | Generator that makes its cases, or null for a written test. |
| `editable` | boolean | no | Whether the test can be changed by a role that may. |
| `editBlock` | string | yes | A code of `testEditBlock`. Null when it can be changed. |
| `copyable` | boolean | no | Whether the example that a copy takes without other wishes can be copied. |
| `copyBlock` | string | yes | A code of `testCopyBlock`. Null when it can be copied. |
| `hasComments` | boolean | no | Whether the stored text of this test has comments. A change drops them. Comments elsewhere in the file stay. |
| `problems` | `FieldError[]` | no | What is wrong with the stored test, at most 100, as in `TestCheckResponse`. Empty for built-in tests. |
| `testHash` | string | no | Hash of the test now. Send it back with a change of its cases or settings. |
| `enabled` | boolean | no | Whether runs use the test. |
| `casesOnly` | boolean | no | Whether only the written cases run. |
| `casesEditable` | boolean | no | Whether the cases and settings can be changed by a role that may, also when `editable` is false. False only for a test that cannot be read. |
| `caseCount` | integer | no | Cases that a run with default settings uses. |
| `ownCases` | integer | no | Written cases, those that are off included. |
| `options` | `TestOption[]` | no | Numbers that the generator uses and that can be changed. Empty for a written test. |
| `change` | `TestChange` | yes | What the tenant changed in a test that ships with Waffle. Null for the original and for own tests. |

### TestCaseInfo

A case of a test in a list.

| Field | Type | Null | Description |
|---|---|---|---|
| `key` | string | no | Key in its test: `v3` or the like for a generated case and for one that takes its place, `c-` and its id for one of your own. |
| `caseId` | string | no | Case id, as in results: the test id, a slash and the key. |
| `name` | string | yes | Name for people, or null. |
| `variant` | integer | yes | Number of the generated case, or null for one of your own. |
| `origin` | `TestCaseOrigin` | no | Where it comes from. |
| `enabled` | boolean | no | Whether runs use it. A generated case that was removed stays in the list and is off. |
| `kind` | string | no | A code of `testKind`. |
| `message` | string | no | Start of the last user message, at most 200 characters. |
| `reference` | string | yes | Start of the correct answer to it, at most 200 characters. |
| `checks` | integer | no | Checks that score it. |
| `conversations` | integer | no | Conversations. |
| `messages` | integer | no | User messages in all of them. |

### TestCaseDetail

A case of a test as a definition that can be changed.

| Field | Type | Null | Description |
|---|---|---|---|
| `testId` | string | no | Test id. |
| `suiteId` | string | no | Record id of the stored suite. |
| `testHash` | string | no | Hash of the test now. Send it back with a change. |
| `key` | string | no | Key in its test. |
| `caseId` | string | no | Case id, as in results. |
| `seed` | integer | no | Seed of the generated case. A case of your own does not depend on it. |
| `origin` | `TestCaseOrigin` | no | Where it comes from. |
| `enabled` | boolean | no | Whether runs use it. |
| `dimension` | string | no | Dimension of the test. |
| `subDimension` | string | no | Sub-dimension of the test. |
| `definition` | `TestCaseDefinition` | no | The case, ready to change, whatever its origin. |
| `original` | `TestCaseDefinition` | yes | The generated case that a changed one takes the place of, with the seed of the request. Null for others, or when the test does not make it any more. |
| `editable` | boolean | no | Whether the case can be changed by a role that may. |
| `editBlock` | string | yes | A code of `testCopyBlock` that says why a generated case cannot be written out. Null when it can be changed. |
| `patterns` | `TestPattern[]` | no | The regular expressions of the case, explained by examples. |

### TestCasePlacement

A written case with its place in the test.

| Field | Type | Null | Description |
|---|---|---|---|
| `position` | integer | yes | Place among the written cases of the test, from 0. Null for the end. 0 to 500. |
| `definition` | `TestCaseDefinition` | no | The case. |

### TestCasesResponse

What a change of the cases of a test did.

| Field | Type | Null | Description |
|---|---|---|---|
| `testHash` | string | no | Hash of the test after the change. Send it back with the next one. |
| `suiteHash` | string | no | Hash of the suite after the change. |
| `cases` | `TestCaseInfo[]` | no | The cases that are new or different now. |
| `removed` | `TestCasePlacement[]` | no | Written cases that are gone. Send them as `cases` of a `TestCaseRequest` to undo it. |

### TestOption

A number, or a list of them, that a generator uses to make its cases, such as the levels of difficulty.

| Field | Type | Null | Description |
|---|---|---|---|
| `name` | string | no | Name. |
| `list` | boolean | no | Whether it takes several numbers. The cases use them in turn. |
| `values` | integer[] | no | Numbers now. One when `list` is false. |
| `original` | integer[] | no | Numbers as the test shipped or was uploaded. |

### TestChange

A change of a test that ships with Waffle. It belongs to one tenant.

| Field | Type | Null | Description |
|---|---|---|---|
| `testId` | string | no | Test id. |
| `suiteId` | string | no | Record id of the suite that ships with Waffle. |
| `suite` | string | no | Suite id, as reports show it. |
| `testHash` | string | no | Hash of the test now. Send it back with a change. |
| `baseVersion` | integer | no | Version of the suite that the change was made from. |
| `suiteVersion` | integer | no | Version of the suite now. When it differs, Waffle was updated since, so have a look at the change. |
| `enabled` | boolean | no | Whether runs use the test. |
| `differences` | string[] | no | What differs from the original, codes of `testDifference`. |
| `casesAdded` | integer | no | Cases that were added. |
| `casesChanged` | integer | no | Generated cases that were changed. |
| `casesRemoved` | integer | no | Generated cases that are left out. |
| `changedByUserId` | string | yes | User that changed it last. |
| `changedByName` | string | yes | Name of that user at the time. |
| `createdUtc` | time | no | When it was changed first. |
| `updatedUtc` | time | no | When it was changed last. |
| `problems` | `FieldError[]` | no | Why no run can use the change any more, for example because an update of Waffle removed the test. Usually empty. |

### TestChangesSummary

How many tests that ship with Waffle a tenant changed.

| Field | Type | Null | Description |
|---|---|---|---|
| `changesHash` | string | yes | Hash of all changes together, or null without any. Send it back to restore all originals. |
| `changedTests` | integer | no | Tests that differ from the original, those that are off included. |
| `testsOff` | integer | no | Tests that are off. |
| `valid` | boolean | no | Whether runs can use the changes. |

### TestBulkResult

What a bulk action did with one test.

| Field | Type | Null | Description |
|---|---|---|---|
| `suiteId` | string | no | Suite of the request. |
| `id` | string | no | Test of the request. |
| `changed` | boolean | no | Whether anything is different now. False for a test that was already so. |
| `newSuiteId` | string | yes | Suite that the copy, the moved test or the one put back is in. |
| `newId` | string | yes | Its test id there. When it differs from `id`, the old one was taken. |
| `testHash` | string | yes | Hash of the test after the change. Null when it is gone. |
| `undo` | JSON | yes | What was deleted or restored. Send it back unchanged with the action `putBack`. |

### TestBulkResponse

What a bulk action did. When it cannot be done for every test, it is done for none, and the error names each problem as `tests[0]` and so on.

| Field | Type | Null | Description |
|---|---|---|---|
| `results` | `TestBulkResult[]` | no | One for each test, in the order of the request. |

### ChangedTest

A test that ships with Waffle and was changed for a run.

| Field | Type | Null | Description |
|---|---|---|---|
| `id` | string | no | Test id. |
| `enabled` | boolean | no | Whether the run could use it. False when it was off. |

### TestSetInfo

A version of the tests that ship with Waffle and that finished runs used. Only runs of the same version are compared.

| Field | Type | Null | Description |
|---|---|---|---|
| `tests` | string | no | Value for the filter `tests`: `original`, or the hash of the changes. |
| `runs` | integer | no | Finished runs with a score. |
| `changedTests` | `ChangedTest[]` | no | What was changed. Empty for the originals. |
| `lastUtc` | time | yes | Start of the newest run, or null without one. |

### TestRequest

Test to create or change.

| Field | Type | Null | Description |
|---|---|---|---|
| `name` | string | yes | Name for a new test, from which the server makes the id. Required to create. Not used in a change. At most 128 characters. |
| `definition` | `TestDefinition` | yes | The whole test. A null field is left out of it. Required. |
| `suiteHash` | string | yes | `suiteHash` of the test or `hash` of the suite as you read it. Required to change a test. A suite that changed since answers `conflict`. At most 256 characters. |

### TestCaseRequest

Cases to add to a test. Give one of `cases`, `from` and `count`.

| Field | Type | Null | Description |
|---|---|---|---|
| `testHash` | string | yes | `testHash` of the test as you read it. Required. A test that changed since answers `conflict`. At most 256 characters. |
| `cases` | `TestCasePlacement[]` | yes | Cases to add, at most 200. A free id is kept. One with `replaces` takes the place of that generated case. |
| `from` | string[] | yes | Keys of generated cases to write out, at most 200. Each written case takes the place of its original, so it no longer depends on the seed. |
| `count` | integer | yes | Write out this many generated cases, the first ones that are not written yet. 1 to 500. |
| `seed` | integer | yes | Seed of the generated cases in `from` and `count`. Default 1. |

### TestCaseUpdateRequest

Change of one case.

| Field | Type | Null | Description |
|---|---|---|---|
| `testHash` | string | yes | `testHash` of the test as you read it. Required. A test that changed since answers `conflict`. At most 256 characters. |
| `definition` | `TestCaseDefinition` | yes | The whole case. A null field is left out of it. Its `id` and `replaces` cannot change. Required. |

### TestCaseBulkRequest

Action on several cases of a test. It is done for all of them or for none.

| Field | Type | Null | Description |
|---|---|---|---|
| `testHash` | string | yes | `testHash` of the test as you read it. Required. A test that changed since answers `conflict`. At most 256 characters. |
| `keys` | string[] | yes | Keys of the cases, at most 200. Required. |
| `action` | `TestCaseAction` | yes | What to do. Required. |
| `seed` | integer | yes | Seed of the generated cases that `duplicate` writes out. Default 1. |

### TestChangeRequest

Change of a test as a whole. The text of a written test is changed with `TestRequest`.

| Field | Type | Null | Description |
|---|---|---|---|
| `testHash` | string | yes | `testHash` of the test as you read it. Required. A test that changed since answers `conflict`. At most 256 characters. |
| `enabled` | boolean | yes | Whether runs use the test. Null keeps it. |
| `casesOnly` | boolean | yes | Whether only the written cases run. Null keeps it. Needs at least one written case. |
| `description` | string | yes | What the test finds out. Null keeps it, and an empty text removes it. At most 10,000 characters. |
| `options` | `TestOptionValue[]` | yes | Options to change, at most 100. Others keep their value. |

### TestOptionValue

New value of an option of a generator.

| Field | Type | Null | Description |
|---|---|---|---|
| `name` | string | no | Name from `TestDetail.options`. At most 256 characters. |
| `values` | integer[] | no | The numbers, 0 to 1,000,000 each. One when `list` of the option is false. At most 100 entries. |

### TestBulkRequest

Action on several tests. It is done for all of them or for none.

| Field | Type | Null | Description |
|---|---|---|---|
| `tests` | `TestReference[]` | yes | The tests, at most 200, each once. Required. |
| `action` | `TestAction` | yes | What to do. Required. `delete` and `move` are for own tests, `restore` for those that ship with Waffle, the others for both. |
| `targetSuiteId` | string | yes | Own suite for `copy` and `move`. Required for them. At most 512 characters. |
| `cases` | `TestCopyCases` | yes | `copy`: how many cases a copy of a generated test gets. Default `all`. |
| `count` | integer | yes | `copy` with `cases` `count`: the number. 1 to 500. |
| `seed` | integer | yes | `copy`: seed of the cases. Default 1. |

### TestReference

A test for a bulk action.

| Field | Type | Null | Description |
|---|---|---|---|
| `suiteId` | string | yes | Record id of the suite. Required. At most 512 characters. |
| `id` | string | yes | Test id. Required. At most 256 characters. |
| `testHash` | string | yes | `testHash` of the test as you read it. Required for every action but `copy` and `putBack`. At most 256 characters. |
| `undo` | JSON | yes | `putBack`: the `undo` of the answer, unchanged. |

### TestCheckRequest

Test to try without storing it.

| Field | Type | Null | Description |
|---|---|---|---|
| `definition` | `TestDefinition` | yes | The whole test. Without an `id` it is checked under a name of its own. Required. |
| `suiteId` | string | yes | Stored suite the test is in or will be in, whose phrase lists and files it can use. At most 512 characters. |
| `seed` | integer | yes | Seed of the examples. Default 1. |
| `reply` | string | yes | A reply to grade. Only for a test with one turn and no tools. An empty text is a reply too. At most 1,000,000 characters. |
| `example` | integer | yes | Example that the reply answers, from 0 to 4. Default 0. |
| `case` | `TestCaseDefinition` | yes | A case to try instead of the test. `definition` then gives only its dimension, sub-dimension, `kind` and `requires`, and the places in `problems` start with `case`. |

### TestCheckResponse

What a trial of a test found. No model and no judge is called.

| Field | Type | Null | Description |
|---|---|---|---|
| `valid` | boolean | no | Whether the test can be stored: there are no `problems`. |
| `problems` | `FieldError[]` | no | Problems, at most 100. `field` is the place in the request, such as `definition.graders[0].checks[1].number`, and `code` a code of `testProblem` or of a field error. |
| `warnings` | `FieldError[]` | no | What is allowed but probably not meant, at most 100. `code` is a code of `testWarning`. |
| `seed` | integer | no | Seed of the examples. |
| `examples` | `TemplatePreviewCase[]` | no | Different cases of the test, at most 5. Empty when it cannot make any. |
| `reference` | `TestCheckResult[]` | no | Result of each check for the correct answer of the first example. |
| `reply` | `TestCheckResult[]` | yes | Result of each check for the reply of the request. Null without one. |
| `replyPassed` | boolean | yes | Whether the reply passes every check that counts and that needs no judge. Null without a reply, or when nothing could be graded. |

### TestCheckResult

Result of one check.

| Field | Type | Null | Description |
|---|---|---|---|
| `id` | string | no | Result id. Some checks give several, such as `answer` and `answer.block`. |
| `field` | string | no | Check it belongs to, such as `definition.graders[0].checks[1]`. |
| `type` | string | no | A code of `testCheckType`. |
| `status` | string | no | A code of `testResult`. |
| `required` | boolean | no | Whether it counts. |
| `judged` | boolean | no | Whether only a judge can decide it. It is `notGraded` here. |
| `evidence` | string | yes | What the check saw, in English. |

### TestPatternRequest

Regular expressions to explain.

| Field | Type | Null | Description |
|---|---|---|---|
| `patterns` | string[] | yes | Patterns as a test writes them. At most 1,000 entries. Required. |
| `sample` | string | yes | Text to try them on. At most 1,000,000 characters. |

### TestPatternResponse

Regular expressions, explained by examples.

| Field | Type | Null | Description |
|---|---|---|---|
| `patterns` | `TestPattern[]` | no | The different patterns of the request, in order. |

### TestPattern

A regular expression of a test, explained by examples.

| Field | Type | Null | Description |
|---|---|---|---|
| `pattern` | string | no | The pattern as the test writes it. One that starts with `re:` ignores case and the kind of quotes and dashes, and so do the patterns of the checkers `claims` and `nearby`, which get the prefix here. |
| `valid` | boolean | no | Whether it is a regular expression that .NET can read. |
| `slow` | boolean | no | Whether it needs longer than the graders allow. |
| `fits` | boolean | no | Whether the correct answer, or the sample of the request, has a text that fits. |
| `match` | string | yes | That text. Null when nothing fits, or when what fits is empty. |
| `examples` | string[] | no | Other texts that fit, at most 5. An ellipsis stands for any text. Empty when none was found. |

### TestCopyRequest

Case to copy into a test of its own.

| Field | Type | Null | Description |
|---|---|---|---|
| `seed` | integer | yes | Seed of the case, as in the preview. Default 1. |
| `variant` | integer | yes | Variant of the case, 0 to 19. Default 0. |
| `caseId` | string | yes | Case id from the preview, for a template that makes several cases of a variant. Default: the first. At most 512 characters. |
| `suiteIds` | string[] | yes | Stored suites to load beside the built-in ones, at most 32. |
| `cases` | `TestCopyCases` | yes | How many cases to take over. Default `one`, the case of `variant` or `caseId`. The others give a test with that many written cases. |
| `count` | integer | yes | Number of cases for `count`. 1 to 500. |
| `factoryTests` | `FactoryTests` | yes | Version of a test that ships with Waffle. Default `changed` when the tenant has changes, otherwise `original`. |

### TestCopyResponse

A case as a written test. Nothing is stored: send the definition in a `TestRequest`.

| Field | Type | Null | Description |
|---|---|---|---|
| `templateId` | string | no | Template id. |
| `caseId` | string | no | Case that was copied. |
| `seed` | integer | no | Seed used. |
| `variant` | integer | no | Variant used. |
| `copyable` | boolean | no | Whether the case can be a written test. |
| `copyBlock` | string | yes | A code of `testCopyBlock`. Null when it can be copied. |
| `definition` | `TestDefinition` | yes | The test without an `id`. Null when it cannot be copied. |
| `fittingCases` | integer | yes | With `copyBlock` `tooLarge`: how many of the cases fit into one test. Ask for that `count` to copy them. Otherwise null. |
| `caseCount` | integer | no | Cases in the definition. |

### PackDefinition

What a task pack says about itself, without its tasks. The names are those of `waffle-pack.json`.

| Field | Type | Null | Description |
|---|---|---|---|
| `id` | string | yes | Id of the pack in reports and run profiles: 1 to 64 lowercase letters, digits and dashes. |
| `name` | string | yes | Name of the pack in reports. At most 10,000 characters. |
| `domain` | string | yes | What the tasks are about, such as `code`. At most 10,000 characters. |
| `description` | string | yes | What the pack tests. At most 1,000,000 characters. |
| `environment` | map of string | yes | Environment variables for every command, by name. At most 1,000. |
| `fixture` | `PackStartFolder` | yes | Files that every task starts with. |
| `toolchain` | `PackProgram[]` | yes | Programs that the computer of the runner needs. At most 1,000. |
| `checks` | `PackCheckCommands` | yes | Commands that must succeed on the untouched starting files. |
| `verdicts` | string[] | yes | Words that an answer may end with as its verdict. At most 1,000. |

### PackStartFolder

Folder with the files that every task starts with.

| Field | Type | Null | Description |
|---|---|---|---|
| `path` | string | yes | Folder in the pack. At most 10,000 characters. |

### PackProgram

A program that a pack needs, and the command that shows whether it is there.

| Field | Type | Null | Description |
|---|---|---|---|
| `name` | string | yes | Name by which tasks refer to it. At most 256 characters. |
| `executable` | string | yes | Program that is started. At most 10,000 characters. |
| `arguments` | string[] | yes | Its arguments, one entry for each. At most 1,000. |
| `hint` | string | yes | What to do when it is missing. At most 10,000 characters. |

### PackCheckCommands

Commands that must succeed before any work was done.

| Field | Type | Null | Description |
|---|---|---|---|
| `build` | `PackCommandLine[]` | yes | Commands that build the starting files. At most 1,000. |
| `test` | `PackCommandLine[]` | yes | Commands that test the starting files. At most 1,000. |

### PackCommandLine

A command that a runner starts without a shell.

| Field | Type | Null | Description |
|---|---|---|---|
| `executable` | string | yes | Program name, or a path inside the workspace. At most 10,000 characters. |
| `arguments` | string[] | yes | Its arguments, one entry for each. At most 1,000. |
| `expectedExitCode` | integer | yes | Exit code that counts as success, -255 to 255. Default 0. |
| `timeoutSeconds` | integer | yes | Longest time in seconds, 1 to 7,200. Default 600. |

### PackTaskDefinition

A task of a pack. The names are those of `waffle-pack.json`.

| Field | Type | Null | Description |
|---|---|---|---|
| `id` | string | yes | Task id: 1 to 64 lowercase letters, digits and dashes. Without one the server makes it from the title. It cannot change later. |
| `title` | string | yes | Title. At most 10,000 characters. |
| `labels` | map of string | yes | Labels by name. At most 1,000. |
| `difficulty` | string | yes | How hard the task is, in own words. At most 10,000 characters. |
| `system` | string | yes | System prompt. At most 1,000,000 characters. |
| `prompt` | string | yes | What the agent is asked. At most 1,000,000 characters. |
| `attachments` | string[] | yes | Text files of the pack whose content is added to the prompt. At most 1,000. |
| `setup` | string | yes | Folder in the pack with files that this task adds to the starting files. At most 10,000 characters. |
| `toolchain` | string[] | yes | Names of the programs that the task needs. Null means every program of the pack, and an empty list none. |
| `timeoutSeconds` | integer | yes | Longest time for the agent in seconds, 1 to 86,400. Null takes the limit of the run. |
| `grader` | `PackTaskCheck` | yes | How the work is checked. |
| `reference` | `PackSolution` | yes | A solution that passes the check. |

### PackTaskCheck

How the work of a task is checked. Which fields count depends on `type`, as in `docs/PACKS.md`. The others are null.

| Field | Type | Null | Description |
|---|---|---|---|
| `type` | string | yes | A code of `packCheckType`. |
| `overlay` | string | yes | Folder in the pack with files that replace those of the agent before the check. At most 10,000 characters. |
| `commands` | `PackCommandLine[]` | yes | Commands that must succeed. At most 1,000. |
| `mutants` | `PackMistake[]` | yes | Mistakes that the tests of the agent must find. At most 1,000. |
| `files` | `PackFilePair[]` | yes | Files that must be equal byte for byte. At most 1,000. |
| `seeded` | `PackFinding[]` | yes | Findings that the answer must name. At most 1,000. |
| `minMatched` | integer | yes | How many findings it must name, 0 to 1,000. Null means all. |
| `maxFalsePositives` | integer | yes | Wrong findings that are allowed, 0 to 1,000. Default 0. |
| `matchAnywhere` | boolean | yes | Whether a finding counts anywhere in the answer, not only in an entry of a list. Default false. |
| `findingSections` | string[] | yes | Headings under which findings are looked for. Without any, the whole answer counts. At most 1,000. |
| `expectedVerdicts` | string[] | yes | Verdicts that count as right. At most 1,000. |
| `verdictTag` | string | yes | Word before the verdict. Default `VERDICT`. At most 256 characters. |
| `verdictReader` | string | yes | Name of a reader of the host that finds the verdict instead. At most 256 characters. |
| `rubric` | string | yes | Text file of the pack with the questions for the judge. At most 10,000 characters. |
| `outputSchemaJson` | string | yes | Form that the answer must have, as text of a JSON Schema. At most 1,000,000 characters. |
| `outputSchemaName` | string | yes | Name of a form that the host knows, instead of `outputSchemaJson`. At most 256 characters. |

### PackMistake

A mistake that is put into a file, to see whether the tests of the agent find it.

| Field | Type | Null | Description |
|---|---|---|---|
| `id` | string | yes | Name of the mistake, unique in the task. At most 10,000 characters. |
| `file` | string | yes | File in the workspace. At most 10,000 characters. |
| `find` | string | yes | Text that is replaced. At most 1,000,000 characters. |
| `replace` | string | yes | Text that takes its place. At most 1,000,000 characters. |

### PackFilePair

A file of the workspace and what it must be.

| Field | Type | Null | Description |
|---|---|---|---|
| `path` | string | yes | File in the workspace. At most 10,000 characters. |
| `expected` | string | yes | File in the pack with the right content. At most 10,000 characters. |

### PackFinding

Something that the answer must name.

| Field | Type | Null | Description |
|---|---|---|---|
| `id` | string | yes | Name of the finding, unique in the task. At most 10,000 characters. |
| `description` | string | yes | What it is about. At most 1,000,000 characters. |
| `keywords` | string[] | yes | Phrases of which one must appear. At most 1,000. |

### PackSolution

A solution of a task that passes its check.

| Field | Type | Null | Description |
|---|---|---|---|
| `overlay` | string | yes | Folder in the pack with the changed files. At most 10,000 characters. |
| `output` | string | yes | Text file of the pack with the final answer. At most 10,000 characters. |

### PackFileEdit

A change to one file of a pack. Without `delete` the file is written, from `content` or from another file.

| Field | Type | Null | Description |
|---|---|---|---|
| `path` | string | yes | Relative path with forward slashes. Required. |
| `content` | string | yes | New content. |
| `encoding` | string | yes | `text` for UTF-8 or `base64`. Default `text`. |
| `from` | string | yes | File of the pack whose content is taken, as it is before the changes of this request. |
| `delete` | boolean | no | Whether the file is deleted. Default false. |

### PackChangeRequest

Change to a pack, but not to its tasks. What is null stays as it is.

| Field | Type | Null | Description |
|---|---|---|---|
| `packHash` | string | yes | `packHash` of the pack as you read it. Required. A pack that changed since answers `conflict`. |
| `name` | string | yes | Display name of the record. At most 128 characters. |
| `description` | string | yes | Description of the record. An empty text clears it. At most 1,024 characters. |
| `pack` | `PackDefinition` | yes | What the pack says about itself, whole. A null field in it is left out. |
| `taskOrder` | string[] | yes | Every task id in the new order. |
| `files` | `PackFileEdit[]` | yes | Files to write, copy and delete. `waffle-pack.json` cannot be among them. |
| `removeUnknown` | boolean | no | Whether fields that Waffle does not know are removed from what is changed. Default false: they stay. |

### PackTaskRequest

Task to add or change.

| Field | Type | Null | Description |
|---|---|---|---|
| `packHash` | string | yes | `packHash` of the pack as you read it. Required to change a task. A pack that changed since answers `conflict`. |
| `task` | `PackTaskDefinition` | yes | The whole task. A null field is left out of it. Required. |
| `files` | `PackFileEdit[]` | yes | Files to write, copy and delete with it. `waffle-pack.json` cannot be among them. |
| `removeUnknown` | boolean | no | Whether fields that Waffle does not know are removed from the task. Default false: they stay. |

### PackTaskCopyRequest

Copy of a task in the same pack.

| Field | Type | Null | Description |
|---|---|---|---|
| `packHash` | string | yes | `packHash` of the pack as you read it. When it is given, a pack that changed since answers `conflict`. |
| `title` | string | yes | Title of the copy, from which the server makes the id. Default: the title of the task. |

### PackCopyRequest

Copy of a pack.

| Field | Type | Null | Description |
|---|---|---|---|
| `name` | string | yes | Name of the copy. Default: the name of the pack. |

### PackCheckRequest

Pack or task to try without storing it.

| Field | Type | Null | Description |
|---|---|---|---|
| `packId` | string | yes | Stored pack that the draft belongs to. Null tries it alone. |
| `taskId` | string | yes | Task that `task` replaces. Null for a new one. |
| `pack` | `PackDefinition` | yes | What the pack says about itself. Null takes the stored values. |
| `task` | `PackTaskDefinition` | yes | The whole task. Null tries the pack alone. |
| `files` | `PackFileEdit[]` | yes | Files to write, copy and delete, as in a change. |
| `reply` | string | yes | An answer to compare with the expected findings and verdicts. Only for a check of the type `seededSet`. At most 1,000,000 characters. |

### PackFileInfo

A file of a pack, described for people.

| Field | Type | Null | Description |
|---|---|---|---|
| `id` | string | no | Record id of the file. |
| `path` | string | no | Relative path with forward slashes. |
| `sizeBytes` | integer | no | Size in bytes. |
| `hash` | string | no | SHA-256 of the content. |
| `text` | boolean | no | Whether it is UTF-8 text. Other files are shown by name only. |
| `byteOrderMark` | boolean | no | Whether the text starts with a byte order mark. |
| `lineEnding` | string | no | A code of `packLineEnding`. |

### PackApproval

A connected runner that approved a pack as it is now.

| Field | Type | Null | Description |
|---|---|---|---|
| `runnerId` | string | no | Runner. |
| `runnerName` | string | no | Name of the runner. |
| `packName` | string | no | Name that the pack has in the policy of the runner. |

### PackTaskDetail

A task with its place and what can be done with it.

| Field | Type | Null | Description |
|---|---|---|---|
| `packId` | string | no | Record id of the pack. |
| `packHash` | string | no | Hash of the pack now. Send it back with a change. |
| `packVersion` | integer | no | Version of the pack. Each change raises it by 1. |
| `id` | string | no | Task id. Empty when the task has none. |
| `index` | integer | no | Place in the pack, from 0. |
| `task` | `PackTaskDefinition` | no | The task. With `editBlock` `packUnreadable` it has only its id and title. |
| `editable` | boolean | no | Whether the task can be changed by a role that may. |
| `editBlock` | string | yes | A code of `packEditBlock`. Null when it can be changed. |
| `hasComments` | boolean | no | Whether the stored text of the task has comments. A change drops them. Comments elsewhere stay. |
| `files` | string[] | no | Files of the pack that the task uses besides the common starting files. |
| `ownFiles` | string[] | no | Those of them that nothing else in the pack uses. |
| `problems` | `FieldError[]` | no | What is wrong with the stored task, at most 100. `field` starts with `task`, and `code` is a code of `packProblem`. |

### PackDetail

A pack for people: what it says about itself, its tasks, its files and what a runner would start.

| Field | Type | Null | Description |
|---|---|---|---|
| `id` | string | no | Record id. |
| `name` | string | no | Display name. |
| `description` | string | yes | Description of the record. |
| `packHash` | string | no | Hash of the pack now. Send it back with a change. Runners approve packs by it. |
| `version` | integer | no | Version of the pack. Each change raises it by 1. 0 when it has none. |
| `builtIn` | boolean | no | Whether it ships with Waffle. |
| `valid` | boolean | no | Whether a run can use it. |
| `editable` | boolean | no | Whether the pack can be changed by a role that may. |
| `editBlock` | string | yes | A code of `packEditBlock`. Null when it can be changed. |
| `hasComments` | boolean | no | Whether the stored values of the pack have comments in them. A change to such a value drops them. |
| `pack` | `PackDefinition` | no | What the pack says about itself. |
| `tasks` | `PackTaskDetail[]` | no | Its tasks, in order. |
| `files` | `PackFileInfo[]` | no | Its files, by path. |
| `commands` | string[] | no | Every command that a runner starts for the pack, as `waffle runner allow pack` shows it. The server starts none of them. |
| `approvals` | `PackApproval[]` | no | Connected runners that approved exactly these files. |
| `problems` | `FieldError[]` | no | What is wrong with the pack besides its tasks, at most 100. `field` starts with `pack`, or is `files` with the parameter `path`. |

### PackCheckResponse

What a trial of a pack or task found. No command is started and no model is called.

| Field | Type | Null | Description |
|---|---|---|---|
| `valid` | boolean | no | Whether the draft can be stored: there are no `problems`. |
| `problems` | `FieldError[]` | no | Problems, at most 100. `field` is the place in the request, such as `task.grader.commands[0].executable`, and `code` a code of `packProblem`. |
| `warnings` | `FieldError[]` | no | What is allowed but probably not meant, at most 100. `code` is a code of `packWarning`. |
| `reply` | `PackReplyResult` | yes | How the reply of the request does. Null without one, or when only commands or a judge can check it. |

### PackReplyResult

How an answer compares with the expected findings and verdicts.

| Field | Type | Null | Description |
|---|---|---|---|
| `passed` | boolean | no | Whether it passes. |
| `matched` | string[] | no | Ids of the findings that it names. |
| `missed` | string[] | no | Ids of the findings that it does not name. |
| `wrongFindings` | string[] | no | Findings of the answer that are not expected. |
| `verdict` | string | yes | Verdict of the answer. Null when it has none or none is expected. |
| `reason` | string | no | Why it passes or not, in English. |

### PackFileContent

A file of a pack with its content.

| Field | Type | Null | Description |
|---|---|---|---|
| `path` | string | no | Relative path with forward slashes. |
| `sizeBytes` | integer | no | Size in bytes. |
| `text` | string | yes | The content, or null when it is no UTF-8 text or longer than 1,000,000 bytes. A byte order mark is left out. |

### TemplatePreviewSession

One conversation of a generated case.

| Field | Type | Null | Description |
|---|---|---|---|
| `system` | string | yes | System prompt. |
| `turns` | `TemplatePreviewTurn[]` | no | Turns in order. |
| `tools` | `TestTools` | yes | Tools, with the files of `fixture` in `files`. Null without tools. |
| `carriedFiles` | string[] | yes | Paths of files taken over from the conversation before, as they stood at its end. Null for none. |
| `actingTools` | string[] | no | Tools that change the simulated files by rules of the generator. |

### TemplatePreviewTurn

One turn of a generated case.

| Field | Type | Null | Description |
|---|---|---|---|
| `user` | string | no | User message. |
| `tag` | string | yes | Label of the turn. |
| `given` | string | yes | Fixed reply of the assistant, which the model finds in the conversation as its own. Null when the model is asked. |
| `reference` | string | no | Correct answer. Empty in a turn with a fixed reply. |
| `referenceToolCalls` | `TestToolCall[]` | no | Tool calls a correct run makes before its answer. |
| `branches` | `TestBranch[]` | yes | What the user says instead, depending on what the model did in the turn before. Null for a fixed message. |

### GraderInfo

A grader.

| Field | Type | Null | Description |
|---|---|---|---|
| `id` | string | no | Grader id. |
| `kind` | string | no | `mechanical` or `judged`. |

### TelemetryField

A recorded field.

| Field | Type | Null | Description |
|---|---|---|---|
| `name` | string | no | Field name as returned by this API. |
| `recordKind` | string | no | Kind of record. |
| `type` | string | no | `text`, `integer`, `number`, `boolean`, `time`, `list`, `map` or `json`. |
| `unit` | string | yes | Unit. |
| `description` | string | no | Description. |
| `sensitivity` | string | no | `content` when it may hold private text, otherwise `none`. |

### ProfileRequest

Profile to create or change.

| Field | Type | Null | Description |
|---|---|---|---|
| `name` | string | yes | Display name. Default: the name in the document. At most 128 characters. |
| `description` | string | yes | Description. At most 1024 characters. |
| `document` | JSON | yes | Run profile document, schema version 1.0. Required to create. |

### ProfileResolveRequest

Settings to resolve.

| Field | Type | Null | Description |
|---|---|---|---|
| `profileId` | string | yes | Stored profile. At most 64 characters. |
| `document` | JSON | yes | Run profile document, instead of `profileId`. |
| `settings` | JSON | yes | Explicit run settings that replace the profile's run-level values. |
| `dimension` | string | yes | Dimension to resolve for. At most 128 characters. |
| `subDimension` | string | yes | Sub-dimension to resolve for. At most 128 characters. |
| `template` | string | yes | Template to resolve for. At most 256 characters. |

### ResolvedSetting

A setting with its value and origin.

| Field | Type | Null | Description |
|---|---|---|---|
| `step` | string | no | `behavior`, `judging`, `performance` or `packs`. |
| `scope` | string | yes | Scope it was resolved for. Null means the whole step. |
| `name` | string | no | Setting name. |
| `group` | string | no | Group. |
| `value` | string | yes | Value as text. Null means not set. |
| `origin` | string | no | Where the value came from, one of `settingOrigin` in the code lists. |
| `originName` | string | yes | Name of the dimension, sub-dimension, template, probe, pack or task the value was set for. |
| `unit` | string | yes | Unit. |
| `affectsResults` | boolean | no | Whether it can change scores. |

### ProfileResolveResponse

Resolved settings.

| Field | Type | Null | Description |
|---|---|---|---|
| `settings` | `ResolvedSetting[]` | no | Settings of every step, at most 1,000. |

### ValidationResponse

Result of a validation.

| Field | Type | Null | Description |
|---|---|---|---|
| `valid` | boolean | no | Whether it is valid. |
| `errors` | string[] | no | Errors, at most 100. |
| `warnings` | string[] | no | Warnings, at most 100. |
| `itemCount` | integer | no | Templates, tasks or settings found. |

### UploadFile

A file in an upload.

| Field | Type | Null | Description |
|---|---|---|---|
| `path` | string | yes | Relative path with forward slashes. Required. At most 512 characters. |
| `content` | string | yes | Text content, or base64 when `encoding` is `base64`. Required. |
| `encoding` | string | yes | `text` (default) or `base64`. At most 16 characters. |

### SuiteRequest

Suite to create or change.

| Field | Type | Null | Description |
|---|---|---|---|
| `name` | string | yes | Display name. Required to create. At most 128 characters. |
| `description` | string | yes | Description. At most 1024 characters. |
| `files` | `UploadFile[]` | yes | All files of the suite. Required to create, where an empty list makes a suite without tests. In an update they replace every stored file and must not be empty. |

### PackRequest

Pack to create or change.

| Field | Type | Null | Description |
|---|---|---|---|
| `name` | string | yes | Display name. Default: the name in `waffle-pack.json`. At most 128 characters. |
| `description` | string | yes | Description. At most 1024 characters. |
| `files` | `UploadFile[]` | yes | All files of the pack, with `waffle-pack.json` at the top. Required to create. In an update they replace every stored file. |

### RunRequest

Run to plan or start.

| Field | Type | Null | Description |
|---|---|---|---|
| `name` | string | yes | Display name. Default: made from the subject and selection. At most 256 characters. |
| `subjectId` | string | yes | Subject. Required. At most 64 characters. |
| `judgeId` | string | yes | Judge. At most 64 characters. |
| `profileId` | string | yes | Profile. Default: built-in limits and defaults only. At most 64 characters. |
| `profile` | JSON | yes | Run profile document, instead of `profileId`. |
| `settings` | JSON | yes | Explicit run settings, for example `{ "trials": 5, "limits": { "maxCostUsd": 2 } }`. A `telemetryLevel` above the setting `runs.telemetryLevel` is refused with `validationFailed`. |
| `selection` | string[] | yes | Dimensions, groups or templates. Default: the profile's selection, otherwise `quick`, as in `waffle run`. `all` runs every dimension. An empty list is refused. |
| `steps` | string[] | yes | Steps to run: `behavior` (the cases), `performance` and `packs`, one or more of them. Default: the cases, and the performance step when the profile turns it on. Not empty. Task packs run whenever `packIds` names some, so `["packs"]` runs nothing else. `performance` needs a subject with `api` or `command` access. `packs` needs `packIds` and a subject with `harness` or `command` access. |
| `suiteIds` | string[] | yes | Stored suites to load beside the built-in ones, at most 32. |
| `packIds` | string[] | yes | Packs to run, at most 32. They need a runner. |
| `executor` | string | yes | `automatic` (default), `server` or `runner`. At most 16 characters. |
| `runnerId` | string | yes | Runner to use. At most 64 characters. |
| `runnerLabels` | string[] | yes | Labels a runner must have, at most 32. |
| `labels` | map of string | yes | Free labels, at most 32. |
| `idempotencyKey` | string | yes | Up to 128 characters. Repeating a request with the same key returns the first run. The `Idempotency-Key` header does the same. At most 128 characters. |
| `factoryTests` | `FactoryTests` | yes | Version of the tests that ship with Waffle. Default `changed` when the tenant has changes, otherwise `original`. A stored request always names it. |

`GET /api/v1/runs/{id}/request` gives this record for a run that was started here. It has no `idempotencyKey`, and `steps` says what the run did. `profileId` is set when the profile is still what it was. When it was changed or deleted since, `profile` has the document as it was, so the same request gives the same run. An import or a repeated judging has no request and answers `invalidState`.

### RunUpdateRequest

Change to a run.

| Field | Type | Null | Description |
|---|---|---|---|
| `name` | string | yes | Display name. At most 256 characters. |
| `hardware` | string | yes | What the model ran on, such as `NVIDIA GB10`. An empty string removes it. At most 128 characters. |
| `labels` | map of string | yes | Replaces every label, at most 32. |

### RunCloneRequest

Start a run again.

| Field | Type | Null | Description |
|---|---|---|---|
| `name` | string | yes | Display name of the new run. At most 256 characters. |
| `subjectId` | string | yes | Different subject. At most 64 characters. |
| `idempotencyKey` | string | yes | As in `RunRequest`. At most 128 characters. |

### RunReplayRequest

Repeat judging over stored transcripts.

| Field | Type | Null | Description |
|---|---|---|---|
| `judgeId` | string | yes | Judge. Required. At most 64 characters. |
| `name` | string | yes | Display name of the new run. At most 256 characters. |
| `idempotencyKey` | string | yes | As in `RunRequest`. At most 128 characters. |

### RunPlanDimension

Planned size of one dimension.

| Field | Type | Null | Description |
|---|---|---|---|
| `dimension` | string | no | Dimension id. |
| `cases` | integer | no | Cases. |
| `applicableCases` | integer | no | Cases the subject can run. |
| `trials` | integer | no | Trials. |

### RunExecutorOption

An executor and whether it can do the run.

| Field | Type | Null | Description |
|---|---|---|---|
| `executor` | string | no | `server` or `runner`. |
| `runnerId` | string | yes | Runner. |
| `name` | string | no | Name. |
| `eligible` | boolean | no | Whether it can run it now. |
| `reason` | string | yes | Why not. |
| `remedy` | string | yes | Command that allows the work, to run on the computer of the runner, or null when no command does. |

### RunMessage

A sentence with its code, so that it can be shown in another language.

| Field | Type | Null | Description |
|---|---|---|---|
| `text` | string | no | The sentence in English, exactly as in the list that shows it. |
| `code` | string | no | Stable code, one of `reportMessage`, `planMessage` or `resumeMessage` in the code lists. |
| `parameters` | map of string | no | Values in the sentence. |

### TaskMutant

One deliberate mistake that tests had to find.

| Field | Type | Null | Description |
|---|---|---|---|
| `id` | string | no | Id within the task. |
| `applied` | boolean | no | Whether the mistake could be put into the code. |
| `killed` | boolean | no | Whether the tests found it. |
| `reason` | string | yes | Explanation. Null when the run keeps no content. |

### RunPlanResponse

What a run would do.

| Field | Type | Null | Description |
|---|---|---|---|
| `selection` | string[] | no | Selected dimensions. |
| `settings` | `ResolvedSetting[]` | no | Resolved settings, at most 1,000. |
| `dimensions` | `RunPlanDimension[]` | no | Size by dimension. |
| `cases` | integer | no | Cases. |
| `applicableCases` | integer | no | Cases the subject can run. |
| `trials` | integer | no | Trials. |
| `estimatedRequests` | integer | no | Estimated requests. |
| `estimatedInputTokens` | integer | no | Estimated input tokens. |
| `estimatedOutputTokens` | integer | no | Estimated output tokens. |
| `estimatedCostUsd` | number | yes | Estimated cost, when the subject has prices. |
| `estimatedJudgeRequests` | integer | no | Estimated requests to the judge, without repeated ones. The counts above leave the judge out. |
| `estimatedJudgeInputTokens` | integer | no | Estimated input tokens of the judge. |
| `estimatedJudgeOutputTokens` | integer | no | Estimated output tokens of the judge. |
| `estimatedJudgeCostUsd` | number | yes | Estimated cost of the judge at its own prices, or null when it has none or nothing is judged. |
| `warnings` | string[] | no | Warnings. |
| `messages` | `RunMessage[]` | no | Codes and values of the sentences in `warnings`, matched by equal text. A sentence without a code has no entry. |
| `performance` | `RunPlanPerformance` | yes | What the performance step would send, or null when it will not run. The estimates above leave it out. |
| `packs` | `RunPlanPacks` | yes | What the packs step would do, or null when the run names no pack. The counts above leave it out. Its tokens and cost are not estimated, because an agent decides itself how many requests it sends. |
| `executors` | `RunExecutorOption[]` | no | Executors, at most 100. |
| `factoryTests` | `FactoryTests` | no | Version of the tests that ship with Waffle that the run would use. |
| `changedTests` | `ChangedTest[]` | no | Tests that ship with Waffle, are part of the selection and are changed or off. Empty with `original`. |

### RunPlanPacks

What the packs step of a run would do.

| Field | Type | Null | Description |
|---|---|---|---|
| `tasks` | integer | no | Tasks that are turned on. |
| `trials` | integer | no | Trials of these tasks. |
| `packs` | `RunPlanPack[]` | no | Size by pack. |

### RunPlanPack

Planned size of one task pack.

| Field | Type | Null | Description |
|---|---|---|---|
| `packId` | string | no | Pack. |
| `name` | string | no | Name. |
| `tasks` | integer | no | Tasks that are turned on. |
| `trials` | integer | no | Trials of these tasks. |

### RunPlanPerformance

What the performance step of a run would send.

| Field | Type | Null | Description |
|---|---|---|---|
| `estimatedRequests` | integer | no | Requests before retries. |
| `estimatedInputTokens` | integer | no | Input tokens. |
| `estimatedOutputTokens` | integer | no | Most output tokens. |
| `estimatedCostUsd` | number | yes | Most cost in US dollars, when the subject has prices. |
| `workloads` | `RunPlanWorkload[]` | no | What is measured. |

### RunPlanWorkload

One set of timed requests a run would send.

| Field | Type | Null | Description |
|---|---|---|---|
| `probe` | string | no | Probe. |
| `name` | string | no | Name of the workload. |
| `concurrency` | integer | no | Requests at the same time. |
| `targetInputTokens` | integer | no | Input size asked for. |
| `outputTokens` | integer | no | Most output tokens of a request. |
| `requests` | integer | no | Requests, warm-up included and before retries. 0 when it is skipped. |
| `skipReason` | string | yes | Why it will not run, in English, or null when it will. |

### RunPerformance

What the performance step of a run found out besides its statistics and samples.

| Field | Type | Null | Description |
|---|---|---|---|
| `measured` | boolean | no | Whether the run has a result of the step. Without one, the other fields say nothing. |
| `complete` | boolean | no | Whether everything planned was measured. |
| `incompleteReasons` | string[] | no | Why it is not complete, in English. |
| `warnings` | string[] | no | What to know when reading the numbers, in English. |
| `messages` | RunMessage[] | no | Codes and values of the sentences in incompleteReasons, warnings, timeoutReason, contextReason and the reasons of the workloads, found by their text. |
| `startedUtc` | time | yes | When the step started, or null. |
| `durationMs` | number | no | Milliseconds the step took. |
| `requests` | integer | no | Requests of the step, warm-up and retries included. They are not part of the usage of the run. |
| `inputTokens` | integer | no | Input tokens of the step. |
| `outputTokens` | integer | no | Output tokens of the step. |
| `tokensEstimated` | boolean | no | Whether some tokens were estimated. |
| `estimatedCostUsd` | number | yes | Cost of the step in US dollars, or null without prices. |
| `requestTimeoutSeconds` | integer | yes | Suggested limit for a whole request in seconds, or null. |
| `inactivityTimeoutSeconds` | integer | yes | Suggested limit for silence in a streamed answer, in seconds, or null. |
| `stallTimeoutSeconds` | integer | yes | Silence in seconds after which work that uses the model counts as stuck, or null. |
| `timeoutSamples` | integer | no | Measured requests behind the suggestions. |
| `timeoutReason` | string | yes | Why a suggestion is missing, in English, or null. |
| `configuredContextTokens` | integer | yes | Context size the run was set to, or null when it was not looked up. |
| `reportedContextTokens` | integer | yes | Context size the endpoint reports, or null. |
| `contextSource` | string | yes | Where the endpoint reports it, or null. |
| `contextComparison` | string | yes | `notReported`, `equal`, `reportedSmaller` or `reportedLarger`, or null when it was not looked up. |
| `contextReason` | string | yes | Why the endpoint's context size is not known, in English, or null when it is known or was not looked up. |
| `cacheColdMedianMs` | number | yes | Median time to the first output, or in total when the replies were not streamed, of new prompts, or null when the cache was not measured. |
| `cacheWarmMedianMs` | number | yes | Median time to the first output, or in total when the replies were not streamed, of repeated prompts, or null when the cache was not measured. |
| `sharedRuns` | `RunReference[]` | no | Runs of the same tenant that used the host during the measurement and made it wait, at most 10, with their present names. Runs that were deleted are left out. Empty when there were none, and when the other work belongs to another tenant: nothing tells that. |
| `workloads` | `RunPerformanceWorkload[]` | no | What was measured. |
| `contentWithheld` | boolean | no | Whether error texts are left out because the caller may not read content. |

A run without the step answers `measured: false`. Requests of the step count against the limits of the run, and its usage is kept apart from that of the cases.

### RunReference

Another run, by id and name.

| Field | Type | Null | Description |
|---|---|---|---|
| `id` | string | no | Id of the run. |
| `name` | string | no | Name of the run as it is now. |

### RunPerformanceWorkload

Outcome of one set of timed requests.

| Field | Type | Null | Description |
|---|---|---|---|
| `probe` | string | no | Probe. |
| `name` | string | no | Name of the workload. |
| `concurrency` | integer | no | Requests at the same time. |
| `targetInputTokens` | integer | no | Input size asked for. |
| `requests` | integer | no | Requests without warm-up, retries included. |
| `succeeded` | integer | no | Requests that succeeded. |
| `failed` | integer | no | Requests that failed. |
| `retries` | integer | no | Requests that were sent again. |
| `failures` | map of integer | no | Failed requests by kind of failure. |
| `complete` | boolean | no | Whether everything planned was measured. |
| `skipReason` | string | yes | Why it was skipped, in English, or null. |
| `incompleteReason` | string | yes | Why it is not complete, in English, or null. |
| `requestsPerSecond` | number | yes | Successful requests per second, or null when it was not measured. |
| `outputTokensPerSecond` | number | yes | Output tokens per second of all clients together, or null when it was not measured. |
| `tokensEstimated` | boolean | no | Whether output tokens were estimated. |

### RunUsage

Usage of a run.

| Field | Type | Null | Description |
|---|---|---|---|
| `inputTokens` | integer | no | Input tokens of the model for the cases. The other parts have fields of their own. |
| `outputTokens` | integer | no | Output tokens of the model for the cases. |
| `requests` | integer | no | Requests to the model for the cases. |
| `retries` | integer | no | Retries. |
| `judgeRequests` | integer | no | Judge requests. |
| `tokensEstimated` | boolean | no | Whether some counts are estimates. |
| `estimatedCostUsd` | number | yes | Estimated cost of what the model did for the cases in US dollars. |
| `measurementRequests` | integer | no | Requests of the performance step. |
| `measurementInputTokens` | integer | no | Input tokens of the performance step. |
| `measurementOutputTokens` | integer | no | Output tokens of the performance step. |
| `measurementCostUsd` | number | yes | Estimated cost of the performance step in US dollars, or null when it is not known. |
| `judgeInputTokens` | integer | yes | Input tokens of the judge, or null when none were measured. They are not among `inputTokens`. |
| `judgeOutputTokens` | integer | yes | Output tokens of the judge, or null when none were measured. They are not among `outputTokens`. |
| `judgeCostUsd` | number | yes | Estimated cost of the judge in US dollars, or null when it used nothing or its prices are not known. It is not part of `estimatedCostUsd`. |
| `packRequests` | integer | no | Requests of task packs that the subject reported. They are not among `requests`. |
| `packInputTokens` | integer | no | Input tokens of task packs. They are not among `inputTokens`. |
| `packOutputTokens` | integer | no | Output tokens of task packs. They are not among `outputTokens`. |
| `packCostUsd` | number | yes | Estimated cost of task packs in US dollars, or null when it is not known. |
| `earlierRequests` | integer | no | Requests of parts of the run that were given up because it started over, those to the judge included. |
| `earlierInputTokens` | integer | no | Input tokens of those parts. |
| `earlierOutputTokens` | integer | no | Output tokens of those parts. |
| `earlierCostUsd` | number | yes | Estimated cost of those parts in US dollars, or null when it is not known. |
| `earlierJudgeRequests` | integer | no | Those of `earlierRequests` that went to the judge. |
| `earlierJudgeInputTokens` | integer | no | Those of `earlierInputTokens` that the judge used. |
| `earlierJudgeOutputTokens` | integer | no | Those of `earlierOutputTokens` that the judge used. |
| `earlierCostWithoutJudgeUsd` | number | yes | Estimated cost of those parts without the judge in US dollars, or null when it is not known. |
| `totalRequests` | integer | no | All requests of the run, those to the judge included. |
| `totalRequestsWithoutJudge` | integer | no | All requests of the run except those to the judge. |
| `totalTokens` | integer | no | All tokens of the run, as in `Run`. |
| `totalCostUsd` | number | yes | Estimated cost of all of it in US dollars, as in `Run`. |
| `totalTokensWithoutJudge` | integer | no | All tokens of the run without those of the judge, as in `Run`. |
| `totalCostWithoutJudgeUsd` | number | yes | Estimated cost of the run without the judge in US dollars, as in `Run`. |
| `byDimension` | `UsageGroup[]` | no | Usage of trials by dimension, at most 100. |
| `byTemplate` | `UsageGroup[]` | no | Usage of trials by template, the 100 largest. |
| `byPurpose` | `UsageGroup[]` | no | The parts of the total: `subject` for the cases, `performance`, `packs`, `judge`, and `earlier` for what was used before the run started over. Their tokens add up to `totalTokens`. When stored conversations were judged again, only the judge, and `byDimension` and `byTemplate` are empty: `parentRunId` names the run with the usage of the model. |

### UsageGroup

Usage of one group.

| Field | Type | Null | Description |
|---|---|---|---|
| `key` | string | no | Dimension, template, purpose, model or day. |
| `runs` | integer | no | Runs. |
| `trials` | integer | no | Trials. Those of a run that was judged again count once. |
| `requests` | integer | no | Requests of all parts of the runs, also those of performance steps and to judges. By dimension and template only those of the trials. |
| `inputTokens` | integer | no | Input tokens of the same parts. |
| `outputTokens` | integer | no | Output tokens of the same parts. |
| `costUsd` | number | yes | Estimated cost of the same parts in US dollars. Null when no cost is known. |
| `measurementRequests` | integer | no | Those of the requests that belong to a performance step. |
| `measurementInputTokens` | integer | no | Those of the input tokens that belong to a performance step. |
| `measurementOutputTokens` | integer | no | Those of the output tokens that belong to a performance step. |
| `measurementCostUsd` | number | yes | The part of the cost that belongs to a performance step, or null when it is not known. |
| `judgeRequests` | integer | no | Those of the requests that went to a judge. |
| `judgeInputTokens` | integer | no | Those of the input tokens that a judge used. |
| `judgeOutputTokens` | integer | no | Those of the output tokens that a judge used. |
| `judgeCostUsd` | number | yes | The known part of the cost that belongs to a judge, or null when none is known. |
| `costWithoutJudgeUsd` | number | yes | The known cost of the same parts without the judge in US dollars. A judge without prices does not make it null. |
| `pricedRuns` | integer | no | Runs whose whole cost is known, which `costUsd` adds up. Always 0 by dimension and template. |
| `unpricedRuns` | integer | no | Runs that used tokens without a known cost, because their subject or judge has no prices. `costUsd` leaves those tokens out. Always 0 by dimension and template. |
| `unpricedRunsWithoutJudge` | integer | no | Those of `unpricedRuns` in which something other than the judge has no known cost. `costWithoutJudgeUsd` leaves those tokens out. |

### TimelineItem

A bar on the timeline of a trial.

| Field | Type | Null | Description |
|---|---|---|---|
| `id` | string | no | Record id. |
| `parentId` | string | yes | Record it belongs to. |
| `kind` | string | no | `turn`, `request`, `attempt`, `toolCall`, `command`, `check` or `judgeVote`. |
| `name` | string | yes | Label. |
| `status` | string | yes | Status. |
| `startOffsetMs` | number | yes | Milliseconds from the start of the run. Null when it was not recorded. |
| `durationMs` | number | yes | Duration. |
| `position` | integer | no | Order within its kind. |

### BaselineRequest

Baseline to create or change.

| Field | Type | Null | Description |
|---|---|---|---|
| `name` | string | yes | Display name. Required to create. At most 128 characters. |
| `description` | string | yes | Description. At most 1024 characters. |
| `runId` | string | yes | Run with results. Required to create. At most 64 characters. |

### ComparisonRequest

Comparison to create or rename.

| Field | Type | Null | Description |
|---|---|---|---|
| `name` | string | yes | Display name. At most 256 characters. |
| `baselineRunId` | string | yes | Run compared with. Required to create unless `baselineId` is given. At most 64 characters. |
| `baselineId` | string | yes | Baseline, instead of `baselineRunId`. At most 64 characters. |
| `candidateRunId` | string | yes | Run under test. Required to create. At most 64 characters. |
| `tolerance` | number | yes | Largest drop that is not a regression. Default 0.02. |

### LeaderboardEntry

A model on the leaderboard. The same model in another agent program is another entry. `docs/VALIDITY.md` explains the statistics and what a rank does not say.

The rank comes from one run of each model: the newest that qualifies, among the 50 newest. Runs that are still going on and replays are left out. The score is the mean
over the dimensions of the selection `ranking`, or the one `dimension` of the filter. Models are compared in pairs on the same cases, and a rank is a range,
`rankFrom` to `rankTo`, because models that cannot be told apart share it. They are ranked only within a pool, whose scores all cover the same dimensions. A
model whose runs do not qualify comes last, with `reasons` and without a rank or score. Dimensions that show how a model behaves are in `dimensions` and count for nothing.
The filter `model` leaves out other entries and changes no rank, while the range and `subjectId` limit the runs that are compared.

| Field | Type | Null | Description |
|---|---|---|---|
| `rankFrom` | integer | yes | Best place the results allow: one more than the models that are clearly better. Null without a rank. |
| `rankTo` | integer | yes | Worst place the results allow: the models of the pool without those that are clearly worse. Null without a rank. |
| `groups` | integer[] | no | Groups of the pool that the model belongs to, numbered from the best. No two models of a group can be told apart. |
| `pool` | integer | no | Number of the pool. Models are ranked only among those whose scores cover the same dimensions. 0 without a rank. |
| `poolModels` | integer | no | Models in the pool. 0 without a rank. |
| `smallestDifference` | number | yes | Smallest difference between two models of the pool that is found in 80 of 100 cases. Smaller ones may exist without being seen. Null without a rank. |
| `reasons` | `RunMessage[]` | no | Why the model has no rank. Empty with a rank. |
| `notMeasured` | string[] | no | Dimensions that count and could not be given to the model, for example because it has no tool calling or because prompts did not fit its context window. They are not scored 0. |
| `casesTooLong` | integer | no | Cases of the dimensions that count that did not fit the context window which the endpoint gives the model. They count neither for nor against it. |
| `runId` | string | no | The run that the rank or its reasons come from. |
| `setup` | `LeaderboardSetup` | no | What was measured in that run, and how. |
| `comparisons` | `LeaderboardComparison[]` | no | The model against every other one of its pool. Empty without a rank. |
| `model` | string | no | Model, or the name of the subject when its model is not known. |
| `harness` | string | yes | Agent program that used the model, or null when it was called directly. The same model in another program is another entry. |
| `provider` | string | yes | API style of the newest run, or null when it is not known. |
| `subjectId` | string | yes | Subject of the newest run, or null when it is not known. |
| `subjectName` | string | yes | Name of the subject of the newest run, or null when it is not known. |
| `score` | number | yes | Mean of the scores in the dimensions that count, or null without a rank. Minimum 0, maximum 1. |
| `low` | number | yes | Lower bound of the 95% interval of the score, or null when it is not known. Minimum 0, maximum 1. |
| `high` | number | yes | Upper bound of the 95% interval of the score, or null when it is not known. Minimum 0, maximum 1. |
| `cases` | integer | no | Cases behind the score that every model of the pool has in common. Without a rank the graded cases of the dimensions that count. |
| `runs` | integer | no | Finished runs of the model with a score. |
| `tokensPerSecond` | number | yes | `tokensPerSecond` of the newest run for which it is known, or null. Minimum 0, values that are not finite become null. |
| `lastUtc` | time | no | Start of the newest run. |
| `dimensions` | `LeaderboardScore[]` | no | Scores by dimension, in the order of their ids. |

### LeaderboardSetup

What was measured, and how. A score belongs to this build of a model under these settings, not to its name.

| Field | Type | Null | Description |
|---|---|---|---|
| `hardware` | string | yes | What the model ran on: hardware or a service. Speeds on different hardware say little about the models. Null when it is not known. |
| `quantization` | string | yes | How the weights of the model were made smaller, such as `Q4_K_M`. Null when the endpoint does not tell. |
| `parameterSize` | string | yes | Number of parameters of the model as the endpoint writes it, such as `30.5B`. Null when it does not tell. |
| `contextTokens` | integer | yes | Context window that the endpoint gives the model, in tokens. Null when it does not tell. |
| `trials` | integer | no | Trials of each case. |
| `seed` | integer | yes | Seed of the cases. Null when it is not known. |
| `maxContextTokens` | integer | yes | Largest context of a case, in tokens. Null when it is not known. |
| `maxToolIterations` | integer | yes | Most rounds of tool calls in a turn. Null when it is not known. |
| `temperature` | number | yes | Sampling temperature. Null for the default of the endpoint. |
| `topP` | number | yes | Nucleus sampling. Null for the default of the endpoint. |
| `maxTokens` | integer | yes | Limit on the tokens of a reply. Null for the default of the endpoint. |
| `reasoningEffort` | string | yes | Reasoning effort that was asked for. Null for the default of the model. |
| `suiteVersions` | map of string | no | Suite id to its version. Empty when the versions are not known. |

### LeaderboardComparison

A model compared with another one of its pool, on the same cases.

| Field | Type | Null | Description |
|---|---|---|---|
| `model` | string | no | The other model. |
| `harness` | string | yes | Agent program of the other model. Null for a model behind an endpoint. |
| `difference` | number | no | Score of the entry minus that of the other model, -1 to 1. |
| `standardError` | number | no | Standard error of the difference, from resamples of whole templates. |
| `pValue` | number | no | P-value of the difference after the correction for all pairs of the pool. |
| `separable` | boolean | no | Whether the two models can be told apart. |

### LeaderboardScore

Score of a model in one dimension of the leaderboard, from one run.

| Field | Type | Null | Description |
|---|---|---|---|
| `dimension` | string | no | Dimension id. |
| `score` | number | no | Score. |
| `low` | number | yes | Lower bound of the 95% interval. |
| `high` | number | yes | Upper bound of the 95% interval. |
| `cases` | integer | no | Graded cases. |
| `confidence` | string | no | How sure the score is: `high`, `medium`, `low` or `insufficient`. |
| `subDimensions` | integer | no | Sub-dimensions behind the score. |
| `capability` | boolean | no | Whether the dimension measures what a model is able to do. The others show how it behaves and are never a part of the score. |
| `comparable` | boolean | no | Whether it covers the same sub-dimensions as the scores of most models, with the same own suites. Only then can it count. |
| `ranked` | boolean | no | Whether the dimension counts for the rank that was asked for. An entry without a rank has it too, for the dimensions that would count. |
| `judgeModel` | string | yes | Model of the judge of the run. Null when it had none. |
| `runId` | string | no | Run the score comes from. |
| `runName` | string | no | Name of the run. |
| `atUtc` | time | no | Start of the run. |

### TestQualityEntry

How a template, or one of its cases, did over several models. A flag asks a person to look at the test. It never changes a score.

The newest complete run of each model counts, among runs with the most common seed and the same content of the suites. Only tests that at least five models had are listed.

| Field | Type | Null | Description |
|---|---|---|---|
| `template` | string | no | Template id. |
| `caseKey` | string | yes | Case id. Null for the template as a whole. |
| `dimension` | string | no | Dimension id. |
| `subDimension` | string | no | Sub-dimension id. |
| `models` | integer | no | Models with a score for it, at least 5. |
| `cases` | integer | no | Cases of the template that count. 1 for a case. |
| `solveRate` | number | no | Share of the models that passed a case in every trial. For a template the mean over its cases. |
| `meanScore` | number | no | Mean score over the models. |
| `discrimination` | number | yes | Correlation over the models between the score in this test and the mean score in all others, -1 to 1. Null when every model scored the same. |
| `flags` | string[] | no | Flags, from the list `testFlag`. |
| `review` | boolean | no | Whether a person should look at the template: nobody solves it, or it discriminates negatively. Always false for a case. |

### ModelProfile

Speed, use and behavior of a model, measured in the tests that its place on the leaderboard comes from.

The trials are those of the dimensions that count on the leaderboard, from the runs its scores come from, so all models of one pool were measured in the same tests. Trials of task packs and of the performance step are left out. With `dimension` in the filter, only the tests of that dimension count. The order and the paging are those of the leaderboard.

| Field | Type | Null | Description |
|---|---|---|---|
| `rankFrom` | integer | yes | Best place on the leaderboard that the results allow, or null for a model without a rank. Its numbers can then cover other tests. |
| `rankTo` | integer | yes | Worst place on the leaderboard that the results allow, or null for a model without a rank. |
| `pool` | integer | no | Number of its pool on the leaderboard. Only models of one pool were measured in the same tests. 0 without a rank. |
| `model` | string | no | Model, or the name of the subject when its model is not known. |
| `harness` | string | yes | Agent program that used the model, or null when it was called directly. |
| `score` | number | yes | Score on the leaderboard, or null without a rank. |
| `runIds` | string[] | no | Runs the numbers come from, the newest first. |
| `endpointHosts` | string[] | no | Hosts that answered. Speeds on different computers say little about the models. |
| `graded` | integer | no | Graded trials. |
| `solved` | integer | no | Graded trials with the full score. |
| `partial` | integer | no | Graded trials with a part of the score. |
| `failed` | integer | no | Graded trials with a score of 0. |
| `errors` | integer | no | Trials that ended with an error. They are not graded. |
| `checksTotal` | integer | no | Checks of the graded trials that count for the score. |
| `checksPassed` | integer | no | Checks that passed. |
| `repeatedCases` | integer | no | Cases with two or more graded trials. |
| `steadyCases` | integer | no | Repeated cases with the same score in every trial. |
| `requests` | integer | no | Requests of the trials. |
| `retries` | integer | no | Retries of the trials. |
| `inputTokens` | integer | no | Input tokens of the trials. |
| `outputTokens` | integer | no | Output tokens of the trials, those of reasoning included. |
| `reasoningTokens` | integer | yes | Output tokens spent on reasoning, or null when the endpoint reported none. |
| `costUsd` | number | yes | Cost of the trials in USD, or null when a request has no price. |
| `tokensPerSecond` | number | yes | Output tokens per second of the whole run, all parallel requests together, as on the leaderboard. Null when it is not known. |
| `answerMs` | `ValueSpread` | yes | Time the model took for a trial, waits inside Waffle left out. Null when it was not recorded, as in an imported report. |
| `firstOutputMs` | `ValueSpread` | yes | Time until the first output of a trial. Null when the endpoint did not stream. |
| `answerTokensPerSecond` | `ValueSpread` | yes | Output tokens per second within one trial. Null when its time or tokens are not known. |
| `answerTokens` | `ValueSpread` | yes | Output tokens of a trial. Null when none were reported. |
| `dimensions` | `ModelProfilePart[]` | no | Results by dimension, in the order of their ids. |
| `subDimensions` | `ModelProfilePart[]` | no | Results by sub-dimension, in the order of their ids. |
| `tests` | `ModelProfilePart[]` | no | Results by test, in the order of their ids. |

### ModelProfilePart

Results of a model in a part of its tests: a dimension, a sub-dimension or one test.

| Field | Type | Null | Description |
|---|---|---|---|
| `id` | string | no | Id of the dimension, sub-dimension or test. |
| `dimension` | string | no | Dimension it belongs to. |
| `score` | number | yes | Score, or null when nothing was graded. |
| `trials` | integer | no | Graded trials. |
| `solved` | integer | no | Graded trials with the full score. |
| `medianAnswerMs` | number | yes | Median time the model took for a trial, or null when it is not known. |
| `meanOutputTokens` | number | yes | Mean output tokens of a trial, or null when none were reported. |

### ValueSpread

How a measurement is spread over the trials of a model.

Percentiles lie on a line between the two values next to them.

| Field | Type | Null | Description |
|---|---|---|---|
| `count` | integer | no | Trials with the measurement. |
| `mean` | number | no | Mean. |
| `minimum` | number | no | Smallest value. |
| `p05` | number | yes | 5th percentile, or null below 20 trials. |
| `p25` | number | no | 25th percentile. |
| `median` | number | no | Median. |
| `p75` | number | no | 75th percentile. |
| `p95` | number | yes | 95th percentile by nearest rank, or null below 20 trials. |
| `maximum` | number | no | Largest value. |

### ScorePoint

Score of a dimension in one run.

| Field | Type | Null | Description |
|---|---|---|---|
| `runId` | string | no | Run. |
| `runName` | string | no | Run name. |
| `subjectId` | string | yes | Subject. |
| `model` | string | yes | Model. |
| `dimension` | string | no | Dimension id, or `overall`. |
| `score` | number | yes | Score. |
| `low` | number | yes | Lower bound. |
| `high` | number | yes | Upper bound. |
| `cases` | integer | no | Graded cases. |
| `selection` | string[] | no | What the run was asked to measure, such as `quick`. Empty when it is unknown. |
| `selectionHash` | string | no | Hash of the sub-dimensions behind the score. Only scores with the same value cover the same behaviors. |
| `subDimensions` | integer | no | Sub-dimensions behind the score, the number that `selectionHash` covers. |
| `judged` | boolean | no | Whether the run had a judge. Without one, the behaviors that only a judge can grade have no score. |
| `complete` | boolean | no | Whether every planned trial of the run ran. |
| `atUtc` | time | no | Start of the run. |

### LatencyGroup

Latency of a group of requests or trials.

| Field | Type | Null | Description |
|---|---|---|---|
| `key` | string | no | Model. |
| `source` | string | no | `attempts`: the time of each request that was answered, without those that failed. `trials`: the model time of each graded trial, waits inside Waffle left out. `reports`: the duration of trials of which only a report is known, waits included. Replays are left out. |
| `count` | integer | no | Measurements. |
| `minimumMs` | number | yes | Minimum. |
| `medianMs` | number | yes | Median. |
| `meanMs` | number | yes | Mean. |
| `p95Ms` | number | yes | 95th percentile. Null below 20 measurements. |
| `maximumMs` | number | yes | Maximum. |

### ErrorGroup

Errors of one kind.

| Field | Type | Null | Description |
|---|---|---|---|
| `errorClass` | string | no | Kind of error, one of `errorClass` in the code lists. |
| `model` | string | yes | Model. |
| `count` | integer | no | Trials. |
| `runs` | integer | no | Runs. |
| `lastUtc` | time | yes | Most recent. |
| `example` | string | yes | One error message. |

### ExportRequest

Runs to export.

| Field | Type | Null | Description |
|---|---|---|---|
| `runIds` | string[] | yes | Runs, 1 to 100. Required. |
| `format` | `ExportFormat` | yes | Format. Default `json`. More than one run gives a zip file. |
| `includeTranscripts` | boolean | yes | Whether to include conversations. Default true. Needs the right to read content. |

### RunnerEnrollmentRequest

Runner to enroll.

| Field | Type | Null | Description |
|---|---|---|---|
| `name` | string | yes | Runner name. Required. At most 128 characters. It wins over a name that the runner sends when it enrolls. |
| `labels` | string[] | yes | Labels, at most 32. |
| `expiresMinutes` | integer | yes | Lifetime of the token. Default 60. 1 to 1440. |

### RunnerEnrollmentResponse

A one-time token, shown only here.

| Field | Type | Null | Description |
|---|---|---|---|
| `enrollment` | `RunnerEnrollment` | no | Enrollment. |
| `token` | string | no | Token for `waffle runner enroll`. |

### RunnerRedeemRequest

What a runner says about itself when it enrolls.

| Field | Type | Null | Description |
|---|---|---|---|
| `token` | string | yes | One-time token. Required. At most 512 characters. |
| `name` | string | yes | Name the runner proposes. The name of the enrollment wins. At most 128 characters. |
| `protocolVersion` | string | yes | Protocol version, `major.minor`. Required. At most 16 characters. |
| `waffleVersion` | string | yes | Waffle version of the runner. At most 64 characters. |
| `platform` | string | yes | Operating system. At most 256 characters. |
| `architecture` | string | yes | Processor architecture. At most 32 characters. |
| `labels` | string[] | yes | Labels, at most 64. Used when the enrollment has none. |

### RunnerRedeemResponse

The new runner. The credential is shown only here.

| Field | Type | Null | Description |
|---|---|---|---|
| `runnerId` | string | no | Runner. |
| `name` | string | no | Name of the runner. |
| `credential` | string | no | Secret for the runner link. |

### RequestHistoryBucket

Requests in one time bucket.

| Field | Type | Null | Description |
|---|---|---|---|
| `bucketStartUtc` | time | no | Start. |
| `bucketEndUtc` | time | no | End. |
| `successCount` | integer | no | Responses below 400. |
| `failureCount` | integer | no | Responses of 400 and above. |
| `averageDurationMs` | number | no | Mean duration. |

### RequestHistorySummary

Requests over time.

| Field | Type | Null | Description |
|---|---|---|---|
| `totalCount` | integer | no | Requests. |
| `totalSuccess` | integer | no | Responses below 400. |
| `totalFailure` | integer | no | Responses of 400 and above. |
| `averageDurationMs` | number | no | Mean duration. |
| `buckets` | `RequestHistoryBucket[]` | no | Every bucket of the range, at most 1,000. |

### DeletedResponse

Result of a bulk deletion.

| Field | Type | Null | Description |
|---|---|---|---|
| `deletedCount` | integer | no | Records deleted. |

### HealthResponse

Health of the server.

| Field | Type | Null | Description |
|---|---|---|---|
| `status` | string | no | `healthy` from `/health`, `ready` or `notReady` from `/ready`, and `restarting` from the restart route. |
| `checks` | map of string | no | Check to its result. `/ready` has `database` (`ok` or `databaseUnavailable`) and `server` (`ok` or `shuttingDown`). Empty for the other routes. |

### ServerInfo

About the server.

| Field | Type | Null | Description |
|---|---|---|---|
| `product` | string | no | `Waffle`. |
| `version` | string | no | Version. |
| `commit` | string | yes | Commit. |
| `runtime` | string | no | Runtime. |
| `operatingSystem` | string | no | Operating system. |
| `instanceId` | string | no | Changes at every start. Event sequence numbers belong to one instance. |
| `startedUtc` | time | no | Start. |
| `databaseType` | string | no | `sqlite` or `postgresql`. |
| `schemaVersion` | integer | no | Database schema version. |
| `developmentKeys` | boolean | no | Whether the built-in development keys are in use. |
| `inContainer` | boolean | no | Whether the server runs in a container. There, `127.0.0.1` is the container and not the computer it runs on. |
| `serverExecutorAvailable` | boolean | no | Whether the server itself can run evaluations. |
| `activeRuns` | integer | no | Runs in progress that the caller may see. |
| `queuedRuns` | integer | no | Runs waiting that the caller may see. |
| `contentBytes` | integer | no | Stored content. Zero unless the caller is a system administrator. |
| `contentLimitBytes` | integer | no | Content storage limit. |
| `contentWarning` | boolean | no | Whether content storage passed its warning level. |
| `maxPageSize` | integer | no | Largest page. |

### SettingInfo

A server setting.

| Field | Type | Null | Description |
|---|---|---|---|
| `name` | string | no | Setting name, for example `runs.maxActive`. |
| `group` | string | no | Group. |
| `type` | string | no | `text`, `integer`, `number`, `boolean` or `list`. |
| `title` | string | no | Name in words, in English. |
| `description` | string | no | Description in English. Technical words stand between backticks. |
| `unit` | string | yes | Unit of the number: `bytes`, `percent`, `seconds`, `minutes`, `hours` or `days`. Null when the value has none. |
| `value` | string | yes | Current value as text; lists are separated by commas. Always null for a secret. |
| `defaultValue` | string | yes | Default as text. |
| `minimum` | integer | yes | Minimum. |
| `maximum` | integer | yes | Maximum. |
| `allowedValues` | string[] | no | Allowed values. Empty when any value of the type is allowed. |
| `secret` | boolean | no | Whether the value is secret. |
| `isSet` | boolean | no | Whether a value is set. |
| `applies` | string | no | `live` or `restart`. |
| `environmentVariable` | string | no | Variable that overrides it. |
| `overridden` | boolean | no | Whether the environment sets it now. An overridden setting cannot be changed here. |
| `pendingRestart` | boolean | no | Whether the saved value waits for a restart. |

### SettingsResponse

Every server setting.

| Field | Type | Null | Description |
|---|---|---|---|
| `settings` | `SettingInfo[]` | no | Settings, a fixed list of fewer than 100. |
| `restartRequired` | boolean | no | Whether a saved change waits for a restart. |

### SettingsUpdateRequest

Settings to change.

| Field | Type | Null | Description |
|---|---|---|---|
| `values` | map of string | yes | Setting name to new value as text. Null restores the default. Send a secret only to replace it. |

### FieldError

A problem with one field.

| Field | Type | Null | Description |
|---|---|---|---|
| `field` | string | no | Field in camel case, or a JSON path. |
| `code` | string | no | Stable code: `required`, `invalid`, `outOfRange`, `tooLong`, `unknown`, `notFound`, `duplicate` for a name or email address that another record has, `incorrect` for a wrong current password, `deleted` for a record of an earlier run that is gone, `inactive` for one that is turned off, `severalTenants` for runs that must belong to one tenant, `noReport` for a run without a report, `unsafePath` for a path that leaves its folder, `changed` for a `suiteHash` that is no longer the current one, or a code of `testProblem` or `testWarning` with a written test. |
| `message` | string | no | English message. |
| `parameters` | map of string | no | Values for a translated message: `name` with `deleted`, `inactive` and `noReport`, and `path` with problems of uploaded files. The notes under the code lists name those of `testProblem` and `testWarning`. Often empty. |

### ErrorResponse

Every error has this shape.

| Field | Type | Null | Description |
|---|---|---|---|
| `code` | string | no | Stable code. |
| `message` | string | no | English message. |
| `parameters` | map of string | no | Values for a translated message. |
| `fields` | `FieldError[]` | no | Field errors, at most 100. |
| `requestId` | string | yes | Request id, also in the `x-request-id` header. |
| `traceId` | string | yes | Trace id. |

### TemplateFilter

Filter and paging for case templates.

| Field | Type | Null | Description |
|---|---|---|---|
| `suiteId` | string | yes | Stored suite to list, whatever `origin` says. Default: the suites of `origin`. At most 512 characters. |
| `origin` | `TestOrigin` | yes | Whose suites to list. Default `builtIn`. |
| `dimension` | string | yes | Only this dimension. At most 512 characters. |
| `subDimension` | string | yes | Only this sub-dimension. At most 512 characters. |
| `kind` | string | yes | Only `trap`, `control` or `standard`. At most 512 characters. |
| `enabled` | boolean | yes | Only tests that are on, or only those that are off. |
| `changed` | boolean | yes | Only tests that the tenant changed, or only the others. |
| `minCases` | integer | yes | Only tests with at least this `caseCount`. 0 to 1,000,000. |
| `maxCases` | integer | yes | Only tests with at most this `caseCount`. 0 to 1,000,000. |

### TestCaseFilter

Filter and paging for the cases of a test. `search` looks at the key, the name, the messages and the correct answers.

| Field | Type | Null | Description |
|---|---|---|---|
| `seed` | integer | yes | Seed of the generated cases. Default 1. |
| `origin` | `TestCaseOrigin` | yes | Only cases of this origin. |
| `enabled` | boolean | yes | Only cases that are on, or only those that are off. |

### TelemetryFieldFilter

Filter and paging for recorded fields.

| Field | Type | Null | Description |
|---|---|---|---|
| `recordKind` | string | yes | Only fields of this kind of record. At most 512 characters. |

### AnalyticsFilter

Filter and paging for analytics. `createdAfterUtc` and `createdBeforeUtc` limit the time the runs were stored.

| Field | Type | Null | Description |
|---|---|---|---|
| `subjectId` | string | yes | Only runs of this subject. At most 512 characters. |
| `model` | string | yes | Only runs of this model. At most 512 characters. |
| `hardware` | string | yes | Only runs whose model ran on this, such as `NVIDIA GB10`. At most 512 characters. |
| `dimension` | string | yes | Only this dimension. For scores and errors. The leaderboard ranks by it alone, and the profiles of models measure only its tests. At most 512 characters. |
| `groupBy` | string | yes | `model` (default) or `day`. For usage. At most 512 characters. |
| `tests` | string | yes | `original` (default), or a hash from the list of test sets: only runs with this version of the tests that ship with Waffle. For scores, the leaderboard, the profiles of models and the quality of tests. At most 512 characters. |

### TestQualityFilter

Filter and paging for the quality of tests. `createdAfterUtc` and `createdBeforeUtc` limit the time the runs were stored.

| Field | Type | Null | Description |
|---|---|---|---|
| `subjectId` | string | yes | Only runs of this subject. At most 512 characters. |
| `model` | string | yes | Only runs of this model. At most 512 characters. |
| `dimension` | string | yes | Only this dimension. For scores and errors. The leaderboard ranks by it alone, and the profiles of models measure only its tests. At most 512 characters. |
| `groupBy` | string | yes | `model` (default) or `day`. For usage. At most 512 characters. |
| `template` | string | yes | Return the cases of this template instead of the templates. At most 512 characters. |
| `flag` | string | yes | Only tests with this flag, from the list `testFlag`, or `review` for every template that needs a look. At most 512 characters. |
| `tests` | string | yes | `original` (default), or a hash from the list of test sets: only runs with this version of the tests that ship with Waffle. For scores, the leaderboard, the profiles of models and the quality of tests. At most 512 characters. |

### RequestHistorySummaryQuery

Range and filter of a request history summary.

| Field | Type | Null | Description |
|---|---|---|---|
| `fromUtc` | time | yes | Start. Default: 24 hours before `toUtc`. |
| `toUtc` | time | yes | End. Default: now. |
| `bucketMinutes` | integer | yes | Bucket length, 1 to 1440. Default 15. 1 to 1440. |
| `method` | string | yes | Only this HTTP method. At most 512 characters. |
| `statusCode` | integer | yes | Only this status. |
| `userId` | string | yes | Only this user. At most 512 characters. |
| `search` | string | yes | Text in the path. At most 512 characters. |

### PublishingStatusResponse

Current waffletest.com publishing configuration status.

| Field | Type | Null | Description |
|---|---|---|---|
| `enabled` | boolean | no | Whether publishing is enabled in server settings. |
| `configured` | boolean | no | Whether a bearer API key is configured. |
| `autoPublishAll` | boolean | no | Whether completed runs are published automatically. |
| `endpoint` | string | no | Target WaffleSaaS base URL. |
| `signupUrl` | string | no | Sign-up URL for creating a waffletest.com account and API key. |
| `visibility` | string | no | Default visibility for published runs. |

### PublishRunToSaaSRequest

Optional overrides when publishing a run to waffletest.com.

| Field | Type | Null | Description |
|---|---|---|---|
| `endpoint` | string | yes | Optional target WaffleSaaS base URL override. |
| `visibility` | string | yes | Optional visibility override (`Public` or `Unlisted`). |
| `label` | string | yes | Optional submitter label override. |
| `notes` | string | yes | Optional notes attached to the published run. |
| `gpuModel` | string | yes | Optional GPU model override. |
| `gpuVramGb` | number | yes | Optional GPU VRAM in GB override. |
| `hostingType` | string | yes | Optional hosting type override (`Local`, `Cloud`, or `SelfHosted`). |

### PublishRunToSaaSResponse

Result of publishing a local Waffle run to waffletest.com.

| Field | Type | Null | Description |
|---|---|---|---|
| `runId` | string | no | Local Waffle run identifier. |
| `published` | boolean | no | Whether the publish request succeeded. |
| `endpoint` | string | no | Target WaffleSaaS endpoint URL. |
| `remoteRunId` | string | yes | Remote published run identifier returned by waffletest.com. |
| `publicUrl` | string | yes | Public URL for the published run on waffletest.com. |
| `error` | string | yes | Error message when `published` is false. |
