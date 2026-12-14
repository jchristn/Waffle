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
