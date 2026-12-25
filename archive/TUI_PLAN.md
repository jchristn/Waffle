# Waffle TUI plan

A full terminal application for evaluating models, in the style of the Armada and Mux TUIs, built on TUIKit 1.14.
It replaces the small screen-stack TUI of 0.1.0 while keeping its detail screens (Report, Dimension, Case, Compare).

The TUI adds no evaluation behavior of its own: every number comes from the `Waffle.Eval` library, as in the CLI.

Status: implemented. [docs/TUI.md](../docs/TUI.md) describes the TUI as built. Not built from this plan: a default
endpoint setting and sidebar settings in Settings.

## Goals

- Everything a person does when evaluating models, without leaving the terminal: register models, check them,
  evaluate one or several, watch runs, read and compare results, see how models rank and how a model changes over
  time, and understand what a test case actually asks.
- Runs keep going while you browse. Several runs can be queued; each can be watched, canceled or reopened.
- Discoverable: menu bar (F10), command palette (Ctrl+K), key help (? or F1), key hints in the status bar.
- Works at 80 by 24 (the sidebar collapses), with mouse support, ASCII fallback and the three TUIKit themes.

## Shell

```
 Waffle 0.1.0   results ./results   ● 2 running  1 queued                                   [bell 0]
 File  Evaluate  Results  Catalog  View  Help                                               F10 Menu
╭──────────────────────╮╭──────────────────────────────────────────────────────────────────────────╮
│ Dashboard            ││ <screen>                                                                 │
│ EVALUATE             ││                                                                          │
│   New evaluation  n  ││                                                                          │
│   Runs           2 ● ││                                                                          │
│   Models             ││                                                                          │
│ RESULTS              ││                                                                          │
│   Reports            ││                                                                          │
│   Leaderboard        ││                                                                          │
│   Compare            ││                                                                          │
│   Trends             ││                                                                          │
│ CATALOG              ││                                                                          │
│   Dimensions         ││                                                                          │
│   Templates          ││                                                                          │
│ SYSTEM               ││                                                                          │
│   Settings           ││                                                                          │
│   About              ││                                                                          │
╰──────────────────────╯╰──────────────────────────────────────────────────────────────────────────╯
 Enter Open  Tab Next pane  n New evaluation  Ctrl+K Palette  ? Help  F10 Menu
```

- Regions: header (1 row), menu bar (1 row), sidebar (24 columns, hidden below 100 columns or with Ctrl+B), body,
  status bar (1 row).
- Navigation: sidebar entries are top-level routes. Opening a detail (a report, a dimension, a case) pushes onto the
  route's own stack; Esc pops; choosing a sidebar entry resets to that route's root.
- Commands: one `CommandRegistry` feeds the menu bar, the palette, the key help and the chords. Screens add their own
  commands while shown.
- Notifications: toasts when a run finishes, fails or is canceled, with an Open action; Ctrl+N opens the history.
- Tab and Shift+Tab move between sidebar and body; inside the body, between the screen's frames.

## Services (in `TuiContext`)

| Service | Role |
|---|---|
| `RunManager` | Queue of evaluation runs. Runs `RunConcurrency` at a time (default 1, a setting). Each `RunHandle` has its draft, state (Queued, Running, Completed, Failed, Canceled), live `EvaluationProgress`, failed-check timeline, report and paths. Raises `Changed`. Cancel, remove, rerun. Writes reports to the results folder like `--results-dir`. |
| `ReportIndex` | Cached summaries of every report in the results folder (model, served model, label, date, seed, depth, selection, overall, per-dimension scores and labels, complete). Refreshes on demand and when a run finishes. Loads full reports lazily. |
| `ModelCatalog` | Saved subjects (profiles) plus models discovered at known endpoints. Discovery uses `ModelDiscovery` in the library: `GET <endpoint>/models` (OpenAI-compatible list), which is free on every provider. |

## Screens

| Route | Screen | Content |
|---|---|---|
| dashboard | Dashboard | Empty state with the banner and "Get started" when there are no reports. Otherwise: KPI strip (reports, models, runs active, last run), leaderboard top 5, recent reports, weakest dimensions across the latest reports (bar chart), quick action buttons. |
| new | New evaluation | The wizard, extended: pick one or several models (saved, discovered or typed). One run per model with the same seed and selection, so they compare. Review shows the plan per model. Start queues the runs and opens Runs. |
| runs | Runs | All runs of this session: state, model, progress bar, trials, errors, score so far, elapsed. Enter opens the live view; actions cancel, open report, rerun, remove. |
| runs/<id> | Live run | The current live screen, attached to a `RunHandle` (leaving it does not stop the run). |
| models | Models | Saved subjects and discovered models: name, access, endpoint, model, last overall, last evaluated, connection status. Actions: add and edit (form modal), delete, check connection (latency, served model, tools, context), discover models at an endpoint, evaluate selected. |
| reports | Reports | Every report: date, model, label, depth, seed, overall, complete, weakest dimension. Filter box, sort, multi-select. Actions: open, compare two, replay (re-grade), export Markdown, delete. |
| leaderboard | Leaderboard | Latest report per model (option: only reports with the same seed and selection, so they compare). Heat map of models by dimensions with the overall column; sort by any dimension; Enter opens that report's dimension. Warns when the reports' settings differ. |
| compare | Compare | Pick a baseline and a candidate (pickers over the report index), then the existing compare screen. |
| trends | Trends | Pick a model: overall and per-dimension scores over its reports (line chart) and a table of the reports. |
| dimensions | Dimensions | The 16 dimensions: description, sub-dimensions, template count, what access they need. Enter opens their templates. |
| templates | Templates | Tree of dimension, then template. Detail: description, kind, grader, parameters, and a case preview for a chosen seed and variant: the prompt, the tools and files, the checks, and the reference response. |
| settings | Settings | Results folder, default depth, theme, run concurrency, default endpoint, sidebar. |
| about | About | Banner, version, license, links, key summary. |

Detail screens that stay: Report, Dimension, Case, Compare.

## Conventions

- Code style as in CLAUDE.md. Screens implement `ITuiScreen`; heavy work runs off the UI thread and posts back with
  `shell.Post`. No `Console` calls.
- Every screen is testable headlessly with `TuiTestHost`: render at 120 by 40 and 80 by 24, check key handling, focus
  is clean, no exceptions. Screens read data through the services, which tests can fill with sample reports.
- Text: sentence case, no em dashes, numbers with two decimals, intervals as `[0.64, 0.79]` as today.

## Files

| Area | Files |
|---|---|
| Shell | `Tui/Shell/*` (ShellView, HeaderBar, SidebarView, routes, commands), `WaffleTuiShell.cs`, `WaffleTuiApp.cs` |
| Services | `Tui/Services/*` (RunManager, RunHandle, ReportIndex, ModelCatalog), `src/Waffle/Subjects/ModelDiscovery.cs` |
| Screens | `Tui/Screens/*` |
| Tests | `Test.Shared.Cli/Tui/*` |
| Docs | `docs/TUI.md`, README screenshots |
