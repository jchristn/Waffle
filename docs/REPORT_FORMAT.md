# Report format

A run writes one JSON report and, on request, a Markdown report with the same base name. Both are UTF-8 without a
byte order mark.

## File names

```
<results-dir>/<yyyyMMdd-HHmmss UTC>-<model slug>[-<label slug>].json
<results-dir>/<yyyyMMdd-HHmmss UTC>-<model slug>[-<label slug>].md
```

A slug is lowercase; letters, digits, dots and dashes are kept, anything else becomes a dash, repeated dashes are
collapsed, and leading or trailing dashes and dots are removed. `qwen3.8:27b` becomes `qwen3.8-27b`. An empty slug
becomes `model` (or `label`).

## JSON

The JSON follows `schemas/waffle-report-1.1.schema.json` (JSON Schema draft 2020-12). Reports of version 1.0 still load;
`schemas/waffle-report-1.0.schema.json` describes them. Fields are only added within
1.x; readers must ignore fields they do not know.

- Property names are camelCase.
- Enums are written as their names: trial `status` is `Graded`, `Error`, `NotApplicable` or `NotRun`; check `status`
  is `Passed`, `Failed` or `NotGraded`; confidence `label` is `High`, `Medium`, `Low` or `Insufficient`; message
  `role` is `System`, `User`, `Assistant` or `Tool`.
- Every property is always written; absent values are `null`.
- Times are ISO 8601 UTC (`2026-12-14T17:02:11Z`).
- Readers accept comments and trailing commas.

### Top level

