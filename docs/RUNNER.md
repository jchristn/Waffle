# Runner

`waffle runner` connects a computer to a Waffle server, so that the server can run evaluations there. Use one when:

- the model is on a network that the server cannot reach, or only on that computer;
- you evaluate an agent harness or a local command, which the server does not run itself;
- an API key must stay on that computer;
- you want latency measured from a particular place.

The runner opens the connection to the server, so it works behind NAT and needs no open port. The owner of the computer
decides what the server may ask for. The messages are described in [RUNNER_PROTOCOL.md](RUNNER_PROTOCOL.md).

## Quick start

1. On the server, add a runner on the Runners page. It shows the command for the next step, with the one-time token.
2. On the computer, run it. It installs the `waffle` tool for the current user, enrolls the runner, and starts it now and at
   each login. On macOS, Linux and WSL:

   ```sh
   curl -fsSL https://github.com/jchristn/Waffle/releases/download/v0.2.0/install-runner.sh | sh -s -- --server https://waffle.example.com --token <one-time token>
   ```

   On Windows, in PowerShell:

   ```powershell
   & ([scriptblock]::Create((irm https://github.com/jchristn/Waffle/releases/download/v0.2.0/install-runner.ps1))) -Server https://waffle.example.com -Token <one-time token>
   ```

3. Allow what the server may use. API endpoints are allowed from the start, everything else is not:

   ```sh
   waffle runner allow harness claude-code
   ```

Where the tool is installed already, use `waffle runner enroll --server <url> --token <token>`, and then `waffle runner run` or
`waffle runner install-service`.

## Installers

Every release has these files. They need no .NET, no clone and no administrator rights, and they check each download against
`SHA256SUMS`.

| File | What it does |
|---|---|
| `install.sh`, `install.ps1` | Installs the tool. |
| `install-runner.sh`, `install-runner.ps1` | Installs the tool, enrolls a runner and installs its service. |
| `uninstall.sh`, `uninstall.ps1` | Removes the service, the program and its place in `PATH`. |

| | macOS, Linux and WSL | Windows |
|---|---|---|
| Program | `~/.local/share/waffle/app` | `%LOCALAPPDATA%\Programs\Waffle\app` |
| Command | a link in `~/.local/bin` | the folder of the program is added to `PATH` |

- To update, run the installer of the newer release. An enrolled runner needs no token again. On macOS and Linux the service is
  restarted; on Windows, remove it first with `waffle runner uninstall-service`, because Windows does not replace a running program.
- Options for `sh` follow `-s --`, for example `| sh -s -- --no-service`. `--help` or `-Help` lists them.
- `WAFFLE_RUNNER_TOKEN` can hold the token, which keeps it out of the shell history.
- The removal keeps the enrollment, unsent results, profiles and journals. `--delete-settings` or `-DeleteSettings` deletes
  them too.
- The programs are not signed with a certificate. A program that a browser downloaded can therefore be stopped by macOS or
  Windows; the installers are not affected on macOS.
- Linux needs glibc. On Alpine and other systems with musl, install from the source code.

## Commands

| Command | What it does |
|---|---|
| `runner enroll --server <url> --token <token>` | Exchanges the one-time token for a credential of this runner. |
| `runner run [--labels a,b] [--max-runs n] [--log-file <file>]` | Connects and works until stopped with Ctrl+C or SIGTERM. |
| `runner status [--json]` | Shows the enrollment, link, runs and policy. It reads local files and does not contact the server. Exit code 1 when not enrolled. |
| `runner allow harness\|command\|pack\|key\|endpoint <name>` | Allows something. |
| `runner deny harness\|command\|pack\|key\|endpoint <name>` | Takes it back. |
| `runner install-service [--dry-run]` | Starts the runner in the background, now and at each login. |
| `runner uninstall-service [--dry-run]` | Stops and removes the service. |

Options of `enroll`:

- `--token` can be left out when `WAFFLE_RUNNER_TOKEN` is set, which keeps the token out of the shell history.
- `--name` is a name for this runner, the computer name by default. It counts only when the server has none: the name that was
  given with the token on the server wins, and `enroll` says so when both were given and differ.
- `--labels gpu,office` helps the server to choose a runner.
- One address can try 60 times in a minute (server setting `security.loginMaxPerMinute`). After that the server answers
  `tooManyAttempts`; wait a minute and try again. Behind a proxy, set `rest.trustedProxies` on the server, or all computers
  behind it count as one.
