namespace Waffle.Packs
{
    using System;
    using System.Collections.Concurrent;
    using System.Collections.Generic;
    using System.Diagnostics;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Exceptions;
    using Waffle.Hosting;
    using Waffle.Judging;
    using Waffle.Subjects;
    using Waffle.Telemetry;
    using Waffle.Workspaces;

    /// <summary>
    /// Validates task packs, prepares and grades single tasks for a host that does the work itself, and runs whole packs
    /// against an agent. Packs run code, so nothing that runs a command works until <see cref="AllowCommands"/> is set.
    /// Thread safe once configured.
    /// </summary>
    public class TaskPackEvaluator
    {
        private readonly ConcurrentDictionary<string, IPackVerdictReader> _VerdictReaders = new ConcurrentDictionary<string, IPackVerdictReader>(StringComparer.Ordinal);
        private readonly ConcurrentDictionary<string, IPackOutputSchema> _OutputSchemas = new ConcurrentDictionary<string, IPackOutputSchema>(StringComparer.Ordinal);
        private int _ProbeTimeoutSeconds = 60;
        private int _ValidationConcurrency = 4;

        /// <summary>
        /// True when the person responsible has seen the pack's commands and content hash and allows it to run them.
        /// Default false.
        /// </summary>
        public bool AllowCommands { get; set; } = false;

        /// <summary>
        /// Judge for rubric tasks, or null to leave them notGraded. Not disposed here.
        /// </summary>
        public IJudge? Judge { get; set; }

        /// <summary>
        /// Seconds to wait for each tool probe. Default 60, minimum 1, maximum 3600.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">Out of range.</exception>
        public int ProbeTimeoutSeconds
        {
            get { return _ProbeTimeoutSeconds; }
            set { _ProbeTimeoutSeconds = Guard.Range((int?)value, 1, 3600)!.Value; }
        }

        /// <summary>
        /// Tasks validated at the same time. Default 4, minimum 1, maximum 64.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">Out of range.</exception>
        public int ValidationConcurrency
        {
            get { return _ValidationConcurrency; }
            set { _ValidationConcurrency = Guard.Range((int?)value, 1, 64)!.Value; }
        }

        /// <summary>
        /// Register a reader for packs that name it in grader.verdictReader. A task whose reader is not registered is
        /// couldNotRun, before a subject works on it.
        /// </summary>
        /// <param name="name">Name: a letter, then up to 63 letters, digits, dashes and underscores. Case matters.</param>
        /// <param name="reader">Reader. Not null.</param>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        /// <exception cref="ArgumentException">The name is not valid or already registered.</exception>
        public void RegisterVerdictReader(string name, IPackVerdictReader reader)
        {
            ArgumentNullException.ThrowIfNull(reader);
            Register(_VerdictReaders, name, reader);
        }

        /// <summary>
        /// Register an output schema for packs that name it in grader.outputSchemaName. A task whose schema is not registered
        /// is couldNotRun, before a subject works on it.
        /// </summary>
        /// <param name="name">Name: a letter, then up to 63 letters, digits, dashes and underscores. Case matters.</param>
        /// <param name="schema">Schema, such as a <see cref="JsonPackOutputSchema"/>. Not null.</param>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        /// <exception cref="ArgumentException">The name is not valid or already registered.</exception>
        public void RegisterOutputSchema(string name, IPackOutputSchema schema)
        {
            ArgumentNullException.ThrowIfNull(schema);
            Register(_OutputSchemas, name, schema);
        }

        private static void Register<T>(ConcurrentDictionary<string, T> known, string name, T value) where T : class
        {
            Guard.NotBlank(name, nameof(name));
            ArgumentNullException.ThrowIfNull(value);
            if (!PackManifestValidator.IsName(name)) throw new ArgumentException("'" + name + "' must be a word of letters, digits, dashes and underscores.", nameof(name));
            if (!known.TryAdd(name, value)) throw new ArgumentException("'" + name + "' is already registered.", nameof(name));
        }

