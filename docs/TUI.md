# Waffle terminal UI

`waffle tui`, or `waffle` with no arguments in an interactive terminal, opens a full-screen application for
evaluating models: register them, run evaluations, watch the runs, read and compare the reports, and look inside
the test cases. It is a front end and nothing more. Every score it shows comes from the same `Waffle.Eval` library
calls the command line makes, so a report produced in the TUI is identical to one produced by `waffle run`.

Install the `waffle` command with the script for your platform (`./scripts/macos/install.sh` and so on; see
[Install](../README.md#install-from-source-with-the-scripts)), then run `waffle` from any folder.

When standard input or output is redirected, or the terminal is smaller than 80 by 24, Waffle prints a short message
and falls back to the command line. `waffle view <file.json>` opens one report directly (and prints it as Markdown
when the terminal is not interactive). `--results-dir <dir>` on either command chooses the results folder the
session reads and writes.

## The shell

The screen has five parts. A header row shows the version, where you are (a breadcrumb such as
`Reports › gemma3:4b › reasoning`), how many runs are active and the results folder. Below it sits the menu bar. The
sidebar on the left lists the routes, the body on the right shows the current screen, and the status bar at the
bottom shows the keys that work right now.

```
 Waffle v0.2.0  ›  Templates                                       2 running, 1 queued   results ./results
  File  Evaluate  Results  Catalog  View  Help                                                    F10 Menu
┌─────── Waffle ───────┐┌──────────── Filter ────────────┐┌──────────────── Case preview ────────────────┐
│ Dashboard            ││type to filter templates        ││> Seed    1234                                │
│                      │├────────── Templates ───────────┤│  Variant 0                                   │
│ EVALUATE             ││▾ All dimensions (300 templates)││  [ Generate ] [ Reset ]                      │
│   New evaluation     ││  ▾ reasoning (6)               │├──────────────────────────────────────────────┤
│   Runs             2 ││      reasoning.arithmetic.mul  ││Reference passes its checks                   │
│   Models             ││      reasoning.constraints.sc  │├────────────────── Details ───────────────────┤
│ ...                  ││  ▸ output (8)                  ││ Info   Prompt   Tools   Checks   Reference   │
└──────────────────────┘└────────────────────────────────┘└──────────────────────────────────────────────┘
 Enter Open   Up/Down Move   Ctrl+K Palette   F1 Help   F10 Menu
```

Each sidebar entry is a route with its own stack of screens. Opening a detail (a report, one of its dimensions, a
case) pushes a screen onto the current route's stack, and Esc pops it. Choosing a route in the sidebar always starts
that route fresh at its root. At a route's root, Esc moves focus to the sidebar, so pressing Esc a few times always
gets you somewhere you can navigate from.

Tab and Shift+Tab move between the sidebar and the body, and inside the body between the screen's framed panes. The
pane with focus has a heavy frame.

### Routes

| Section | Route | Keys | What it is for |
|---|---|---|---|
| | Dashboard | `g d` | Where the TUI opens |
| Evaluate | New evaluation | `g n`, Ctrl+N | The wizard that starts runs |
| Evaluate | Runs | `g u` | Every run of this session; the sidebar shows how many are active |
| Evaluate | Models | `g m` | Saved and discovered models |
| Results | Reports | `g r` | Every report in the results folder |
| Results | Leaderboard | `g l` | Models ranked by dimension |
| Results | Compare | `g c` | Two reports side by side |
| Results | Trends | `g t` | One model over time |
| Catalog | Dimensions | `g i` | The 22 behavioral dimensions |
| Catalog | Templates | `g p` | Templates and a preview of the cases they generate |
| System | Settings | `g s` | Preferences |
| System | About | | Version, folders and a key summary |

The `g` keys are two-key sequences: press `g`, release, then the letter.

### Menus, palette and help

One list of commands feeds three places, so whatever you find in one you can find in the others. F10 opens the menu
bar (File, Evaluate, Results, Catalog, View, Help); arrows move through it and Enter runs a command. Ctrl+K opens
the command palette, which filters every command and route as you type. F1 or `?` opens the key help: global keys,
the `g` routes, every command that has a key, and a section for the current screen's own keys.

| Menu | Commands |
|---|---|
| File | New evaluation (Ctrl+N), Open report file (Ctrl+O), Reload reports (F5), Quit (Ctrl+Q; see [Quitting](#quitting)) |
| Evaluate | New evaluation, Runs, Models, Cancel all runs, Clear finished runs |
| Results | Reports, Leaderboard, Compare two reports, Trends |
| Catalog | Dimensions, Templates and case preview |
| View | Show or hide the sidebar (Ctrl+B), Go to the sidebar, Notification history, Dark, Light and High contrast themes |
| Help | Keys (F1), Command palette (Ctrl+K), About Waffle |

Commands that cannot run at the moment, such as Cancel all runs with nothing running, are shown disabled.

## Screens

### Dashboard

With no reports yet, the dashboard shows the banner and a way to get started. Once reports exist, it shows a row of
figures (reports, models, active runs, last run), the top of the leaderboard, recent reports, the weakest dimensions
across the latest reports and buttons for the common actions.

A JSON file in the results folder that is no report, or is damaged, is not in any list. The dashboard and Reports say how many
such files there are and name the first.

### New evaluation

A wizard: Subject, Connection (an optional single tiny request that reports latency, the served model and tool
support), Dimensions (a checkbox tree with presets), Depth and limits (quick, standard or thorough: at least 40, 60 or 120
cases per dimension, see [SCORING.md](SCORING.md#case-targets)), Judge (optional), Sandbox (harness subjects
only, naming the sandbox folder and asking you to confirm) and Review, which shows the dry-run estimate. Alt+Right and
Alt+Left (or Alt+F and Alt+B) move between steps.

You can pick several models: saved ones, ones discovered at an endpoint, or a name you type. Waffle plans one run per
model with the same seed and the same selection, which is what makes their reports comparable; Review shows the plan
for each. Start queues the runs and opens Runs. In the Judge step, "List models" shows the models of the judge's endpoint
and fills in the one you choose.

Depth and limits also takes a cost cap in USD. It needs the price of a million input tokens, of a million output tokens or
both, and the step does not go on without one. The prices also give the cost in the report. The cap counts the judge too, at
the prices in the Judge step. "Leave the judge out of the cost cap and other limits" there counts only the tested model.

The last field of Depth and limits takes a run profile, by name or file (see [Run profiles](RUN_PROFILES.md)). With
one, the profile decides the depth and the concurrency, and its selection applies unless you change the dimensions.

### Runs, and runs that keep going

Runs belong to the session, not to a screen. Leaving the live view, opening a report or browsing templates does not
stop anything; the header keeps counting running and queued runs, and the Runs entry in the sidebar carries a badge.
Runs execute a few at a time (the run concurrency setting, 1 by default), and the rest wait in the queue.

The Runs screen lists every run with its state (queued, running, completed, failed, canceled), model, progress,
trials, errors, score so far and elapsed time. Enter opens the live view of a run: a progress bar per dimension,
compliance so far, failed checks as they happen, tokens and cost. Leaving the live view with Esc does not stop the run.
On the list, `x` cancels a run (after a confirmation if it is running), `o` opens its report, `r` reruns it with the
same seed, Delete removes a finished run from the list and `n` starts a new evaluation. In the live view, `x` cancels
and, once the run has finished, Enter opens its report. A canceled run still writes its partial report. When a run ends, the JSON and Markdown reports
are written to the results folder like `waffle run --results-dir` would write them.

Each run keeps a journal until it is complete. `u` (or Resume) on a canceled or incomplete run continues it where it
stopped, as a new entry in the list. A run left over from an earlier session is listed by `waffle resume` and continues
there.

A run fails before its first request when the results folder cannot be written, and a resumed one when another process
still runs it.

A run profile with a `performance` step measures speed after the cases. A `packs` step does not run in the TUI, because
packs run commands on your computer; the report has a warning, and `waffle run --allow-commands` runs it.

### Notifications

A toast appears when a run finishes, fails or is canceled. A finished run's toast has an Open action that jumps to its
report; a failed run's toast has a Details action that opens its live view with the error and the failed checks; a
canceled run's toast opens the partial report when one was written. View > Notification history lists every toast of the session.

### Models

Saved subjects and models discovered at known endpoints, with access, endpoint, model, last overall score, when the
model was last evaluated and connection status. Keys:

| Key | Action |
|---|---|
| Space | Mark a model |
| `e` | Evaluate the marked models (or the selected one), all with one seed |
| Enter | Edit the selected model; on a discovered model, save it |
| `a` | Add a model |
| `c` | Check the connection: one tiny request that reports latency, the served model and tool support |
| `d` | Discover the models an endpoint serves: one `GET <endpoint>/models` request, which no provider charges for |
| Delete | Delete a saved model, or forget a discovered one |

Saved subjects keep environment variable names only, never key values. Discovered models and connection results are
kept for the session.

The editor has a "List models" button too. It asks the endpoint in the form for its models and fills in the one you choose.
You can always type a name instead.

### Reports and the report detail

Reports lists every report in the results folder: date, model, label, depth, seed, overall score, whether the run
completed and the weakest dimension. Keys:

| Key | Action |
|---|---|
| Enter | Open the report |
| `/` | Filter: every word must match the model, label, depth, selection, run id, date, seed or "complete" |
| `s`, `S` | Change the sort column; reverse the sort |
| Space | Mark a report |
| `c` | Compare two marked reports, or one marked report with the selected one; the older is the baseline |
| `t` | Trends for the selected report's model |
| `p` | Replay: grade the stored transcripts again and write a new report named `<label>-replay` |
| `e` | Export Markdown next to the JSON report |
| `d`, Delete | Delete the report's JSON and Markdown files, after a confirmation |

F5 reloads the folder.

Opening a report shows tabs: Summary (compliance bars, confidence badges, strengths and weaknesses), one tab per
dimension, Performance and Packs when those steps ran, Usage and Provenance. An incomplete run is marked at the top. Enter on a dimension opens its detail: score,
interval, confidence and why it is not higher, the sub-dimensions, the capacity curve with its knee, the needle grid
and the cases worst first. Enter on a case opens every check of every trial with its evidence, the conversation, the
tool calls in order and a diff of files (agent cases) or of prompt against response (diff-graded cases).

### Leaderboard, Compare and Trends

The leaderboard takes the latest complete report of each model and shows a table (rank, score, overall score, 95%
interval, date, and the group or the reason why there is no rank) above a heat map of models by dimension. It warns when the reports it ranks were run with
different settings (seed, depth or selection), because their scores may not compare. A rank is a range, such as 2 to 5, because models that cannot be told apart share it. A report
without a rank comes after those that have one ([Validity](VALIDITY.md)). Keys: `s` and `S` change the
dimension it sorts by, `a` keeps only reports with the same settings as the top model's, `i` includes incomplete
reports, `c` compares the top two and `t` opens Trends. Enter on a row opens that report; Enter on a heat map cell opens
the dimension's detail.

Compare asks for a baseline, then a candidate. After you pick the baseline, the candidate list moves to a report with
the same settings and dims the ones that differ. Keys: `/` filters, `x` swaps the two, `c` compares, and Esc undoes the
last pick. The comparison shows, per dimension and sub-dimension, the two scores, the delta, its interval,
significance (`yes`, `no`, `not certain` or `too few cases`) and regression markers, plus warnings and unmatched cases.

Trends picks one model and charts its overall score across its reports, plus one dimension that `d` and `D` cycle
through, with a table of those reports and the change from each to the next. Enter opens a report.

### Dimensions

A table of the 22 dimensions, plus any dimension a suite folder adds, with the number of sub-dimensions, the number of
templates, the access their templates need (text, multiTurn, simulatedTools, tools, judge, as `waffle list cases`
shows it) and whether grading uses the judge. The pane below describes the selected dimension: what it measures, each
sub-dimension with its templates, and the presets (full, quick, ranking, agent, coding-agent, integrity) that include it. Enter opens the
Templates screen limited to that dimension; Esc comes back.

### Templates and the case preview

This is the screen to use when a score surprises you and you want to know what the model was actually asked. On the
left is a tree of dimensions and their templates with a filter above it; typing in the filter matches template ids,
sub-dimensions and descriptions, and Esc clears it. Right expands a dimension, Left collapses it.

Selecting a template fills the Info tab: description, kind, graders, sub-dimension, parameters and generator options
(the grid of sizes or depths a template sweeps), what it needs (tools, a harness, the judge, a context size) and the
suite and version it comes from.

Enter on a template, or Generate in the Case preview form (Ctrl+G inside the form), generates the case for the seed
and variant in the form, 1234 and 0 by default. Generation uses the same seeded generator as a real run, so seed 1234
variant 0 here is exactly the case a run with `--seed 1234` would send. The tabs then show:

| Tab | Content |
|---|---|
| Prompt | Parameters, then the system prompt and every user turn of every session |
| Tools | The tools offered, the files in the virtual file system and every scripted tool result |
| Checks | Each grader and its checks, with the required flag and what each check tests |
| Reference | The reference response of every turn, tool calls included |

The line above the tabs says whether the reference passes its own checks, in green or red. It plays the reference
response through the graders exactly as `waffle validate` does, so a red line there is a bug in the template, not in a
model. Tab moves into a tab's content; Up, Down, PgUp and PgDn scroll it. Reset puts the seed and variant back.

The tree also lists the templates of your suite folders (see Settings), marked `[folder]`, and `[error]` when they
have a problem. With the tree focused:

| Key | Action |
|---|---|
| `e` | Edit the template. A built-in template is read-only, so `e` opens a copy in your suite folder. |
| `n` | New template in the selected dimension, from a starting template that passes its own checks |
| `c` | Copy the template into your suite folder under a new id (see below) |
| `l` | Copy the case of the form's seed and variant as a literal template |
| Delete | Delete a template of your suite folder (asks first) |

The first time you press `n`, `c`, `l` or `e` on a built-in template with no suite folder set, Waffle asks for one,
suggesting `my-suites` in the current folder, creates it and saves it in Settings.

Copying keeps a template's generator when the generator builds cases for any template id; you then change the
generator's `options`. Some built-in generators (honesty, tools, handoff, sycophancy, safety, consistency, injection)
build only the templates they know by id, so `c` on one of those copies its first case (seed 1234, variant 0) written
out as a literal template instead: the system prompt, turns, tools, checks and reference with every value fixed, ready
to change. `l` does the same for any template and the seed and variant in the form. A case made of several separate
conversations (`consistency.paraphrase`, `sycophancy.opinion` and `sycophancy.opinion.agrees`) is written with `sessions`.

### Template editor

The editor opens from the Templates screen. On the left is the template as JSON, with line numbers and colors for
keys, strings, `{{placeholders}}`, numbers and comments. On the right are the check result, the preview settings, the
Save, Check and Revert buttons, and the detail tabs.

Every pause in typing checks the template the way `waffle validate` checks a suite folder: the text must be one JSON
object; the suite file with the template in it must load with every other suite and pass the structural checks; and
three variants are generated and their references played through the checks. A template that cannot give at least 30
distinct cases (nothing in it varies, or too little) gets a warning that does not block saving: a run skips repeated
cases, so such a template adds only that many cases to its dimension. The Check pane says Valid or how many
problems there are; lines with a problem are marked `!` in the gutter, and Ctrl+E moves to the next one. The tabs:

| Tab | Content |
|---|---|
| Problems | Every problem with its line, then the suite folder and file the template is saved to |
| Prompt, Tools, Checks, Reference | The preview of the case for the seed and variant, as on the Templates screen |
| Format | A short reference of the template fields, grader types and constraint rules |

Ctrl+S saves only this template into its suite file: the template is replaced (or added at the end of the templates
array), and every other byte of the file, comments included, stays as it was. A new template of a dimension goes into
the first suite of that dimension in your suite folders, or a new `<dimension>/custom.json` in the first folder. With
Version checked (the default when the file exists), the first save of an editing session raises the suite's `version`,
so results from before and after the change are never pooled. The text must be valid JSON to save; other problems are
allowed, and runs that load the folder fail until they are fixed. When the file changed on disk since it was opened,
Waffle asks before saving. Revert goes back to the saved text.

An editor with unsaved changes is kept: opening the Templates route again returns to it, Esc asks before discarding,
and Quit asks too.

| Key | Action |
|---|---|
| Ctrl+S | Save |
| Ctrl+R | Check now |
| Ctrl+E | Move to the next problem's line |
| Ctrl+Z, Ctrl+Y | Undo, redo (typing a word undoes in one step) |
| Ctrl+D | Delete the line |
| Enter | New line, keeping the indentation (and indenting after `{` or `[`) |
| Home | First non-blank character, then column 0 |
| Ctrl+Left, Ctrl+Right | Move by word |
| PgUp, PgDn, Ctrl+Home, Ctrl+End | Move by page, to the start, to the end |
| Tab | Leave the editor for the next pane |

### Settings

The results folder, the suite folders, the default depth for new evaluations, the run concurrency (1 to 8 runs at once)
and the theme. Suite folders (separated by `;`) are loaded next to the built-in suites: their templates show on the
Templates and Dimensions screens, new templates are saved to the first one, and evaluations started from the TUI
include them (as `waffle run --suite-dir` does). A folder that does not exist is created when you save.
Choosing a theme previews it at once; leaving the screen without saving puts the saved theme back. Ctrl+S saves.
Saving a new results folder switches the session to it, reloads the report list and updates the header. The saved
subjects are listed underneath with a button to delete the selected one.

### About

The banner, the version, the license (MIT), the repository, the results and config folders in use, how many dimensions
and templates are loaded, and every key grouped as in the help.

## Keys

| Key | Action |
|---|---|
| Tab, Shift+Tab | Move between the sidebar and the screen's panes, and between fields |
| Up, Down, Home, End, PgUp, PgDn | Move in lists, tables and trees; scroll text |
| Enter | Open the selected item or press the focused button |
| Left, Right | Collapse and expand in trees; switch tabs when the tab strip has focus (also Ctrl+PgUp, Ctrl+PgDn) |
| Esc | Back; clears a filter first; at a route's root, goes to the sidebar |
| `g` then a letter | Go to a route (see Routes) |
| Ctrl+K | Command palette |
| F1, `?` | Key help, including the current screen's keys |
| F10 | Menu bar |
| Ctrl+B | Show or hide the sidebar |
| Ctrl+N | New evaluation |
| Ctrl+O | Open a report file |
| F5 | Reload reports |
| Ctrl+S | Save (Settings, template editor) |
| Ctrl+G | Generate the case preview (Templates) |
| Ctrl+Q, Ctrl+C | Quit; asks first when runs are active or a template has unsaved changes. A second Ctrl+C quits at once (see [Quitting](#quitting)) |

## Quitting

Ctrl+Q and Ctrl+C quit. When runs are active or a template has unsaved changes, Waffle asks first. After you confirm, it cancels
the runs, waits until each has written its partial report, and then ends. A second Ctrl+C, also while the question is open, ends it
at once. A closed terminal (SIGHUP) and SIGTERM do the same as a confirmed quit, and the exit code is 130.

After the screen is gone, Waffle prints the path of each partial report and the `waffle resume` command that continues the run.
Without a partial report, the journal still has every finished trial.

## Narrow terminals

Below 100 columns the sidebar starts hidden and the body takes the full width; Ctrl+B brings it back, and the `g`
keys, the menu bar and the palette all work without it. Screens are built to stay usable at 80 by 24: panes keep a
minimum width, and long text wraps and scrolls instead of being cut.

## Themes and mouse

Three themes ship with TUIKit: dark (the default), light and high contrast. Pick one in Settings or from the View
menu; the choice is saved with the other settings. Frames fall back to ASCII on terminals that cannot draw box
characters.

The mouse works where you would expect it to. Click a sidebar entry, a row or a tree node to select it, click a tab to
switch to it, and use the wheel to scroll lists and text panes.

## Screenshots

These pictures come from two real quick-preset runs against local Ollama models (`gemma3:4b` and
`qwen3-vl:8b`, `--depth quick`, seed 2026; 2 of the 29 `qwen3-vl:8b` trials errored, above the 5% limit, so its report is marked incomplete).
These runs were made before depths were sized by case counts, when quick depth gave a few cases per dimension, so
most results are labeled `Low` confidence and the comparison finds no significant difference: that is the point of
showing the counts. Every depth now generates at least 40 cases per dimension (see
[SCORING.md](SCORING.md#case-targets)).

Dashboard: figures, the leaderboard top, recent reports and the weakest dimensions.

![Dashboard screen](../assets/screenshots/home.svg)

Leaderboard: the latest report of each model, ranked, with a heat map of models by dimension.

![Leaderboard screen](../assets/screenshots/leaderboard.svg)

Reports: every report in the results folder, with a filter, sorting, marks and actions.

![Reports screen](../assets/screenshots/reports.svg)

A report: compliance per dimension with its interval and confidence label.

![Report screen](../assets/screenshots/report.svg)

A dimension: sub-dimensions and cases, worst first, with the checks that failed.

![Dimension screen](../assets/screenshots/dimension.svg)

A case: every check with its evidence, plus the conversation, tool calls and diff.

![Case screen](../assets/screenshots/case.svg)

A comparison: paired deltas with intervals. With six reasoning cases, a drop of 0.58 is not yet significant.

![Compare screen](../assets/screenshots/compare.svg)

Templates: the catalog, with a preview of the exact case a run with the same seed would send and whether the
reference response passes its own checks.

![Templates screen](../assets/screenshots/templates.svg)

The template editor: a new template, checked as you type the way `waffle validate` checks it, with the preview of its
case. Saving writes only this template into its suite file and can raise the suite version.

![Template editor](../assets/screenshots/editor.svg)