- `--replace` enrolls a computer again. Unfinished runs of the earlier enrollment stay on disk but are not delivered.
- `--allow-insecure` permits `http` to another computer. The credential and all results then travel unprotected.
  Without it, `http` works for `localhost` only.

Every command accepts `--runner-dir <dir>` to use another folder, for example to run two runners on one computer.

## What the server may do

Changes apply to the next offer, without a restart. A connected runner tells the server about them within 15 seconds.
Runs that already started are not stopped. When the server asks for something that is not allowed, the refusal shows
the command that would allow it: in the log of the runner, in the error `noExecutor` of the server and on the page of a new
run. A name with characters that a shell could read as something else is shown as `<name>`.

### Endpoints

Every API endpoint is allowed at first. To allow only some hosts:

```sh
waffle runner deny endpoint '*'
waffle runner allow endpoint api.openai.com
waffle runner allow endpoint 192.168.1.20:8000
waffle runner allow endpoint '*.example.com'
```

With `*`, the server can send requests to any host that this computer can reach, including your local network. Restrict
the list if you do not trust everyone who can start runs on the server. Link-local addresses such as
`169.254.169.254`, where cloud providers keep credentials, are never contacted, whatever name leads to them. For the same
reason the runner follows no redirects and does not use the proxy settings of your system. A reply of an endpoint may have
at most 64 MB, also after decompression; a request with a longer reply fails.

### Keys

A subject on the server can name a key as `env:OPENAI_API_KEY`. The runner looks it up on this computer, and the value
is never sent to the Waffle server. You allow each key for the hosts that may receive it:

```sh
waffle runner allow key OPENAI_API_KEY --host api.openai.com
```

Without the host rule, the server could send your key to any address. The runner sends a key over plain `http` to another
computer only when the rule names the port too, as in `--host 192.168.1.20:8000`. Keys come from the environment of the runner, or
from `keys.env` in the runner folder with one `NAME=value` per line. The file must be readable by you only
(`chmod 600`). A service does not see the variables of your shell, so use `keys.env` there.

A key that is stored on the server arrives with the offer, and so do extra headers that take their value from a secret. The runner keeps them in memory and never writes them to disk. If
the runner restarts during such a run, the run waits until the server sends the offer again.

### Harnesses

```sh
waffle runner allow harness claude-code
waffle runner allow harness codex --harness-path /opt/codex --harness-clean-env --harness-env OPENAI_API_KEY=CODEX_KEY
```

Someone who can start runs on the server can also write the tasks of the harness. Allowing one therefore lets them do on
this computer what the harness can do. Allow it only when you trust them, or limit the harness with its own options.

The options are those of `waffle run`. The server chooses the harness by name and the model. It cannot set the program,
its arguments or its environment. A harness runs with your account in a temporary folder, but nothing stops it from
reading other files you can read. Use a separate account or a virtual machine if that matters.

### Commands

```sh
waffle runner allow command my-model --command ./generate.sh --command-arg=--quiet
```

The server sees the name `my-model` and can use it as a subject. The protocol has no field for a command line.

### Task packs

```sh
waffle runner allow pack ./packs/python
```

The command shows every command the pack can run. A pack is allowed by the hash of its content, the same that
`waffle pack` shows, and after any change it must be allowed again. The runner reads the pack once, checks it and works
with that copy, so a change during a run has no effect.

A run of a server can have cases and packs, or only packs with `"steps": ["packs"]`. Harnesses and commands can work on packs, API endpoints cannot. A command runs in the folder of the task and gets the
task as its prompt. Each trial has a new folder in the runner folder. The commands of the pack run with your account
but without your environment variables. They can still read your files, so allow only packs you trust.

### Limits

Limits are in `runner.json` in the runner folder. The server can ask for less but not for more.

| Setting | Default | Range | Meaning |
|---|---|---|---|
| `maxRuns` | 1 | 1 to 64 | Runs at a time. |
| `maxConcurrency` | 4 | 1 to 64 | Trials at a time in one run. |
| `maxRequests` | 16 | 1 to 1024 | Requests at a time over all runs. |
| `maxRunMinutes` | 1440 | 1 to 10080 | Longest run. A longer one ends as incomplete with what it has. |
| `maxAttempts` | 10 | 1 to 1000 | How often a run is started again after the runner stopped. |
| `maxTelemetryLevel` | `full` | `summary`, `standard`, `full` | Most detail that is sent. `summary` sends the results only. |
| `maxSpoolBytes` | 2 GiB | 16 MiB to 1 TiB | Disk space for unsent results. |
| `labels` | none | 64 labels | Labels shown to the server. |