        private string? Unregistered(PackTask task)
        {
            PackGrader g = task.Grader;
            if (g.Type == PackGraderTypeEnum.SeededSet && g.VerdictReader != null && !_VerdictReaders.ContainsKey(g.VerdictReader)) return "the verdict reader '" + g.VerdictReader + "' is not registered here";
            if (g.Type == PackGraderTypeEnum.Rubric && g.OutputSchemaName != null && !_OutputSchemas.ContainsKey(g.OutputSchemaName)) return "the output schema '" + g.OutputSchemaName + "' is not registered here";
            return null;
        }

        /// <summary>
        /// Check a pack: the manifest and files, then that its checks succeed on the untouched fixture, and that every task
        /// fails untouched and passes with its reference. Without <see cref="AllowCommands"/>, what needs commands is skipped
        /// and the result is not complete.
        /// </summary>
        /// <param name="pack">Pack. Not null.</param>
        /// <param name="workspaces">Creates a workspace per attempt. Not null.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>The result, with every problem found.</returns>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        /// <exception cref="SandboxException">A workspace cannot be created or prepared.</exception>
        /// <exception cref="OperationCanceledException">Canceled.</exception>
        public async Task<PackValidationResult> ValidatePackAsync(TaskPack pack, IWorkspaceProvider workspaces, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(pack);
            ArgumentNullException.ThrowIfNull(workspaces);
            token.ThrowIfCancellationRequested();
            PackValidationResult ret = new PackValidationResult { Pack = pack.Id, ContentHash = pack.ContentHash, Problems = pack.Problems.ToList() };
            if (!pack.IsValid) return ret;

            using (SemaphoreSlim slots = new SemaphoreSlim(ValidationConcurrency, ValidationConcurrency))
            using (CancellationTokenSource stop = CancellationTokenSource.CreateLinkedTokenSource(token))
            {
                Task<List<PackProblem>> checks = SlotAsync(slots, () => CheckFixtureAsync(pack, workspaces, ret, stop.Token), stop.Token);
                List<Task<PackTaskValidation>> tasks = pack.Manifest.Tasks.Select(t => ValidateTaskAsync(pack, t, workspaces, slots, stop.Token)).ToList();
                List<Task> all = new List<Task>(tasks) { checks };
                try
                {
                    await Task.WhenAll(all).ConfigureAwait(false);
                }
                catch
                {
                    // Let the others finish cleaning up before the semaphore goes away.
                    await stop.CancelAsync().ConfigureAwait(false);
                    await Task.WhenAll(all.Select(t => t.ContinueWith(done => done.Exception, CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default))).ConfigureAwait(false);
                    token.ThrowIfCancellationRequested();
                    throw;
                }
                ret.Problems.AddRange(await checks.ConfigureAwait(false));
                for (int i = 0; i < tasks.Count; i++)
                {
                    PackTaskValidation v = await tasks[i].ConfigureAwait(false);
                    ret.Tasks.Add(v);
                    AddProblems(pack.Manifest.Tasks[i], v, "$.tasks[" + i + "]", ret.Problems);
                }
            }
            return ret;
        }

        /// <summary>
        /// Build what a subject is told about a task, without a workspace and without writing a file. Use it to show or send a
        /// prompt, or when the files are in place already.
        /// </summary>
        /// <param name="pack">Valid pack. Not null.</param>
        /// <param name="taskId">Task id.</param>
        /// <returns>The task with its prompt, attachments included. ToolchainChecked is false. Problem says when a part that
        /// the grader names is not registered here.</returns>
        /// <exception cref="ArgumentNullException">Pack is null.</exception>
        /// <exception cref="WaffleConfigurationException">The pack is invalid or has no such task.</exception>
        public PreparedTask DescribeTask(TaskPack pack, string taskId)
        {
            ArgumentNullException.ThrowIfNull(taskId);
            PackTask task = Find(pack, taskId);
            return new PreparedTask
            {
                Pack = pack.Id,
                Task = task.Id,
                ContentHash = pack.ContentHash,
                System = task.System,
                Prompt = TaskPrompt.Build(pack, task),
                Labels = new Dictionary<string, string>(task.Labels, StringComparer.Ordinal),
                TimeoutSeconds = task.TimeoutSeconds,
                Problem = Unregistered(task)
            };
        }

