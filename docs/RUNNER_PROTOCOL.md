# Runner protocol 1.0

This document is the contract between a Waffle server and `waffle runner`. The runner opens a WebSocket to the server
and keeps it open. The server offers runs over it, and the runner sends back telemetry and results.

The classes in `Waffle.Runner.Protocol` implement every message, limit and code on this page. A server written in .NET
should reference `src/Waffle.Runner` and use `RunnerProtocol.Serialize` and `RunnerProtocol.Deserialize`. Tests compare
this page with those classes. [RUNNER.md](RUNNER.md) explains how to install and use a runner.

## Contents

1. [Transport](#transport)
2. [Enrollment](#enrollment)
3. [Handshake and versions](#handshake-and-versions)
4. [Capabilities](#capabilities)
5. [Messages](#messages)
6. [Leases and offers](#leases-and-offers)
7. [Delivery](#delivery)
8. [Records](#records)
9. [Pause, resume and cancel](#pause-resume-and-cancel)
10. [Losing the link](#losing-the-link)
11. [Timings and limits](#timings-and-limits)
12. [Keys and policy](#keys-and-policy)
13. [Error codes](#error-codes)
14. [What the server must do](#what-the-server-must-do)
15. [Messages from the server](#messages-from-the-server)
16. [Messages from the runner](#messages-from-the-runner)
17. [Objects](#objects)

## Transport

- The runner connects to `<server>/api/v1/runners/connect`. An `https` server address gives `wss`, and `http` gives `ws`.
- The runner requires TLS unless the server's host is a loopback address or the user enrolled with `--allow-insecure`.
- The upgrade request carries `Authorization: Bearer <credential>`.
- Each WebSocket text message holds one JSON object in UTF-8 of at most 2 MiB (2,097,152 bytes). There are no binary
  messages.
- Property names are camel case. A property that has no value is left out.
- Times are ISO 8601 in UTC.

Every message has a `type`. Each may also have:

| Field | Type | Limits | Meaning |
|---|---|---|---|
| `correlationId` | string | 1 to 128 characters | Set by the sender of a request and repeated in its answer |
| `traceParent` | string | W3C trace context, version 00 | Lets the runner's work join the server's trace |

A receiver ignores properties that it does not know. A runner answers a message it cannot read with `error` and keeps
the link open. After 10 unreadable messages on one link it closes the link with status 1002.

## Enrollment

An administrator creates a one-time token on the server. `waffle runner enroll` exchanges it with
`POST <server>/api/v1/runner-enrollments/redeem`. The request has no other authentication. The runner does not follow
redirects.

Request body:

| Field | Type | Required | Limits | Meaning |
|---|---|---|---|---|
| `token` | string | yes | 1 to 512 characters | The one-time token. |
| `name` | string | yes | 1 to 128 characters | Name shown to people. |
| `protocolVersion` | string | yes | 1 to 16 characters | Protocol version, `major.minor`. |
| `waffleVersion` | string | yes | 1 to 64 characters | Waffle version of the runner. |
| `platform` | string | yes | 1 to 256 characters | Operating system. |
| `architecture` | string | yes | 1 to 32 characters | Processor architecture. |
| `labels` | string array | no | at most 64 items of 1 to 64 characters | Labels of the runner. |

A successful answer has status 200 or 201:

| Field | Type | Required | Limits | Meaning |
|---|---|---|---|---|
| `runnerId` | id | yes | 1 to 64 letters, digits, `_`, `-` | Id of the new runner. |
| `name` | string | no | at most 128 characters | Name the server stored. |
| `credential` | string | yes | 16 to 4096 printable ASCII characters, no spaces | The secret for the link. The server shows it once. |

A failed answer has another status, and its body is:

| Field | Type | Required | Limits | Meaning |
|---|---|---|---|---|
| `code` | string | yes | 1 to 64 characters | Error code. |
| `message` | string | no | cut at 1024 characters | Detail for people. |

A server should limit how often one address can try. Waffle answers 429 with `tooManyAttempts` and a `Retry-After` header
after `security.loginMaxPerMinute` attempts (default 60) in a minute.

The server must accept a token once, store only a hash of the credential and show the credential only in this answer.

```json
{ "token": "enr_example", "name": "office-gpu", "protocolVersion": "1.0", "waffleVersion": "0.2.0", "platform": "Ubuntu 24.04.1 LTS", "architecture": "X64", "labels": ["gpu"] }
```

```json
{ "runnerId": "rnr_4fT9", "name": "office-gpu", "credential": "an-example-credential-value" }
```

## Handshake and versions

1. The runner opens the WebSocket. The server may refuse the upgrade with status 401 or 403.
2. The runner sends `handshake` at once. If none arrives within 15 seconds, the server closes with status 4002.
3. The server checks the credential, that it belongs to `runnerId`, and the version. It answers `handshakeAck` before it
   sends anything else. The runner waits 15 seconds for it.
4. With `accepted: true` the link is open. Otherwise `code` and `reason` say why, and the server closes the link.

The version is `major.minor`. The two sides can work together when the major numbers are equal. Each side checks: the
server refuses with `versionMismatch`, and the runner closes the link if the server accepted another major version.
Within a major version, new message types, properties and codes can be added. A sender uses a new feature only after
the other side has named its capability. The values of an enum do not change within a major version.

While the link is open, the server checks the credential again every 30 seconds. If it was revoked, the server sends
`credentialRevoked` and closes with status 4001.

If a second link arrives for the same runner, the server keeps the new one and closes the old one with status 4003.

## Capabilities

`handshake.capabilities` lists what the runner can do now, after its local policy:

| Flag | Meaning |
|---|---|
| `api` | The runner evaluates API endpoints. |
| `harness` | At least one harness is allowed. |
| `command` | At least one command is defined. |
| `packs` | The runner runs approved task packs. |
| `performance` | The runner takes performance measurements. A server gives it no run with a `performance` step without this. |
| `profiles` | The runner applies run profiles. |
| `suites` | The runner accepts suite files with an offer. |
| `judge` | The runner grades judged checks. |
| `resume` | After a restart the runner continues a run from its journal. Without it, the run starts over. |
| `suiteChanges` | The runner knows [changes of built-in tests and own cases](CASE_FORMAT.md), and suite files that are [sent in parts](#suite-files-in-parts). |


The server must not offer work whose capability is missing. A runner refuses such an offer with `unsupported` or the
policy code. If the owner changes the policy, the runner closes the link and connects again with the new list.

## Messages

| Type | Direction | Sequenced | Purpose |
|---|---|---|---|
| [`handshakeAck`](#handshakeack) | server to runner | no | Answers `handshake`. |
| [`runOffer`](#runoffer) | server to runner | no | Offers a run. |
| [`suitePart`](#suitepart) | server to runner | no | Carries a part of a suite file ahead of the offer that names it. |
| [`runPause`](#runpause) | server to runner | no | Finishes active trials and starts no new ones. |
| [`runResume`](#runresume) | server to runner | no | Continues a paused run. |
| [`runCancel`](#runcancel) | server to runner | no | Stops a run at any stage. |
| [`subjectTest`](#subjecttest) | server to runner | no | Sends one small request to a model. |
| [`modelList`](#modellist) | server to runner | no | Lists the models of an API endpoint. |
| [`packValidate`](#packvalidate) | server to runner | no | Validates a task pack on the runner. |
| [`telemetryAck`](#telemetryack) | server to runner | no | Acknowledges every sequenced message up to `sequence`, or rejects the lease. |
| [`heartbeatAck`](#heartbeatack) | server to runner | no | Answers `heartbeat`. |
| [`credentialRevoked`](#credentialrevoked) | server to runner | no | The credential is no longer valid. |
| [`handshake`](#handshake) | runner to server | no | The first message on every link. |
| [`runAccepted`](#runaccepted) | runner to server | no | The run is stored on the runner and will be executed. |
| [`runRefused`](#runrefused) | runner to server | no | The run will not be executed. |
| [`telemetryBatch`](#telemetrybatch) | runner to server | yes | Telemetry records. |
| [`runState`](#runstate) | runner to server | yes | A run changed state. |
| [`runCompleted`](#runcompleted) | runner to server | yes | The last message of a run. |
| [`subjectTestResult`](#subjecttestresult) | runner to server | no | Answers `subjectTest` with the same `correlationId`. |
| [`modelListResult`](#modellistresult) | runner to server | no | Answers `modelList` with the same `correlationId`. |
| [`packValidateResult`](#packvalidateresult) | runner to server | no | Answers `packValidate` with the same `correlationId`. |
| [`heartbeat`](#heartbeat) | runner to server | no | Shows that the runner is alive. |
| [`error`](#error) | runner to server | no | A message could not be handled. |


## Leases and offers

The server gives every run a lease with an epoch. The first is 1. It raises the epoch whenever it hands the run out
again, whether to another runner or to the same one. Every message about a run carries `runId` and `leaseEpoch`.

The runner handles an offer as follows:

| Situation | Answer |
|---|---|
| New run, allowed and free | Stores the run on disk, then `runAccepted` |
| Same run and epoch as one it holds | The same `runAccepted` again. The run is not started twice. |
| Same run and epoch, and the state is `waitingForSecret` | `runAccepted`, and the run continues with the key from the offer |
| Higher epoch of a run it holds | Stops the older lease, deletes its messages and continues after its finished trials |
| Higher epoch of a run in `keptRuns` | Continues after the finished trials, see [Continuing under a new lease](#continuing-under-a-new-lease) |
| Lower epoch | `runRefused` with `staleLease` |
| A lease it finished and delivered | `runRefused` with `alreadyFinished` |
| No free run | `runRefused` with `atCapacity` and `retryable: true` |
| Not allowed by the owner | `runRefused` with the policy code and the command that would allow it |

If the link breaks before the answer arrives, the server looks for the run in the next `handshake.activeRuns`. If it is
there, the offer was accepted. If not, the server can offer the same epoch again.

The server must reject results of an older epoch with `telemetryAck` and `accepted: false`, code `staleLease`.

### Suite files in parts

An offer is one message, so it has room for less than 2 MiB of suite files. With the capability `suiteChanges`, the server can send larger ones
ahead of the offer. Without that capability, it sends no `suitePart`, no `suiteRefs`, and no suite file with a change of a built-in test, an own
case or another field that needs it.

1. The server sends each file in `suitePart` messages, with the run and the epoch of the offer that will follow on the same link. The order of the
   parts does not matter. A part that comes again replaces the earlier one, and one with another `count` starts its file over.
2. The offer names each file in `settings.suiteRefs` with its length and SHA-256.
3. The runner joins the parts and checks both before it accepts. It then keeps the files in the folder of the run and checks them again
   after a restart.

| Situation | Runner |
|---|---|
| A file is missing, lacks a part, or has another length or hash | `runRefused` with `suiteFilesIncomplete` and `retryable: true` |
| The files of the run take more than 64 MiB, or are more than 512 | `error` with `suiteFilesTooLarge` as soon as a part goes over the limit, and `runRefused` with the same code |
| More than 64 runs or 128 MiB wait for their offers | `error` with `busy` for the part, which is not kept |
| A part for an older epoch than the one that waits | `error` with `staleLease` for the part |
| A part for a run and epoch that the runner holds | Ignores it |

There is no answer to a part that was kept. The runner drops the parts of a run when it refuses the offer, whatever the reason, when `runCancel` comes
for it, when the link ends, and when neither another part nor the offer comes for 5 minutes. A server that offers the run again therefore sends every part again first.

## Delivery

`telemetryBatch`, `runState` and `runCompleted` are sequenced. The runner writes each one to disk before it sends it and
keeps it until the server acknowledges it.

- `sequence` starts at 1 for each lease and rises by 1 with no gaps over the three types together.
- Delivery is at least once. A message that is sent again is identical, with the same `deliveryId`.
- The server stores messages in order. It ignores a sequence it already has and acknowledges it again.
- `telemetryAck.sequence` covers every message up to that number. The server sends it after the data is stored durably.
  It may acknowledge several messages with one answer.
- The runner sends at most 32 messages or 8 MiB ahead of the last acknowledgement.
- If nothing is acknowledged for 60 seconds while messages are waiting, the runner sends them again from the first
  unacknowledged one.
- After a reconnect, the runner continues after `lastSequence` from `handshakeAck.runs`.

A message that was damaged on the runner's disk is replaced by an empty `telemetryBatch` with the same sequence and
`lost: true`, so there is never a gap. The run then has `telemetryComplete: false`.

`runCompleted` is always the last message of a lease. Once it is acknowledged, the runner deletes the messages of the run. When the run
is not complete, it keeps the journals with the finished trials.

## Records

A `telemetryBatch` carries records whose content the runner does not interpret. `attempt` and `sequence` together
identify a record within the run.

- `attempt` starts at 1 and rises each time the runner process starts the run again, also under a new lease that continues.
- A `runState` with `running` says whether the attempt `continues` the one before. If it does not, the records of
  earlier attempts are abandoned: keep them if you like, but leave them out of the results. An attempt can first say that
  it continues and then, in a second `running` with `continues: false`, that it could not. The later one counts, and its
  `message` gives the reason.
- A continued run does not repeat finished trials and sends each of their records once. The records of all attempts since
  the last one that did not continue belong together.
- The kind `report` holds the final report in the format of [REPORT_FORMAT.md](REPORT_FORMAT.md). The last attempt's
  report counts. Its `runId` is the one of the offer.
- The kind `packs` holds the results of the task packs, a `PackEvaluation` as `waffle pack run --output` writes it. The last
  attempt's counts.

| Kind | Data |
|---|---|
| `trial` | A graded or failed trial of the evaluation: `caseId`, `dimension`, `trial` (from 0) and `result` as in the report. |
| `packTrial` | A finished trial of a pack task, as in `packs`; `pack`, `task` and `trial` name it. When a run says that only its task packs start over, a later record of the same trial replaces the earlier one. |
| `event` | `event` is `retry` or `notice`, with a `message`. The last second of events can be missing after a crash. |
| `telemetry` | A record of the telemetry catalog, whose own `kind` says what it is. Two attempts can send a record with the same `id`, such as the one of the run: the last one counts. A crash can lose the records of its last seconds. |

At telemetry level `summary` only `report` and `packs` are sent. Without `captureContent`, prompts, replies, command
output and judge evidence are left out of every kind.

A record of more than 512 KiB is compressed with gzip and split. Each part is a record with the same `attempt`,
`sequence` and `kind` and a `chunk` instead of `data`. Join `chunk.content` in order of `index`, decode the base64 and
decompress. `RunnerRecordAssembler` does this. A receiver should limit the size after decompression.

If the runner's disk space for unsent messages runs low, it drops content first and records second. States, the report
and `runCompleted` come last. `runCompleted` has the counts.

## Pause, resume and cancel

- `runPause`: the runner reports `pausing`, lets active trials finish, then reports `paused`.
- `runResume`: the runner reports `running`.
- `runCancel`: the runner reports `cancelling`, stops active requests and processes, sends a partial report if there is
  one, then `runCompleted` with `cancelled`.

Each can be repeated without effect. A message for a run or lease that the runner does not hold gets `error` with
`unknownRun`. A cancel that arrives after the run ended changes nothing: the outcome already recorded stands.

If the user pauses or cancels while the runner is away, the server puts the action into `handshakeAck.runs`.

## Continuing under a new lease

A run that was cancelled, failed or reached a limit can be continued. The server then offers it with a higher epoch.

- The runner keeps the journals of such a run and names it in `keptRuns` of the handshake and of every heartbeat. `runCompleted` says the
  same at once with `canContinue`.
- The new lease starts with a `runState` `running` whose `continues` is true. Its report and task pack results cover all leases, with
  everything that was used under them.
- When the journals are gone, `continues` is false and the run starts over. The server compares `keptRuns` before it offers the run, so
  that it can say so to the user first.
- The runner keeps at most 50 runs for 30 days, and no more bytes than it may use for unsent messages. The oldest go first. It deletes a
  run when it completes, or when `handshakeAck.runs` answers it with `discard`.

## Losing the link

| Event | Runner |
|---|---|
| The link drops, the server is unreachable or it closes with status 1000 or 1001 | Tries again after 3 seconds, for as long as it takes |
| Status 401 or 403, `accepted: false`, another major version, or status 1002, 1008, 1009 or 4001 to 4003 | Waits 10 seconds, then doubles the wait for each refusal in a row, up to 5 minutes |
| No `heartbeatAck` for 45 seconds, or for three heartbeat intervals if that is longer | Treats the link as dropped |

A drop resets the wait after refusals. A link that was open also resets it.

Runs continue while the link is down. When the runner process stops, unfinished runs start again at its next start. A
key that the server sent in an offer is not stored, so such a run then has the state `waitingForSecret` until the server
sends the same offer again.

The server marks a run `waitingForRunner` when its runner has been away for 60 minutes. It does not give the run to
another runner by itself, because that could repeat paid work. There is one exception: the server chose the runner, no
trial of the run was started yet, and the link ended before the server sent the offer. Then any suitable runner can get the run at once. An offer that
was sent counts as received, even without an answer, and so does every offer from before a restart of the server. If a user moves the run, the server raises the epoch and
answers the old runner with `discard`.

`credentialRevoked`, as a message, as the code of a refused handshake or as close status 4001, cancels the runner's runs, because
their results could no longer be delivered. The runner then ends and does not connect again. Other refusals leave the runs
running, and the runner tries again. That includes HTTP status 401 at connecting, which a proxy can send as well.

No decision depends on the two clocks agreeing. The runner reports a difference of more than 5 minutes in its log.

## Timings and limits

| Item | Value |
|---|---|
| Handshake and its answer | 15 seconds each |
| Connection attempt | 15 seconds |
| Heartbeat interval | 15 seconds |
| Heartbeat interval while a run is active | 2 seconds |
| Link considered dead without `heartbeatAck` | 45 seconds or 3 intervals |
| Retry after a drop | 3 seconds |
| Retry after a refusal | 10 seconds, doubling to 5 minutes |
| Credential check on the server | every 30 seconds |
| Unacknowledged messages sent again | after 60 seconds |
| Close handshake | 5 seconds |
| Records collected before a batch is written | 1 second or 256 KiB |
| Largest message | 2 MiB |
| Largest `suitePart` | 1 MiB |
| Suite files in parts for a run | 512 files and 64 MiB |
| Suite files in parts for all runs that wait for an offer | 64 runs and 128 MiB |
| Parts of suite files dropped without an offer | after 5 minutes |
| Records in a batch | 500 |
| Sent ahead of the acknowledgement | 32 messages or 8 MiB |
| `subjectTest` and `modelList` at a time | 4, each at most 60 seconds |
| `packValidate` at a time | 1, at most 15 minutes |
| Delivered but unacknowledged runs held | 200, then `atCapacity` |
| Unsent messages on disk | 2 GiB for all runs, set in `runner.json` |

## Keys and policy

- `apiKeyRef` and `valueRef` such as `env:OPENAI_API_KEY` are resolved on the runner. The owner allows each variable for
  named hosts. The value never crosses the link.
- `apiKey` and `headers[].value` are keys that the server holds. They cross the link, so TLS matters. The runner keeps
  them in memory only.
- The runner removes known key values from every message before it is stored or sent.
- A harness or command is only a name. The protocol has no field for a command line, a path or an environment variable.
  The runner ignores any that is added.
- Packs are identified by the content hash of the pack loader, without its `sha256:` prefix, and are read from the runner's
  disk. The server cannot send one. An offer with packs needs a harness or a command as its subject.
- Headers that belong to the connection, such as `Host` or `Content-Length`, are refused with `invalidConfiguration`.
- A key by reference goes over `http` to another computer only when the owner allowed that host with its port.
- A profile obeys the limits at every scope: concurrency, telemetry level and content capture are lowered in the steps,
  dimensions, templates, packs and tasks too. A profile that names a judge is refused with `invalidConfiguration`,
  because an offer carries one judge without a name.
- A `performance` step runs after the cases when the profile has it and does not turn it off. The limits of the offer hold
  for the cases and the measurements together, and a pause waits for the measurements that have begun. A step that could
  not finish gives the outcome `incomplete`, and the report has the scores and what was measured.
- The limits of the offer count the requests, tokens and cost of the judge, unless `limitsIncludeJudge` is false. The cost of
  the judge uses the prices in `judge`. Without them, the report has the warning `judgeUnpriced`, and only tokens and requests
  of the judge count.
- The server can ask for less than the local limits allow, never more.

## Error codes

Codes are used in `error`, `runRefused`, `runCompleted`, `handshakeAck`, `telemetryAck`, test results and enrollment
answers. Treat an unknown code like `internalError`.

| Code | Meaning |
|---|---|
| `invalidMessage` | The message is not valid JSON or breaks a rule. |
| `unknownType` | The message type is not known. The receiver ignores the message. |
| `messageTooLarge` | The message is larger than 2 MiB, or a `suitePart` than 1 MiB. |
| `handshakeRequired` | The first message was not a handshake or an answer to one. |
| `handshakeTimeout` | No handshake or answer came within 15 seconds. |
| `versionMismatch` | The major protocol versions differ. |
| `credentialInvalid` | The credential is missing, unknown, expired or belongs to another runner. |
| `credentialRevoked` | The credential was revoked. The runner cancels its runs and ends. |
| `tokenInvalid` | The enrollment token is unknown, used or expired. |
| `tooManyAttempts` | Too many attempts to enroll came from one address. Wait and try again. |
| `atCapacity` | The runner has no free run. |
| `stopping` | The runner is shutting down. |
| `staleLease` | The lease epoch is older than the current one. |
| `alreadyFinished` | The runner finished this lease before and delivered it. |
| `unknownRun` | The runner does not hold this run and lease. |
| `unsupported` | This runner cannot do that kind of work. |
| `endpointNotAllowed` | The local policy does not allow the endpoint. |
| `keyNotAllowed` | The local policy does not allow this key for this endpoint. |
| `keyMissing` | The key is allowed, but the runner has no value for it. |
| `harnessNotAllowed` | The local policy does not allow the harness. |
| `commandNotAllowed` | No command with this name is defined on the runner. |
| `packNotAllowed` | The pack content is not approved on the runner. |
| `packChanged` | The approved pack changed on disk since it was approved. |
| `policyUnreadable` | The local policy file cannot be read, so nothing is allowed. |
| `suiteFilesIncomplete` | A suite file that the offer names is missing, incomplete or not the one that it describes. Send its parts and the offer again. |
| `suiteFilesTooLarge` | The suite files of the run are larger than the runner takes. |
| `invalidConfiguration` | The subject or the run settings are invalid. |
| `subjectFailed` | The model or endpoint returned an error. |
| `emptyReply` | The model answered a connection test with an empty reply. |
| `timeout` | The work took longer than its limit. |
| `timeLimit` | The run reached the longest run time that the owner allows. |
| `tooManyRestarts` | The runner restarted too often while the run was active. |
| `leaseLost` | The server rejected the lease. |
| `busy` | Too many tests or validations are running at once. |
| `internalError` | An unexpected error. The runner log has the details. |


## What the server must do

1. Send `handshakeAck` before any other message, and include one entry in `runs` for every entry in `activeRuns`.
   Use `discard` for a run it does not know and for an older epoch.
2. Keep offers within `maxRuns`, count held runs that are not finished, and check capabilities, harness, command and pack
   names first.
3. Raise the epoch for each new lease and reject older ones.
4. Store sequenced messages once and in order, and acknowledge only what is stored durably. On a gap, acknowledge the
   last number before it and wait.
5. Answer every heartbeat.
6. Check the credential every 30 seconds.
7. Limit message size, records per batch and the decompressed size of a record.
8. Treat all text from a runner as untrusted.

## Messages from the server

### handshakeAck

Answers `handshake`. The link is open only when `accepted` is true.

| Field | Type | Required | Limits | Meaning |
|---|---|---|---|---|
| `accepted` | boolean | no | default false | Whether the link is open. |
| `code` | string | no | at most 64 characters | Error code of a refusal. |
| `reason` | string | no | cut at 1024 characters | Why the link was refused, for people. |
| `protocolVersion` | string | yes | 1 to 16 characters | Protocol version of the server, sent with every answer. |
| `serverVersion` | string | no | at most 64 characters | Waffle version of the server. |
| `serverTimeUtc` | timestamp | yes | ISO 8601, UTC | Server clock. Used only to report a clock difference. |
| `capabilities` | string array | no | at most 64 items of 1 to 64 characters | Optional features of the server. |
| `runs` | [RunnerRunInstruction](#runnerruninstruction) array | no | at most 1000 items | One entry for every run in `handshake.activeRuns`, and `discard` for each one in `keptRuns` that nobody will continue. |

```json
{
  "type": "handshakeAck",
  "accepted": true,
  "protocolVersion": "1.0",
  "serverVersion": "0.2.0",
  "serverTimeUtc": "2026-12-25T10:15:30Z",
  "capabilities": [],
  "runs": [
    {
      "runId": "run_7Kq2",
      "leaseEpoch": 3,
      "lastSequence": 40,
      "action": "continue"
    }
  ]
}
```

### runOffer

Offers a run. The runner answers `runAccepted` or `runRefused`.

| Field | Type | Required | Limits | Meaning |
|---|---|---|---|---|
| `runId` | id | yes | 1 to 64 letters, digits, `_`, `-` | The run. |
| `leaseEpoch` | integer | yes | 1 to 9223372036854775807 | Lease the message belongs to. |
| `group` | id | no | 1 to 64 letters, digits, `_`, `-` | Whose run it is. A measurement that waited for another run on the same host names that run only when both offers have the same group. Without it, no run is named. |
| `subject` | [RunnerSubject](#runnersubject) | yes |  | The model under test. |
| `judge` | [RunnerJudge](#runnerjudge) | no |  | Judge, or null. |
| `settings` | [RunnerRunSettings](#runnerrunsettings) | yes |  | What to run. |
| `profile` | object | no | needs capability `profiles` | Run profile document. |
| `packs` | [RunnerPackRef](#runnerpackref) array | no | at most 64 items | Task packs to run; needs capability `packs`. |
| `telemetryLevel` | string | no | `summary`, `standard`, `full`; default `full` | Telemetry wanted. The runner lowers it to its own limit. |
| `captureContent` | boolean | no | default true | Whether prompts, replies and other content may be recorded. |

```json
{
  "type": "runOffer",
  "correlationId": "offer-91",
  "traceParent": "00-4bf92f3577b34da6a3ce929d0e0e4736-00f067aa0ba902b7-01",
  "runId": "run_7Kq2",
  "leaseEpoch": 3,
  "subject": {
    "access": "api",
    "provider": "openai",
    "endpoint": "https://api.openai.com/v1",
    "model": "gpt-example",
    "apiKeyRef": "env:OPENAI_API_KEY",
    "timeoutSeconds": 120
  },
  "judge": {
    "subject": {
      "access": "api",
      "provider": "openai",
      "endpoint": "http://127.0.0.1:11434/v1",
      "model": "judge-example",
      "auth": "none"
    },
    "family": "example"
  },
  "settings": {
    "dimensions": [
      "quick"
    ],
    "trials": 3,
    "seed": 1234,
    "concurrency": 4
  },
  "packs": [],
  "telemetryLevel": "full",
  "captureContent": true
}
```

### suitePart

Carries a part of a suite file ahead of the offer that names it; needs capability `suiteChanges`. See [Suite files in parts](#suite-files-in-parts).

| Field | Type | Required | Limits | Meaning |
|---|---|---|---|---|
| `runId` | id | yes | 1 to 64 letters, digits, `_`, `-` | The run that the next offer is for. |
| `leaseEpoch` | integer | yes | 1 to 9223372036854775807 | Lease of that offer. |
| `name` | string | yes | 1 to 256 characters | Name of the file, as in the offer. |
| `index` | integer | yes | 0 to 1023, below `count` | Position of the part, from 0. |
| `count` | integer | yes | 1 to 1024 | Number of parts of the file. |
| `content` | string | yes | 1 to 1048576 characters | Part of the text of the file. It can be white space, and it never ends inside a surrogate pair. |

```json
{
  "type": "suitePart",
  "runId": "run_7Kq2",
  "leaseEpoch": 3,
  "name": "context.json",
  "index": 0,
  "count": 3,
  "content": "{ \"changes\": 1, \"suite\": \"context\","
}
```

### runPause

Finishes active trials and starts no new ones.

| Field | Type | Required | Limits | Meaning |
|---|---|---|---|---|
| `runId` | id | yes | 1 to 64 letters, digits, `_`, `-` | The run. |
| `leaseEpoch` | integer | yes | 1 to 9223372036854775807 | Lease the message belongs to. |

```json
{
  "type": "runPause",
  "runId": "run_7Kq2",
  "leaseEpoch": 3
}
```

### runResume

Continues a paused run.

| Field | Type | Required | Limits | Meaning |
|---|---|---|---|---|
| `runId` | id | yes | 1 to 64 letters, digits, `_`, `-` | The run. |
| `leaseEpoch` | integer | yes | 1 to 9223372036854775807 | Lease the message belongs to. |

```json
{
  "type": "runResume",
  "runId": "run_7Kq2",
  "leaseEpoch": 3
}
```

### runCancel

Stops a run at any stage. The runner sends what it has, then `runCompleted`.

| Field | Type | Required | Limits | Meaning |
|---|---|---|---|---|
| `runId` | id | yes | 1 to 64 letters, digits, `_`, `-` | The run. |
| `leaseEpoch` | integer | yes | 1 to 9223372036854775807 | Lease the message belongs to. |
| `reason` | string | no | cut at 1024 characters | Why, for people. |

```json
{
  "type": "runCancel",
  "runId": "run_7Kq2",
  "leaseEpoch": 3,
  "reason": "Cancelled by a user."
}
```

### subjectTest

Sends one small request to a model. Needs a `correlationId`.

| Field | Type | Required | Limits | Meaning |
|---|---|---|---|---|
| `subject` | [RunnerSubject](#runnersubject) | yes |  | The model to try. |

```json
{
  "type": "subjectTest",
  "correlationId": "test-5",
  "subject": {
    "access": "api",
    "provider": "openai",
    "endpoint": "https://api.openai.com/v1",
    "model": "gpt-example",
    "apiKeyRef": "env:OPENAI_API_KEY",
    "timeoutSeconds": 120
  }
}
```

### modelList

Lists the models of an API endpoint. Needs a `correlationId`.

| Field | Type | Required | Limits | Meaning |
|---|---|---|---|---|
| `subject` | [RunnerSubject](#runnersubject) | yes |  | The endpoint to ask. |

```json
{
  "type": "modelList",
  "correlationId": "models-6",
  "subject": {
    "access": "api",
    "provider": "openai",
    "endpoint": "http://127.0.0.1:11434/v1",
    "model": "any",
    "auth": "none"
  }
}
```

### packValidate

Validates a task pack on the runner. Needs a `correlationId`.

| Field | Type | Required | Limits | Meaning |
|---|---|---|---|---|
| `pack` | [RunnerPackRef](#runnerpackref) | yes |  | The pack. |

```json
{
  "type": "packValidate",
  "correlationId": "pack-7",
  "pack": {
    "name": "python",
    "sha256": "9f86d081884c7d659a2feaa0c55ad015a3bf4f1b2b0b822cd15d6c15b0f00a08"
  }
}
```

### telemetryAck

Acknowledges every sequenced message up to `sequence`, or rejects the lease.

| Field | Type | Required | Limits | Meaning |
|---|---|---|---|---|
| `runId` | id | yes | 1 to 64 letters, digits, `_`, `-` | The run. |
| `leaseEpoch` | integer | yes | 1 to 9223372036854775807 | Lease the message belongs to. |
| `sequence` | integer | no | 0 or more; a negative value becomes 0 | Highest sequence number stored without a gap. |
| `accepted` | boolean | no | default true | False when the lease is no longer valid. The runner then stops the run and deletes its messages. |
| `code` | string | no | at most 64 characters | Error code when `accepted` is false. |

```json
{
  "type": "telemetryAck",
  "runId": "run_7Kq2",
  "leaseEpoch": 3,
  "sequence": 41,
  "accepted": true
}
```

### heartbeatAck

Answers `heartbeat`.

| Field | Type | Required | Limits | Meaning |
|---|---|---|---|---|
| `sequence` | integer | yes | 1 to 9223372036854775807 | Sequence number of the heartbeat. |
| `serverTimeUtc` | timestamp | yes | ISO 8601, UTC | Server clock. |

```json
{
  "type": "heartbeatAck",
  "sequence": 12,
  "serverTimeUtc": "2026-12-25T10:15:30Z"
}
```

### credentialRevoked

The credential is no longer valid. The server closes the link after it. The runner cancels its runs.

| Field | Type | Required | Limits | Meaning |
|---|---|---|---|---|
| `reason` | string | no | cut at 1024 characters | Why, for people. |

```json
{
  "type": "credentialRevoked",
  "reason": "Revoked by an administrator."
}
```

## Messages from the runner

### handshake

The first message on every link.

| Field | Type | Required | Limits | Meaning |
|---|---|---|---|---|
| `runnerId` | id | yes | 1 to 64 letters, digits, `_`, `-` | Runner id from enrollment. |
| `name` | string | yes | 1 to 128 characters | Name shown to people. |
| `protocolVersion` | string | yes | 1 to 16 characters | Protocol version, `major.minor`. |
| `waffleVersion` | string | yes | 1 to 64 characters | Waffle version of the runner. |
| `platform` | string | yes | 1 to 256 characters | Operating system. |
| `architecture` | string | yes | 1 to 32 characters | Processor architecture. |
| `sentUtc` | timestamp | yes | ISO 8601, UTC | Runner clock. |
| `maxRuns` | integer | no | 1 to 64 | Runs the runner takes at a time. |
| `maxConcurrency` | integer | no | 1 to 64 | Largest number of trials at a time in one run. |
| `maxTelemetryLevel` | string | no | `summary`, `standard`, `full`; default `full` | Highest telemetry level the owner allows. |
| `capabilities` | string array | no | at most 64 items of 1 to 64 characters | Features, see [Capabilities](#capabilities). |
| `labels` | string array | no | at most 64 items of 1 to 64 characters | Labels that a run can ask for. |
| `harnesses` | string array | no | at most 64 items of 1 to 64 characters | Harnesses that the owner allows. |
| `commands` | string array | no | at most 256 items of 1 to 64 characters | Names of the commands that the owner defined. |
| `packs` | [RunnerPackRef](#runnerpackref) array | no | at most 256 items | Packs that the owner approved. |
| `activeRuns` | [RunnerActiveRun](#runneractiverun) array | no | at most 1000 items | Every run whose messages are not all acknowledged. |
| `keptRuns` | [RunnerKeptRun](#runnerkeptrun) array | no | at most 1000 items | Runs that ended before they were complete and continue under a new lease. |
| `reconnects` | integer | no | 0 or more; a negative value becomes 0 | Links made since the runner started, less one. |
| `heartbeatIntervalMs` | integer | no | 1 to 3600000 | Time between heartbeats. |

```json
{
  "type": "handshake",
  "runnerId": "rnr_4fT9",
  "name": "office-gpu",
  "protocolVersion": "1.0",
  "waffleVersion": "0.2.0",
  "platform": "Ubuntu 24.04.1 LTS",
  "architecture": "X64",
  "sentUtc": "2026-12-25T10:15:30Z",
  "maxRuns": 2,
  "maxConcurrency": 4,
  "maxTelemetryLevel": "full",
  "capabilities": [
    "api",
    "judge",
    "suites",
    "suiteChanges",
    "harness"
  ],
  "labels": [
    "gpu",
    "office"
  ],
  "harnesses": [
    "claude-code"
  ],
  "commands": [],
  "packs": [],
  "activeRuns": [
    {
      "runId": "run_7Kq2",
      "leaseEpoch": 3,
      "state": "running",
      "finished": false,
      "attempt": 1,
      "lastSequence": 41,
      "acknowledgedSequence": 40,
      "totalTrials": 180,
      "completedTrials": 96,
      "activeTrials": 4,
      "errors": 0,
      "requests": 121,
      "retries": 1,
      "judgeRequests": 6,
      "checksTotal": 310,
      "checksPassed": 287,
      "estimatedCostUsd": 0.42,
      "inputTokens": 48211,
      "outputTokens": 9120,
      "measurements": 0,
      "totalMeasurements": 0,
      "packTrials": 0,
      "completedPackTrials": 0,
      "passedPackTrials": 0
    }
  ],
  "reconnects": 1,
  "heartbeatIntervalMs": 15000
}
```

### runAccepted

The run is stored on the runner and will be executed. A repeated offer gets the same answer.

| Field | Type | Required | Limits | Meaning |
|---|---|---|---|---|
| `runId` | id | yes | 1 to 64 letters, digits, `_`, `-` | The run. |
| `leaseEpoch` | integer | yes | 1 to 9223372036854775807 | Lease the message belongs to. |
| `limits` | [RunnerRunLimits](#runnerrunlimits) | yes |  | Limits that apply. |
| `seed` | integer | no | Int32.MinValue to Int32.MaxValue | Seed of the generated cases. |

```json
{
  "type": "runAccepted",
  "correlationId": "offer-91",
  "runId": "run_7Kq2",
  "leaseEpoch": 3,
  "limits": {
    "concurrency": 4,
    "maxRunMinutes": 1440,
    "telemetryLevel": "full"
  },
  "seed": 1234
}
```

### runRefused

The run will not be executed.

| Field | Type | Required | Limits | Meaning |
|---|---|---|---|---|
| `runId` | id | yes | 1 to 64 letters, digits, `_`, `-` | The run. |
| `leaseEpoch` | integer | yes | 1 to 9223372036854775807 | Lease the message belongs to. |
| `code` | string | yes | 1 to 64 characters | Error code. |
| `reason` | string | no | cut at 1024 characters | Why, for people. |
| `remedy` | string | no | cut at 1024 characters | Command on the runner that would allow the work, or null. |
| `retryable` | boolean | no | default false | Whether the same offer can succeed later without a change by a person. |

```json
{
  "type": "runRefused",
  "correlationId": "offer-91",
  "runId": "run_7Kq2",
  "leaseEpoch": 3,
  "code": "harnessNotAllowed",
  "reason": "Harness 'claude-code' is not allowed on this runner.",
  "remedy": "waffle runner allow harness claude-code",
  "retryable": false
}
```

### telemetryBatch

Telemetry records. Sequenced.

| Field | Type | Required | Limits | Meaning |
|---|---|---|---|---|
| `runId` | id | yes | 1 to 64 letters, digits, `_`, `-` | The run. |
| `leaseEpoch` | integer | yes | 1 to 9223372036854775807 | Lease the message belongs to. |
| `sequence` | integer | yes | 1 to 9223372036854775807 | Position in the run, starting at 1 and rising by 1 over all sequenced messages of the lease. |
| `deliveryId` | string | yes | 1 to 128 characters | Deduplication key: `runId:leaseEpoch:sequence`. |
| `records` | [RunnerRecord](#runnerrecord) array | no | at most 500 items | Records in the order they were made. Empty when the messages were damaged on disk. |
| `lost` | boolean | no | default false | Whether this message replaces one that was damaged on disk. |

```json
{
  "type": "telemetryBatch",
  "runId": "run_7Kq2",
  "leaseEpoch": 3,
  "sequence": 41,
  "deliveryId": "run_7Kq2:3:41",
  "records": [
    {
      "attempt": 1,
      "sequence": 96,
      "kind": "trial",
      "data": {
        "caseId": "reasoning.arithmetic.1",
        "trial": 1
      }
    },
    {
      "attempt": 1,
      "sequence": 97,
      "kind": "report",
      "chunk": {
        "index": 0,
        "count": 1,
        "content": "H4sIAAAAAAAC/6tWKk7OSM1NDEstKs7Mz1OyUjLUM1CqBQA0Ly7eFwAAAA=="
      }
    }
  ]
}
```

### runState

A run changed state. Sequenced.

| Field | Type | Required | Limits | Meaning |
|---|---|---|---|---|
| `runId` | id | yes | 1 to 64 letters, digits, `_`, `-` | The run. |
| `leaseEpoch` | integer | yes | 1 to 9223372036854775807 | Lease the message belongs to. |
| `sequence` | integer | yes | 1 to 9223372036854775807 | Position in the run, starting at 1 and rising by 1 over all sequenced messages of the lease. |
| `deliveryId` | string | yes | 1 to 128 characters | Deduplication key: `runId:leaseEpoch:sequence`. |
| `state` | string | yes | `accepted`, `running`, `pausing`, `paused`, `cancelling`, `waitingForSecret` | New state. |
| `atUtc` | timestamp | yes | ISO 8601, UTC | Runner clock. |
| `attempt` | integer | no | 1 to 1000000 | Runner process attempt. |
| `continues` | boolean | no | default false | Whether this attempt continues the one before it. When false on an attempt above 1, records of earlier attempts are abandoned. |
| `message` | string | no | cut at 1024 characters | Detail for people. |

```json
{
  "type": "runState",
  "runId": "run_7Kq2",
  "leaseEpoch": 3,
  "sequence": 2,
  "deliveryId": "run_7Kq2:3:2",
  "state": "running",
  "atUtc": "2026-12-25T10:15:30Z",
  "attempt": 1
}
```

### runCompleted

The last message of a run. Sequenced.

| Field | Type | Required | Limits | Meaning |
|---|---|---|---|---|
| `runId` | id | yes | 1 to 64 letters, digits, `_`, `-` | The run. |
| `leaseEpoch` | integer | yes | 1 to 9223372036854775807 | Lease the message belongs to. |
| `sequence` | integer | yes | 1 to 9223372036854775807 | Position in the run, starting at 1 and rising by 1 over all sequenced messages of the lease. |
| `deliveryId` | string | yes | 1 to 128 characters | Deduplication key: `runId:leaseEpoch:sequence`. |
| `outcome` | string | yes | `completed`, `incomplete`, `failed`, `cancelled` | How the run ended. |
| `code` | string | no | at most 64 characters | Error code when the run did not complete. |
| `reason` | string | no | cut at 1024 characters | Why the run did not complete, for people. |
| `attempt` | integer | no | 1 to 1000000 | Runner process attempt. |
| `startedUtc` | timestamp | yes | ISO 8601, UTC | When the attempt started. |
| `finishedUtc` | timestamp | yes | ISO 8601, UTC | When it ended. |
| `records` | integer | no | 0 or more; a negative value becomes 0 | Records written in this attempt. |
| `hasReport` | boolean | no | default false | Whether a `report` record was sent in this attempt. |
| `hasPacks` | boolean | no | default false | Whether a `packs` record was sent in this attempt. |
| `canContinue` | boolean | no | default false | Whether the runner keeps the finished trials, so that a new lease continues after them. |
| `telemetryComplete` | boolean | no | default true | Whether every record was sent whole. |
| `droppedRecords` | integer | no | 0 or more; a negative value becomes 0 | Records that were dropped. |
| `droppedContent` | integer | no | 0 or more; a negative value becomes 0 | Records whose content was dropped. |
| `damagedMessages` | integer | no | 0 or more; a negative value becomes 0 | Messages that were damaged on disk. |

```json
{
  "type": "runCompleted",
  "runId": "run_7Kq2",
  "leaseEpoch": 3,
  "sequence": 42,
  "deliveryId": "run_7Kq2:3:42",
  "outcome": "completed",
  "attempt": 1,
  "startedUtc": "2026-12-25T10:00:00Z",
  "finishedUtc": "2026-12-25T10:15:30Z",
  "records": 97,
  "hasReport": true,
  "telemetryComplete": true
}
```

### subjectTestResult

Answers `subjectTest` with the same `correlationId`.

| Field | Type | Required | Limits | Meaning |
|---|---|---|---|---|
| `success` | boolean | no | default false | Whether the model answered. |
| `code` | string | no | at most 64 characters | Error code of a failure. |
| `reason` | string | no | cut at 1024 characters | Why it failed, for people. |
| `remedy` | string | no | cut at 1024 characters | Command on the runner that would allow the work, or null. |
| `servedModel` | string | no | at most 256 characters | Model name the endpoint reported. |
| `durationMs` | integer | no | 0 or more; a negative value becomes 0 | Time taken. |
| `reply` | string | no | cut at 1000 characters | Start of the reply, in which the subject introduces itself. |
| `firstOutputMs` | number | no | 0 or more; a negative value becomes 0 | Time to the first output in milliseconds, when the reply was streamed. |
| `outputTokensPerSecond` | number | no | 0 or more; a negative value becomes 0 | Output tokens per second after the first output. |
| `inputTokens` | integer | no | 0 or more; a negative value becomes 0 | Input tokens the endpoint reported. |
| `outputTokens` | integer | no | 0 or more; a negative value becomes 0 | Output tokens the endpoint reported, with those for reasoning. |
| `reasoningTokens` | integer | no | 0 or more; a negative value becomes 0 | Reasoning tokens the endpoint reported. |
| `toolCalling` | string | no | at most 64 characters | What the test found out about tool calls: `works`, `notCalled`, `refused` or `off`. |

```json
{
  "type": "subjectTestResult",
  "correlationId": "test-5",
  "success": true,
  "servedModel": "gpt-example-2026",
  "durationMs": 640,
  "reply": "I am gpt-example, a language model. I explain code and summarize texts.",
  "firstOutputMs": 210,
  "outputTokensPerSecond": 48.8,
  "inputTokens": 38,
  "outputTokens": 22,
  "toolCalling": "works"
}
```

### modelListResult

Answers `modelList` with the same `correlationId`.

| Field | Type | Required | Limits | Meaning |
|---|---|---|---|---|
| `success` | boolean | no | default false | Whether the endpoint answered. |
| `code` | string | no | at most 64 characters | Error code of a failure. |
| `reason` | string | no | cut at 1024 characters | Why it failed, for people. |
| `remedy` | string | no | cut at 1024 characters | Command on the runner that would allow the work, or null. |
| `models` | string array | no | at most 1000 items of 1 to 256 characters | Model names. |
| `truncated` | boolean | no | default false | Whether the endpoint has more models than fit. |

```json
{
  "type": "modelListResult",
  "correlationId": "models-6",
  "success": true,
  "models": [
    "qwen3:8b",
    "gemma3:4b"
  ]
}
```

### packValidateResult

Answers `packValidate` with the same `correlationId`.

| Field | Type | Required | Limits | Meaning |
|---|---|---|---|---|
| `success` | boolean | no | default false | Whether the pack is valid. |
| `code` | string | no | at most 64 characters | Error code of a failure. |
| `reason` | string | no | cut at 1024 characters | Why it failed, for people. |
| `remedy` | string | no | cut at 1024 characters | Command on the runner that would allow the work, or null. |
| `tasks` | integer | no | 0 or more; a negative value becomes 0 | Tasks in the pack. |
| `problems` | string array | no | at most 200 items of 1 to 1024 characters | Problems found. |

```json
{
  "type": "packValidateResult",
  "correlationId": "pack-7",
  "success": false,
  "code": "packNotAllowed",
  "reason": "Pack 'python' is not approved on this runner.",
  "remedy": "waffle runner allow pack <folder>"
}
```

### heartbeat

Shows that the runner is alive.

| Field | Type | Required | Limits | Meaning |
|---|---|---|---|---|
| `sequence` | integer | yes | 1 to 9223372036854775807 | Rises by 1 with each heartbeat of a link, from 1. |
| `sentUtc` | timestamp | yes | ISO 8601, UTC | Runner clock. |
| `activeRuns` | [RunnerActiveRun](#runneractiverun) array | no | at most 1000 items | Every run whose messages are not all acknowledged, with progress. |
| `keptRuns` | [RunnerKeptRun](#runnerkeptrun) array | no | at most 1000 items | Runs that ended before they were complete and continue under a new lease. |
| `roundTripMs` | number | no | 0 or more | Time the last answered heartbeat took. |
| `reconnects` | integer | no | 0 or more; a negative value becomes 0 | Links made since the runner started, less one. |
| `freeRuns` | integer | no | 0 to 64 | Runs the runner could accept now. |
| `spoolBytes` | integer | no | 0 or more; a negative value becomes 0 | Bytes waiting on disk. |

```json
{
  "type": "heartbeat",
  "sequence": 12,
  "sentUtc": "2026-12-25T10:15:30Z",
  "activeRuns": [
    {
      "runId": "run_7Kq2",
      "leaseEpoch": 3,
      "state": "running",
      "finished": false,
      "attempt": 1,
      "lastSequence": 41,
      "acknowledgedSequence": 40,
      "totalTrials": 180,
      "completedTrials": 96,
      "activeTrials": 4,
      "errors": 0,
      "requests": 121,
      "retries": 1,
      "judgeRequests": 6,
      "checksTotal": 310,
      "checksPassed": 287,
      "estimatedCostUsd": 0.42,
      "inputTokens": 48211,
      "outputTokens": 9120,
      "measurements": 0,
      "totalMeasurements": 0,
      "packTrials": 0,
      "completedPackTrials": 0,
      "passedPackTrials": 0
    }
  ],
  "roundTripMs": 18.4,
  "reconnects": 1,
  "freeRuns": 1,
  "spoolBytes": 20480
}
```

### error

A message could not be handled. The link stays open unless the server closes it.

| Field | Type | Required | Limits | Meaning |
|---|---|---|---|---|
| `code` | string | yes | 1 to 64 characters | Error code. |
| `message` | string | no | cut at 1024 characters | Detail for people. |
| `runId` | id | no | 1 to 64 letters, digits, `_`, `-` | The run, when there is one. |

```json
{
  "type": "error",
  "correlationId": "offer-91",
  "code": "invalidMessage",
  "message": "The message is invalid."
}
```

## Objects

### RunnerActiveRun

A run that the runner holds, finished or not, whose messages are not all acknowledged.

| Field | Type | Required | Limits | Meaning |
|---|---|---|---|---|
| `runId` | id | yes | 1 to 64 letters, digits, `_`, `-` | The run. |
| `leaseEpoch` | integer | yes | 1 to 9223372036854775807 | Lease the message belongs to. |
| `state` | string | no | `accepted`, `running`, `pausing`, `paused`, `cancelling`, `waitingForSecret`; default `accepted` | State on the runner. |
| `finished` | boolean | no | default false | Whether the run ended and only delivery is left. |
| `attempt` | integer | no | 1 to 1000000 | How many times the runner process started this run. |
| `lastSequence` | integer | no | 0 or more; a negative value becomes 0 | Highest sequence number written for this lease. |
| `acknowledgedSequence` | integer | no | 0 or more; a negative value becomes 0 | Highest sequence number the server acknowledged. |
| `totalTrials` | integer | no | 0 or more; a negative value becomes 0 | Trials planned, or 0 before planning. |
| `completedTrials` | integer | no | 0 or more; a negative value becomes 0 | Trials finished. |
| `activeTrials` | integer | no | 0 or more; a negative value becomes 0 | Trials under way. |
| `errors` | integer | no | 0 or more; a negative value becomes 0 | Trials that ended in an error. |
| `requests` | integer | no | 0 or more; a negative value becomes 0 | Requests to the subject, retries included. |
| `retries` | integer | no | 0 or more; a negative value becomes 0 | Requests that were sent again. |
| `judgeRequests` | integer | no | 0 or more; a negative value becomes 0 | Requests to judges. |
| `judgeInputTokens` | integer | no | 0 or more; a negative value becomes 0 | Input tokens of judges so far, or null when none were measured. |
| `judgeOutputTokens` | integer | no | 0 or more; a negative value becomes 0 | Output tokens of judges so far, or null when none were measured. |
| `judgeCostUsd` | number | no | 0 or more; a negative value becomes 0 | Cost of judges so far in US dollars, or null when it is not known. |
| `checksTotal` | integer | no | 0 or more; a negative value becomes 0 | Checks of the finished trials. |
| `checksPassed` | integer | no | 0 or more; a negative value becomes 0 | Checks of the finished trials that passed. |
| `estimatedCostUsd` | number or null | no | 0 or more; a negative value becomes 0 | Cost in US dollars, or null when no prices are known. |
| `inputTokens` | integer | no | 0 or more; a negative value becomes 0 | Input tokens used. Work from before a pause or a restart of the runner is included. |
| `outputTokens` | integer | no | 0 or more; a negative value becomes 0 | Output tokens used. Work from before a pause or a restart of the runner is included. |
| `measurements` | integer | no | 0 or more; a negative value becomes 0 | Performance measurements finished, warm-up included. |
| `totalMeasurements` | integer | no | 0 or more; a negative value becomes 0 | Performance measurements planned, or 0 while the performance step has not started. |
| `packTrials` | integer | no | 0 or more; a negative value becomes 0 | Trials of task packs planned, or 0 while the packs step has not started. |
| `completedPackTrials` | integer | no | 0 or more; a negative value becomes 0 | Trials of task packs finished. Work from before a pause or a restart of the runner is included. |
| `passedPackTrials` | integer | no | 0 or more; a negative value becomes 0 | Trials of task packs that passed. |

### RunnerKeptRun

| Field | Type | Required | Limits | Meaning |
|---|---|---|---|---|
| `runId` | string | yes | 1 to 64 letters, digits, _, - | The run. |
| `leaseEpoch` | integer | yes | 1 or more | Lease under which the trials were made. |

### RunnerRunInstruction

What the runner must do with a run it holds, as the server sees it after a reconnect.

| Field | Type | Required | Limits | Meaning |
|---|---|---|---|---|
| `runId` | id | yes | 1 to 64 letters, digits, `_`, `-` | The run. |
| `leaseEpoch` | integer | yes | 1 to 9223372036854775807 | Lease the message belongs to. |
| `lastSequence` | integer | no | 0 or more; a negative value becomes 0 | Highest sequence number the server stored without a gap. Acts as an acknowledgement. |
| `action` | string | no | `continue`, `pause`, `cancel`, `discard`; default `continue` | What to do. `continue` also resumes a paused run, so send `pause` for a run that is to stay paused. |

### RunnerPackRef

A task pack, named by its content.

| Field | Type | Required | Limits | Meaning |
|---|---|---|---|---|
| `name` | string | yes | 1 to 128 characters | Name shown to people. |
| `sha256` | string | yes | 64 lowercase hexadecimal digits | SHA-256 of the pack content, as `waffle runner allow pack` prints it. |

### RunnerSuiteFile

A suite file sent with a run.

| Field | Type | Required | Limits | Meaning |
|---|---|---|---|---|
| `name` | string | yes | 1 to 256 characters | File name, for messages. |
| `content` | string | yes | 1 to 1048576 characters | The suite file (JSON text). |

### RunnerSuiteRef

A suite file whose text was sent ahead of the offer in `suitePart` messages.

| Field | Type | Required | Limits | Meaning |
|---|---|---|---|---|
| `name` | string | yes | 1 to 256 characters | Name of the file, as in its parts. |
| `sha256` | string | yes | 64 lowercase hexadecimal digits | SHA-256 of the UTF-8 text of the whole file. |
| `bytes` | integer | yes | 1 to 67108864 | Length of the UTF-8 text of the whole file. |

### RunnerHeader

An extra HTTP header for an API endpoint. Give a value or a reference.

| Field | Type | Required | Limits | Meaning |
|---|---|---|---|---|
| `name` | string | yes | 1 to 128 characters of an HTTP token | Header name. |
| `value` | string | no | at most 8192 characters, no line breaks | Literal value. Treated as a secret and held in memory only. |
| `valueRef` | string | no | `env:NAME` | Reference that the runner resolves. |

### RunnerSubject

A model and how to reach it. Harnesses and commands are named, never described: the runner knows what they run.

| Field | Type | Required | Limits | Meaning |
|---|---|---|---|---|
| `access` | string | no | `api`, `harness`, `command`; default `api` | How the model is reached. |
| `provider` | string | no | `openai`, `ollama`, `anthropic`, `gemini`; default `openai` | Wire format of an API endpoint. |
| `endpoint` | string | no | at most 2048 characters | Base URL of an API endpoint, or null for the default of the provider. |
| `model` | string | no | at most 256 characters | Model name. Required for `api`. |
| `auth` | string | no | `default`, `bearer`, `header`, `query`, `none`; default `default` | How the key is sent. |
| `authHeader` | string | no | at most 128 characters | Header name when `auth` is `header`. |
| `apiKeyRef` | string | no | `env:NAME` | Reference to a key on the runner. The key never crosses the link. |
| `apiKey` | string | no | at most 8192 characters, no line breaks | Literal key that the server holds. The runner keeps it in memory only. Not with `apiKeyRef`. |
| `headers` | [RunnerHeader](#runnerheader) array | no | at most 32 items | Extra headers. |
| `harness` | string | no | at most 64 characters | Harness name, for example `claude-code`, when `access` is `harness`. |
| `command` | string | no | at most 64 characters | Name of a command defined on the runner, when `access` is `command`. |
| `timeoutSeconds` | integer | no | 1 to 3600 | Time limit of one request. |
| `episodeTimeoutSeconds` | integer | no | 10 to 86400 | Time limit of one harness episode. |
| `enableTools` | boolean | no | default true | Whether tools are offered to the model. |

### RunnerJudge

The model that grades judged checks. Only API endpoints can judge.

| Field | Type | Required | Limits | Meaning |
|---|---|---|---|---|
| `subject` | [RunnerSubject](#runnersubject) | yes |  | How the judge is reached. |
| `family` | string | no | at most 64 characters | Model family, or null to detect it. |
| `kappa` | number | no | -1 to 1 | Measured agreement with people, or null. |
| `inputPerMillionTokens` | number | no | 0 to 1000000 | Price of the judge for a million input tokens in US dollars, or null when it is not known. |
| `outputPerMillionTokens` | number | no | 0 to 1000000 | Price of the judge for a million output tokens in US dollars, or null when it is not known. |

### RunnerRunSettings

What to run. A missing field takes the value of the offer's `profile`, then the default of `EvaluationRequest`. A field that
is given wins over the run and step values of the profile, but not over its narrower scopes.

| Field | Type | Required | Limits | Meaning |
|---|---|---|---|---|
| `dimensions` | string array | no | at most 1000 items of 1 to 256 characters | Dimensions, groups or template ids; a leading `-` excludes. Empty means `quick`. |
| `depth` | string | no | `quick`, `standard`, `thorough` | Case targets by name. |
| `variants` | integer | no | 1 to 50 | Variants of each template. |
| `trials` | integer | no | 1 to 50 | Trials of each case. |
| `seed` | integer | no | Int32.MinValue to Int32.MaxValue | Seed of the generated cases. When it is missing, the runner takes the one of the profile or draws one, and reports it in `runAccepted`. |
| `temperature` | number | no | 0 to 2 | Sampling temperature. |
| `topP` | number | no | 0 to 1 | Nucleus sampling. |
| `maxTokens` | integer | no | 1 to Int32.MaxValue | Output limit of one request. |
| `reasoningEffort` | string | no | at most 32 letters, digits, `_`, `.`, `-`; no dash first | Reasoning effort sent to the provider. |
| `samplingSeed` | integer | no | Int32.MinValue to Int32.MaxValue | Seed sent to the provider. |
| `toolMode` | string | no | `auto`, `native`, `off`; default `auto` | Tool calling. |
| `maxContextTokens` | integer | no | 1024 to 2000000 | Largest prompt to send. |
| `concurrency` | integer | no | 1 to 64 | Trials at a time. The runner lowers it to its own limit. |
| `requestsPerMinute` | integer | no | 1 to 100000 | Request rate. |
| `maxRetries` | integer | no | 0 to 20 | Retries of one request. |
| `retryBaseDelayMs` | integer | no | 0 to 60000 | First retry delay. |
| `maxToolIterations` | integer | no | 1 to 100 | Tool rounds in one turn. |
| `maxErrorRate` | number | no | 0 to 1 | Share of failed trials that makes a run incomplete. |
| `stopAfterIdenticalErrors` | integer | no | 0 to 1000 | Stop after this many equal errors in a row; 0 never stops. |
| `minCases` | integer | no | 1 to 5000 | Distinct applicable cases wanted per dimension. |
| `minCasesPerSubDimension` | integer | no | 0 to 1000 | Distinct applicable cases wanted per sub-dimension. |
| `maxVariantsPerTemplate` | integer | no | 1 to 10000 | Most variants a template may be asked for while reaching a target. |
| `attemptTimeoutSeconds` | integer | no | 1 to 7200 | Longest one request may take. |
| `firstOutputTimeoutSeconds` | integer | no | 1 to 7200 | Longest wait for the first output of a streamed response. |
| `idleTimeoutSeconds` | integer | no | 1 to 7200 | Longest silence between two parts of a streamed response. |
| `trialTimeoutSeconds` | integer | no | 1 to 86400 | Longest one trial may take, including tool calls and retries. |
| `stepTimeoutSeconds` | integer | no | 1 to 604800 | Longest a step may take. |
| `runTimeoutSeconds` | integer | no | 1 to 604800 | Longest the run may take. The limit of the runner holds as well. |
| `pauseBetweenTrialsMs` | integer | no | 0 to 600000 | Wait after each trial. |
| `votes` | integer | no | 1 to 15, odd | Independent verdicts for each judged check. Odd. |
| `onTrialTimeout` | string | no | `error`, `fail` | What a trial that reaches its time limit becomes. |
| `votePolicy` | string | no | `majority`, `unanimous` | How votes become one verdict. |
| `streaming` | string | no | `off`, `auto`, `on`; default `off` | Whether streamed responses are asked for. |
| `maxRequests` | integer | no | 1 to 9000000000000000 | Most requests in total, retries included. |
| `maxTokensTotal` | integer | no | 1 to 9223372036854775807 | Token budget. |
| `maxCostUsd` | number | no | 0 to 1000000000 | Cost budget. |
| `limitsIncludeJudge` | boolean | no |  | Whether `maxRequests`, `maxTokensTotal` and `maxCostUsd`, and the limits of the profile, count the judge too. Absent or null: what `limits.includeJudge` of the profile says, else true. |
| `inputPerMillionTokens` | number | no | 0 to 1000000 | Price of input tokens in US dollars. |
| `outputPerMillionTokens` | number | no | 0 to 1000000 | Price of output tokens in US dollars. |
| `transcripts` | string | no | `none`, `failed`, `all`; default `failed` | Transcripts kept in the report. |
| `redactEndpoint` | boolean | no | default false | Whether the report hides the endpoint host. |
| `label` | string | no | at most 256 characters | Label stored in the report. |
| `includeBuiltInSuites` | boolean | no | default true | Whether the built-in suites are loaded. |
| `suites` | [RunnerSuiteFile](#runnersuitefile) array | no | at most 64 items | Additional suites. |
| `suiteRefs` | [RunnerSuiteRef](#runnersuiteref) array | no | at most 512 items; needs capability `suiteChanges` | Suite files whose text was sent ahead in parts. Each name is used once, in `suites` too. |

### RunnerRunLimits

The limits that apply to an accepted run, after the local policy.

| Field | Type | Required | Limits | Meaning |
|---|---|---|---|---|
| `concurrency` | integer | no | 1 to 64 | Trials at a time. |
| `maxRunMinutes` | integer | no | 1 to 10080 | Longest time the run may take. |
| `telemetryLevel` | string | no | `summary`, `standard`, `full`; default `full` | Telemetry level used. |

### RunnerRecordChunk

A part of a record that is too large to send whole.

| Field | Type | Required | Limits | Meaning |
|---|---|---|---|---|
| `index` | integer | no | 0 or more; a negative value becomes 0 | Position of the part, from 0. |
| `count` | integer | yes | 1 to 100000 | Number of parts. |
| `content` | string | yes | 1 to 1400000 characters | Part of the base64 text. All parts joined are the gzip-compressed UTF-8 JSON of the record. |

### RunnerRecord

One telemetry record. The runner does not interpret its data.

| Field | Type | Required | Limits | Meaning |
|---|---|---|---|---|
| `attempt` | integer | no | 1 to 1000000 | Runner process attempt that made the record. |
| `sequence` | integer | yes | 1 to 9223372036854775807 | Position in the attempt, starting at 1. With `attempt` it identifies the record within the run. |
| `kind` | id | yes | 1 to 64 letters, digits, `_`, `-` | Record kind. `report` is the final report; others belong to the telemetry catalog. |
| `data` | any JSON | no |  | The record. Missing when `chunk` is given. |
| `chunk` | [RunnerRecordChunk](#runnerrecordchunk) | no |  | Part of a large record, instead of `data`. |
| `contentDropped` | boolean | no | default false | Whether content was left out because the spool was nearly full. |

