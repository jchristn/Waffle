# CLAUDE.md

Notes for agents working in this repository.

## Build and test

```sh
dotnet build src/Waffle.sln                                   # must build with 0 warnings (TreatWarningsAsErrors)
dotnet run --project src/Test.Automated -f net10.0            # every suite, JIT (also run -f net8.0)
dotnet publish src/Test.Aot -c Release -r osx-arm64 -o out/aot && ./out/aot/Test.Aot   # library suites, native AOT
dotnet run --project src/Waffle.Cli -f net10.0 -- validate    # load and self-test the built-in suites
WAFFLE_UPDATE_BASELINE=1 dotnet run --project src/Test.Automated -f net10.0   # rewrite baselines/stub-models.json
WAFFLE_SCREENSHOTS="<outDir>;<a.json>;<b.json>" dotnet run --project src/Test.Automated -f net10.0   # TUI captures
python3 assets/screenshots/ansi2svg.py <outDir>/*.ansi                         # then copy the .svg files to assets/screenshots
./scripts/macos/reinstall.sh [net8.0|net10.0]                 # install this checkout as the global waffle tool
```

`scripts/{macos,linux,wsl,wsl2}/{install,reinstall,uninstall}.sh` are thin wrappers over `scripts/common/waffle-tool.sh`;
`scripts/windows/*.bat` call `waffle-tool.ps1`. `.gitattributes` keeps `.sh` files LF and `.bat`/`.ps1` CRLF. Check
the shell scripts with `shellcheck -x -P SCRIPTDIR scripts/*/*.sh`.

Test.Xunit3 runs the same descriptors under `dotnet test src/Test.Xunit3`; CI builds it but does not run it.

## Projects

| Project | Role |
|---|---|
| `src/Waffle` | The library (`Waffle.Eval` package). net8.0 and net10.0, AOT compatible, no console output. |
| `src/Waffle.Cli` | The `waffle` tool. Assembly name `Waffle.Cli` (a `waffle.dll` would collide with `Waffle.dll` on case-insensitive file systems); `ToolCommandName` is `waffle` and release binaries are renamed. TUI in `Tui/`. |
| `src/Test.Shared` | Touchstone suites for the library, stub model server, known-flaw models, CI gate. Runs under AOT. |
| `src/Test.Shared.Cli` | CLI and TUI suites. JIT only: an AOT executable cannot reference the CLI executable. |
| `src/Test.Automated`, `src/Test.Aot`, `src/Test.Xunit3` | Hosts. Test.Aot runs `WaffleSuites` (library); the others run `WaffleJitSuites` (everything). |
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

## Code style

Follows `~/Code/Agents/requirements/CODE_STYLE.md`, enforced in part by the `SourceGuards` suite:

- Usings inside the namespace, `System` first. No `var`, no tuples. Private fields `_PascalCase`.
- One class or enum per file. XML docs on every public member.
- `ConfigureAwait(false)` and a `CancellationToken` on every async method. Specific exceptions.
- No `Console` in `src/Waffle`. No em dash (U+2014) in any file.
- Do not change versions (`src/Directory.Build.props`) unless asked.