        /// <summary>
        /// Put the files of a task into an empty workspace and build its prompt. When commands are allowed, also look for the
        /// tools it needs, before a subject can change anything they read.
        /// </summary>
        /// <param name="pack">Valid pack. Not null.</param>
        /// <param name="taskId">Task id.</param>
        /// <param name="workspace">Workspace. Not null.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>The prepared task. Problem says when it cannot run on this computer, or that the workspace could not be
        /// reached or cannot do what the task needs.</returns>
        /// <exception cref="ArgumentNullException">Pack or workspace is null.</exception>
        /// <exception cref="WaffleConfigurationException">The pack is invalid or has no such task.</exception>
        /// <exception cref="SandboxException">A file cannot be written.</exception>
        /// <exception cref="OperationCanceledException">Canceled.</exception>
        public async Task<PreparedTask> PrepareTaskAsync(TaskPack pack, string taskId, IWorkspace workspace, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(taskId);
            ArgumentNullException.ThrowIfNull(workspace);
            PackTask task = Find(pack, taskId);
            ArgumentNullException.ThrowIfNull(workspace);
            PreparedTask ret = DescribeTask(pack, taskId);
            try
            {
                await CopyAsync(pack, pack.Manifest.Fixture.Path, workspace, token).ConfigureAwait(false);
                if (task.Setup != null) await CopyAsync(pack, task.Setup, workspace, token).ConfigureAwait(false);
                if (!AllowCommands) return ret;
                Dictionary<string, string> missing = await PackCommandRunner.ProbeAsync(pack, pack.ToolsFor(task), workspace, ProbeTimeoutSeconds, token).ConfigureAwait(false);
                ret.ToolchainChecked = true;
                ret.MissingTools = missing.Keys.ToList();
                ret.Problem ??= MissingText(missing, workspace);
            }
            catch (WorkspaceUnavailableException ex)
            {
                ret.Problem = Unreachable(ex.Message);
            }
            catch (WorkspaceUnsupportedException ex)
            {
                ret.Problem = Unsupported(ex.Message);
            }
            return ret;
        }

        /// <summary>
        /// Grade work that is already in a workspace, whoever did it. Every file the grader changes is put back, also after a
        /// failure or cancellation. Build output of the commands stays.
        /// </summary>
        /// <param name="pack">Valid pack. Not null.</param>
        /// <param name="taskId">Task id.</param>
        /// <param name="workspace">Workspace with the work. Not null.</param>
        /// <param name="finalOutput">Final message of whoever did the work. Null counts as empty.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>The result. It is couldNotRun when the workspace could not be reached while grading or putting files
        /// back, or cannot do what the grader needs.</returns>
        /// <exception cref="ArgumentNullException">Pack or workspace is null.</exception>
        /// <exception cref="WaffleConfigurationException">The pack is invalid or has no such task.</exception>
        /// <exception cref="CommandsNotAllowedException">The grader runs commands and they are not allowed.</exception>
        /// <exception cref="OperationCanceledException">Canceled; the workspace is restored first.</exception>
        public Task<TaskResult> GradeTaskAsync(TaskPack pack, string taskId, IWorkspace workspace, string? finalOutput, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(taskId);
            ArgumentNullException.ThrowIfNull(workspace);
            return GradeAsync(pack, taskId, workspace, finalOutput, true, null, null, token);
        }

