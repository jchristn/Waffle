# CLAUDE.md

Notes for agents working in this repository.

## Build and test

```sh
dotnet build src/Waffle.sln                                   # must build with 0 warnings (TreatWarningsAsErrors)
dotnet run --project src/Test.Automated -f net10.0            # every suite, JIT (also run -f net8.0)
scripts/test.sh [processes per framework]                     # both frameworks, split over processes
src/Test.Automated/bin/Debug/net10.0/Test.Automated --suite <id>   # one suite, after a build
dotnet publish src/Test.Aot -c Release -r osx-arm64 -o out/aot && ./out/aot/Test.Aot   # library suites, native AOT
dotnet run --project src/Waffle.Cli -f net10.0 -- validate    # load and self-test the built-in suites
WAFFLE_UPDATE_BASELINE=1 dotnet run --project src/Test.Automated -f net10.0   # rewrite baselines/stub-models.json
WAFFLE_SCREENSHOTS="<outDir>;<a.json>;<b.json>" dotnet run --project src/Test.Automated -f net10.0   # TUI captures
python3 assets/screenshots/ansi2svg.py <outDir>/*.ansi                         # then copy the .svg files to assets/screenshots
./scripts/macos/reinstall.sh [net8.0|net10.0]                 # install this checkout as the global waffle tool
```

`scripts/{macos,linux,wsl,wsl2}/{install,reinstall,uninstall}.sh` are thin wrappers over `scripts/common/waffle-tool.sh`;
`scripts/windows/*.bat` call `waffle-tool.ps1`. `.gitattributes` keeps `.sh` files LF and `.bat`/`.ps1` CRLF. Check
the shell scripts with `git ls-files -z '*.sh' | xargs -0 shellcheck -x -P SCRIPTDIR`, and the workflows with `actionlint`.

Suites that need PostgreSQL are skipped unless `WAFFLE_TEST_POSTGRES` holds a connection string or Docker runs. Give a server that the
tests may create databases on, for example `Host=127.0.0.1;Port=5432;Username=postgres;Password=...;Database=postgres`.
With `WAFFLE_TEST_REQUIRE_POSTGRES=1`, a run fails instead of skipping them; CI sets it. A run in which no test ran fails too.

These checks are not part of the suites. CI runs them too:

| Command | Checks |
|---|---|
| `scripts/test-consumer.sh` | The packed library from a program outside the solution, its API against 0.1.0, and every C# sample in the documents |
| `scripts/test-packages.sh [folder]` | The contents of both NuGet packages, and the packed tool from outside the repository. Leaves the global tool alone |
| `scripts/test-installers.sh <folder>` | The installers of a release (`scripts/release`) with the files of `scripts/package-native.sh`, against a new server |
| `scripts/test-docker-scripts.sh` | The build scripts and those in `docker/` against a stand-in for Docker, and the PowerShell one when `pwsh` is installed |
| `scripts/test-postman.sh [--no-model]` | The Postman collection with Newman against a new server |
| `scripts/validate-packs.sh --docker` | The shipped task packs, in containers |
| `npm run check`, `npm run contract:check`, `npm run build`, `npm run test:e2e`, `npm run test:real` in `dashboard/` | Types, lint, translations, unit tests, contract, bundle, browser tests with the mock server, and with the real one after a build of the solution |
| `npm run test:real` in `dashboard/`, after `dotnet build src/Waffle.sln` | The built dashboard with the real server, a runner and an example model |

Files that are written from code. Change the code, run the command, and commit both:

| File | Command |
|---|---|
| `REST_API.md`, `MCP_API.md`, `Waffle.postman_collection.json` | `WAFFLE_UPDATE_API_DOCS=1 dotnet run --project src/Test.Automated -f net10.0 -- --suite ServerDocumentsSqlite` |
| Settings table in `docs/SERVER.md`, `serverSetting` texts in `dashboard/src/i18n/locales/en.json`, `dashboard/mock/settings.json` | `WAFFLE_UPDATE_SETTINGS_DOC=1 dotnet run --project src/Test.Automated -f net10.0 -- --suite ServerSettingsDocument` |
| List of tests in `README.md` | `WAFFLE_UPDATE_TEST_LIST=1 dotnet run --project src/Test.Automated -f net10.0 -- --suite Documents` |
| Field tables in `docs/TELEMETRY.md` | `WAFFLE_UPDATE_TELEMETRY=1 dotnet run --project src/Test.Automated -f net10.0 -- --suite Telemetry-Catalog` |
| `dashboard/src/api/types.ts`, `records.ts`, `dashboard/mock/contract.json` | `npm run contract` in `dashboard/` |

The `Documents` suite compares links, files, `waffle` commands and options in all documents with the repository. A new option needs a sentence in
a document.

