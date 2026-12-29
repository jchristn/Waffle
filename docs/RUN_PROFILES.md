# Run profiles

A run profile is a JSON file with the settings of a run: how many cases and trials, sampling, tools, time limits,
concurrency, judging and budgets. It can give a setting for the whole run, for one step, or for a single dimension,
sub-dimension or template. Use one to repeat a run exactly, or to share how a team evaluates.

A run profile says how to test. The subject profiles of `waffle profile` say what to test (endpoint, model, key
variable), so the two are separate commands and files.

## Contents

1. [Use a profile](#use-a-profile)
2. [The file](#the-file)
3. [Which value applies](#which-value-applies)
4. [Settings](#settings)
5. [How some settings work](#how-some-settings-work)
6. [Profiles that come with Waffle](#profiles-that-come-with-waffle)
7. [Reports, the configuration hash and comparisons](#reports-the-configuration-hash-and-comparisons)
8. [In the library](#in-the-library)

## Use a profile

```bash
waffle run-profile list
waffle run-profile show standard
waffle run-profile validate team.json
waffle run-profile resolve team.json --trials 2
waffle run --model qwen3:8b --run-profile team.json --dry-run
waffle run --model qwen3:8b --run-profile team.json
```

The value of `--run-profile` is a file, or a name. A name is looked up in the `run-profiles` folder of the
configuration folder first (`~/.config/waffle/run-profiles/<name>.json`), then among the profiles that come with Waffle.

`validate` prints every problem with its place in the file, and also checks the names of dimensions, sub-dimensions
and templates against the suites. Add `--suite-dir` for your own suites. `resolve` prints the value of every setting
that is not a default, and where it comes from; `--all` adds the defaults and `--format json` prints JSON.

## The file

```json
{
  "schemaVersion": "1.0",
  "name": "team",
  "description": "Weekly run: more trials where answers vary.",
  "selection": ["quick", "-grounding"],
  "defaults": { "trials": 3, "maxRetries": 6 },
  "steps": {
    "behavior": {
      "minCases": 60,
      "concurrency": 8,
      "trialTimeoutSeconds": 300,
      "limits": { "maxTokens": 5000000 },
      "dimensions": { "reasoning": { "trials": 5, "maxTokens": 8000 } },
      "subDimensions": { "tools.selection": { "concurrency": 2 } },
      "templates": { "output.json.bare": { "enabled": false } }
    },
    "judging": { "votes": 3, "votePolicy": "majority" }
  }
}
```

| Field | Meaning |
|---|---|
| `schemaVersion` | `1.0`. Optional. |
| `name` | Required. |
| `description` | Optional. |
| `selection` | Dimensions, sub-dimensions, templates and presets, as in `--dimensions`. Used when the run gives none. When neither gives one, `quick` runs, in the tool, the REST interface and MCP. |
| `defaults` | Settings for every step that uses them, judging included. |
| `steps` | `behavior` (the cases), `judging` (the judge's requests), `performance` and `packs`. |
| `dimensions`, `subDimensions`, `templates` | Inside `behavior` and `judging`: settings by id. |
| `probes` | Inside `performance`: settings by probe. |
| `packs`, `tasks` | Inside `packs`: settings by pack and task. |

Unknown fields, settings in a place that does not take them, and values out of range are errors. Nothing is sent to a
model until the profile is valid. `schemas/waffle-run-profile-1.0.schema.json` gives completion in editors: add
`"$schema": "<path or URL>"` at the top.

### Which steps run

| Command | Steps |
|---|---|
| `waffle run`, `waffle resume` | The cases with judging, then `performance`, then `packs`. |
| TUI | The cases, then `performance`. It leaves packs out, with a warning. |
| `waffle perf` | `performance` only. |
| `waffle pack run` | `packs` only. |
| Server and runners | The cases, then `performance`. Then the packs that the run names. `steps` of the request chooses: `["packs"]` runs the packs without any case, `["performance"]` only measures. |

A step runs when the profile has it and does not set `enabled` to `false`. The two extra steps start after the cases are
scored. They never change a score, the configuration hash or an exit code: a failed task, a failed measurement or a step
that could not run is a result or a warning in the report. If the behavior step is off, the run has no cases and no
scores, and only the other steps run.

- **Packs run commands on your computer**, so `waffle run` asks for the same permission as `waffle pack run`:
  `--allow-commands`. It prints the commands and the content hash first. Without the option the step is skipped with a
  warning and the rest of the run goes on. A pack whose selected tasks run no commands needs no permission.
- `--pack <pack>` or `--pack <pack>/<task>`, repeatable, names what to run. Without it, the packs that the `packs` step has
  settings for run, whole. When there are none, the step is skipped with a warning.
- Packs need an agent (`--access harness`). Performance measures single requests and needs a model, not an agent. A
  profile may turn on both; the one that does not fit the subject is skipped with a warning.
- `--max-cost-usd`, `--max-tokens-total` and `--max-requests` apply to each step separately: with a limit of 5 dollars, the
  cases, the measurements and the packs may each use 5. `--max-context` also applies to the measurements. The other
  options of the run, such as `--trials` and `--concurrency`, are for the cases only. Set those of the steps in the profile.
- On the server and on runners, the limits of a run hold for the cases and the measurements together.
- `--dry-run` lists what each step would do.

In the library, `RunAsync` runs a step when the profile turns it on and the request has `Performance` or `Packs`.
`EvaluationRequest.SkippedSteps` gives the reason when your application leaves one out.

## Which value applies

From strongest to weakest:

1. The template's value.
2. The sub-dimension's value.
3. The dimension's value.
4. A value given for the run: an option of `waffle run`, or a property set on `EvaluationRequest`.
5. The step's value.
6. The value in `defaults`.
7. The built-in default.

So `--trials 2` replaces the trials of `defaults` and of the step, and a dimension that asks for 5 keeps its 5. Only
options you give count; with a run profile there is no default depth. Variants and case targets are two ways to say how
many cases there are: of the two, the one from the stronger place applies.

For judging, the run can give votes, the vote policy, streaming and the time limits. Sampling, retries and the rate
limit given for a run describe the subject, so they never change how the judge is called.

## Settings

"Result" says whether the setting is part of the configuration hash, because it can change scores.

#### Run

| Setting | Values | Default | Steps | Scopes | Result | Meaning |
|---|---|---|---|---|---|---|
| `seed` | any whole number | none | behavior | run | yes | Case generation seed. Drawn at random when absent. |

#### Iterations

| Setting | Values | Default | Steps | Scopes | Result | Meaning |
|---|---|---|---|---|---|---|
| `trials` | 1 to 50 | 3 | behavior, packs | run, step, dimension, sub-dimension, template, pack, task | yes | Times each case or task runs. |
| `warmupIterations` | 0 to 100 | 1 | performance | run, step, probe | yes | Unmeasured requests sent before a probe is measured. |
| `repetitions` | 1 to 10000 | 5 | performance | run, step, probe | yes | Measured requests per probe and workload. |

#### Cases

| Setting | Values | Default | Steps | Scopes | Result | Meaning |
|---|---|---|---|---|---|---|
| `variants` | 1 to 50 | none | behavior | run, step, dimension, sub-dimension, template | yes | Fixed number of variants per template. Replaces the case targets where it is given. |
| `minCases` | 1 to 5000 | 60 | behavior | run, step, dimension | yes | Distinct applicable cases wanted per dimension. |
| `minCasesPerSubDimension` | 0 to 1000 | 0 | behavior | run, step, dimension, sub-dimension | yes | Distinct applicable cases wanted per sub-dimension. |
| `maxVariantsPerTemplate` | 1 to 10000 | 500 | behavior | run, step, dimension, sub-dimension, template | yes | Most variants a template may be asked for while reaching a target. |
| `enabled` | true or false | true | all | step, dimension, sub-dimension, template, probe, pack, task | yes | Whether this part of the run is included. |

#### Time

| Setting | Values | Default | Steps | Scopes | Result | Meaning |
|---|---|---|---|---|---|---|
| `attemptTimeoutSeconds` | 1 to 7200 | none | all | run, step, dimension, sub-dimension, template, probe, pack, task | yes | Longest one request may take. The subject's own timeout applies when absent. |
| `firstOutputTimeoutSeconds` | 1 to 7200 | none | behavior, judging, performance | run, step, dimension, sub-dimension, template, probe | yes | Longest wait for the first output of a streamed response. |
| `idleTimeoutSeconds` | 1 to 7200 | none | behavior, judging, performance | run, step, dimension, sub-dimension, template, probe | yes | Longest silence between two parts of a streamed response. |
| `trialTimeoutSeconds` | 1 to 86400 | none | behavior, packs | run, step, dimension, sub-dimension, template, pack, task | yes | Longest one trial may take, including its tool calls and retries. |
| `stepTimeoutSeconds` | 1 to 604800 | none | behavior, performance, packs | run, step | no | Longest a step may take. The run is marked incomplete when it is reached. |
| `runTimeoutSeconds` | 1 to 604800 | none | behavior, performance, packs | run | no | Longest the run may take. The run is marked incomplete when it is reached. |
| `onTrialTimeout` | `error`, `fail` | error | behavior, packs | run, step, dimension, sub-dimension, template, pack, task | yes | error records a timed out trial as an error, which counts toward the error rate. fail records it as a failed trial. |

#### Sampling

| Setting | Values | Default | Steps | Scopes | Result | Meaning |
|---|---|---|---|---|---|---|
| `temperature` | 0 to 2 | none | behavior, judging, performance | run, step, dimension, sub-dimension, template, probe | yes | Sampling temperature. Provider default when absent. |
| `topP` | 0 to 1 | none | behavior, judging, performance | run, step, dimension, sub-dimension, template, probe | yes | Nucleus sampling. Provider default when absent. |
| `maxTokens` | 1 to 2147483647 | none | behavior, judging, performance | run, step, dimension, sub-dimension, template, probe | yes | Most output tokens per response. Provider default when absent. |
| `reasoningEffort` | text | none | behavior, judging, performance | run, step, dimension, sub-dimension, template, probe | yes | Reasoning effort, passed through to providers that support it. |
| `samplingSeed` | any whole number | none | behavior, judging, performance | run, step, dimension, sub-dimension, template, probe | yes | Seed sent to providers that support one. |

`samplingSeed` is the seed of the first trial of a case. Every further trial sends the next number, because with the same seed a provider can give the
same answer again. Without it no seed is sent.

#### Tools

| Setting | Values | Default | Steps | Scopes | Result | Meaning |
|---|---|---|---|---|---|---|
| `toolMode` | `auto`, `native`, `off` | auto | behavior | run, step, dimension, sub-dimension, template | yes | Whether tools are offered to the subject. |
| `maxToolIterations` | 1 to 100 | 12 | behavior | run, step, dimension, sub-dimension, template | yes | Most rounds of tool calls per turn. |

#### Context

| Setting | Values | Default | Steps | Scopes | Result | Meaning |
|---|---|---|---|---|---|---|
| `maxContextTokens` | 1024 to 2000000 | 32768 | behavior, performance | run, step, dimension, sub-dimension, template, probe | yes | Largest prompt to generate. |

#### Reliability

| Setting | Values | Default | Steps | Scopes | Result | Meaning |
|---|---|---|---|---|---|---|
| `maxRetries` | 0 to 20 | 4 | all | run, step, dimension, sub-dimension, template, probe, pack, task | no | Retries of a transient failure. |
| `retryBaseDelayMs` | 0 to 60000 | 1000 | all | run, step, dimension, sub-dimension, template, probe, pack, task | no | First retry delay. It doubles for each further retry. |
| `maxErrorRate` | 0 to 1 | 0.05 | behavior | run, step | no | Error rate above which the run is marked incomplete. |
| `stopAfterIdenticalErrors` | 0 to 1000 | 5 | behavior | run, step | no | Stop when this many first trials fail with the same error. 0 never stops. |

#### Throughput

| Setting | Values | Default | Steps | Scopes | Result | Meaning |
|---|---|---|---|---|---|---|
| `concurrency` | 1 to 64 | 4 | behavior, performance, packs | run, step, dimension, sub-dimension, template, probe, pack, task | no | Trials that run at the same time within this scope. |
| `requestsPerMinute` | 1 to 100000 | none | all | run, step, dimension, sub-dimension, template, probe, pack, task | no | Request rate limit within this scope. |
| `pauseBetweenTrialsMs` | 0 to 600000 | 0 | behavior, performance, packs | run, step, dimension, sub-dimension, template, probe, pack, task | no | Wait after each trial before its place is given to the next. |

#### Judging

| Setting | Values | Default | Steps | Scopes | Result | Meaning |
|---|---|---|---|---|---|---|
| `judge` | text | none | judging | run, step, dimension, sub-dimension, template | yes | Name of the judge to use. The run's main judge when absent. |
| `votes` | 1 to 15 | 1 | judging | run, step, dimension, sub-dimension, template | yes | Independent verdicts per rubric check. Must be odd. |
| `votePolicy` | `majority`, `unanimous` | majority | judging | run, step, dimension, sub-dimension, template | yes | How votes become one verdict. |

#### Performance

| Setting | Values | Default | Steps | Scopes | Result | Meaning |
|---|---|---|---|---|---|---|
| `inputTokens` | list of 1 to 2000000 | 4000, 32000 | performance | run, step, probe | yes | Input sizes to measure. |
| `outputTokens` | 1 to 100000 | 256 | performance | run, step, probe | yes | Output tokens to ask for. |
| `concurrencyLevels` | list of 1 to 1024 | 1, 2, 4 | performance | run, step, probe | yes | Simultaneous requests to measure in the concurrency probe. |

#### Capture

| Setting | Values | Default | Steps | Scopes | Result | Meaning |
|---|---|---|---|---|---|---|
| `telemetryLevel` | `summary`, `standard`, `full` | standard | all | run, step | no | How much telemetry is recorded. |
| `captureContent` | true or false | none | all | run, step, dimension | no | Record request and response bodies. On at the full level unless turned off. |
| `streaming` | `off`, `auto`, `on` | off | behavior, judging, performance | run, step, dimension, sub-dimension, template, probe | yes | Ask for streamed responses, which first-output times need. |

#### Limits

| Setting | Values | Default | Steps | Scopes | Result | Meaning |
|---|---|---|---|---|---|---|
| `limits.maxTokens` | 1 to 9000000000000000 | none | behavior, performance, packs | run, step | no | Most input and output tokens in total. |
| `limits.maxCostUsd` | 0 to 1000000000 | none | behavior, performance, packs | run, step | no | Most estimated cost in total. Needs prices. |
| `limits.maxRequests` | 1 to 9000000000000000 | none | behavior, performance, packs | run, step | no | Most requests in total, retries included. |
| `limits.includeJudge` | true or false | true | behavior, packs | run, step | no | Whether the limits count the judge too, its cost at its own prices. |

## How some settings work

**Concurrency and rate limits.** The run's limit covers everything. A limit on a dimension, sub-dimension or template
applies inside it as well. A trial takes its place in the narrowest scope first and waits there without holding a place
in the wider ones, so a full template never blocks the others.

**Trials.** Trials are averaged within a case before cases are combined, so a case with 5 trials weighs as much as one
with 1.

**Time limits.** `attemptTimeoutSeconds` limits one request; reaching it is a transient error and is retried.
`trialTimeoutSeconds` limits a trial with its retries and tool calls. Waiting for a place, a rate limit or the host's
limiter does not count. With `onTrialTimeout` `error` the trial is an error, with `fail` its checks fail. A step or run
that reaches its limit stops; the report is marked incomplete and says why. After a resume, step and run limits start
again.

**Limits.** `limits` counts the requests and tokens of the subject and the judge, retries included. With
`"includeJudge": false` it counts only the subject. The judge's cost uses the judge's own prices; see
[Judging](JUDGING.md#limits-and-the-judge). Each limit follows the `includeJudge` of its place: one in `defaults` can count the
judge while one in a step does not. Results show the totals with and without the judge. Tokens and cost are
checked before each request, with the most it may use; see [Budgets](LIBRARY.md#budgets). Limits in `defaults`
and in a step both apply. A limit given for the run replaces both.

**Judges.** `judge` names a judge. For the `waffle` command that is the saved subject profile of the same name, for
example one made with `waffle profile save strong --provider anthropic --model claude-sonnet-5-6`. In the library it is a
key of `EvaluationRequest.Judges`. An unknown name is an error before anything is sent.

**Votes.** With `votes` above 1 each judged check is asked that many times. `majority` passes with more than half of all
votes, `unanimous` with every vote. A vote that fails counts for neither side; when the rest cannot decide, the check is
not graded. See [Judging](JUDGING.md#votes).

**Temperature.** Some models take no temperature. When a profile sets one for such a model the value is still sent, and
the plan warns.

**Telemetry.** `telemetryLevel` and `captureContent` apply when the run writes a trace: with `--trace`, or with a
`TelemetrySink` in the library. They never change a score or the configuration hash. See [Telemetry](TELEMETRY.md).

## Profiles that come with Waffle

| Name | Purpose |
|---|---|
| `quick`, `standard`, `thorough` | The same runs as `--depth quick`, `standard` and `thorough`. `quick` is a smoke test and never gives a rank. |
| `ranking` | For comparing models: the selection `ranking`, at least 60 cases for each dimension, three trials and the seed 2026. [Validity](VALIDITY.md) has the calculation behind it. |
| `performance` | Settings for the performance step. |
| `packs` | Settings for the packs step. |

To start your own, save one and edit it: `waffle run-profile show standard > team.json`.

## Reports, the configuration hash and comparisons

The JSON report stores the profile (`profile`) and every resolved setting with its origin (`resolvedSettings`). The
Markdown report lists the settings that were given.

The configuration hash changes only for settings that can change results and differ from the default. A run without a
profile, and the same run through a profile, have the same hash. The hash of a run without new settings is the one 0.1.0
computed. A run-level `samplingSeed` and `maxVariantsPerTemplate` were never part of the hash and still are not.

`waffle compare` lists the settings that differ and warns when sampling, tools, judging or streaming differ, because
then the difference in score may not come from the model.

## In the library

```csharp
RunProfile profile = await RunProfileJson.ReadFileAsync("team.json", token).ConfigureAwait(false);
EvaluationRequest request = new EvaluationRequest { Subject = subject, Profile = profile, Trials = 2 };
EvaluationPlan plan = await evaluator.PlanAsync(request, token).ConfigureAwait(false);
foreach (ResolvedSettingInfo s in plan.Settings) Console.WriteLine(s.Step + " " + s.Setting + " = " + s.Value + " (" + s.Origin + ")");
```

A property of the request counts as given once it is set, even to its default value: `Trials = 3` replaces a profile's
trials, and a `Trials` that nobody touched does not. `RunProfileJson.TryParse` collects every problem instead of
throwing, `RunSettingCatalog.All` describes each setting for a form or an editor, and `RunProfileLibrary` has the
profiles that come with Waffle. See [Library](LIBRARY.md#run-profiles-limits-and-journals).