        /// <summary>
        /// Grade a final message without a workspace. That is enough for seededSet and rubric tasks, see
        /// <see cref="PackTask.NeedsWorkspace"/>; other tasks are couldNotRun.
        /// </summary>
        /// <param name="pack">Valid pack. Not null.</param>
        /// <param name="taskId">Task id.</param>
        /// <param name="finalOutput">Final message of whoever did the work. Null counts as empty.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>The same result that <see cref="GradeTaskAsync"/> gives.</returns>
        /// <exception cref="ArgumentNullException">Pack is null.</exception>
        /// <exception cref="WaffleConfigurationException">The pack is invalid or has no such task.</exception>
        /// <exception cref="OperationCanceledException">Canceled.</exception>
        public async Task<TaskResult> GradeOutputAsync(TaskPack pack, string taskId, string? finalOutput, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(taskId);
            PackTask task = Find(pack, taskId);
            token.ThrowIfCancellationRequested();
            Stopwatch watch = Stopwatch.StartNew();
            TaskResult result = NewResult(pack, task, finalOutput ?? "");
            if (task.NeedsWorkspace)
            {
                result.Outcome = TaskOutcomeEnum.CouldNotRun;
                result.Reason = "the grader needs the workspace with the work, not only the final message";
                result.Summary = "needs a workspace";
            }
            else if (!Lacks(task, result)) await GradeMessageAsync(pack, task, finalOutput ?? "", null, null, result, token).ConfigureAwait(false);
            result.GradingMs = watch.ElapsedMilliseconds;
            return result;
        }

        /// <summary>
        /// Run packs against an agent: a new workspace per trial, the agent, then the grader. Trials, timeouts and limits come
        /// from the run profile's packs step.
        /// </summary>
        /// <param name="request">What to run. Not null.</param>
        /// <param name="subject">Agent. Not null and not disposed here.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>The pack section of a report.</returns>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        /// <exception cref="WaffleConfigurationException">A pack is invalid, or a task or scope is unknown.</exception>
        /// <exception cref="CommandsNotAllowedException">A selected task runs commands and they are not allowed.</exception>
        /// <exception cref="OperationCanceledException">Canceled.</exception>
        public Task<PackEvaluation> EvaluatePacksAsync(PackEvaluationRequest request, IEpisodeSubject subject, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(request);
            ArgumentNullException.ThrowIfNull(subject);
            PackEvaluationRequest given = request.Copy();
            given.Settings = TelemetrySetup.ExplicitCopy(request.Settings, request.Telemetry, request.TelemetrySink);
            if (given.RunId == null && given.TelemetrySink != null) given.RunId = "wfk_" + Guid.NewGuid().ToString("N");
            return new PackRun(this, given, subject).RunAsync(token);
        }

        internal async Task<TaskResult> GradeAsync(TaskPack pack, string taskId, IWorkspace workspace, string? finalOutput, bool probe, RequestContext? origin, PackJudging? judging, CancellationToken token)
        {
            PackTask task = Find(pack, taskId);
            ArgumentNullException.ThrowIfNull(workspace);
            if (task.RunsCommands && !AllowCommands) throw NotAllowed(pack, task);
            token.ThrowIfCancellationRequested();
            string output = finalOutput ?? "";
            Stopwatch watch = Stopwatch.StartNew();
            TaskResult result = NewResult(pack, task, output);
            if (Lacks(task, result)) return result;
            WorkspaceRestorer files = new WorkspaceRestorer(workspace);
            try
            {
                string? missing = !task.RunsCommands || !probe ? null
                    : MissingText(await PackCommandRunner.ProbeAsync(pack, pack.ToolsFor(task), workspace, ProbeTimeoutSeconds, token).ConfigureAwait(false), workspace);
                if (missing != null)
                {
                    result.Outcome = TaskOutcomeEnum.CouldNotRun;
                    result.Reason = missing;
                    result.Summary = "a tool is missing";
                    return result;
                }
                switch (task.Grader.Type)
                {
                    case PackGraderTypeEnum.Command:
                        await CommandTaskGrader.GradeAsync(pack, task, workspace, files, result, token).ConfigureAwait(false);
                        break;
                    case PackGraderTypeEnum.Mutation:
                        await MutationTaskGrader.GradeAsync(pack, task, workspace, files, result, token).ConfigureAwait(false);
                        break;
                    case PackGraderTypeEnum.ByteComparison:
                        await ByteComparisonTaskGrader.GradeAsync(pack, task, workspace, result, token).ConfigureAwait(false);
                        break;
                    default:
                        await GradeMessageAsync(pack, task, output, origin, judging, result, token).ConfigureAwait(false);
                        break;
                }
            }
            catch (WorkspaceUnavailableException ex)
            {
                NotReached(result, ex.Message);
            }
            catch (WorkspaceUnsupportedException ex)
            {
                result.Outcome = TaskOutcomeEnum.CouldNotRun;
                result.Score = null;
                result.Reason = Unsupported(ex.Message);
                result.Summary = "the workspace cannot do this";
            }
            catch (SandboxException ex)
            {
                // The files were fine when the task was prepared, so what is in the way came from the work itself. Calling
                // it couldNotRun would let a subject leave the pass rate by breaking its own workspace.
                result.Outcome = TaskOutcomeEnum.Failed;
                result.Score = 0;
                result.Reason = "the workspace could not be graded: " + ex.Message;
                result.Summary = "the workspace could not be graded";
            }
            finally
            {
                result.RestoreProblems = await files.RestoreAsync().ConfigureAwait(false);
                if (files.Unreachable != null && result.Outcome != TaskOutcomeEnum.CouldNotRun) NotReached(result, files.Unreachable);
                result.GradingMs = watch.ElapsedMilliseconds;
            }
            return result;
        }

