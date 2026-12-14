# Waffle terminal UI

`waffle tui` (or `waffle` with no arguments in an interactive terminal) opens the terminal UI. It runs the same
library calls as the command line: it adds no behavior of its own. When the terminal is redirected or smaller than
80 by 24, Waffle prints a message and falls back to the command line.

`waffle view <file.json>` opens a report directly (and prints it as Markdown when the terminal is not interactive).
`waffle tui --results-dir <dir>` and `waffle view --results-dir <dir>` choose the folder the home screen lists.

## Screens

| Screen | What it shows |
|--------|---------------|
| Home | Actions (New evaluation, Open report, Compare two reports, Settings, Quit), saved subjects, and recent reports from the results folder with model, date, label, overall score and weakest dimension. |
| New evaluation | A wizard: Subject (access, provider, endpoint, model, key variable name), Connection (optional, one tiny request: latency, served model, tool support), Dimensions (checkbox tree with presets), Depth and limits, Judge (optional), Sandbox (harness subjects only: names the sandbox folder and asks you to confirm), Review (with the dry-run estimate). Start begins the run. |
| Live run | A progress bar per dimension, live compliance so far, failed checks as they happen, tokens and cost so far. |
| Report | Tabs: Summary (compliance bars, confidence badges, strengths and weaknesses), one tab per dimension, Usage, Provenance. An incomplete run is marked at the top. |
| Dimension | Score, interval, confidence and why it is not higher; sub-dimensions; the capacity curve with its knee; the needle grid; cases worst first. |
| Case | Parameters and score; every check of every trial with evidence; the conversation; tool calls in order; a diff of files (agent cases) or prompt against response (diff-graded cases). |
| Compare | Per dimension and sub-dimension: baseline, candidate, delta, interval, significance and regression markers; warnings and unmatched cases. |
| Settings | Results folder, default depth, theme; saved subjects with a delete button. |

Saved subjects keep environment variable names only, never key values.

## Keys

| Key | Action |
|-----|--------|
| Tab, Shift+Tab | Move between panes and fields |
| Up, Down, Home, End | Move in lists and tables |
| Enter | Open the selected item or press the focused button |
| Left, Right | Switch tabs when the tab strip has focus (also Ctrl+PgUp, Ctrl+PgDn) |
| Alt+Right, Alt+Left (Alt+F, Alt+B) | Next and previous wizard step |
| Ctrl+S | Save settings |
| Esc | Back; on Live run, asks to cancel (the partial report is still written); in the wizard, cancels it |
| Ctrl+Q | Quit |

When a run ends, the JSON and Markdown reports are written to the results folder and the Report screen opens.
