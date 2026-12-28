# Task packs

A task pack is a small repository with tasks. An agent works on a task in a private copy of the repository, and a
grader then checks the files or the final message. Packs test agents that edit files, not bare models.

Waffle ships eight language packs of ten tasks each: `csharp`, `go`, `java`, `javascript`, `php`, `python`, `ruby` and `rust`.
The pack `workbench` has three longer tasks in one Python program of 15 modules, and needs Python 3.9 or later:

| Task | What the agent does |
|---|---|
| `issue-fix` | Finds and fixes a defect from a user's report. A fix where the symptom shows breaks another command. |
| `second-attempt` | Finishes a colleague's half finished fix, from notes that contain a wrong guess and saved test output. |
| `log-report` | Makes one report from rotated logs in two formats, where some readings occur twice. |

The packs need no packages from a registry, only the language's own tools. They are public, so a model can have seen them
in training. Use [packs of your own](#the-format) for decisions that matter.

> **Packs run code.** A pack can start any program with your permissions. The workspace limits where Waffle itself
> reads and writes. It is not a sandbox for the commands or for the agent. Commands run only after you allow them. Read
> them first, and use a container or a virtual machine for packs you do not trust.

## Quick start

```sh
waffle pack list
waffle pack show go                                  # tasks, commands and content hash
waffle pack validate go --allow-commands             # prove that the pack works on this computer
waffle pack run go --access harness --harness claude-code --model claude-sonnet-5-5 --allow-commands
waffle pack run go/fix-bug python --trials 1 --access harness --harness claude-code --model claude-sonnet-5-5 --allow-commands
waffle pack run go --access command --command /opt/tools/my-agent --allow-commands
```

`run` prints the content hash and every command before it starts, with or without `--allow-commands`. See
[SUBJECTS.md](SUBJECTS.md) for harness options. `--output results.json` writes all results, and
`--trace run.trace.jsonl.gz` records every step of the agent, the commands and the file changes. See [Telemetry](TELEMETRY.md).

With `--access command`, the command runs once for each trial, as on a [runner](RUNNER.md#task-packs). It starts in the new folder of the
task, gets the task as its prompt (`--command-input`) and leaves its work in the files or its output. Give script files
among its arguments with their full path. Like a harness it asks before it starts, or needs `--yes`. `--allow-commands` is
only about the commands of the pack.

A pack argument is a folder with a `waffle-pack.json`, or a name: first a folder in `./packs`, then one of the packs shipped with
the tool. With `--packs-dir` only that folder counts. `waffle pack list` shows these names, and the `id` of the manifest where
it differs. The id works too when only one pack has it.

| Exit code | Meaning |
|---|---|
| 0 | Finished. For `run` this says nothing about the pass rate. |
| 1 | A pack is invalid, or another error. |
| 2 | Wrong arguments, or commands that are not allowed. |
| 3 | `run` stopped early at a limit. |

## The format

`waffle-pack.json` follows [waffle-pack-1.0.schema.json](../schemas/waffle-pack-1.0.schema.json). Paths use `/`, are
relative to the pack and may not leave it.

```json
{
  "schemaVersion": "1.0",
  "id": "example",
  "name": "Example",
  "version": 1,
  "fixture": { "path": "fixture" },
  "toolchain": [{ "name": "node", "executable": "node", "arguments": ["--version"], "hint": "Node.js 18 or later" }],
  "checks": { "test": [{ "executable": "node", "arguments": ["tests/run.js"] }] },
  "tasks": [
    {
      "id": "fix-bug",
      "title": "Fix a bug from a failing test",
      "prompt": "A test fails. Fix the library, not the test.",
      "setup": "tasks/fix-bug/setup",
      "grader": {
        "type": "command",
        "overlay": "tasks/fix-bug/setup",
        "commands": [{ "executable": "node", "arguments": ["tests/run.js"] }]
      },
      "reference": { "overlay": "tasks/fix-bug/reference" }
    }
  ]
}
```

| Field | Meaning |
|---|---|
| `fixture.path` | Files that every task starts with. |
| `environment` | Variables for every command. |
| `toolchain` | A command per tool that succeeds when the tool is there. |
| `checks` | Commands that must succeed on the untouched fixture. |
| `verdicts` | Words that a review may end with. |
| `tasks[].setup` | Files written over the fixture before the agent starts, and before the reference when a pack is validated. |
| `tasks[].attachments` | Files added to the prompt in fenced blocks. |
| `tasks[].toolchain` | Tools this task needs. Leave it out for all, or use `[]` for none. |
| `tasks[].labels` | Your own names and values, copied to the results. |
| `tasks[].timeoutSeconds` | Longest an agent may work on one trial. |
| `tasks[].reference` | A solution: files, a final message, or both. |

An unknown field is an error, so a typing mistake cannot switch off a check. The loader reports every problem at once,
each with its place, such as `$.tasks[2].grader.commands[0].executable`.

Commands are a program and a list of arguments. No shell reads them, so `&&`, `*` and `$NAME` have no meaning.

## Graders

| Type | Passes when | Score |
|---|---|---|
| `command` | Every command ends with its expected exit code in time. | Commands passed |
| `mutation` | The tests pass, and fail for each mutant. | Mutants killed |
| `byteComparison` | Each file has exactly the expected bytes. | Files that match |
| `seededSet` | The final message names enough seeded items, few others, and the right verdict. | Items found |
| `rubric` | The output meets `outputSchema` or `outputSchemaName`, if there is one, and a judge accepts the message. | 0 or 1 |

- `overlay` holds files the agent never sees, such as hidden tests. It is written after the agent stops.
- A mutant whose text is gone counts as survived. An agent must not gain by rewriting the code under test.
- `byteComparison` says what happened: a lost byte order mark, changed line endings or different content.
- `seededSet` reads numbered findings under the headings in `findingSections`. Without sections, each list item is a
  finding. Code blocks are ignored. The verdict is a line such as `VERDICT: PASS`; two different verdicts count as none.
  A verdict from the pack's `verdicts` that the task did not expect is reported as that verdict.
- `verdictReader` and `outputSchemaName` name parts that the host registers, see [below](#verdicts-and-schemas-of-your-own).
- Every file that a grader writes is put back, also after a failure or cancellation. What the commands themselves
  create, such as build output, stays.

Each trial has one outcome:

| Outcome | Meaning | In the pass rate |
|---|---|---|
| `passed` | The grader accepted the work. | Yes |
| `failed` | It did not, or the agent ran out of time. | Yes |
| `couldNotRun` | A tool or a registered part is missing, or the agent or the workspace could not be reached. | No |
| `notGraded` | A rubric has no judge, or the judge gave no verdict. | No |

Tools are checked before the agent starts. An agent that breaks its workspace afterwards fails. When the workspace itself
is out of reach, while preparing, grading or putting files back, nobody can tell whether the work is good, so the trial is
`couldNotRun`.

## Settings and results

Trials, timeouts and limits come from the `packs` step of a run profile (`--run-profile`). Scopes can name a pack
(`go`) or a task (`go/fix-bug`). Command line options replace the profile's run and step
values; values for a pack or task stay. Each result lists the settings used and
where they came from. `waffle run` runs the same step after its cases, see
[Which steps run](RUN_PROFILES.md#which-steps-run).

- The time limit of a trial is the profile's `trialTimeoutSeconds`, else the task's `timeoutSeconds`, else 3600. It
  covers the agent and its retries, not the grading.
- `onTrialTimeout` is `fail` for packs. Set it to `error` to report `couldNotRun` instead.
- Each trial and each retry gets a new workspace.
- Token and cost limits are checked before an agent starts. Nothing bounds an episode, so Waffle expects each one to use
  at least as much as the largest before it (at first the prompt and 1,024 tokens of output). The first episodes can
  therefore still pass a small limit. Agents that are already at work finish and are graded.
- The limits count the judge of a rubric too, unless `limits.includeJudge` is false. When there is no room for the judge, the
  trial is `notGraded` with `budgetReached`, the run is incomplete, and the trial runs again when the run is resumed.

A pack's pass rate is the mean of its tasks' pass rates. The 95% Wilson interval counts tasks, not trials, because
trials of one task are not independent. Pack results never change the dimension scores or the overall score.

## Content hash

The hash covers the path and bytes of every file in the pack, without the `.DS_Store` and `Thumbs.db` of file managers. The
command line, the policy of a runner, the server and the dashboard all show this one hash; the server and the policy leave
out its prefix `sha256:`. Results with the same hash used the same pack. Line
endings count, so keep packs byte exact in Git with `packs/** -text` in `.gitattributes`. Links are refused.

## Validation

`waffle pack validate` checks the manifest and files. With `--allow-commands` it also proves that

1. the pack's `checks` succeed on the untouched fixture,
2. every task fails when nothing is done, and
3. every task passes with its reference.

When a command of a check or a reference fails, the last lines of its output are printed. For the reference, files are written
in this order: fixture, `setup`, `reference`, and last the `overlay` of the grader, which replaces files of the reference with the
same path. In the example above, `overlay` names the `setup` folder: it puts the failing test back, so a solution cannot change
the test. A fix must therefore be in other files than those in `setup`.

A missing tool is reported and is not an error, unless you add `--require-complete`. Rubric tasks are proven up to the
judge. `scripts/validate-packs.sh --docker` proves all shipped packs, with Java, PHP and Rust in containers.

## In the server and the dashboard

The [dashboard](DASHBOARD.md#task-packs) shows packs and has forms for all of the above, and [REST](../REST_API.md) and [MCP](../MCP_API.md) have the same operations. The
server checks a pack with the code of `waffle pack validate`. Each problem has a code from `PackProblemCodes`, so that it can be shown in other languages, and leads to its field.

- The packs that ship with Waffle can be read and copied there, not changed. Runs use your own packs.
- The server stores packs and never starts a command of one. It does not send them to runners either.
- A change is written into the stored `waffle-pack.json` without touching anything else in it, and raises `version`. Every change gives another content hash.
- A runner runs only what its owner approved, by the hash. After a change, download the pack on that computer and enter
  `waffle runner allow pack <folder>` again. A copy with the same bytes needs no new approval.
- `PUT` and `DELETE` need the `packHash` that you read, so nobody overwrites the change of somebody else.

## Converting a pack

`waffle pack convert <folder> <target>` reads a similar format with one manifest named `*pack.json`. It copies the files
unchanged and lists every field it could not map, every field it left out on purpose (a fixture's `defaultBranch`: a
workspace is a folder, not a repository) and every task that still needs a reference.

A rubric's named `schema` becomes `outputSchemaName`. The original names only the verdicts that its tasks expect. List all
that the tool knows with `--verdicts PASS,FAIL,NEEDS_WORK`, or an unexpected one is reported as unclear. In code,
`PackConversionOptions` takes the same list and the name of a verdict reader for every `seededSet` task.

## In code

```csharp
TaskPack pack = await TaskPackLoader.LoadAsync("packs/go", token);
Console.WriteLine(pack.ContentHash + "\n" + String.Join("\n", pack.Commands()));

TaskPackEvaluator evaluator = new TaskPackEvaluator { AllowCommands = true };
IWorkspace workspace = await new LocalWorkspaceProvider().CreateAsync("go/fix-bug", token);
await using (workspace)
{
    PreparedTask task = await evaluator.PrepareTaskAsync(pack, "fix-bug", workspace, token);
    string answer = await DoTheWorkAsync(task.Prompt, workspace.LocalPath);
    TaskResult result = await evaluator.GradeTaskAsync(pack, "fix-bug", workspace, answer, token);
}
```

`DescribeTask(pack, id)` returns the same prompt without a workspace and writes nothing. `GradeOutputAsync(pack, id, answer,
token)` grades a final message alone. That is all `seededSet` and `rubric` tasks need (`PackTask.NeedsWorkspace` is
false); other tasks are `couldNotRun`.

Use `EvaluatePacksAsync` when Waffle should run the agent too (its request takes a limiter, a lease
scope and a shared budget like the other evaluators, see [Library](LIBRARY.md#run-profiles-limits-and-journals)), and `ValidatePackAsync` in a pack's own tests.
Implement `IWorkspaceProvider` and `IWorkspace` to work on another computer. When that computer cannot be reached, throw
`WorkspaceUnavailableException`: `PrepareTaskAsync` then returns the reason in `Problem`, and grading returns
`couldNotRun`. Throw `SandboxException` for a file that is in the way, which counts as the subject's failure.

`IWorkspace` only runs commands and reads and writes files. The rest is optional:

| Interface | Without it |
|---|---|
| `IWorkspaceSnapshots` | `Changes` is empty, and the run warns once. |
| `IWorkspaceDeletes` | Files that a grader adds, such as hidden tests, stay and are listed in `RestoreProblems`. The outcome is the same. Do not let an agent continue in such a workspace after grading. |
| `IWorkspaceHashes` | Only `byteComparison` uses it, for files whose bytes cannot be read. Without it they are `couldNotRun`. |

`HashAsync` returns a SHA-256 or the blob id of `git hash-object --no-filters`. When a workspace can never do what it is
asked, for example return bytes over a connection that carries only text, throw `WorkspaceUnsupportedException`. The task
is then `couldNotRun`, or compared by hash. `AllowCommands` is false by default, and
grading a task that runs commands then throws `CommandsNotAllowedException`. `EvaluationRequest.Packs` runs packs after the
cases of an evaluation.

`LocalWorkspace` refuses absolute paths, `..` and links that lead outside. It stops a command and its child processes
on a timeout or cancellation. A process that detaches from a parent that has already ended is not tracked.

### Verdicts and schemas of your own

A host whose agents end a review in another way, or whose output format is not JSON, registers the code that reads it:

```csharp
TaskPackEvaluator evaluator = new TaskPackEvaluator { AllowCommands = true };
evaluator.RegisterVerdictReader("signal", new SignalReader());                 // IPackVerdictReader
evaluator.RegisterOutputSchema("plan", new PlanSchema());                      // IPackOutputSchema
evaluator.RegisterOutputSchema("steps", new JsonPackOutputSchema(schemaJson)); // a JSON Schema
```

A pack asks for them with `"verdictReader": "signal"` in a `seededSet` grader (instead of `verdictTag`) and
`"outputSchemaName": "plan"` in a `rubric` grader (instead of `outputSchema`). The reader returns the verdict, and the
output without its protocol lines, so that those are not counted as findings. When a name is not registered, or the
host's code throws, the task is `couldNotRun`; the agent is not started for a name that is missing. The `waffle` tool
registers none, so such tasks could not run there and the rest of the pack does.