        private static TaskResult NewResult(TaskPack pack, PackTask task, string output)
        {
            return new TaskResult
            {
                Pack = pack.Id,
                Task = task.Id,
                Labels = new Dictionary<string, string>(task.Labels, StringComparer.Ordinal),
                Grader = task.Grader.Type,
                Output = PackOutput.Tail(output, 65536)
            };
        }

        private bool Lacks(PackTask task, TaskResult result)
        {
            string? unregistered = Unregistered(task);
            if (unregistered == null) return false;
            result.Outcome = TaskOutcomeEnum.CouldNotRun;
            result.Reason = unregistered;
            result.Summary = "the host lacks a part of the grader";
            return true;
        }

        private async Task GradeMessageAsync(TaskPack pack, PackTask task, string output, RequestContext? origin, PackJudging? judging, TaskResult result, CancellationToken token)
        {
            PackGrader g = task.Grader;
            if (g.Type == PackGraderTypeEnum.SeededSet) SeededSetTaskGrader.Grade(g, pack.Manifest.Verdicts, g.VerdictReader == null ? null : _VerdictReaders[g.VerdictReader], output, result);
            else await RubricTaskGrader.GradeAsync(pack, task, output, g.OutputSchemaName == null ? null : _OutputSchemas[g.OutputSchemaName], Judge, origin, judging, result, token).ConfigureAwait(false);
        }

        internal static string Unreachable(string message)
        {
            return "the workspace could not be reached: " + message;
        }

        internal static string Unsupported(string message)
        {
            return "the workspace cannot do what this task needs: " + message;
        }

        private static void NotReached(TaskResult result, string message)
        {
            result.Outcome = TaskOutcomeEnum.CouldNotRun;
            result.Score = null;
            result.Reason = Unreachable(message);
            result.Summary = "the workspace could not be reached";
        }

        internal static PackTask Find(TaskPack pack, string taskId)
        {
            ArgumentNullException.ThrowIfNull(pack);
            CheckValid(pack);
            return pack.FindTask(taskId) ?? throw new WaffleConfigurationException("Pack '" + pack.Id + "' has no task '" + taskId + "'. Tasks: " + String.Join(", ", pack.Manifest.Tasks.Select(t => t.Id)) + ".");
        }

        internal static void CheckValid(TaskPack pack)
        {
            ArgumentNullException.ThrowIfNull(pack);
            if (!pack.IsValid) throw new WaffleConfigurationException("Pack '" + pack.Id + "' is invalid: " + String.Join("; ", pack.Problems.Take(5)) + (pack.Problems.Count > 5 ? "; and " + (pack.Problems.Count - 5) + " more" : "") + ".");
        }

