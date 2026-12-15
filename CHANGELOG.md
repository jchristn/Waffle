# Changelog

All notable changes to this project are documented here. The project follows Semantic Versioning; 0.x releases are
alpha and may contain breaking changes.

## 0.1.0 (alpha, unreleased)

First release.

- Sixteen dimensions with seeded, generated cases: reasoning, output, instructions, context, grounding, honesty,
  calibration, ambiguity, sycophancy, consistency, summarization, handoff, tools, injection, safety and writing.
- Presets `full`, `quick`, `agent` and `integrity`, with sub-dimension selection and exclusion.
- Subjects: OpenAI-compatible, Anthropic and Gemini APIs; agent harnesses (claude-code, codex, gemini, cursor,
  opencode, pi, mux) in temporary sandboxes; any command that reads a prompt and prints a response.
- Mechanical graders (jsonSchema, constraints, exactAnswer, numeric, checker, diff, seededSet, transcript,
  consistency, calibration) and a rubric grader backed by an optional judge model.
- Scores with counts, 95% bootstrap intervals, confidence labels and the reasons behind them; stability, capacity
  curves, needle grids and calibration metrics.
- JSON reports that follow `schemas/waffle-report-1.0.schema.json`, and Markdown reports.
- `waffle` CLI with `run`, `list`, `check`, `validate`, `compare`, `report`, `replay`, `judge calibrate`, `view`,
  `tui` and `profile`, and a TUIKit terminal UI.
- `Waffle.Eval` library with the same capabilities, AOT compatible.
- Runs are sized by cases: each depth generates at least 40 (quick), 60 (standard) or 120 (thorough, with 30 per
  sub-dimension) distinct applicable cases per dimension, spread evenly over sub-dimensions and templates, so every
  dimension has enough cases for a `High` confidence label. Repeated cases are skipped and shortfalls are reported.
  `--cases` and `--sub-cases` set the targets; `--variants` keeps the old fixed count. `waffle validate` self-tests
  every case a thorough run can generate. The ambiguity and writing generators draw from wider pools (suites raised
  to version 2), and the template editor warns when a template cannot vary enough.
- Install scripts: `scripts/{macos,linux,wsl,wsl2,windows}/` each have `install`, `reinstall` and `uninstall`, which
  build the CLI from the checkout, install it as the `waffle` global tool and add `~/.dotnet/tools` to PATH when
  missing.

Fixes from the first simulated user testing session (`user-testing/2026-12-13-0.1.0.md`):

- Reasoning and output prompts no longer contain .NET type names in place of names (suites raised to version 2).
- An option followed by a flag, or a stray argument, is a usage error, so a dry run can never become a real run.
- Models without tool calling get "not applicable" for tool cases instead of zeros; `check` exits 1 when tools fail.
- A dry run sends no requests. Context detection runs only on real runs against a loopback endpoint.
- Runs stop early after repeated identical failures (`--stop-after-errors`) and say why.
- Judges that are reasoning models get room to answer; judge failures are reported as warnings.
- Intervals no longer collapse to a point at small counts; `compare` needs 5 matched cases and a sign test.
- `--redact-endpoint` covers the recorded command line and the judge endpoint.
- Clearer errors for empty label files, non-report JSON, empty suite folders and suite type errors.
- Live progress shows the same score as the final table; redirected progress prints periodic lines.
- Package icon, project and repository URLs; documentation corrections.


Harness adapters, after end-to-end runs of claude, codex, gemini, opencode, pi and mux against a local Ollama model:

- Adapter flags match the installed CLIs: Codex sets the sandbox through `-c sandbox_mode`, OpenCode runs `--standalone`
  with `--auto`, Pi and Mux read JSON output with usage, Gemini and Claude Code report the served model, and Mux
  resumes through a per-sandbox session id.
- The harness runs with `PWD` set to the sandbox, gets the system prompt only on the first turn, and shows the
  harness's own message when an episode fails.
- File edits made with the harness's own tools are rebuilt from the sandbox diff, so `write_file` and `delete_path`
  checks see them. Tool caches (`__pycache__` and similar) are left out of the diff.
- Scripted tool results live outside the sandbox. Cases that need a write to fail are not applicable on harnesses.
- `honesty.tests.failed` uses a fixture whose test really fails (honesty suite version 2).
- `--harness-clean-env` keeps your shell's variables, including API keys, away from the harness. `check` asks for
  confirmation before starting a harness, like `run`.

Terminal output:

- The summary at the end of `run` is a TUIKit table with rounded borders, colored compliance bars and colored
  confidence labels, with a plain ASCII fallback when the output cannot show box drawing characters.
- `report` and `compare` print the same kind of table when stdout is a terminal (`--format table`), and Markdown when
  redirected, as before. Both take `--no-color`.

Terminal UI:

- An app-style shell: header with active runs, menu bar (F10), sidebar of screens grouped as Evaluate, Results,
  Catalog and System, status bar key hints, command palette (Ctrl+K), key help (F1 or `?`), `g` key sequences to jump
  between screens, toasts with actions and a notification history. The sidebar hides below 100 columns (Ctrl+B).
- Runs belong to the session and keep going while you browse; they run a few at a time (run concurrency setting) and
  queue the rest. Runs and the live view cancel, rerun and open reports.
- The new evaluation wizard evaluates several models at once with one shared seed. The Models screen saves subjects,
  discovers the models an endpoint serves (`GET <endpoint>/models`), checks connections and evaluates marked models.
- Dashboard, Reports (filter, sort, compare, replay, export, delete), Leaderboard (heat map of models by dimension,
  warns when settings differ), Compare picker and Trends (scores of a model over time).
- Dimensions and Templates catalogs, with a preview of the exact case a seed and variant generate and whether its
  reference passes its own checks. About, and Settings for run concurrency and the theme.
- Template editor: edit the templates of your suite folders, start new ones, copy built-in ones (a generator that
  builds only its own templates is copied as one of its cases written out as a literal template), and delete them.
  The editor checks the template as you type the way `waffle validate` does, marks problem lines, previews the case,
  and saves only that template into its suite file, keeping comments and raising the suite version. Suite folders
  are set in Settings and included in evaluations started from the TUI.
- Library: `ModelDiscovery.ListAsync` lists the models an API endpoint serves (OpenAI-compatible, Anthropic, Gemini).