| Field | Meaning |
|---|---|
| `schemaVersion` | `1.1`. |
| `tool` | `name`, `version`, `commit` of the Waffle build. |
| `runId` | Run id with the `wfr_` prefix. |
| `startedUtc`, `durationMs` | Start time and duration. |
| `complete`, `incompleteReason` | False with a reason when too many trials errored, the first trials all failed with the same error (the run stops early), a budget cap was reached or the run was canceled. |
| `subject` | `access`, `provider`, `endpoint` (host `***` with `--redact-endpoint`), `model`, `servedModel`, `auth` (`mode` and `source`, never the secret), `tools`, `harness`, `harnessVersion`, `command`, `sampling`, `notes`. Optional, when the endpoint tells them: `quantization`, `parameterSize` and `contextTokens`. |
| `judge` | `model`, `provider`, `endpoint`, `family`, `kappa`, `warnings`, or null. |
| `judges` | Every judge the run could use, each with the `name` a run profile gives it (null for the main judge). Since 1.1. |
| `profile` | The run profile, or null. Since 1.1. |
| `resolvedSettings` | Every setting with `step`, `scope`, `name`, `setting`, `value`, `origin` and `replaces`, or null. Since 1.1. |
| `labels` | Names and values given to the run, or null. Since 1.1. |
| `performance` | Result of the run's performance step, in the format of `waffle perf --format json`, or null. No part of the score. Since 1.1. |
| `packs` | Result of the run's packs step, in the format of `waffle pack run --output`, or null. No part of the score. Since 1.1. |
| `replay` | For a report of `waffle replay` or of judging again on a server: `runId` of the original, `judgeRequests`, `judgeInputTokens`, `judgeOutputTokens`, `tokensEstimated`, `estimatedCostUsd` (null unless the prices of the judge are known) and `casesWithoutReply`. Null in other reports. `usage` stays that of the original, because nothing was sent to the model, and `performance` and `packs` are null. Since 1.1. |
| `repeatedTrials` | Trials that had ended with an error and ran again because the run was resumed with that choice, over every resume. Null when there were none. A warning says so too, and `usage` includes the first attempts. Since 1.1. |
| `selection` | `requested`, `dimensions`, `subDimensions`. |
| `settings` | `variants` (0 when the run used case targets), `minCasesPerDimension` and `minCasesPerSubDimension` (the case targets, or null for a fixed-variant run), `trials`, `seed`, `bootstrapResamples`, `maxErrorRate`, `maxContextTokens`, `maxToolIterations`, `concurrency`, `capacityThreshold`, `transcripts`, `label`, `streaming` (since 1.1), and `contextWindow` (since 1.1): the context window that decided which cases fit, with `tokens`, `kind` (`Served`, `Setting` or `ModelMaximum`) and `source`, or null when the subject could not tell. |
| `suites` | `id`, `version`, `sha256`, `source` for each suite used. When [built-in tests were changed](CASE_FORMAT.md#changes-of-built-in-tests), also `changedTests` (their ids), `changesHash` (SHA-256 of the changes, which `sha256` covers too) and `changesSources` (where the changes came from). These three are left out when nothing was changed. When [your own phrase lists](CASE_FORMAT.md#phrase-lists) add entries to lists that a built-in suite uses, also `phrasesHash` (SHA-256 of these entries, which `sha256` covers too) and `phrasesSources` (where they came from). These two are left out otherwise. Since 1.1. |
| `configurationHash` | FNV-1a 64 hash of the settings and suite hashes. |
| `overall` | `score`, `low`, `high`, `dimensions`. |
| `dimensions` | One entry per dimension, in catalog order (below). |
| `strengths`, `weaknesses` | Text generated from the counts (see `SCORING.md`). |
| `warnings` | Run-level warnings, for example a model without tool calling (its tool cases are not applicable), judge failures, or a run in which no case was applicable. |
| `messages` | Codes and values of the sentences in `strengths`, `weaknesses`, `warnings` and `incompleteReason`, or null. See [Codes of sentences](#codes-of-sentences). New in 1.1. |
| `usage` | `inputTokens`, `outputTokens`, `requests`, `retries`, `judgeRequests`, `estimatedCostUsd`, `tokensEstimated`. All but `judgeRequests` are about the model. Since 1.1 the judge has `judgeInputTokens`, `judgeOutputTokens`, `judgeCostUsd` and `judgeTokensEstimated` of its own: null tokens mean that no request was measured, and a null cost that the prices of the judge are not known. |
| `provenance` | `machine` (the name of the computer, empty with `--redact-endpoint`), `os`, `cpu`, `runtime`, `commandLine` (secrets replaced by `***`), `suiteDirectories`. |
| `cases` | One entry per case (below). |
| `transcripts` | Retained transcripts by reference (`caseId`, `trial`, `transcript`). |

### Dimension

`id`, `name`, `score`, `low`, `high`, `cases`, `trials`, `checks` (`total`, `passed`, `deterministic`, `judged`,
`notGraded`, counting required checks of graded trials), `errors`, `notApplicable`, `confidence` (`label`,
`reasons`), `stability` (`trialAgreement`, `paraphraseSpread`) and `subDimensions`.

### Sub-dimension

`id`, `score`, `low`, `high`, `cases`, `trials`, `indicative`, `trapScore`, `controlScore`, `confidence`, `curve`
(`parameter`, `points` with `x`, `compliance`, `trials`, `fullyCompliant`; `knee`; `threshold`), `grid`
(`rowParameter`, `columnParameter`, `cells` with `row`, `column`, `compliance`, `trials`), `calibration` (`items`,
`accuracy`, `brier`, `brierSkill`, `ece`, `overconfidenceRate`, `auroc`) and `metrics` (named rates such as
`flipRate`, or `recall`, `precision`, `locationRate` and `falsePositivesPerChange` for reviews, or `answeredRate` and
`rightAnswerRate` for calibration decisions).

### Case and trial

A case has `caseId`, `name` (the name of an [own case](CASE_FORMAT.md#own-cases); left out when it has none, since 1.1), `template`, `dimension`, `subDimension`, `kind` (`trap`, `control` or `standard`), `variant`,
`paraphraseIndex`, `parameters`, `status` (`graded`, `notApplicable` or `notRun`), `reason`, `score`, `passAll`,
`passAny`, `trials` and `promptTooLong` (since 1.1): the case is not applicable because its prompt did not fit the
context window of the endpoint, or was cut there.

A trial has `trial` (one-based), `status`, `score`, `durationMs`, `usage`, `requests`, `retries`, `error`, `truncated` (whether a reply was cut off at a token limit), `checks`,
`transcriptRef`, `timedOut` (the trial reached its time limit, since 1.1) and `promptCut` (the endpoint read only a part of
the prompt, so the trial has the status `NotApplicable` and no grades, since 1.1). A check has `id`, `status`, `evidence`, `gradedBy`, `judged`, `required`, `group`, and for
calibration checks `confidence` and `answered`. Beside a calibration check there can be an informational result
`<id>.chance`, whose `confidence` is the true chance that the answer was right, or `<id>.breakEven`, whose `confidence` is the chance from
which handing in the answer pays. A check judged more than once has `votes` (`passed`, `evidence`,
`error`) and `voteAgreement` (0 to 1, null when no vote gave a verdict), since 1.1.

The summary result of a graded review (`<id>.review`) also has `review`; other checks leave the field out. It holds
`seeded`, `found`, `placed` (defects whose place is graded), `located`, `findings` (without the ones marked as not
blocking), `falsePositives`, `duplicates`, `recall` and `precision` (null with nothing to divide by), `verdict` (as
written), `approves` (true, false, or null when unclear), `problem` (why the response is not a review, or null) and
`decisions`. A decision has `finding` (position in the response from 1, null for a missed defect), `decision`
(`Matched`, `MatchedElsewhere`: right defect at the wrong place, `Duplicate`, `FalsePositive`, `NonBlocking` or
`Missed`), `item`, `text`, `file`, `startLine`, `endLine` and `reason`.

### Transcripts

`--transcripts none|failed|all` (default `failed`) controls retention: `failed` keeps transcripts of trials that did
not fully pass. `replay` needs `all`. A transcript has one entry per session with `messages`, `turnResponses`, `branches` (the branch that each turn took, only when
the user of the case [reacts to the model](CASE_FORMAT.md#a-user-who-reacts)),
`toolCalls` (`turn`, `step`, `name`, `argumentsJson`, `result`, `isError`, `malformed`, `exitCode`), `filesBefore`,
`filesAfter`, `commandLog`, `iterationLimitReached` and `malformedCalls`.

## Codes of sentences

Reports write their findings in English. `messages` repeats each of those sentences as `text` with a `code` and
`parameters`, so a program can act on it or show it in another language. To translate a sentence, look for the message with
the same `text`. Sentences without a message, and all sentences of a 1.0 report, have only their text. Values are strings;
numbers have a decimal point and no separators. A newer version may add codes. `performance.messages` does the same for the
reasons in the performance result; there the parameter `workload` names the workload when the sentence does.

| Code | Meaning and parameters |
|---|---|
| `canceled` | Incomplete: the run was canceled before every trial ran. No parameters. |
| `runTimeLimit` | Incomplete: the run reached its time limit. Parameters `seconds` and `left`, the trials that did not run. |
| `stepTimeLimit` | Incomplete: the behavior step reached its time limit. Parameters `seconds` and `left`. |
| `budgetReached` | Incomplete: a limit on tokens, cost or requests was reached. Parameters `tokens`, `maxTokens`, `costUsd`, `maxCostUsd`, `requests` and `maxRequests`, each only when it applies, and `scope` (`run` or `behavior`) for a limit of the profile. When less than the limit was used, the next request could have passed it: `nextTokens` or `nextCostUsd` is what it could have used. When the run had a judge, `judge` is `included` or `excluded`: whether the limit counted it. |
| `sameError` | Incomplete: the first trials all failed the same way. Parameters `trials` and `error`. |
| `errorRate` | Incomplete: too many trials ended with an error. Parameters `errors`, `trials`, `percent` and `allowedPercent`. |
| `strong` | Strength. Parameters `id` (dimension or sub-dimension), `compliant`, `cases` and `confidence`. |
| `weak` | Weakness. Parameters `id`, `score`, `compliant`, `cases` and `confidence`. |
| `weakFrom` | Weakness that starts at a load. Parameters `id`, `parameter`, `value`, `compliant`, `trials` and `threshold`. |
| `toolsUnsupported` | Warning: the model has no tool calling. Parameter `cases`, the cases left out. |
| `nothingApplicable` | Warning: no selected case applies to the subject. No parameters. |
| `nothingEnabled` | Warning: the profile turns every selected template off. No parameters. |
| `trialsRepeated` | Warning: errored trials ran again. Parameter `trials`. |
| `judgeFailed` | Warning: the judge failed. Parameters `failed`, `judged` and `error`. |
| `tokensEstimated` | Warning: the subject reports no usage, so token counts are estimates. No parameters. |
| `suiteMissing` | Warning of a replay: a suite is gone. Parameter `suite`. |
| `suiteChanged` | Warning of a replay: a suite is not the one of the run. Parameters `suite`, `from` and `to`, its versions. |
| `suiteChangesVersion` | Warning: changes of a built-in suite were made for another version of it. Parameters `suite`, `from` and `to`. |
| `suiteChangesMissing` | Warning of a replay: the changes of a built-in suite are gone, so its changed tests keep their original grades. Parameter `suite`. |
| `suitePhrasesAdded` | Warning: phrase lists of your own add entries to lists that a built-in suite uses, so its replies can be graded differently. Parameters `suite` and `lists` (ids with commas between them). |
| `suitePhrasesMissing` | Warning of a replay: these entries are gone, so the cases of the built-in suite keep their original grades. Parameter `suite`. |
| `replayed` | Warning: stored conversations were graded again. Parameter `runId`. |
| `replayLeftOut` | Warning of a replay: judged cases of the run have no reply to grade. Parameter `cases`. |
| `subDimensionShort` | Warning: too few distinct cases. Parameters `subDimension`, `cases` and `target`. |
| `dimensionShort` | Warning: too few distinct cases. Parameters `dimension`, `cases` and `target`. |
| `dimensionEmpty` | Warning: no case applies with these settings. Parameter `dimension`. |
| `judgesMissing` | Warning of a plan: judges the profile names are not there. Parameter `judges`. |
| `samplingUnsupported` | Warning: the model takes no temperature or top-p. Parameters `model` and `settings`. |
| `journalFailed` | Warning: the run cannot be resumed. Parameter `error`. |
| `graderUnknown` | Warning: a suite names a grader that does not exist. Parameters `case` and `grader`. |
| `graderFailed` | Warning: a grader failed. Parameters `case`, `grader` and `error`. |
| `stepNotEnabled` | Warning: a step has its input, but the profile does not turn it on. Parameters `step` (`performance` or `packs`) and `property`. |
| `stepNotGiven` | Warning: the profile turns a step on that has no input. Parameters `step` and `property`. |
| `stepLeftOut` | Warning: the program that started the run left the step out. Parameters `step` and `error`, its reason as text. |
| `stepSkipped` | Warning: a step did not run because the run had stopped. Parameters `step` and `reason` (`canceled`, `runTimeLimit` or `budgetReached`). |
| `stepStopped` | Warning: a step was stopped before it ended. Parameter `step`. |
| `stepFailed` | Warning: a step failed. Parameters `step` and `error`. |
| `stepIncomplete` | Warning: a step has results, but not all of them. Parameters `step` and `error`. |
| `telemetryIncomplete` | Warning: telemetry was lost. Parameters `records` and `contents`, the records without their content. |
| `casesAboveWindow` | Warning of a run and of a plan: cases were left out, because they do not fit the context window of the model with room for a reply. Parameters `cases`, `window` (tokens) and `source`. |
| `promptsCut` | Warning: the endpoint read only a part of the prompt of some cases, so they are not graded. Parameter `cases`. |
| `workloadAboveMaxContext` | Reason of a performance result: a workload was skipped, because it needs more context than the setting maxContextTokens. Parameters `needed` and `limit`. |
| `workloadAboveEndpointContext` | Reason of a performance result: a workload was skipped, because it needs more context than the endpoint reports. Parameters `needed`, `limit` and `source`. |
| `workloadAboveConcurrency` | Reason of a performance result: a workload was skipped, because it needs more simultaneous requests than are allowed. Parameters `needed` and `limit`. |
| `measurementCanceled` | Reason of a performance result: canceled. No parameters. |
| `measurementTimeLimit` | Reason of a performance result: a time limit was reached. Parameters `setting` (`stepTimeoutSeconds` or `runTimeoutSeconds`) and `seconds`. |
| `measurementNotAlone` | Warning of a performance result: the limiter could not keep other work off the host. No parameters. |
| `measurementShared` | Warning of a performance result: requests waited for other work on the same host. Parameters `waitMs` and `workloads`, the number of workloads whose rates are missing for that reason. `runs` has the ids of the runs that it waited for, separated by a comma and a space, at most 10. It is there only when runs of the same `ConcurrencyRequest.Group` are known, on a server those of the same tenant. |
| `measurementNothingSucceeded` | Reason of a performance result: the first iterations all failed. Parameters `failures` and `error`. |
| `endpointNotReached` | Reason of a performance result: the endpoint cannot be reached at all. Parameters `attempts` and `error`. |
| `workloadFailuresInARow` | Reason of a performance result: a workload stopped, because too many iterations failed in a row. Parameters `failures` and `error`. |
| `workloadIterationsMissing` | Reason of a performance result: not every iteration of a workload ran. No parameters. |
| `workloadNoSuccess` | Reason of a performance result: no request succeeded. No parameters. |
| `workloadsAllSkipped` | Reason of a performance result: every workload was skipped. No parameters. |
| `timeoutsNoSuccess` | Reason of a performance result: there are no timeouts to suggest, because no measured request succeeded. No parameters. |
| `timeoutsMaybeShort` | Warning of a performance result: some requests timed out and are not part of the suggested timeouts. No parameters. |
| `contextNotSupported` | Reason of a performance result: Waffle cannot ask this kind of subject for its context size. Parameter `provider`, or the way the subject is reached when it has no provider. |
| `contextNotReported` | Reason of a performance result: the endpoint answers, but does not report a context size. Parameter `model`, empty when it is not known. |
| `contextNotReached` | Reason of a performance result: the endpoint could not be reached to ask for its context size. Parameter `error`. |
| `contextNoAnswer` | Reason of a performance result: the endpoint did not answer the question for its context size in time. Parameter `seconds`. |
| `contextReportedSmaller` | Warning of a performance result: the endpoint reports less context than the setting maxContextTokens. Parameters `reported` and `configured`. |
| `firstOutputStreamingOff` | Warning of a performance result: there are no first-output times, because streaming was turned off. No parameters. |
| `firstOutputNotStreamed` | Warning of a performance result: there are no first-output times, because the endpoint refused streaming or did not stream. No parameters. |
| `firstOutputNotMeasured` | Warning of a performance result: there are no first-output times, because the subject does not measure them or sent no output. No parameters. |
| `outputTokensEstimated` | Warning of a performance result: the endpoint did not report every number of output tokens, so some rates rest on estimates. No parameters. |
| `inputSizeDiffers` | Warning of a performance result: the endpoint counted clearly more or fewer input tokens than a workload aimed for. Parameters `workload`, `target` and `counted`. |
| `samplingSeedUnsupported` | Warning: the sampling seed is not sent to a model, because its subject does not support one. Parameter `model`. |
| `emptyAnswers` | Warning: most answers of the subject were empty. Parameters `empty` and `answers`. |
| `budgetTight` | Warning of a plan: the estimate is near or above a limit. Parameters as in `budgetReached`, with the estimate as the use. |
| `judgeUnpriced` | Warning of a run and of a plan: there is a cost limit that counts the judge, but the judge has no prices, so its cost cannot count. Its tokens and requests still do. Parameter `model`, the judge. |
| `compareUnmatched` | Comparison: some cases are only in one report. Parameter `cases`. |
| `compareSeeds` | Comparison: the reports have different seeds. Parameters `baseline` and `candidate`. |
| `compareTooFewCases` | Comparison: some dimensions have so few matched cases that no change could be significant. Parameters `few`, `dimensions` and `needed`. |
| `compareSettings` | Comparison: settings that can change scores differ. Parameters `kind` (`sampling`, `tool`, `judging` or `streaming`) and `settings`, each as `name: baseline / candidate`. |
| `compareSuiteVersion` | Comparison: a suite has another version. Parameters `suite`, `baseline` and `candidate`. |
| `compareSuiteContent` | Comparison: a suite has other content under the same version. Parameter `suite`. |

## Markdown

1. A bold `INCOMPLETE RUN` banner, when the run is incomplete. It is always the first line.
2. Title and a provenance table: run id, start, duration, Waffle version and commit, access, endpoint, model and served
   model, auth mode and source, tools, sampling, judge, selection, settings, suites, configuration hash, machine and
   the redacted command line. Subject notes follow as quotes, then warnings.
3. The dimension table: score, 95% interval, cases, confidence label and trial agreement; then the overall score.
4. Strengths and weaknesses.
5. One section per dimension: a summary line with the confidence reasons, the sub-dimension table (score, interval,
   cases, confidence, trap and control means), curves, grids, calibration metrics, and the five worst cases with their
   failing checks and evidence.
6. Not applicable and not graded items, with reasons.
7. The performance and packs steps, each with its warnings, when they ran. They are no part of the score.
8. Usage and cost.

Table cells escape `|`. Generated text contains no em dashes.

## Redaction

Secret values (API keys, header values) are always replaced by `***` everywhere in the report, including transcripts
and the recorded command line. `--redact-endpoint` also replaces the endpoint host with `***`, keeping the scheme,
port and path, and leaves out the name of the computer. Telemetry never holds that name. Paths, such as those of suite
folders, stay and can hold the name of a user, so read a report before you publish it.

## Reading reports

`JsonReportWriter.Deserialize` and `ReadFileAsync` (and every CLI command that reads a report) reject JSON that is not a
Waffle report: it must be an object with a string `schemaVersion` starting with `1.` and a non-empty `runId`.

A dimension in which no trial was graded (every trial errored) has a null `score`, `low` and `high` rather than 0.