        internal static CommandsNotAllowedException NotAllowed(TaskPack pack, PackTask task)
        {
            ArgumentNullException.ThrowIfNull(pack);
            ArgumentNullException.ThrowIfNull(task);
            return new CommandsNotAllowedException("Task '" + pack.Id + "/" + task.Id + "' runs commands. Review them and the content hash " + pack.ContentHash + ", then allow commands.");
        }

        private static async Task<T> SlotAsync<T>(SemaphoreSlim slots, Func<Task<T>> work, CancellationToken token)
        {
            await slots.WaitAsync(token).ConfigureAwait(false);
            try
            {
                return await work().ConfigureAwait(false);
            }
            finally
            {
                slots.Release();
            }
        }

        private static string? MissingText(Dictionary<string, string> missing, IWorkspace workspace)
        {
            return missing.Count < 1 ? null : workspace.HostLabel + " lacks " + String.Join("; ", missing.Values);
        }

        private static async Task CopyAsync(TaskPack pack, string folder, IWorkspace workspace, CancellationToken token)
        {
            foreach (string file in pack.FilesIn(folder)) await workspace.WriteAsync(file, pack.ReadFile(folder + "/" + file), token).ConfigureAwait(false);
        }

        private static void AddProblems(PackTask task, PackTaskValidation v, string path, List<PackProblem> problems)
        {
            if (task.Reference == null) problems.Add(PackProblem.Of(path + ".reference", PackProblemCodes.NotProven, task.Id + " has no reference, so nothing proves that it can be solved"));
            if (v.Baseline != null && v.Baseline.Outcome != TaskOutcomeEnum.Failed && v.Baseline.Outcome != TaskOutcomeEnum.CouldNotRun)
                problems.Add(PackProblem.Of(path, PackProblemCodes.NotProven, task.Id + " is " + Name(v.Baseline.Outcome) + " without any work; it must fail"));
            // A rubric without a judge is as far as validation can go.
            if (v.Reference != null && v.Reference.Outcome != TaskOutcomeEnum.Passed && v.Reference.Outcome != TaskOutcomeEnum.CouldNotRun && v.Reference.Outcome != TaskOutcomeEnum.NotGraded)
                problems.Add(PackProblem.Of(path + ".reference", PackProblemCodes.NotProven, task.Id + " fails with its reference: " + v.Reference.Reason));
            foreach (TaskResult? r in new TaskResult?[] { v.Baseline, v.Reference })
            {
                if (r == null || r.Outcome == TaskOutcomeEnum.CouldNotRun) continue;
                // A file that this workspace cannot delete says nothing about the pack.
                List<string> left = r.RestoreProblems.Where(p => !p.EndsWith(WorkspaceRestorer.CannotDelete, StringComparison.Ordinal)).ToList();
                if (left.Count > 0) problems.Add(PackProblem.Of(path, PackProblemCodes.NotProven, task.Id + " left files changed: " + String.Join("; ", left)));
            }
        }

        private static string Name(TaskOutcomeEnum outcome)
        {
            return outcome == TaskOutcomeEnum.Passed ? "passed" : "not graded";
        }

        private async Task<List<PackProblem>> CheckFixtureAsync(TaskPack pack, IWorkspaceProvider workspaces, PackValidationResult result, CancellationToken token)
        {
            List<PackProblem> ret = new List<PackProblem>();
            PackChecks checks = pack.Manifest.Checks;
            if (!AllowCommands || checks.Build.Count + checks.Test.Count < 1) return ret;
            try
            {
                PackProblem? problem = await RunChecksAsync(pack, checks, workspaces, token).ConfigureAwait(false);
                if (problem != null) ret.Add(problem);
            }
            catch (WorkspaceUnavailableException ex)
            {
                result.ChecksCouldNotRun = Unreachable(ex.Message);
            }
            return ret;
        }

