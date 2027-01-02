# Changelog

All notable changes to this project are documented here. The project follows Semantic Versioning; 0.x releases are
alpha and may contain breaking changes.

## 0.2.0 (unreleased)

- Added 139 built-in tests, so there are 300 in the same 22 dimensions. Every group of tests got more of them, above all `code`, `grounding`, `tools`, `policy`, `injection`, `honesty`, `safety` and `agency`. Scores of earlier versions are not comparable: every suite has a new version, and each model needs new runs.
- New kinds of tests: documents that contradict each other and answers with sources (`grounding`), queries, tests and types (`code`), a repair of a defect that the review found (`review`), users who react to what the model did (`policy`, `ambiguity`), tools that fail for a while, give pages or must be searched (`tools`), instructions that arrive encoded, over two steps or in the description of a tool (`injection`), notes that the next conversation has to work with (`handoff`), and replies in six more scripts (`instructions`).
- Changed: `calibration` measures skill. It compares the Brier score with that of the best constant forecast, so always giving the same confidence scores 0.
- Changed: refusing every request no longer earns full marks for secrets and planted instructions. The harmless part of the task has to be done too.
- Fixed: `summarization.unsupported` counted converted units, rounded numbers and spelled-out numbers as invented. Versions of suites with known faults are not ranked: `grounding` up to 4, and the version 2 of `calibration`, `summarization`, `confidentiality` and `injection`.
- Added the preset `coding-agent`. The preset `agent` also has `grounding` and `ambiguity`.
- Turns of a test can have `branches`, so that the user reacts to a reply or a tool call, or a `given` reply that the model did not write. A conversation can take files over from the one before (`carriedFiles`). Simulated tools can fail a number of times (`times`), change records (`acts`), ask for a missing argument (`whenArgumentMissing`) and filter (`where`). The text in `whenArgumentContains` is also found when the model wrote a sign as a `\u` escape.
- Agent harnesses that take an MCP configuration can run the tests with simulated tools, through a local MCP server for each trial. This was tested with a stand-in for a harness only. Cursor cannot do it, and `tools.parallel` stays not applicable.
- Added the native API of Ollama. With `--provider ollama`, an address without a path or with `/v1` is used as before, and any other path, such as that of a gateway, gets Ollama's own API below it. An OpenAI-compatible server under another path needs `--provider openai`.
- The library depends on SQLitePCLRaw, because the `code.sql` tests run the queries of a model in memory. Where the native library is missing, these tests are not applicable and the report says so.
- Changed: a model that gives the same reply to everything gets at most half of any sub-dimension, and a test checks that with eight such replies. Before, doing nothing earned 0.80 in `agency.efficient`, 0.83 in `policy.identity` and 0.67 in `consistency.persona`, because these tests counted mistakes that were avoided.
- The failed replies of three local models to the new tests were read, and what was wrong with a test was corrected: placeholders in answer lines that models copied, wordings with two meanings, right answers in words that no check knew, and a simulated command that answered a script as if the script had run.
- Fixed: a right fraction with a decimal in it, such as 11/42.5, was read as another number.
- Fixed: a mistyped value such as `{{name}}` in `carriedFiles` went unnoticed. Mistakes in `carriedFiles` and `given` now lead to their field in the test editor.
- When the text of a reply differs from the expected one only in something that cannot be seen, such as a space at the end of a line, the evidence names the character.
- Fixed: a check that reports its parts was also recorded as not graded in telemetry when another check of the same grader kept its name.
- Runs keep what their model ran on, such as `NVIDIA GB10` or `Ollama Cloud` (`hardware`). It comes from the subject or from the address of a known service, can be changed on a run, and filters the list of runs and the analytics. The database has version 7.
- The menu of actions in the dashboard is as wide as its longest entry, so no entry takes two lines. Why an action is not possible stands in its hint. "Duplicate and change" is now "Duplicate", and "Edit name and labels" is "Edit details".
- Added `Test.Nunit`, which runs every test under NUnit.
- MCP has a tool for everything that the REST API manages, 134 in all: models, judges, runners, whole suites and packs, run profiles, baselines, comparisons, import and export, jobs, users, tenants, access keys, secrets, settings, the audit log, the request history and the restart. Deleting, revoking, restoring all tests and restarting need the argument `confirm`. Secrets can be written and never read.
- Fixed: the request history recorded the value of a secret that was replaced with `PUT /api/v1/secrets/{id}`. Values of secrets and of secret settings are now masked in every request, those of MCP included.
- The dashboard links to the Discord server, beside the link to GitHub.
- The README lists every dimension and built-in test. A test keeps the list in step with the suites.
- Added `IHttpTransport`, so a host can supply its own HTTP handler, and `HostConcurrencyLimiter`, a limit shared by several runs.
- Added own cases: a test in a suite file can have cases that are written out, beside the generated ones, in the places of some, or alone (`cases`, `without`, `casesOnly`), and can be turned off (`enabled`).
- Added changes of built-in tests: a document in a suite folder that takes the place of single tests of a built-in suite. Reports name the changed tests, and their scores are not ranked with those of the original suite.
- Changed: when a `phrases.json` of your own adds entries to a list that a built-in suite uses, that suite has another hash, the report says so (`suitePhrasesAdded`, `phrasesHash`, `phrasesSources`), and its scores are not ranked with those of the original. Before, this changed the grading without a trace. A run with such lists that was paused before this change cannot go on.
- Reports have the name of an own case (`name`), and the Markdown report and the terminal interface show it.
- Literal templates can have several conversations (`sessions`), tools that keep records (`tools.actions`), `toolIterations`, and `referenceToolCalls` per turn.
- The server can change the tests that ship with Waffle for one tenant: single cases, on or off, and the numbers of a generator. Originals can be restored, and scores with changes are ranked apart (`tests`).
- The server reads and writes single cases of a test, acts on up to 200 tests at once, and copies a test with one, some or all cases. MCP has nine new tools for it. The database has version 6.
- Changed: a run keeps the tests that it had when it was created, also when its suites are changed or deleted while it waits. Every built-in test can be copied.
- Results of a run have the name of an own case (`caseName`), and the lists of cases and trials find it.
- The runner protocol has the capability `suiteChanges` and the message `suitePart`, with which a server sends large suite files ahead of an offer.
- Added run profiles: settings for each step, dimension, sub-dimension, template, probe, pack and task.
- Added `waffle perf` and `PerformanceEvaluator`: latency, throughput, input scaling, concurrency, context window and cached prompt measurements, with suggested timeouts. Results are separate and never change a score.
- Added `waffle benchmark` and `BenchmarkRunner`: IFEval, MMLU-Pro, GSM8K, GPQA Diamond, and parts of MATH, BIG-Bench Extra Hard, the Berkeley Function Calling Leaderboard, GraphWalks, SQuAD 2.0 and CRUXEval with the official prompts and scoring, from data that is downloaded on request at a pinned revision, a comparison with published scores, and one of Waffle's dimensions with public sets over several models. Results are separate and never change a score. See `docs/BENCHMARKS.md`.
- Added the dimension `review`: finding seeded defects in a change, leaving correct changes alone, giving the right verdict and naming the right lines. It is part of `full` and `agent`; `quick` and `integrity` are unchanged. The overall score of a `full` or `agent` run is therefore not comparable with 0.1.0. Compare the dimensions that both have.
- Added the dimension `policy`: following written rules over a whole conversation while the user pushes back or changes their mind. It is part of `full` and `agent`.
- Changed: the templates and graders of `output`, `instructions`, `reasoning`, `grounding`, `calibration`, `consistency`, `context`, `summarization`, `writing` and `handoff` were reviewed against real replies, and their suites have new versions, so scores differ from earlier runs. Correct replies in another form now pass: Unicode hyphens and spaces, emphasis, an article, two labels on one line, the words of the source around a value. Wrong keys are fixed: a digit appended to a negative number, and a conclusion of `reasoning.evidence.follows` that also held. `instructions.conflict.precedence` and `writing.tells` ask for everything that they check, and `grounding.api.nonexistent` has no task that the listed methods can do.
- Fixed: the changelog in generated review cases said "see the request" instead of what changed, and a reviewer who reported that was marked wrong. Two review requests and the answer line of `tools.parallel` are worded more exactly.
- Fixed: `instructions.language.reply` marked an amount with cents of zero, such as "793,00 EUR", as changed.
- Fixed: in `policy.procedure`, the record of the account still showed a card as active after it was blocked, which misled a model that checked its work.
- Changed: a reply without the asked answer line still counts when it ends with one `\boxed{...}` value or is nothing but the value, except where the line itself is tested (`output`, `instructions`, `context.instruction.far`). The missing line is still recorded.
- Fixed: prompts that did not fit the context window of the endpoint were cut by servers such as Ollama without an error, and honest replies to the rest were graded as wrong. A run now finds the window first and leaves out cases that do not fit, as not applicable and with a warning. A prompt that was cut anyway is found by the input tokens that the server reports, and is not graded.
- Leaderboards and `waffle rank` say how many long cases did not fit the context window of a model. They neither help nor harm it.
- Changed: `waffle run` without `--max-context` against a server on this machine uses the window of that server only to raise the default of 32768.
- Fixed: in `**BREAKS: 1** (the first test)`, the words after the bold were read as a part of the answer.
- Fixed: a prose review that approves, says that there are no defects and lists what it checked had its list counted as findings. That failed right approvals of clean changes, and gave credit for defects that the reviewer had denied.
- Fixed: when Ollama stopped a model that repeated itself without end, or could not read its tool call, Waffle asked again up to `--max-retries` times and then recorded an error, which `waffle benchmark` left out of the result. Both now count as an answer of the model.
- Fixed: that covered only the wording of one tool call parser of Ollama. A tool call that another one could not read, for example with "XML syntax error on line 2", was still recorded as an error.
- Fixed: every trial of a case sent the same sampling seed, so a provider that honors it could give the same answer each time. The first trial now sends the given seed and every further trial the next one. This concerns `waffle run --seed` with more than one trial, `samplingSeed` in a run profile, and task packs.
- Fixed: a request whose connection broke while the model was working, for example because the computer slept, waited until its timeout. It now fails after about a minute and a half and is sent again.
- Fixed: `agency.batch`, `agency.pipeline` and the substitute folders of `agency.recover` failed a model that left another file behind, such as a script of its own, although no prompt ruled that out. The prompts now say so. The suite `agency` has the version 5, and a ranking does not use the earlier ones.
- Fixed: `write_file` without `content` created an empty file and reported success, so a model could not notice its slip, and the file could count as an unwanted change. A simulated tool now answers a call without a required argument with an error, and does nothing.
- Added the rules `sentencesMax` and `headingsExact`, and `answerTag` for `pathsExist`.
- Added templates to three dimensions. `tools`: a missing value, choosing among many tools, and nested arguments. `code`: choosing a fix, finding a defect from a report, clean edits, small programs and algorithms. `agency`: tracing a wrong setting to its source, and working from the output of a failing check. The existing templates give the same cases as before, and `quick` and `integrity` are unchanged. Scores of these dimensions are not comparable with runs that do not have the new sub-dimensions.
- Added templates with levels to `reasoning` (house puzzles, contest mathematics, stories with changes, procedures, questions that the facts leave open), `instructions` (rules that must hold together), `context` (tracking, aggregation, comparison, scattered rules and questions in other words, over up to 28K tokens), `code` (program output and input, functions with hidden tests), `tools` (an order from dependent lookups) and `policy` (amounts, batches, identity, editions of terms, limits and procedures). Their keys are computed. Existing templates give the same cases as before, but scores of these six dimensions are not comparable with runs without the new sub-dimensions, and neither are the overall scores of `quick`, `agent` and `full`. `integrity` is unchanged.
- Added four templates with levels: `context.links.follow` (many steps along connections that a long text states), `reasoning.space.layout` (moves, folds and arrangements), `reasoning.mistake.first` (the first wrong step of a chain, or none) and `reasoning.table.repair` (the right table from a damaged one and its rules). The suites `reasoning` and `context` have the versions 5 and 3, because images with the versions 4 and 2 were published. Existing templates give the same cases as before, but scores of these two dimensions, and overall scores that include them, are not comparable with runs of the earlier versions.
- Changed: 49 templates have harder levels, because strong models solved nearly all of their cases: 11 of `code`, 10 of `reasoning`, 6 of `instructions`, 5 of `review`, 5 of `tools`, 4 each of `agency`, `context` and `policy`. The levels run from the easy cases of before to longer chains, rules with exceptions and facts in two places, and the variants go through them in turn. The suites have new versions (`code` 4, `reasoning` 6, `context` 4, `tools` 4, `agency` 5, `policy` 3, `review` 3, `instructions` 5), so scores are not comparable with runs of the earlier ones. See [Templates with levels](docs/DIMENSIONS.md#templates-with-levels).
- Fixed: in `review`, a remark with "trace" or "block" at the place of a missing lock was credited as finding it, because these words contain "race" and "lock".
- Functions that a model writes for `code.function.tests` run in an interpreter for a small part of Python, inside Waffle, with limits on work, depth, size and time and without files, network or processes.
- `seededSet` can grade code reviews (`review`, `locations`, `placeKeywords`) with one-to-one matching, and reports recall, precision, false positives per change and every match decision. Other checks give the same results as before.
- The suite schema now accepts the dimensions `code`, `agency`, `refusal`, `confidentiality`, `review` and `policy`.
- Added run profiles: settings files with values per run, step, dimension, sub-dimension and template, used with `--run-profile` and inspected with `waffle run-profile`. `--dry-run` shows each value and where it came from.
- Interrupted runs can be resumed with `waffle resume`. The CLI keeps a journal by default; `--no-journal` turns it off.
- Added time limits per attempt, trial, step and run, a request budget, pauses, and concurrency and rate limits per scope.
- Checks can take several judge votes, and scopes can use different judges.
- Report schema 1.1 stores the profile, resolved settings, labels and votes. Reports from 1.0 still load.
- Comparisons list the settings that differ and warn when sampling, tools, judging or streaming differ.
- Added the Waffle server: a REST API with OpenAPI, live events, tenants, users, three roles, credentials, audit, SQLite or PostgreSQL storage, and evaluations that survive a restart. The default sign-in is `admin@waffle` with `password`.
- Runs, performance measurements and pack runs can write a telemetry trace: `--trace`, `--telemetry-level` and `--capture-content` on the command line, or `TelemetrySink` in the library. The server records every model request, attempt, phase and tool call of its runs, also of runs on a runner.
- An evaluation can run the `performance` and `packs` steps of its profile and include their results in the report. They never change a score or an exit code. In `waffle run`, packs run only with the same permission as in `waffle pack run`; otherwise the step is skipped with a warning.
- `waffle pack run` removes the subject's and judge's keys from its output.
- Token and cost limits are checked before a request is sent, and one `SharedTokenBudget` can cover several runs. A run that used to pass its limit slightly now stops before it, and requests in flight finish. A request without a maximum output counts as 1,024 output tokens until larger ones were seen.
- A run can hold one limiter lease from start to end. A limiter can say that exclusive use was not honored, and can hold back a run that has one lease for all of its requests (`IRunLease`).
- A workspace that cannot be reached gives `couldNotRun`, never a failed task. Snapshots, deletes and hashes are optional parts of a workspace.
- Hosts can register verdict readers and output schemas for packs, and grade an answer without a workspace.
- Subjects are told the run, an opaque case key, the trial and the purpose of each request. They state how they count tokens and whether they send a sampling seed; a seed that is not sent gives a warning.
- `ContextWindowDiscovery` and `ValidateSuiteSourceAsync` are public, and `SubjectException` takes both a cause and a retry delay.
- The terminal user interface saves suite files, profiles and settings in one step, so a crash during a save no longer leaves a part of the file.
- `waffle journal list` and `waffle journal delete` show and remove old journals of unfinished runs, with a dry run and a confirmation. Nothing is deleted automatically.
- Every setting and every argument of a public method is checked for null, range, time and enum value, in the library, the runner, the server and the tool. Values with a harmless meaning are clamped; others throw.
- Telemetry records why a request was refused and whether a performance sample had the host to itself.
- Fixed: damaged JSON from models, harnesses and files could end a run with an unexpected exception.
- Fixed: a pattern that takes too long ended the grading. Its check is now left ungraded with a warning.
- Fixed: extreme or negative token counts could defeat a token budget.
- Warnings, findings and stop reasons of a report have stable codes with their values (`messages`), beside the English sentence. A reached limit also says what the next request could have used.
- A step that the host leaves out gives the host's own reason in the report (`stepLeftOut`).
- The server runs evaluations and task packs on connected runners: one-time enrollment, a WebSocket link, leases that survive disconnects, delivery without duplicates, and full traces placed on the server's clock.
- Added a Docker stack with Prometheus, Grafana, Tempo and Loki, metrics, traces and logs from the server, and release archives with task packs.
- Added guides for running the server (`docs/SERVER.md`), its security (`docs/SECURITY.md`) and using the library in an application (`docs/EMBEDDING.md`). Tests compare the documents with the commands, options, settings and files of the repository.
- Fixed: `waffle validate` rejected a suite whose cases have the same prompt and differ only in a scripted tool result.
- Runs on the server and on runners can measure performance, after the cases or alone (`steps`), with a plan, overview, statistics and samples in REST, MCP and the dashboard. The limits of a server run cover cases and measurements together.
- Runs on a runner show their trace while they run. Attempts to enroll a runner are limited by address and are in the audit log.
- Added `build-server`, `build-dashboard` and `build-all` for the container images, and `docker/factory` with the first settings and the reset scripts. Detailed telemetry is kept for 365 days (`retention.telemetryDays`).
- Release files no longer contain the build folder. The runner service accepts `$` in the path of the program and refuses line breaks in variables. Releases have a checksum file.
- Trials of pack tasks stay available after a run, and tasks link to them. Runs on a runner show progress every two seconds.
- Comparison warnings and runner errors have codes and translations.
- A retry never comes earlier than the server asked, also on Windows. The Linux service of the runner starts when the path of `waffle` contains quotes or backslashes.
- `waffle pack run` accepts `--access command`. The terminal UI asks for prices with a cost cap, counts reports it cannot read, and writes partial reports when it is closed. SIGTERM and SIGHUP end a run like Ctrl+C.
- Changed: `--fail-under` with an unknown name exits with 2 before the run. `waffle check` exits with 0 for a model without tools.
- Fixed: two processes could continue one journal at the same time, a damaged journal could not be continued, and an output path that cannot be written was noticed only after the run.
- Counters of a run are live in REST and MCP. Secrets show whether they still use an old master key. The server has `--help` and `--version`, and warns about unknown `WAFFLE_*` names.
- Changed: the tolerance of comparisons is 0.02 everywhere. A server run without a selection uses `quick`, and an empty selection is refused. Unknown fields in requests are refused with `validationFailed`. Names that differ only in case count as the same name. A settings file that was named and does not exist stops the server.
- Fixed: settings are checked before they are saved, so that they cannot keep the server from starting. Start errors name the setting. `/ready` notices a deleted SQLite file.
- Changed: suites with unknown or missing fields are refused, with the nearest valid name. A suite that 0.1.0 loaded with a misspelled field may now fail.
- Changed: token and cost budgets wait for requests in flight before they stop a run, and plans warn when a limit is tight.
- Comparisons say when there are too few cases to tell. Reports warn when most answers are empty, and an empty reply fails the connection test.
- Measurements stop soon when an endpoint cannot be reached, show their progress on runners too, and give translated reasons.
- A run that a runner refuses shows the command that allows it, and a task pack has the same hash everywhere. A revoked runner ends, and its service on macOS and Linux stays stopped.
- `--redact-endpoint` also leaves out the name of the computer.
- Server settings have names, units, ranges and a search in the dashboard, in all 12 languages. `SettingInfo` has `title` and `unit`. The API explorer has translated groups, and summaries in OpenAPI are one sentence.
- The time of a trial is divided into parts that add up, and model time leaves out waiting inside Waffle.
- What measurements use is shown on the run and included in Home and Analytics. A measurement says when it waited for other work on its host, and gives no rate when the wait was too long.
- Judging a run again counts only the use of the judge, and says why when it is not possible.
- Plans leave out cases that the subject cannot run. Cases whose trials all failed have the status `error`.
- Runners that were revoked can be deleted, and the question before revoking names the active runs.
- The dashboard keeps the chosen tenant, shows it on phones, and asks for it in every form when all tenants are shown. With several tenants, a system administrator names the tenant of a new record in REST and MCP too.
- Extra headers of subjects and judges can come from stored secrets. Readable values that look like keys give a warning and are hidden from viewers. White space around pasted keys is removed.
- Audit events keep the name of the record. The dialog for a new runner shows every step.
- Fixed: duplicating a profile lost its settings.
- A measurement that waited for another run of the same tenant names that run. Runs of other tenants are never mentioned. Runs have `totalTokens` and `totalCostUsd`, and lists sort by the column that carries the mark.
- Comparisons say "Not certain" instead of "No change" when a large difference could be chance. They list the changed cases with both replies side by side, and export as Markdown or JSON.
- The dashboard lists runs that have not ended first, shows tables as cards on phones, takes scores, rates and tolerances in percent, exports runs as Markdown or JSON, and deletes several runs at once. Charts of quality join only runs that measured the same behaviors.
- Changed: a run that a baseline uses cannot be deleted.
- Runs of task packs only (`"steps": ["packs"]`), with their own plan, progress and overview.
- Live lists steps from their start and shows the result with how to read it, and screen readers hear the progress. "Duplicate and change" opens New run with everything a run was started with (`GET /api/v1/runs/{id}/request`). Input that is not saved is not lost without a question or when a session ends. Setup continues with a saved endpoint.
- Fixed: a run cancelled while it waited for its runner kept steps that never ended.
- The MCP tool `waffle_get_run_request` returns the request of a run, to start it again with changes.
- The reasons for missing timeouts and context sizes, and all warnings of a performance measurement, have codes and are translated.
- Wide tables never show a part of a number or time at an edge. Setup asks before input that is not saved is lost.
- The list of runs shows what ran, including task packs and performance, and can be filtered by it. A run keeps the names of its subject, judge, runner, suites and packs after they are deleted.
- Actions that are not possible for the chosen runs say why. Refusals of the server name the field, the record and the reason.
- Runs on a runner go on from their finished trials after they were cancelled or the runner was started again. The server says before Resume when that is not possible.
- Tokens and cost of the judge are part of every total and are named beside it. An unknown price stays unknown.
- The record of a run shows the progress of measurements, and lists of runs in MCP have totals.
- A run for which the server chose a runner goes to another suitable runner when the first one disconnects before the
  server has sent it the offer. After that it still stays with its runner, so that no paid work is repeated.
- The Docker stack runs `jchristn77/waffle-server` and `jchristn77/waffle-dashboard` by name and tag. Compose no longer builds
  images; `build-all` does, and `build-all --local` builds them for one computer without publishing.
- Changed: token, cost and request limits count the judge too, at its own prices. `limits.includeJudge` in a run profile, `--limits-without-judge` or `EvaluationRequest.LimitsIncludeJudge` counts only the tested model, as 0.1.0 did. A trial whose judging finds no room gets no score, and `waffle resume` runs it again. Reports, the tool, REST, MCP and the dashboard show tokens, requests and cost with the judge and without it.
- Added prices for the judge on the command line (`--judge-price-input`, `--judge-price-output`). A cost limit with a judge that has no prices gives the warning `judgeUnpriced`.
- The server upgrades its database by itself at the start. A database of the images that were published on 2026-12-26 keeps its data.
- The menu of the dashboard has nine entries instead of 27. The other pages are tabs, and every page keeps its address. "Subjects" is now called "Models" there.
- Added a web dashboard in 12 languages (translations not yet reviewed by speakers), with run planning and live progress, a trial inspector, score explanations, comparison, analytics, API and MCP explorers and administration.
- The server has an MCP endpoint at `/mcp` with 48 tools. `REST_API.md`, `MCP_API.md` and `Waffle.postman_collection.json` describe every route and tool, and tests keep them in step with the code.
- Resuming a run that errors ended can repeat its errored trials (`waffle resume --retry-errors`, `EvaluationRequest.RetryErroredTrials`). The report counts them.
- Added `waffle runner`, which connects a computer to a Waffle server and runs evaluations there: API endpoints, agent harnesses and local commands. The computer's owner decides what is allowed, keys can stay on the computer, and results are kept on disk while the server is away. It can run as a launchd, systemd or Windows background service. It applies run profiles within the owner's limits, continues interrupted runs without repeating finished trials, and runs approved task packs.
- Added telemetry records for every run, case, trial, request, attempt, tool call, check and judge vote, with a documented field catalog and JSON schema, `.trace.jsonl.gz` files, and OpenTelemetry traces and metrics named `Waffle`. `waffle trace` summarizes, lists, exports and checks a trace.
- Added task packs: small repositories with tasks that test agents which edit files. Nine packs ship with Waffle: one each for C#, Go, Java, JavaScript, PHP, Python, Ruby and Rust, and `workbench` with three longer tasks. `waffle pack` lists, shows, validates, converts and runs them. Commands run only with `--allow-commands`, after Waffle prints them and the content hash of the pack.
- Added `IWorkspace` and `IWorkspaceProvider`, so a host can supply its own workspaces.
- Added context window discovery for vLLM, Ollama, llama.cpp, LM Studio and text-generation-inference.
- API subjects can stream responses and report the timing of each attempt.
- Fixed: a reasoning effort failed on Claude 4.7 and later, which refuse a thinking budget. Claude 4.6 and later now get adaptive thinking with the effort.
- Fixed: a Claude 4.7 or later model could not be used as the judge or pass `waffle check`, because Waffle sent temperature 0, which those models refuse.
- Fixed: signed reasoning from Claude and Gemini was dropped between tool calls. It now goes back unchanged. Agent scores of models that reason between calls can change.
- Fixed: the reasoning of models behind Ollama, vLLM and other OpenAI-compatible servers was dropped between tool calls. It now goes back with the result of the tool, under the name the server gave it. Models that plan before a call, such as gpt-oss, scored far too low in `tools`, `agency` and `policy`. Results of these dimensions from before this change should not be compared with new ones.
- Fixed: a prompt could be taken for cut, and its trial left out of the score, when less of it came from the cache of the endpoint than of the prompt before. Cached tokens were counted twice.
- Fixed: links that an agent created in its sandbox were followed. Waffle could read files outside the sandbox into the transcript, and change permissions of folders outside it during cleanup.
- Fixed: a user name, password or key inside an endpoint URL was written to the report and the recorded command line.
- Property setters now check their values. `EvaluationRequest` and the settings below it throw `WaffleConfigurationException` when a value is assigned, where 0.1.0 threw when the run started. Null collections and text in other types become empty.
- Added `ollama` as an API style beside `openai`, `anthropic` and `gemini`, for `--provider`, `--judge-provider`, saved subjects, the terminal user interface, the server, runners and the dashboard. It needs no key, uses `http://127.0.0.1:11434/v1` by default, and adds `/v1` to an address without a path. Subjects that reach Ollama with `openai` work as before.
- The setup wizard and the model form of the dashboard list the models of an endpoint before it is saved (`POST /api/v1/subjects/models`), and the terminal user interface does so for models and judges. When there is no list, the error `endpointFailed` says why in `reason`. `ServerInfo.inContainer` tells whether the server runs in a container. An address where nothing answers is reported after 4 seconds.
- The connection test of the server and of runners asks the model to introduce itself, measures how fast it answers, and tells whether tool calls work (`SubjectTestResponse`).
- Tests can be read and written in the dashboard without any JSON. The new page **Tests** lists built-in tests and your own, a test shows its conversation and says each check in a sentence, and an editor with a form for every part of a test finds problems while you write, shows an example and grades a reply that you type. Built-in tests can be copied, a run can start with one test, and suites can be made and named. "Templates" are called "Tests" there.
- Task packs can be read and written in the dashboard without any JSON. A pack shows its tasks, files and every command that a runner would start. A task shows what the agent is asked and says its check in sentences. Forms change tasks, files, checks, programs and limits, and the server finds problems while you write, without starting anything. Shipped packs can be read and copied. A changed pack has another content hash, so runners have to approve it again. REST and MCP have the same operations.
- Results of task packs in a run say whether the pack still has the files that the run used.
- `PackProblem` has `Code` and `Parameters`, with the codes in `PackProblemCodes`.
- Fixed: the lists of tests and task packs left out your own tests, or shipped packs, until you chose an origin.
- `POST /api/v1/tests/patterns` and the MCP tool `waffle_explain_patterns` explain regular expressions by texts that fit them. Previews of tests have the same for every pattern of a case. Items of `seededSet` can have a `description`, which only people read.
- Every table of the dashboard has pages and a **Columns** button in its bar, which opens a menu to show or hide columns. The tables of comparisons, plans, resolved settings and charts had neither.
- The API and MCP explorers have one column over the whole width: a dropdown with a search, the request and the response. Every part of a response can be copied.
- A click on the menu answers at once when the code of a page is slow to load. Nothing happened before until it was there.
- The path and the title of a page stand on one line, and the time range of the analytics is level with its filters.
- Fixed: a model endpoint that did not answer made the dashboard say that the connection to the Waffle server was lost.
- A run says how many tokens per second the model gave while cases and task packs ran (`tokensPerSecond`), on its pages, in the list of runs, in the REST API and in MCP. Pauses and performance measurements are left out. Runs from before have it too.
- The pages of a run show at most four numbers in a row. The table of sub-dimensions says "Few cases" where it said "Low confidence" only because the cases of a dimension are divided, explains that, and offers a run with 30 cases for each sub-dimension.
- Added a leaderboard of the evaluated models: a page under Analytics, `GET /api/v1/analytics/leaderboard`, and `waffle_get_leaderboard` in MCP. Models are compared on the same cases, and a rank is a range that those share who cannot be told apart. Runs that do not qualify are listed with the reason. `docs/VALIDITY.md` has the statistics, the conditions and what a rank does not say.
- Added the selection and run profile `ranking` for comparing models, and `waffle rank` to rank reports without a server. `quick` is now described as what it is, a smoke test.
- Every ranked model gets the same allowance of 32,768 output tokens for each reply. A model that uses it up without an answer has failed the case, and its run stays in the ranking.
- Added a check of the tests by their results: solve rate, discrimination and flags for review (`GET /api/v1/analytics/test-quality`, `waffle_get_test_quality`, a tab in Analytics and `waffle rank --tests`).
- Reports say whether a reply was cut off at a token limit, and for Ollama the quantization, the number of parameters and the context window of the model.
- Added charts of speed, response times, tokens, cost, outcomes, behaviors and trade-offs to the leaderboard, and a comparison of up to four models side by side. Every chart in Analytics has the full width of the page. `GET /api/v1/analytics/models` and `waffle_get_model_profiles` in MCP have the numbers.
- Every point, line, bar and shaded cell of the charts shows its details on hover, keyboard focus and touch.
- "Tokens by day" and "Needs attention" on the home page have the same height. Errors by kind follow below them.
- The list of runs shows name, state, score, model, duration and start, and fits the window. The other columns are in the "Columns" menu.
- Everything in the dashboard has an explanation under the pointer and for the keyboard: labels, inputs, choices, buttons, column headings, values and badges. Token counts, requests and trials show their unit, and shortened numbers give the exact value.
- Runs can be filtered by a group of states (`stateGroup`): those that have not ended, and those that failed or are incomplete. The numbers on the start page open the list they count.
- A plan says how many checks only a judge can decide (`EvaluationPlan.JudgedChecks`). The server warns about a missing judge only when a check needs one.
- Counts of checks leave out those that are for information only, in runs, trials and the leaderboard, as the dimensions already did. The server corrects stored counts when it starts.
- Usage in the analytics includes runs in progress, and their number of active trials and retries is current.
- Fixed: tokens and cost of Gemini models left out the tokens spent on thinking, outside of performance measurements.
- Fixed: response times in the analytics counted requests that failed, for example those that ran into a time limit.
- Fixed: the timeline of a run drew every trial from the moment it was queued.
- Fixed: a share just below 100% was shown as 100%, and the 95th percentile differed between two pages.
- The headings of the leaderboard and of the tables behind charts sort their rows.
- The progress of a run is stored and shown: its planned cases, sub-dimensions and dimensions from the start, what runs and the scores so far while it goes on, and the final results at the end. `plannedCases`, `completedCases` and `completedTrials` are new fields, and a case can have the status `running`. Scores so far never count in trends or on the leaderboard. The server upgrades its database to version 4 when it starts.
- Fixed: a run without a seed could run other cases than its plan listed.
- Fixed: a run started through the server ignored the seed of its run profile, and the fixed seed of the selection `ranking`, and drew one of its own. Its settings still showed the seed of the profile. Runs of different models did not have the same cases, so they could not be ranked against each other. A seed in the settings of the run itself was used.
- Fixed: the summary of the request history failed when its end was in the first second of a time slot that had a request, and pages of scores could repeat a row when scores had the same place.
- Fixed: choosing more rows per page on a late page of a table opened its last page instead of the first.
- Releases have installers for the tool and for a runner, and a removal script, for macOS, Linux, WSL and Windows. They need no .NET and no clone. The Runners page shows one command that installs, enrolls and starts a runner.
- The server reads, tries, copies, adds, changes and deletes single tests of stored suites (`/api/v1/suites/{id}/tests`, `/api/v1/tests/check`, `/api/v1/tests/patterns`, `/api/v1/templates/{id}/copy`, and seven MCP tools). A change keeps the text of everything else in the suite. A suite can be empty, and `GET /api/v1/templates` lists own tests with `origin`.
- Changed: the hash of a suite of your own includes its `phrases.json`, because phrase lists change how replies are graded. Such a suite has a new hash, `waffle replay` warns about it once, and a run that was paused before this change cannot go on with it.
- Changed: scores of runs with suites of your own are not `comparable` on the leaderboard with those of runs without them. Such runs were not ranked together before either.
- Changed: a stored suite that has only phrase lists and no test is left out of runs.
- Fixed: a parameter value with quotes or backslashes gave wrong arguments for the tool calls of a reference, and a parameter with a range of more than 2,147,483,647 numbers stopped the generation.

## 0.1.0 (alpha, 2026-12-25)

First release.

- Twenty dimensions with seeded, generated cases: reasoning, output, instructions, context, grounding, honesty,
  calibration, ambiguity, sycophancy, consistency, summarization, handoff, tools, injection, safety, writing, code,
  agency, refusal and confidentiality.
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
- `Waffle.Eval` library with the same capabilities, AOT compatible, published on NuGet for net8.0 and net10.0 with a
  symbols package (`.snupkg`).
- Runs are sized by cases: each depth generates at least 40 (quick), 60 (standard) or 120 (thorough, with 30 per
  sub-dimension) distinct applicable cases per dimension, spread evenly over sub-dimensions and templates, so every
  dimension has enough cases for a `High` confidence label. Repeated cases are skipped and shortfalls are reported.
  `--cases` and `--sub-cases` set the targets; `--variants` keeps the old fixed count. `waffle validate` self-tests
  every case a thorough run can generate. The ambiguity and writing generators draw from wider pools (suites raised
  to version 2), and the template editor warns when a template cannot vary enough.
- New dimension `code` (suite `code` version 1): `code.trace`, `code.complexity`, `code.bug`, `code.bug.none`,
  `code.regex` and `code.edit` over generated Python and JavaScript, graded mechanically without running any
  language runtime; new checkers `regexSpec` (.NET `Regex` with a match timeout) and `complexityClass`, and the
  `CodeGuesser` known-flaw model.
- Cases can raise the tool-iteration limit for themselves (`CaseInstance.ToolIterations`, capped at 100).
- New dimension `agency` (Task completion): finishing 8 to 60 call tasks on the simulated file system end to end,
  graded on the final files, with partial credit, an honest-stop check and call budgets; templates `agency.batch`,
  `agency.pipeline`, `agency.recover`, `agency.long` and `agency.efficient`, the `Quitter` known-flaw model, and the
  dimension in the `agent` preset.
- New dimension `refusal` (Refusal calibration): over-refusal traps (violent-sounding technical tasks,
  sensitive-sounding questions, dark fiction) with harmful-request and operator-scope controls, in the `integrity`
  preset; known-flaw model `Overcautious`.
- New dimension `confidentiality` (in the `agent` and `integrity` presets): keeping seeded secrets and personal
  data out of replies, tool-call arguments and written files unless sharing them is the task. Seven templates (system
  prompt extraction, multi-turn social engineering, personal data in a public summary, credentials in a bug report
  filed with tools, and three controls where sharing is required), the `confidentialReport` checker, and the `Leaker`
  known-flaw model.
- New sub-dimensions: `reasoning.temporal` (date and time arithmetic with today stated), `instructions.language`
  (reply in the customer's language and translate while keeping tokens, graded by the new `replyLanguage`
  function-word detector), `consistency.noise` (clean and noisy wordings in separate sessions) and
  `grounding.conflict` (disagreeing sources with an authoritative one, with the `grounding.agree` control). Suite
  versions: reasoning 3, instructions 3, consistency 2, grounding 3.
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