Test.Nunit runs the same descriptors, those of the server included, under `dotnet test src/Test.Nunit`, and Test.Xunit3 those of the library and
the tool under `dotnet test src/Test.Xunit3`. CI builds both but does not run them.

## Projects

| Project | Role |
|---|---|
| `src/Waffle` | The library (`Waffle.Eval` package). net8.0 and net10.0, AOT compatible, no console output. |
| `src/Waffle.Cli` | The `waffle` tool. Assembly name `Waffle.Cli` (a `waffle.dll` would collide with `Waffle.dll` on case-insensitive file systems); `ToolCommandName` is `waffle` and release binaries are renamed. TUI in `Tui/`. |
| `src/Waffle.Runner` | `waffle runner`: the protocol, policy, spool and execution of runs for a server. Referenced by the tool and the server. |
| `src/Waffle.Server.Core` | Models, SQLite and PostgreSQL databases, services, run scheduler, settings. net10.0. |
| `src/Waffle.Server` | The server: routes, event and runner sockets, MCP endpoint. net10.0. |
| `dashboard` | The web interface, React and TypeScript. `docs/DASHBOARD.md` describes its folders. |
| `docker` | The Compose stack with monitoring. `assets/grafana` has its dashboards. |
| `packs`, `run-profiles`, `schemas`, `suites` | Data shipped with Waffle. |
| `src/Test.Shared` | Touchstone suites for the library, stub model server, known-flaw models, CI gate. Runs under AOT. |
| `src/Test.Shared.Cli` | CLI and TUI suites. JIT only: an AOT executable cannot reference the CLI executable. |
| `src/Test.Shared.Server` | Server suites, on SQLite and PostgreSQL. net10.0. |
| `src/Test.Consumer` | A host application that uses the packed library. Not in the solution. |
| `src/Test.Automated`, `src/Test.Aot`, `src/Test.Nunit`, `src/Test.Xunit3` | Hosts. Test.Aot runs `WaffleSuites` (library); the others run `WaffleJitSuites` (library and tool). Test.Automated on net10.0 and Test.Nunit also run `ServerSuites`. |
| `src/Test.FakeHarness` | A console app that plays an agent harness for harness adapter tests. |

## Architecture

- `WaffleEvaluator` is the entry point: load suites (embedded `suites/**/*.json` plus `--suite-dir` folders), select
  templates, generate cases with a seeded generator per template, check applicability, run trials concurrently through
  `RequestGateway` (retries, budget, usage), grade with registered graders, score with `ReportScorer`.
- Determinism: `SeededRandom.From(seed, suiteId, templateId, variant)` per case. Never use `GetHashCode`, `Random` or
  wall-clock time in generation or grading.
- Every template carries a reference response (`TurnScript.Reference`). `waffle validate` plays the references through
  the graders; the Perfect stub model is the same oracle. A template whose reference fails its own checks is a bug.
- Known-flaw models (`Test.Shared/KnownFlaw`) play `flaw.<Model>` hints that generators attach to trap cases. A flawed
  model must fail its target dimension and pass the others; `baselines/stub-models.json` pins every model's scores.
- Graders are mechanical wherever possible. `rubric` is the only judged grader and is used only by
  `summarization.faithful`, `handoff.write` and `writing.clarity`.
- Suite ids in Touchstone may contain only letters, digits, `_` and `-`.

## Codes, contract and translations

- `docs/contracts/rest-contracts.md` is the contract of the server. A test compares it with the routes, roles, types and fields in the code.
- A sentence that a report, a run event or an error shows to people needs a code and parameters. Codes of reports are in `ReportMessageCodes`,
  codes of runs in `RunMessageCodes`, and both, with every other closed list, in `CodeLists`. Add a new code to the contract, and a report code to
  `docs/REPORT_FORMAT.md` too.
- Each code needs the text `message.<code>` in all 12 languages of the dashboard, and each new field `field.<name>` and `fieldHelp.<name>`. `docs/I18N.md` explains
  the steps with `npm run i18n:merge`. Never change a translation file without them, because they also store the hash of the English text.
- `ServerGuards` and `NullSweep` call every public method of the server and the tool with null. Start a new method with its guard clauses.

## Code style

Follows `~/Code/Agents/requirements/CODE_STYLE.md`, enforced in part by the `SourceGuards` suite:

- Usings inside the namespace, `System` first. No `var`, no tuples. Private fields `_PascalCase`.
- One class or enum per file. XML docs on every public member.
- `ConfigureAwait(false)` and a `CancellationToken` on every async method. Specific exceptions.
- No `Console` in `src/Waffle`. No em dash (U+2014) in any file.
- Do not change versions (`src/Directory.Build.props`) unless asked.