        private async Task<PackProblem?> RunChecksAsync(TaskPack pack, PackChecks checks, IWorkspaceProvider workspaces, CancellationToken token)
        {
            IWorkspace workspace = await workspaces.CreateAsync(pack.Id + "/checks", token).ConfigureAwait(false);
            await using (new WorkspaceScope(workspace, null).ConfigureAwait(false))
            {
                await CopyAsync(pack, pack.Manifest.Fixture.Path, workspace, token).ConfigureAwait(false);
                if ((await PackCommandRunner.ProbeAsync(pack, pack.Manifest.Toolchain, workspace, ProbeTimeoutSeconds, token).ConfigureAwait(false)).Count > 0) return null;
                List<PackCommandOutcome> outcomes = new List<PackCommandOutcome>();
                PackCommandOutcome? stopped = await PackCommandRunner.RunAllAsync(pack, checks.Build, workspace, outcomes, token).ConfigureAwait(false);
                string path = "$.checks.build";
                if (stopped == null)
                {
                    path = "$.checks.test";
                    stopped = await PackCommandRunner.RunAllAsync(pack, checks.Test, workspace, outcomes, token).ConfigureAwait(false);
                }
                return stopped == null ? null : PackProblem.Of(path, PackProblemCodes.NotProven, "fails on the untouched fixture, " + PackCommandRunner.Describe(stopped) + "\n" + stopped.Output);
            }
        }

        private async Task<PackTaskValidation> ValidateTaskAsync(TaskPack pack, PackTask task, IWorkspaceProvider workspaces, SemaphoreSlim slots, CancellationToken token)
        {
            PackTaskValidation ret = new PackTaskValidation { Task = task.Id };
            if (task.RunsCommands && !AllowCommands)
            {
                ret.Skipped = true;
                return ret;
            }
            Task<TaskResult> baseline = SlotAsync(slots, () => AttemptAsync(pack, task, false, workspaces, token), token);
            Task<TaskResult>? reference = task.Reference == null ? null : SlotAsync(slots, () => AttemptAsync(pack, task, true, workspaces, token), token);
            // Wait for both even when one fails, so no attempt outlives this call.
            await Task.WhenAll(baseline, reference ?? baseline).ConfigureAwait(false);
            ret.Baseline = await baseline.ConfigureAwait(false);
            if (reference != null) ret.Reference = await reference.ConfigureAwait(false);
            foreach (TaskResult? r in new TaskResult?[] { ret.Baseline, ret.Reference })
                if (r != null && r.Outcome == TaskOutcomeEnum.CouldNotRun) ret.CouldNotRun = r.Reason;
            return ret;
        }

        private async Task<TaskResult> AttemptAsync(TaskPack pack, PackTask task, bool reference, IWorkspaceProvider workspaces, CancellationToken token)
        {
            try
            {
                return await TryAsync(pack, task, reference, workspaces, token).ConfigureAwait(false);
            }
            catch (WorkspaceUnavailableException ex)
            {
                return new TaskResult { Pack = pack.Id, Task = task.Id, Grader = task.Grader.Type, Outcome = TaskOutcomeEnum.CouldNotRun, Reason = Unreachable(ex.Message) };
            }
        }

        private async Task<TaskResult> TryAsync(TaskPack pack, PackTask task, bool reference, IWorkspaceProvider workspaces, CancellationToken token)
        {
            IWorkspace workspace = await workspaces.CreateAsync(pack.Id + "/" + task.Id, token).ConfigureAwait(false);
            await using (new WorkspaceScope(workspace, null).ConfigureAwait(false))
            {
                PreparedTask prepared = await PrepareTaskAsync(pack, task.Id, workspace, token).ConfigureAwait(false);
                if (prepared.Problem != null && (task.RunsCommands || !prepared.ToolchainChecked)) return new TaskResult { Pack = pack.Id, Task = task.Id, Grader = task.Grader.Type, Outcome = TaskOutcomeEnum.CouldNotRun, Reason = prepared.Problem };
                string output = "";
                if (reference && task.Reference?.Overlay != null) await CopyAsync(pack, task.Reference.Overlay, workspace, token).ConfigureAwait(false);
                if (reference && task.Reference?.Output != null) output = PackText.Decode(pack.ReadFile(task.Reference.Output));
                return await GradeAsync(pack, task.Id, workspace, output, false, null, null, token).ConfigureAwait(false);
            }
        }
    }
}
