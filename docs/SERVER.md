# Waffle server

`Waffle.Server` runs evaluations for several people and keeps their results. It has a [REST API](../REST_API.md), live
events and an [MCP endpoint](../MCP_API.md) on one port. The [dashboard](DASHBOARD.md) is a separate web page that uses
the REST API.

The easiest way to run both is the Docker stack, which [DOCKER.md](DOCKER.md) describes. Read on to run the server
without Docker, or to look up a setting. Before other people can reach the server, read [SECURITY.md](SECURITY.md).

## Contents

1. [Install and start](#install-and-start)
2. [Run it as a service](#run-it-as-a-service)
3. [Change settings](#change-settings)
4. [Database](#database)
5. [Stored content](#stored-content)
6. [Retention](#retention)
7. [Runs and restarts](#runs-and-restarts)
8. [Tests of your own](#tests-of-your-own)
9. [Back up and restore](#back-up-and-restore)
10. [Upgrade](#upgrade)
11. [Master key](#master-key)
12. [Health and metrics](#health-and-metrics)
13. [Limits](#limits)
14. [All settings](#all-settings)

## Install and start

You need the .NET 10 SDK and a checkout of this repository. There is no package of the server to download yet. In the
root of the repository:

```sh
dotnet publish src/Waffle.Server -c Release -o waffle-server
mkdir waffle && cd waffle
dotnet ../waffle-server/Waffle.Server.dll
```

The computer that runs the published files needs only the .NET 10 runtime. The server prints where it listens:

```text
Waffle server 0.2.0 is listening on http://127.0.0.1:8840
```

It creates its database and a folder for content in `data` under the current folder, which is why the example starts it
in a folder of its own. At the first start it also creates the user `admin@waffle` with the password `password`. Sign in
and ask who you are:

```sh
curl -s http://127.0.0.1:8840/api/v1/auth/login -H 'content-type: application/json' \
  -d '{"email":"admin@waffle","password":"password"}'
```

The answer has a `token` for the header `authorization: Bearer <token>`. [REST_API.md](../REST_API.md) continues from
there to a first run.

The server does not serve the dashboard. [DASHBOARD.md](DASHBOARD.md) tells how to start it for development and how to
put its files behind a web server.

To stop the server, press Ctrl+C or send it SIGTERM.

## Run it as a service

The exit code tells a supervisor what to do:

| Code | Meaning |
|---|---|
| 0 | The server was asked to stop. |
| 1 | It did not start. The reason is on standard error. |
| 75 | Somebody asked for a restart, in the dashboard or with `POST /api/v1/server/restart`. The supervisor has to start it again. |

Without a supervisor, a restart request only stops the server. For systemd, this unit starts it again after 75 and after
a crash:

```ini
[Service]
User=waffle
WorkingDirectory=/var/lib/waffle
EnvironmentFile=/etc/waffle/secrets.env
ExecStart=/usr/bin/dotnet /opt/waffle-server/Waffle.Server.dll
Restart=on-failure
UMask=0077
TimeoutStopSec=30

[Install]
WantedBy=multi-user.target
```

The settings file is `waffle.json` in the working folder. `secrets.env` holds the line `WAFFLE_SECURITY_MASTER_KEY=<your key>` and must be readable by root only. `UMask=0077`
matters: the server creates its database with the default permissions of its process, so otherwise other users of the
computer could read it.

## Change settings

A setting can come from three places. The first one that has it wins:

1. An environment variable, such as `WAFFLE_REST_PORT` for `rest.port`.
2. The settings file. `--settings <file>` names it, then `WAFFLE_SETTINGS`, and the default is `waffle.json` in the
   current folder. The default file may be missing. A file that you name has to exist, so a wrong path does not start a
   server with an empty database. A file with `{}` uses every default. The Docker image writes its file at the first
   start.
3. The default in the [table below](#all-settings).

The file groups settings by the first part of their names:

```json
{
  "rest": { "port": 9000 },
  "runs": { "maxActive": 6, "maxActivePerTenant": 3 },
  "retention": { "telemetryDays": 365 }
}
```

An unknown name or a value out of range in the file stops the start with a message, so a typing mistake does not go
unnoticed. An unknown variable that starts with `WAFFLE_` does not stop the server, because other programs may use it.
It gives a warning in the log with the nearest known name.

A start can also fail because of the computer: the port is in use, the database does not answer, or a folder cannot be
written. The message names the setting, its value and what to do. A secret is never in it. `--help` and `--version` print
their text and end with 0.

A system administrator can also change settings on the Settings page of the dashboard or through the API. Values are
text there:

```sh
curl -s -X PUT http://127.0.0.1:8840/api/v1/settings \
  -H "authorization: Bearer $TOKEN" -H 'content-type: application/json' \
  -d '{"values":{"runs.maxActive":"6"}}'
```

The server writes the change to the settings file and makes the file readable by its owner only. Settings marked "at
once" in the table apply immediately. The others wait for a restart, and the answer says so in `restartRequired`. A
setting that comes from an environment variable cannot be changed this way: the answer is `settingOverridden` with the
name of the variable.

Before it saves anything, the server checks that it could start again with the new values, the file and the environment
together: that the address can be used and has its own master key when it is not on this computer, that the port is free,
that the database answers, and that the folders for content and logs can be written. If one check fails, the answer is
`validationFailed` with the setting, and nothing is saved.

## Database

SQLite is the default and needs no setup. The database is one file, `data/waffle.db`, with two companions that end in
`-wal` and `-shm` while the server runs.

For PostgreSQL, create a user and an empty database, and then tell the server:

```sh
export WAFFLE_DATABASE_TYPE=postgresql
export WAFFLE_DATABASE_HOSTNAME=db.example.com
export WAFFLE_DATABASE_NAME=waffle
export WAFFLE_DATABASE_USERNAME=waffle
export WAFFLE_DATABASE_PASSWORD='<password>'
export WAFFLE_DATABASE_REQUIRE_ENCRYPTION=true
```

The user must own the database, because the server creates its tables. PostgreSQL 16 and 17 are tested. Without
`database.requireEncryption` the connection uses TLS when PostgreSQL offers it and goes on without when it does not.

Let only one server use a database. Nothing stops a second one, and both would then work on the same runs. Nothing moves
data from SQLite to PostgreSQL. You can export the reports of single runs and import them into the new server.

## Stored content

Prompts, answers, tool output, reports and exports are compressed files in `content.directory`, by default
`data/content`. The database refers to them by hash, and the same text is stored once for each tenant. They are not
encrypted.

The detailed records of a run need far more space in the database than the content does. As a measure, a run of 6,365
trials with short answers took 121 MB in SQLite and 2.7 MB of content. Real prompts and answers take more content. To
store less, choose the telemetry level `standard` or `summary` for a run, or set `runs.telemetryLevel` as the upper
limit for all runs.

When the content passes `content.warnPercent` of `content.limitBytes`, the server logs a warning and the dashboard shows
one. At the limit, runs go on, but new ones capture at the level `standard`. The limit does not cover the database.

## Retention

A job deletes old data every `retention.sweepMinutes`:

| Data | Kept for | What stays |
|---|---|---|
| Captured content, and the journal of an unfinished run | `retention.contentDays`, 30 | Sizes and hashes of the texts |
| Detailed telemetry rows | `retention.telemetryDays`, 365 | Scores, performance results and the report. [Sizes](TELEMETRY.md#size-and-retention) |
| Request history | `retention.requestHistoryDays`, 30 | |
| Audit events | `retention.auditDays`, 365 | |
| Finished jobs and exported files | `retention.jobDays`, 30 | |

The same text is stored once for a tenant. A prompt that a newer or pinned run also used therefore stays readable, in the older run too,
until the last of these runs loses its content.

Pin a run to keep its content. A run that has lost its journal cannot be resumed, so continue a paused run in time. With
`retention.pausedRunDays`, runs that stay paused for that long are cancelled. The default, 0, never does that.

## Runs and restarts

The server writes every finished trial to a journal. When it stops or crashes, a run in progress goes back to the queue
at the next start and continues with the trials that are missing. The trials that were under way at that moment are sent
to the model again. A run that was being paused is paused, and one that was being cancelled is cancelled.

Runs on a [runner](RUNNER.md) go on while the server is away. The runner connects again and delivers what it has.

The planned cases are stored when a run is created. While it goes on, the server counts the finished trials and stores the scores so far,
at most every two seconds, and less often when a run is so large that counting takes long. `plannedCases` and `completedCases` of a
dimension, and `trialCount` and `completedTrials` of a case, say how far it is. The overall score of a run stays empty until its report
is there.

### What a model runs on

The endpoint of a model does not tell its hardware, and `machine` and `processor` of a run describe the computer that ran Waffle. So a
subject has the field `hardware`, such as `NVIDIA GB10`. Every new run copies it, and a later change of the subject leaves earlier runs
as they were. When a subject has none, the server names the service behind a known address: `Ollama Cloud`, `OpenAI`, `Anthropic` or
`Google`. Earlier runs at these addresses got the name with version 7 of the database. For other runs, `PATCH /api/v1/runs/{id}` with
`hardware` sets it.

`GET /api/v1/runs` and the analytics take `hardware` as a filter, so the speed of one model on two kinds of hardware can be told
apart. Exported reports do not contain it.

## Tests of your own

A stored suite holds tests of your own beside the built-in ones. Upload its files, or start with an empty suite and add tests one by
one. Viewers can read, try and copy every test. Tenant administrators can add, change and delete the tests of their tenant's suites.

| Step | Request |
|---|---|
| Find tests | `GET /api/v1/templates?origin=own`, or `builtIn` or `all` |
| Read one | `GET /api/v1/suites/{id}/tests/{testId}` |
| Try one without storing it | `POST /api/v1/tests/check`. It names each problem and its field, shows up to five examples, and grades a reply that you type. It never calls a model. |
| Start from another test | `POST /api/v1/templates/{id}/copy` |
| Add, change and delete | `POST`, `PUT` and `DELETE` below `/api/v1/suites/{id}/tests` |
| See and change single cases | `GET`, `POST`, `PUT` and `DELETE` below `/api/v1/suites/{id}/tests/{testId}/cases` |
| Turn a test on or off, or use its written cases alone | `PUT /api/v1/suites/{id}/tests/{testId}/changes` |
| Do one thing with up to 200 tests | `POST /api/v1/tests/bulk` |

- A change is stored only when the test has no problems. A suite that is not valid because of another test can still be changed,
  so it can be repaired one test at a time.
- A change needs the `suiteHash` that was read with the test. When somebody else changed the suite since then, the answer is 409
  and nothing is overwritten.
- Only the changed test and the `version` of its document are written. Every other test, comment and file keeps its text. Comments
  inside the changed test are lost, and `hasComments` says so before.
- The common text of a built-in test, and of one that a generator makes, is read-only. Its cases are not. See the next section.
- A test has at most 500 written cases and 4,000,000 characters. A copy that would be larger is refused, and `fittingCases` says how
  many cases fit.
- A run keeps the tests that it had when it was created. A change, a restored original or a deleted suite has no effect on a run that
  waits, is paused or is continued. Its report records the version and the hash of the suites it used.
- A run that loads suites of your own is not ranked together with runs without them, because it did not take the same test. Select
  the built-in tests alone, without `suiteIds`, for the leaderboard.

### Change the tests that ship with Waffle

Each built-in test can be changed for one tenant. The original stays, other tenants do not see the change, and an update of Waffle
does not remove it.

- **Cases**: `GET .../cases` lists what the test asks, each with a `key`. `PUT .../cases/{key}` replaces one, also one that a generator
  makes: it is written out and keeps its id. `DELETE` leaves it out. `POST .../cases` adds your own, or writes out generated ones as they
  are, with `from` or `count`. Encode a key in an address, because some contain `/`.
- **Settings**: `PUT .../changes` turns the test off, changes its description or the numbers of its generator (`options`), or asks only
  the written cases (`casesOnly`).
- **Back to the original**: `DELETE .../changes` for one test, `DELETE /api/v1/tests/changes` for all. `GET /api/v1/tests/changes` lists
  what was changed. All changes of a tenant together have at most 64 MiB.
- **Conflicts**: every write needs the `testHash` that was read. The answer is 409 when the test changed since.
- **Runs**: a new run uses the changed tests. Send `factoryTests: "original"` for the originals. The run shows `changesHash` and
  `changedTests`.
- **Scores**: runs with changed tests are never ranked with others. Leaderboard, scores, model profiles and test quality show the
  originals, unless `tests` has a `changesHash`. `GET /api/v1/analytics/test-sets` lists the values.
- **Runners**: a runner of an earlier version still takes every run with the original tests. For changed tests or written cases it has to
  be updated, and `suiteChangesUnsupported` says so when a run is planned.

MCP has the same as tools, for example `waffle_get_test`, `waffle_update_test_case` and `waffle_act_on_tests`. So it is with everything
else that the REST API manages. See [MCP_API.md](../MCP_API.md).

## Back up and restore

Save three things: the database, the content folder and the settings file. Keep the master key too, in another place
than the backup, because whoever has both can read the stored API keys.

### SQLite

Stop the server, so that the companion files are merged into the database, and copy everything:

```sh
tar czf waffle-backup.tar.gz waffle.json data
```

To restore, unpack the archive into an empty folder and start the server there with the same master key. Leave out
`waffle.json` if you do not have one.

A copy of `waffle.db` alone from a running server can be damaged or old. If you cannot stop it, let SQLite make the
copy. Save the content afterwards, so that it has every file the database refers to:

```sh
sqlite3 data/waffle.db ".backup 'waffle-copy.db'"
cp -R data/content waffle-content
```

### PostgreSQL

```sh
pg_dump -h db.example.com -U waffle -Fc -f waffle.dump waffle
```

Restore into an empty database, and put the content folder and the settings file back beside it:

```sh
pg_restore -h db.example.com -U waffle --no-owner -d waffle waffle.dump
```

After a restore, test one subject on its page. A failure with "cannot be decrypted with the current master key" means
that the server runs with another key than the one it had at the time of the backup.

## Upgrade

1. Make a backup.
2. Stop the server.
3. Get the new version, publish it into an empty folder and start it.

The server brings the database up to date when it starts. There is no way back: an older server refuses a database that
a newer one has changed, so restore the backup if you need the old version. Runs that were in progress continue.

## Master key

The master key encrypts the API keys that people store in Waffle. Set your own before you store any:

```sh
export WAFFLE_SECURITY_MASTER_KEY="$(openssl rand -hex 32)"
```

Any text of 32 to 1,024 characters works. Without one, the server uses a development key that is part of the source
code, and then it refuses to listen on anything but this computer. If the key is lost, the server still starts, but
every stored API key has to be entered again.

To replace the key:

1. Set `security.previousMasterKey` to the old key and `security.masterKey` to the new one, and restart. Both can come
   from the environment, as `WAFFLE_SECURITY_PREVIOUS_MASTER_KEY` and `WAFFLE_SECURITY_MASTER_KEY`. Secrets that were
   encrypted with the old key can still be read, and new ones use the new key.
2. Store every secret again that is not marked as current, on the Secrets page or with `PUT /api/v1/secrets/{id}` and its
   `value`. The server does not encrypt existing secrets again by itself. The column "Master key" of the page, and
   `keyState` in the API, tell which key a secret still needs. Each tenant has its own secrets, and a system administrator
   sees those of all tenants. Database backups from before still need the old key.
3. When no secret says `previous`, remove `security.previousMasterKey` and restart. A secret that was missed says `missing`,
   and a subject that uses it fails its test. Store that secret again.

| `keyState` | Meaning |
|---|---|
| `current` | Encrypted with the key in `security.masterKey`. |
| `previous` | Encrypted with the key in `security.previousMasterKey`. |
| `development` | Encrypted with the development key, although the server has its own key now. |
| `missing` | Encrypted with a key that this server does not have. It cannot be read. |

When you move from the development key to your own, leave out the previous key: the server can always read secrets that
were stored with the development key. Store them again all the same, because everybody knows that key.

## Health and metrics

| Address | Answer |
|---|---|
| `/health` | 200 while the process works. It does not ask the database. Use it to decide whether to restart. |
| `/ready` | 200 when the server can work, 503 when the database is away, the SQLite file was deleted or moved, or the server is stopping. Use it to decide whether to send requests. |
| `/metrics` | Numbers for Prometheus. |

None of them needs a sign-in. `GET /api/v1/server/info` tells a signed-in user the version, the database type, active
runs and the size of the content. [OBSERVABILITY.md](OBSERVABILITY.md) explains the metrics, and how to send traces and
logs to a collector.

The log goes to the console. `logging.filename` writes it to a file with one file for each day, and `logging.syslogHost`
sends it to a syslog server. Times in it are UTC, and so is the day in the name of a file, such as `waffle.log.20261225`.

An answer with an error has a `requestId`. Errors of the server itself are in the log with that id at the levels `error` and
`warn`. Requests that were refused, for example for a missing sign-in or a wrong field, are in the log only when
`logging.level` is `debug`. Their lines have the method, the path without its query, the status, the code, the names of
wrong fields, the user and the address, but no values that were sent.

## Limits

| What | Limit |
|---|---|
| Runs at the same time | `runs.maxActive`, and `runs.maxActivePerTenant` for each tenant. The rest wait in a queue. |
| Requests to models | `runs.maxModelRequests` over all runs and `runs.maxModelRequestsPerHost` for one host. |
| Tokens, cost and time of a run | Set for each run, or in its [run profile](RUN_PROFILES.md). There is none by default. |
| Size of a request | `rest.maxBodyBytes`, and `rest.maxUploadBytes` for imports, suites and packs. |
| Records in one page | 1,000 |
| Sign-ins | `security.loginMaxFailures` for one account and `security.loginMaxPerMinute` for one address. |

The server's own executor sends requests to model endpoints. It does not start agent programs, commands or task packs.

The address of an endpoint ends before the path of the chat, for example in `/v1`. With the provider `ollama`, an address without a path or with
one that ends in `/v1` is that of the OpenAI-compatible API. Any other path, such as `http://gateway:8900/v1.0/api/some-name/`, has Ollama's own API
below it, which is what many gateways pass. This holds for lists of models, the connection test, runs on the server and on a runner, and
judges. [SUBJECTS.md](SUBJECTS.md#the-two-apis-of-ollama) has the details.
For those, connect a [runner](RUNNER.md).

It also [measures performance](PERFORMANCE.md#on-a-server-or-a-runner), after the cases or as the only step of a run. The
limits of a run hold for the cases and the measurements together, and count the judge unless `limits.includeJudge` is false. A
measurement that needs more requests at the same time
than `runs.maxModelRequests` or `runs.maxModelRequestsPerHost` is skipped, and the plan and the result say so. Other runs
share these places, so measure while the server has nothing else to do.

## All settings

"Limits" are the smallest and largest value, or the values that are allowed. The environment variable is `WAFFLE_` and
the name with an underscore before each capital letter, in capitals: `rest.maxBodyBytes` is
`WAFFLE_REST_MAX_BODY_BYTES`. Lists are separated by commas.

The Settings page of the dashboard shows the same names and descriptions in its 12 languages. It shows sizes and times in larger
units, where 1 KB is 1,024 bytes, and always stores the whole numbers of this table.

The table is written from `SettingsCatalog`. After a change there, run
`WAFFLE_UPDATE_SETTINGS_DOC=1 dotnet run --project src/Test.Automated -f net10.0 -- --suite ServerSettingsDocument`.
It also writes the English texts of the dashboard, which then need a [translation](I18N.md#names-and-descriptions-of-settings).

<!-- settings:begin -->

### Settings of `rest`

| Setting | Name | Default | Limits | Applies | Meaning |
|---|---|---|---|---|---|
| `rest.hostname` | Listen address | `127.0.0.1` | text | after a restart | Address the server listens on. `0.0.0.0` listens on every address, which needs your own `security.masterKey`. |
| `rest.port` | Port | `8840` | 0 to 65,535 | after a restart | Port the server listens on. 0 picks a free port. |
| `rest.maxBodyBytes` | Largest request body | `4194304` | 1,024 to 1,073,741,824 bytes | at once | Largest JSON body that a request may have. |
| `rest.maxUploadBytes` | Largest upload | `268435456` | 1,024 to 2,147,483,648 bytes | after a restart | Largest file for imports, suites and packs. |
| `rest.corsOrigins` | Allowed web origins | `http://127.0.0.1:8841, http://localhost:8841` | list | at once | Origins whose pages may call the API. `*` allows every origin. |
| `rest.trustedProxies` | Trusted proxies | empty | list | at once | Addresses of proxies whose `X-Forwarded-For` header is believed. |

### Settings of `database`

| Setting | Name | Default | Limits | Applies | Meaning |
|---|---|---|---|---|---|
| `database.type` | Database type | `sqlite` | `sqlite`, `postgresql` | after a restart | SQLite keeps everything in one file. PostgreSQL is a server of its own. |
| `database.filename` | SQLite file | `data/waffle.db` | text | after a restart | Path of the database file. Used only with SQLite. |
| `database.hostname` | PostgreSQL host | `localhost` | text | after a restart | Name or address of the PostgreSQL server. |
| `database.port` | PostgreSQL port | `5432` | 1 to 65,535 | after a restart | Port of the PostgreSQL server. |
| `database.name` | PostgreSQL database | `waffle` | text | after a restart | Name of the database on the PostgreSQL server. |
| `database.username` | PostgreSQL user | empty | text | after a restart | User name on the PostgreSQL server. |
| `database.password` | PostgreSQL password | empty | text | after a restart | Password of the PostgreSQL user. Secret: the API never returns it. |
| `database.requireEncryption` | Require TLS for PostgreSQL | `false` | `true`, `false` | after a restart | Whether connections to PostgreSQL must use TLS. |
| `database.maxConnections` | PostgreSQL connections | `50` | 5 to 1,000 | after a restart | Most connections to PostgreSQL at the same time. |

### Settings of `security`

| Setting | Name | Default | Limits | Applies | Meaning |
|---|---|---|---|---|---|
| `security.masterKey` | Master key | empty | text | after a restart | Key that encrypts stored secrets, 32 to 1,024 characters. Empty uses the development key, which works only on this computer. Secret: the API never returns it. |
| `security.previousMasterKey` | Previous master key | empty | text | after a restart | Former master key, so that secrets encrypted with it can still be read. Secret: the API never returns it. |
| `security.passwordIterations` | Password hash iterations | `600000` | 100,000 to 10,000,000 | at once | PBKDF2 iterations of new password hashes. |
| `security.sessionHours` | Session lifetime | `24` | 1 to 720 hours | at once | How long a session lasts after signing in. |
| `security.loginMaxFailures` | Failed sign-ins before a wait | `10` | 1 to 1,000 | at once | Failed sign-ins of one account before it has to wait. |
| `security.loginLockoutMinutes` | Wait after failed sign-ins | `15` | 1 to 1,440 minutes | at once | How long an account waits, and the time over which failures count. |
| `security.loginMaxPerMinute` | Sign-in attempts per minute | `60` | 1 to 100,000 | at once | Most sign-in attempts from one address in a minute. Attempts to enroll a runner have the same limit and are counted on their own. |
| `security.allowedEndpointHosts` | Allowed endpoint hosts | empty | list | at once | Hosts that subjects may use. Empty allows every host except link-local and metadata addresses. `*.example.com` allows subdomains. |

### Settings of `runs`

| Setting | Name | Default | Limits | Applies | Meaning |
|---|---|---|---|---|---|
| `runs.serverExecutor` | Run evaluations on the server | `true` | `true`, `false` | at once | Whether the server itself runs evaluations. If not, only runners do. |
| `runs.maxActive` | Runs at once | `4` | 1 to 1,000 | at once | Most runs in progress at the same time. |
| `runs.maxActivePerTenant` | Runs at once per tenant | `2` | 1 to 1,000 | at once | Most runs in progress at the same time for one tenant. |
| `runs.maxModelRequests` | Model requests at once | `16` | 1 to 10,000 | at once | Most model requests in flight over all runs. |
| `runs.maxModelRequestsPerHost` | Model requests at once per host | `4` | 1 to 10,000 | at once | Most model requests in flight to one host. |
| `runs.telemetryLevel` | Highest telemetry level | `full` | `summary`, `standard`, `full` | at once | Highest telemetry level a run may ask for, and the level of runs that name none. A request above it is refused. |

### Settings of `content`

| Setting | Name | Default | Limits | Applies | Meaning |
|---|---|---|---|---|---|
| `content.directory` | Content folder | `data/content` | text | after a restart | Folder for captured content, reports and exports. |
| `content.limitBytes` | Storage limit | `21474836480` | 1,048,576 to 1,125,899,906,842,624 bytes | at once | Most storage that content may use. At the limit, new runs capture at `standard`. |
| `content.warnPercent` | Storage warning | `80` | 1 to 100 percent | at once | Share of the storage limit at which the server warns. |

### Settings of `retention`

| Setting | Name | Default | Limits | Applies | Meaning |
|---|---|---|---|---|---|
| `retention.contentDays` | Keep captured content | `30` | 1 to 3,650 days | at once | How long to keep captured content of runs that are not pinned, with the journal that an unfinished run is continued from. |
| `retention.telemetryDays` | Keep detailed telemetry | `365` | 1 to 3,650 days | at once | How long to keep detailed telemetry rows. Scores, checks and performance results are kept. |
| `retention.requestHistoryDays` | Keep request history | `30` | 1 to 3,650 days | at once | How long to keep request history. |
| `retention.auditDays` | Keep audit events | `365` | 1 to 3,650 days | at once | How long to keep audit events. |
| `retention.jobDays` | Keep finished jobs | `30` | 1 to 3,650 days | at once | How long to keep finished jobs and exported files. |
| `retention.pausedRunDays` | Cancel paused runs after | `0` | 0 to 3,650 days | at once | Time after which a run that is still paused is cancelled, so that its journal can be deleted. 0 never cancels one. |
| `retention.sweepMinutes` | Time between clean-ups | `60` | 1 to 1,440 minutes | at once | How often the server deletes what is past its time. |

### Settings of `requestHistory`

| Setting | Name | Default | Limits | Applies | Meaning |
|---|---|---|---|---|---|
| `requestHistory.enabled` | Record requests | `true` | `true`, `false` | at once | Whether requests to this server are recorded. |
| `requestHistory.maxBodyBytes` | Recorded part of a body | `65536` | 0 to 1,048,576 bytes | at once | Largest part of a body to record. 0 records no bodies. |

### Settings of `logging`

| Setting | Name | Default | Limits | Applies | Meaning |
|---|---|---|---|---|---|
| `logging.level` | Log level | `info` | `debug`, `info`, `warn`, `error` | at once | Lowest severity to log. |
| `logging.console` | Log to the console | `true` | `true`, `false` | after a restart | Whether to log to the console. |
| `logging.filename` | Log file | empty | text | after a restart | Path of the log file. A date is added to the name. Empty writes no file. |
| `logging.syslogHost` | Syslog server | empty | text | after a restart | Name or address of a syslog server. Empty sends nothing. |
| `logging.syslogPort` | Syslog port | `514` | 1 to 65,535 | after a restart | Port of the syslog server. |
| `logging.retentionDays` | Keep log files | `30` | 1 to 3,650 days | after a restart | How long to keep log files. |

### Settings of `metrics`

| Setting | Name | Default | Limits | Applies | Meaning |
|---|---|---|---|---|---|
| `metrics.enabled` | Metrics page | `true` | `true`, `false` | at once | Whether `/metrics` answers. |
| `metrics.otlpEndpoint` | OTLP endpoint | empty | text | after a restart | Address of a collector, such as `http://127.0.0.1:4317`. Empty sends nothing. |
| `metrics.otlpProtocol` | OTLP protocol | `grpc` | `grpc`, `http` | after a restart | gRPC usually uses port 4317, and HTTP port 4318. |
| `metrics.otlpMetrics` | Send metrics to OTLP | `true` | `true`, `false` | after a restart | Whether metrics go to the OTLP endpoint. Turn it off when Prometheus reads `/metrics`. |
| `metrics.otlpTraces` | Send traces to OTLP | `true` | `true`, `false` | after a restart | Whether traces go to the OTLP endpoint. |
| `metrics.otlpLogs` | Send logs to OTLP | `true` | `true`, `false` | after a restart | Whether log lines go to the OTLP endpoint. |
| `metrics.sampleSeconds` | Time between counts | `15` | 1 to 3,600 seconds | at once | Time between two counts of runs, jobs, runners and storage for the metrics. |

### Settings of `publishing`

| Setting | Name | Default | Limits | Applies | Meaning |
|---|---|---|---|---|---|
| `publishing.enabled` | Enable waffletest.com publishing | `false` | `true`, `false` | at once | Whether publishing results to waffletest.com is turned on. |
| `publishing.endpoint` | Publishing endpoint | `https://waffletest.com` | text | at once | Base URL of waffletest.com or another WaffleSaaS instance. |
| `publishing.apiKey` | Publishing API key | empty | text | at once | Bearer API key created in your waffletest.com account. Secret: the API never returns it. |
| `publishing.autoPublishAll` | Publish every completed run | `false` | `true`, `false` | at once | When enabled, every completed run is published to waffletest.com automatically. |
| `publishing.visibility` | Published run visibility | `Public` | `Public`, `Unlisted` | at once | Whether published runs appear on the public leaderboard or as unlisted links. |
| `publishing.label` | Published run label | empty | text | at once | Optional label attached to runs published from this server. |
| `publishing.gpuModel` | Hardware GPU model | empty | text | at once | Optional GPU model name recorded on published runs, such as `NVIDIA RTX 4090`. |
| `publishing.gpuVramGb` | Hardware GPU VRAM | `0` | 0 to 65,536 | at once | Optional GPU memory in gigabytes (0 omits VRAM). |
| `publishing.hostingType` | Hardware hosting type | `Unknown` | `Unknown`, `Local`, `Cloud`, `SelfHosted` | at once | Whether models run locally, in a cloud API, or self-hosted. |

<!-- settings:end -->