A run profile from the server cannot go around the limits: they hold for each step, dimension, template, pack and task.

A runner also [measures the performance](PERFORMANCE.md#on-a-server-or-a-runner) of a model, after the cases or as the only
step of a run. It never sends more than `maxConcurrency` requests at a time, so higher levels are not measured. A harness is
not measured. An older runner cannot do this, and the server then says that it cannot measure performance.

A misspelled setting makes the file invalid. The runner then allows nothing until it is repaired, and says so in its log.

## Watch a run

The server shows a run on a runner while it is running, as it does for its own runs: phases, trials, requests, retries,
tool calls and commands. The runner sends them about once a second. A few things are different:

- Times are placed on the server's clock, also when the clock of the runner is wrong.
- When the link is away, nothing new appears until it is back. Then the rest arrives.
- When the runner has to start a run over, what the abandoned attempt showed goes away.
- Scores, and the results of tasks under Tasks, come with the report at the end. The trials of tasks are listed with
  the other trials, during the run and after it, and each task links to its trial.

## When something goes wrong

| Event | What happens |
|---|---|
| The server or network is away | The run goes on. Results are kept on disk and sent when the server is back. The runner tries again every 3 seconds. |
| The runner stops or crashes | Unfinished runs continue at the next start. Finished trials are not repeated; the ones that were active are. Programs and folders that were left behind are removed. |
| The journal of a run is damaged | The run starts over, which repeats its requests and their cost. The log and the server say so. |
| The server refuses the credential | The runner waits 10 seconds, then longer each time, up to 5 minutes. Runs go on. |
| A run is cancelled, fails or reaches a limit | The runner keeps its finished trials for 30 days, for at most 50 runs. Resume goes on from them, also after a restart of the runner. If they are gone, the server says before Resume that the run starts over, and what it used stays counted |
| An administrator revokes the runner | Its runs fail and cannot be continued. The runner deletes its credential and ends with exit code 1. Enroll again to use it. |
| The disk space for unsent results runs low | Prompts and replies are dropped first, then other details. The report comes last. The server shows that the details are incomplete. |
| The clocks differ by more than 5 minutes | The log says so. Nothing depends on it, but times will not line up. |

`waffle runner status` shows the last problem.

## Files

The runner folder is `runner` in the configuration folder (`~/.config/waffle/runner`, or `WAFFLE_CONFIG_DIR`). On
macOS and Linux, only its owner can read it.

| File | Content |
|---|---|
| `credential.json` | The credential of this runner. Treat it like a password. |
| `runner.json` | The policy and limits. |
| `keys.env` | Optional keys. You create it. |
| `runs/` | Accepted runs, their journals and results that the server has not confirmed. `waffle journal delete` does not touch them. |
| `validate/` | Folders of a pack validation. |
| `finished.json` | Leases that ended, so that none is run twice. |
| `status.json` | The last status, for `waffle runner status`. |
| `processes.json` | Programs that runs started, so that they can be stopped after a crash. |
| `runner.lock` | Held while a runner uses the folder. |
| `runner.log` | Log of the service on macOS and Windows. |

Known key values are replaced with `***` in messages, results and logs.

## Service

`install-service` needs no administrator rights and installs for the current user only.

| System | What is installed | Log |
|---|---|---|
| macOS | launchd agent `~/Library/LaunchAgents/eval.waffle.runner.plist` | `runner.log` in the runner folder |
| Linux | systemd user unit `~/.config/systemd/user/waffle-runner.service` | `journalctl --user -u waffle-runner` |
| Windows | scheduled task `WaffleRunner` at logon | `runner.log` in the runner folder |

- The service runs only while there is a credential. After a runner was revoked it stays stopped. When you enroll again, launchd
  starts it by itself; on Linux and Windows run `waffle runner install-service` again. Services that were installed by an earlier
  version need this once for the new rule.
- The service starts at login. On Linux, `loginctl enable-linger` keeps it running while nobody is logged in.
- On Windows, the task runs in a console window, because running without one needs administrator rights.
- `PATH` and `DOTNET_ROOT` are copied into the service file on macOS and Linux, so that harnesses are found. Nothing else
  of your environment is copied. Install the service again after you change `PATH`.
- systemd refuses a program with a quote or a backslash in its path. The unit then starts it through `/bin/sh` with `exec`.
- `--dry-run` shows the file without installing it.
- `uninstall-service` keeps the enrollment, the policy and unsent results.
