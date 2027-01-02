# Security of the Waffle server

This page describes who can do what on a Waffle server, how it protects keys and results, and what it does not protect.
[SERVER.md](SERVER.md) explains how to run the server. A run on the command line or in your own program involves no
server: there, keys come from the environment, and reports and traces never contain them.

## Contents

1. [Before others can reach the server](#before-others-can-reach-the-server)
2. [Sign-in](#sign-in)
3. [Roles](#roles)
4. [API keys and other secrets](#api-keys-and-other-secrets)
5. [Captured content](#captured-content)
6. [Outgoing requests](#outgoing-requests)
7. [Runners](#runners)
8. [The tool server of a trial](#the-tool-server-of-a-trial)
9. [Commands of task packs](#commands-of-task-packs)
10. [Requests from web pages](#requests-from-web-pages)
11. [Audit log and request history](#audit-log-and-request-history)
12. [What is not protected](#what-is-not-protected)

## Before others can reach the server

**A new server has the user `admin@waffle` with the password `password`, and everybody can read that here.** Waffle
never forces you to change it. The server starts with a warning in its log and listens only on `127.0.0.1`, so at first
only people on the same computer can use it. Do these things before you change that:

1. Change the password. In the dashboard, select your name and then "Change password".
   [DOCKER.md](DOCKER.md#change-the-password) shows the same with the API.
2. Set your own [master key](SERVER.md#master-key). The server refuses to listen on other addresses without one. It does
   not check the password.
3. Put a proxy with HTTPS in front. The server speaks only plain HTTP, so without a proxy, passwords and tokens cross
   the network unencrypted.
4. Name the proxy in `rest.trustedProxies`. Otherwise the audit log and the limit for sign-ins see the address of the
   proxy for everyone.
5. If the server runs in a network with internal services, list the model hosts in `security.allowedEndpointHosts`. See
   [Outgoing requests](#outgoing-requests).
6. Run it as a user of its own. On macOS and Linux, the server creates its settings file, SQLite database and content
   files so that only this user can read them. Folders and files that already exist keep their rights, and log files
   follow the umask, so 077 is still a good choice. The Docker image does both.

## Sign-in

The sign-in page shows the address and password of a new server only while they still work. For that, `GET /api/v1/auth/options`
answers yes or no to somebody who is not signed in, and nothing else.

People sign in with an address and a password. The server stores passwords as PBKDF2-SHA256 hashes with a salt and
`security.passwordIterations` rounds. A sign-in gives a token that is valid for `security.sessionHours`. When a password
changes, the other sessions of that user end.

Programs use a credential, which has an access key and a secret key. The secret key is shown once. A credential has its
own role, which cannot be higher than that of its owner, and it can have an expiry date. Give a dashboard or AI client
that only reads a credential with the role `viewer`.

Of session tokens, secret keys and enrollment tokens, the server stores only a SHA-256 hash.

After `security.loginMaxFailures` failed attempts, an account waits for `security.loginLockoutMinutes`. One address can
try `security.loginMaxPerMinute` times in a minute. The server counts in memory, so a restart clears the counts.
Attempts to enroll a runner have the same limit for one address and are counted on their own.

## Roles

Each user belongs to one tenant. A record of another tenant looks like one that does not exist.

| | Viewer | Tenant administrator | System administrator |
|---|---|---|---|
| Runs, scores, comparisons, analytics | read | read, start, change, delete | the same, in every tenant |
| Prompts, answers and tool output | only when the tenant allows it | read | read |
| Subjects, judges, profiles, suites, packs | read | read, change | the same, in every tenant |
| Stored API keys | none | see the name and last four characters, store, replace, delete | the same, in every tenant |
| Runners | read | enroll, revoke | the same, in every tenant |
| Users and credentials | none | of the own tenant | of every tenant |
| Audit log and request history | none | of the own tenant | of every tenant |
| Tenants, server settings, restart | none | none | yes |

A system administrator who creates a record while several tenants exist has to name one, with `?tenantId=` or in the form.
Records that belong to another record take its tenant, for example a judge that of its subject.

Nobody can give a role that is higher than their own, and the last active system administrator cannot be removed.

## API keys and other secrets

The server encrypts a stored API key with AES-256-GCM. The key for that comes from the master key, and the result is
bound to the tenant and the record, so a value that is copied to another row in the database does not decrypt. No API
returns a stored key. It shows the last four characters, and only for keys of 12 characters or more.

White space and line ends around a pasted key are left out, and the answer says so. Passwords are never changed.

Extra headers of a subject can take their value from a stored secret too (`headerSecrets`), and such a value is never
returned. A server or a runner sends it as it is stored, so a secret for `Authorization` starts with a word such as `Bearer`.
Readable headers (`headers`) are for values that everybody in the tenant may know. When the name or the value looks like a
key, `headerWarnings` names the header, the form shows a warning, and viewers see `[redacted]` in place of the value.
Waffle cannot recognize every key, so store keys as secrets.

**A tenant administrator can still get hold of a stored key** by sending it to an endpoint of their own: they choose the
address of a subject and the key that is sent there. `security.allowedEndpointHosts` limits the addresses. A key that
must not be on the server at all can stay on a [runner](#runners).

The settings file holds `security.masterKey` and `database.password` in plain text if you put them there. The server
makes the file readable by its owner only whenever it writes it. Environment variables keep both out of the file.

[SERVER.md](SERVER.md#master-key) explains how to replace the master key.

## Captured content

With the telemetry level `full`, the server keeps every prompt, answer and tool result of a run. Anyone with access to
them can read whatever your suites contain, including holdout cases.

- Viewers do not see content unless `allowViewerContent` is on for their tenant. They see that something was withheld.
- Reading a stored text or a report is written to the audit log as `contentRead`, and the download of an export as
  `exportDownloaded`. The short previews in lists, such as the evidence of a check, are not logged.
- `retention.contentDays` decides how long content stays. A pinned run keeps it.
- Waffle replaces the API keys it knows with `***` before it stores a text. It cannot recognize a password that is part
  of a prompt or that a tool prints.
- The results of a performance measurement hold no prompts and answers. The trace treats its requests like all others. An
  error text of the endpoint counts as content: viewers do not see it, and a run with content capture off does not store it.
- To store less, start a run with content capture off or with a lower telemetry level.

Content files and the database are not encrypted, except for the stored API keys. Use an encrypted disk if that matters.

## Outgoing requests

Tenant administrators choose the addresses that the server sends requests to. It accepts only `http` and `https`, and it
always refuses link-local addresses and the known metadata services of cloud providers, because those hand out
credentials of the computer. The rule holds for every address a name resolves to, for IPv6 forms of the same addresses,
and for each redirect. Redirects are followed at most five times. One that leads from `https` to `http` is refused, and
one that leads to another origin is followed without the headers that carry the key.

Private networks and the server's own computer **are allowed**, because local models run there. A tenant administrator
can therefore reach internal services through the server and may see part of their answers. To prevent that, list the
hosts you want:

```sh
export WAFFLE_SECURITY_ALLOWED_ENDPOINT_HOSTS='api.openai.com,*.models.example.com'
```

## Runners

A [runner](RUNNER.md) runs evaluations on another computer.

The computer with the runner decides what the server may ask for. At first, a runner accepts API endpoints and nothing
else. Harnesses, commands, task packs and local keys have to be allowed one by one on that computer. The server cannot
send a command line. Someone who can start runs on the server can, however, write the prompts for an allowed harness,
and the harness acts on them with the rights of the account that runs it. Use a separate account or a virtual machine
for such a runner.

The server gives a runner a credential that works only for the runner link. The token to enroll one works once and
expires after an hour, unless another time was chosen, up to a day. Enrolling needs no sign-in, so one address can try
`security.loginMaxPerMinute` times in a minute, whether the token is right or not. Then the server answers 429 with the
code `tooManyAttempts`. When you revoke a runner, its link closes within 30
seconds and its runs fail.

A runner reports the results of the runs it was given. The server cannot verify them, so whoever controls the computer
can report any score. A key that is stored on the server travels to the runner that does the run. To keep it from there,
or from the server, use a key that the runner looks up itself.

A runner keeps the finished trials of runs that did not complete for up to 30 days, so that they can continue. They hold
prompts and replies, are readable only by the user of the runner, and go away when the run completes or is deleted.

## The tool server of a trial

For a case with simulated tools, the program that runs a harness opens
[an MCP server](SUBJECTS.md#simulated-tools-for-harnesses): the `waffle` tool, the runner, or a program that uses the library. Each
trial has its own.

- It listens on 127.0.0.1 only, on a free port that the system picks, and closes with the trial, also after a failure or a cancel.
- Every request needs a random token of 256 bits. Each turn and each repeated attempt has a new one, and the server answers only while the
  harness runs. Requests with a foreign `Host` or `Origin` are refused, so a web page cannot use it.
- It can only work on the simulated files of that case in memory. It starts no program, reads no real file, and reaches nothing else
  in the process.
- A request may have 8 MB and take 30 seconds. A turn may make 1000 calls, and 64 connections may be open.
- The harness gets the token in an environment variable, never in an argument. Mux cannot send headers, so its token is in a
  file in the sandbox that only your account can read. Waffle removes the token from recorded output.

A program that runs under the same account can read the environment and files of the harness, and with them the token. It could
then change the result of that trial, and nothing more. The built-in tools of most harnesses are off in these cases, but the other cases
still give a harness the rights of the account.

## Commands of task packs

The server stores packs but never runs their commands. They run on runners, or on your computer with `waffle pack run`,
with the rights of the account and without its environment variables. They can read the files of that account and use
the network. A runner accepts a pack only by the hash of its content, so a pack that somebody changes on the server is
refused until it is allowed again. [PACKS.md](PACKS.md) shows how to look at the commands first.

The same holds for the forms of the dashboard and the tools of MCP that change packs. Trying a pack there reads it and starts nothing. File names
are refused when they leave the pack, also with `..`, a drive, a backslash, a colon or a name that Windows changes, and packs hold no links.

## Requests from web pages

The server uses no cookies. A web page cannot act for a signed-in user unless it has the token. `rest.corsOrigins` lists
the pages that may call the API, and the event socket and the MCP endpoint refuse other origins too. Do not set it to
`*` on a server that others can reach.

The dashboard shows text from models only as text. Characters that hide text or change its direction are shown as codes.

## Audit log and request history

The audit log records sign-ins and enrollments of runners (also failed and limited ones, without the token), denied requests, changes to users, credentials, secrets,
subjects and other records, the start and deletion of runs, changes to settings, and access to content. Each event has
the user, the address, the time, the request id and the name of the record, which stays readable after the record was deleted. A line about it is also in the server log, with the id and the email
address of the user, the tenant, the address, the record and the request id. When a sign-in fails for an account that does
not exist, the log leaves out what was typed, because it may be a password in the wrong field. The audit log keeps it.
Reasons and other details are only in the audit log. Characters that could start a new line or imitate another field are
replaced in every line. Refused requests that are no audit event are in the server log only at the level `debug`. Events are deleted after
`retention.auditDays`. Somebody with access to the database can change them, so send the log to another system if you
need proof.

The request history keeps the requests to the API with headers and up to `requestHistory.maxBodyBytes` of each body, for
tenant administrators. Fields and headers whose names point to a password, token or key are masked, and so is text that
looks like one. Other text stays readable, such as a system prompt in a profile. Set `requestHistory.enabled` to `false`
to turn the history off, or `requestHistory.maxBodyBytes` to 0 to keep no bodies.

## What is not protected

- The connection. The server has no HTTPS of its own.
- `/health`, `/ready`, `/metrics` and `/openapi.json`, which need no sign-in. The metrics hold counts, routes and
  versions, but no names or content.
- The default password. Nothing stops you from opening a server that still has it.
- Sign-in with a second factor or through a company account. Neither exists.
- Single runs within a tenant. Everyone in the tenant sees all of them. Use a tenant for each group that must not see
  the others.
- The files of the server against its own operating system user or an administrator of the computer.
- Models and people against each other: text from a model can contain instructions or links. Waffle shows it safely, but
  the reader decides what to do with it.
