namespace Waffle.Server.Core.Runs
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Security.Cryptography;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Cases;
    using Waffle.Catalog;
    using Waffle.Configuration;
    using Waffle.Exceptions;
    using Waffle.Performance;
    using Waffle.Reporting;
    using Waffle.Server.Core.Catalog;
    using Waffle.Server.Core.Database;
    using Waffle.Server.Core.Endpoints;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Errors;
    using Waffle.Server.Core.Events;
    using Waffle.Server.Core.Models;
    using Waffle.Server.Core.Requests;
    using Waffle.Server.Core.Responses;
    using Waffle.Server.Core.Results;
    using Waffle.Server.Core.Security;
    using Waffle.Server.Core.Runners;
    using Waffle.Server.Core.Services;
    using Waffle.Server.Core.Settings;
    using Waffle.Subjects;

    /// <summary>
    /// Plans, starts and controls runs.
    /// </summary>
    public sealed class RunService
    {
        private readonly IDatabase _Database;
        private readonly SubjectService _Subjects;
        private readonly CatalogService _Catalog;
        private readonly ProfileService _Profiles;
        private readonly ReportStore _Reports;
        private readonly ExecutorRouter _Router;
        private readonly RunScheduler _Scheduler;
        private readonly RunnerLeaseStore _Leases;
        private readonly RunResumeCheck _Resume;
        private readonly ServerSettings _Settings;
        private readonly AuditService _Audit;
        private readonly EventHub _Events;
        private readonly WaffleEvaluator _Evaluator = new WaffleEvaluator();

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="database">Database.</param>
        /// <param name="subjects">Subjects.</param>
        /// <param name="catalog">Catalog.</param>
        /// <param name="profiles">Profiles.</param>
        /// <param name="reports">Report store.</param>
        /// <param name="router">Executor router.</param>
        /// <param name="scheduler">Scheduler.</param>
        /// <param name="hub">Connected runners and their leases.</param>
        /// <param name="settings">Settings.</param>
        /// <param name="audit">Audit log.</param>
        /// <param name="events">Events.</param>
        public RunService(IDatabase database, SubjectService subjects, CatalogService catalog, ProfileService profiles, ReportStore reports, ExecutorRouter router, RunScheduler scheduler, RunnerHub hub, ServerSettings settings, AuditService audit, EventHub events)
        {
            _Database = Require.NotNull(database, nameof(database));
            _Subjects = Require.NotNull(subjects, nameof(subjects));
            _Catalog = Require.NotNull(catalog, nameof(catalog));
            _Profiles = Require.NotNull(profiles, nameof(profiles));
            _Reports = Require.NotNull(reports, nameof(reports));
            _Router = Require.NotNull(router, nameof(router));
            _Scheduler = Require.NotNull(scheduler, nameof(scheduler));
            _Leases = Require.NotNull(hub, nameof(hub)).Leases;
            _Resume = new RunResumeCheck(_Database, hub);
            _Settings = Require.NotNull(settings, nameof(settings));
            _Audit = Require.NotNull(audit, nameof(audit));
            _Events = Require.NotNull(events, nameof(events));
        }

        /// <summary>List runs.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="filter">Filter.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Page.</returns>
        public async Task<EnumerationResult<Run>> ListAsync(Caller caller, RunFilter filter, CancellationToken token = default)
        {
            Require.NotNull(caller, nameof(caller));
            Require.NotNull(filter, nameof(filter));
            EnumerationResult<Run> ret = await _Database.Runs.EnumerateAsync(caller.Scope, filter, false, token).ConfigureAwait(false);
            foreach (Run run in ret.Objects) _Scheduler.CountLive(run);
            await _Resume.AddAsync(ret.Objects, token).ConfigureAwait(false);
            await _Database.Runs.AddRatesAsync(ret.Objects, token).ConfigureAwait(false);
            return ret;
        }

        /// <summary>Read a run.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="id">Run.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Run.</returns>
        public async Task<Run> ReadAsync(Caller caller, string id, CancellationToken token = default)
        {
            Require.NotNull(id, nameof(id));
            Require.NotNull(caller, nameof(caller));
            Run ret = _Scheduler.CountLive(await _Database.Runs.ReadAsync(caller.Scope, id, token).ConfigureAwait(false) ?? throw ServerException.NotFound("run", id));
            await _Resume.AddAsync(new List<Run> { ret }, token).ConfigureAwait(false);
            await _Database.Runs.AddRatesAsync(new List<Run> { ret }, token).ConfigureAwait(false);
            return ret;
        }

        /// <summary>Plan a run. Nothing is sent to the model.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="request">Request.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Plan.</returns>
        public async Task<RunPlanResponse> PlanAsync(Caller caller, RunRequest request, CancellationToken token = default)
        {
            Require.NotNull(request, nameof(request));
            Require.NotNull(caller, nameof(caller)).Demand(RoleEnum.TenantAdministrator);
            caller = await InRunTenantAsync(caller, request, token).ConfigureAwait(false);
            RunDraft draft = await DraftAsync(caller, request, null, token).ConfigureAwait(false);
            EvaluationPlan plan = await PlanAsync(draft, 0, token).ConfigureAwait(false);
            string level = Level(draft, false);
            List<RunMessage> warnings = await WarningsAsync(draft, plan, token).ConfigureAwait(false);
            List<RunMessage> measuring = new List<RunMessage>();
            RunPlanPerformance? performance = Performance(draft, warnings, measuring);
            RunPlanPacks? packs = Packs(draft);
            RunPlanResponse ret = new RunPlanResponse
            {
                FactoryTests = draft.Tests.FactoryTests,
                ChangedTests = draft.Tests.Changed,
                Performance = performance,
                Packs = packs,
                Selection = plan.Dimensions,
                Settings = Resolve(draft, level),
                Cases = plan.Cases.Count,
                ApplicableCases = plan.ApplicableCases,
                Trials = plan.Trials,
                EstimatedRequests = plan.EstimatedRequests,
                EstimatedInputTokens = plan.EstimatedInputTokens,
                EstimatedOutputTokens = plan.EstimatedOutputTokens,
                EstimatedCostUsd = plan.EstimatedCostUsd,
                EstimatedJudgeRequests = plan.EstimatedJudgeRequests,
                EstimatedJudgeInputTokens = plan.EstimatedJudgeInputTokens,
                EstimatedJudgeOutputTokens = plan.EstimatedJudgeOutputTokens,
                EstimatedJudgeCostUsd = plan.EstimatedJudgeCostUsd,
                Warnings = plan.Warnings.Concat(warnings.Select(w => w.Text)).ToList(),
                Messages = RunMessage.From(plan.Messages, plan.Warnings).Concat(warnings).Concat(measuring).ToList(),
                Executors = await _Router.OptionsAsync(draft.Work, token).ConfigureAwait(false)
            };
            int trials = Main(draft).Trials ?? 1;
            ret.Dimensions = plan.Dimensions.Select(d => new RunPlanDimension
            {
                Dimension = d,
                Cases = plan.Cases.Count(c => c.Case.Dimension == d),
                ApplicableCases = plan.Cases.Count(c => c.Case.Dimension == d && c.Applicable),
                Trials = plan.Cases.Count(c => c.Case.Dimension == d && c.Applicable) * (long)trials
            }).ToList();
            return ret;
        }

        /// <summary>Create a run and queue it.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="request">Request.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Run.</returns>
        public Task<RunCreated> CreateAsync(Caller caller, RunRequest request, CancellationToken token = default)
        {
            return CreateAsync(caller, request, null, token);
        }

        /// <summary>Start a run again.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="id">Run.</param>
        /// <param name="request">Changes.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>New run.</returns>
        public async Task<RunCreated> CloneAsync(Caller caller, string id, RunCloneRequest request, CancellationToken token = default)
        {
            Require.NotNull(id, nameof(id));
            Require.NotNull(request, nameof(request));
            Require.NotNull(caller, nameof(caller)).Demand(RoleEnum.TenantAdministrator);
            Run parent = await ReadAsync(caller, id, token).ConfigureAwait(false);
            if (parent.RequestDocument == null || parent.Source != RunSourceEnum.Server) throw ServerException.InvalidState(ServerJson.EnumText(parent.State), "Only a run that was started here can be cloned.");
            RunRequest copy = ReadRequest(parent);
            copy.Name = request.Name;
            copy.SubjectId = request.SubjectId ?? copy.SubjectId;
            // A clone runs what its parent ran, also when the parent was stored under another default.
            if (copy.Selection == null || copy.Selection.Count < 1) copy.Selection = parent.Selection.Count > 0 ? parent.Selection : null;
            copy.IdempotencyKey = request.IdempotencyKey;
            Caller owner = caller.InTenant(parent.TenantId);
            await DemandRecordsAsync(owner, copy, parent, token).ConfigureAwait(false);
            return await CreateAsync(owner, copy, parent, token).ConfigureAwait(false);
        }

        /// <summary>The request that starts the same run again.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="id">Run.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Request. A profile that is still the same is named, one that was changed or deleted since comes as a document.</returns>
        public async Task<RunRequest> ReadRequestAsync(Caller caller, string id, CancellationToken token = default)
        {
            Require.NotNull(id, nameof(id));
            Require.NotNull(caller, nameof(caller));
            Run run = await ReadAsync(caller, id, token).ConfigureAwait(false);
            if (run.RequestDocument == null || run.Source != RunSourceEnum.Server) throw ServerException.InvalidState(ServerJson.EnumText(run.State), "Only a run that was started here has a request.");
            RunRequest ret = ReadRequest(run);
            ret.Name = run.Name;
            ret.Labels = run.Labels;
            ret.IdempotencyKey = null;
            if (ret.Selection == null || ret.Selection.Count < 1) ret.Selection = run.Selection.Count > 0 ? run.Selection : null;
            RunProfile? used = ret.Profile == null ? null : RunProfileJson.Parse(ret.Profile.Value.GetRawText());
            // A request that names a measurement of a harness is refused, although a profile may ask for it.
            ret.Steps = PerformanceStep.Names(used, ret.PackIds?.Count > 0, run.SubjectAccess != ServerJson.EnumText(SubjectAccessEnum.Harness));
            if (used == null) return ret;
            Profile? named = run.ProfileId == null ? null : await _Database.Profiles.ReadAsync(TenantScope.For(run.TenantId), run.ProfileId, token).ConfigureAwait(false);
            // What the steps of the request turned on or off is in the steps already.
            string without = PerformanceStep.WithoutChoice(used);
            bool same = named?.Document != null ? PerformanceStep.WithoutChoice(RunProfileJson.Parse(named.Document.Value.GetRawText())) == without : run.ProfileId == null && without == PerformanceStep.WithoutChoice(new RunProfile { Name = PerformanceStep.ChosenName });
            if (!same) return ret;
            ret.Profile = null;
            ret.ProfileId = named?.Id;
            return ret;
        }

        /// <summary>Repeat the judging of a run over its stored conversations.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="id">Run.</param>
        /// <param name="request">Judge.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>New run.</returns>
        public async Task<RunCreated> ReplayAsync(Caller caller, string id, RunReplayRequest request, CancellationToken token = default)
        {
            Require.NotNull(id, nameof(id));
            Require.NotNull(request, nameof(request));
            Require.NotNull(caller, nameof(caller)).Demand(RoleEnum.TenantAdministrator);
            Run parent = await ReadAsync(caller, id, token).ConfigureAwait(false);
            Caller owner = caller.InTenant(parent.TenantId);
            Judge judge = await JudgeAsync(owner, Input.Text(request.JudgeId, "judgeId", true)!, token).ConfigureAwait(false);
            Subject subject = await _Subjects.ReadSubjectAsync(owner, judge.SubjectId, token).ConfigureAwait(false);
            string? problem = await _Reports.ReplayProblemAsync(parent, token).ConfigureAwait(false);
            if (problem != null) throw ServerException.InvalidState(ServerJson.EnumText(parent.State), Explain(problem)).With("reason", problem);
            string hash = Tokens.Hash("replay|" + parent.Id + "|" + judge.Id + "|" + request.Name);
            Run? first = await RepeatedAsync(owner, request.IdempotencyKey, hash, token).ConfigureAwait(false);
            if (first != null) return new RunCreated(first, true);
            RunWork work = new RunWork(parent.TenantId) { JudgeSubject = subject };
            RunExecutorOption option = await _Router.ChooseAsync(work, token).ConfigureAwait(false);
            string name = Input.Text(request.Name, "name", false) ?? Cut(parent.Name + " (judged by " + judge.Name + ")");
            List<TestSet> sets = parent.TestsStored ? RunTests.Of(parent, await _Database.TestSets.ReadOfRunAsync(parent.Id, token).ConfigureAwait(false)).Sets : new List<TestSet>();
            Run run = new Run
            {
                TenantId = parent.TenantId, Name = name, Source = RunSourceEnum.Replay, State = Start(option), ParentRunId = parent.Id, JudgeId = judge.Id, SubjectId = parent.SubjectId, SubjectName = parent.SubjectName, SubjectAccess = parent.SubjectAccess,
                Provider = parent.Provider, Model = parent.Model, Hardware = parent.Hardware, Selection = parent.Selection, Steps = parent.Steps, RecordNames = new Dictionary<string, string>(parent.RecordNames) { [judge.Id] = judge.Name }, Seed = parent.Seed, Trials = parent.Trials, CaseCount = parent.CaseCount, TrialCount = parent.TrialCount, CreatedByUserId = caller.User.Id,
                FactoryTests = parent.FactoryTests, ChangesHash = parent.ChangesHash, ChangedTests = parent.ChangedTests, TestsStored = parent.TestsStored,
                IdempotencyKey = request.IdempotencyKey, RequestHash = hash, QueuedUtc = Require.Now(), Labels = parent.Labels
            };
            return await StoreAsync(owner, run, new List<RunSetting>(), null, sets, token).ConfigureAwait(false);
        }

        /// <summary>Change the name or labels.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="id">Run.</param>
        /// <param name="request">New values.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Run.</returns>
        public async Task<Run> UpdateAsync(Caller caller, string id, RunUpdateRequest request, CancellationToken token = default)
        {
            Require.NotNull(id, nameof(id));
            Require.NotNull(request, nameof(request));
            Require.NotNull(caller, nameof(caller)).Demand(RoleEnum.TenantAdministrator);
            Run run = await ReadAsync(caller, id, token).ConfigureAwait(false);
            run.Name = Input.Keep(request.Name, run.Name, "name");
            run.Hardware = Input.KeepOptional(request.Hardware, run.Hardware);
            run.Labels = Input.Map(request.Labels, run.Labels, "labels", 256);
            if (!await _Database.Runs.UpdateDetailsAsync(run, token).ConfigureAwait(false)) throw ServerException.NotFound("run", id);
            return await ChangedAsync(caller, id, "runUpdated", "run.updated", token).ConfigureAwait(false);
        }

        /// <summary>Delete a run that has ended, is not pinned and is not the run of a baseline. Its comparisons go with it.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="id">Run.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public async Task DeleteAsync(Caller caller, string id, CancellationToken token = default)
        {
            Require.NotNull(id, nameof(id));
            Require.NotNull(caller, nameof(caller)).Demand(RoleEnum.TenantAdministrator);
            Run run = await ReadAsync(caller, id, token).ConfigureAwait(false);
            if (!await _Database.Runs.DeleteEndedAsync(id, token).ConfigureAwait(false))
            {
                run = await ReadAsync(caller, id, token).ConfigureAwait(false);
                if (run.Pinned) throw new ServerException(ErrorCodes.Pinned, "The run is pinned. Unpin it first.");
                if (!RunStates.Ended.Contains(run.State)) throw ServerException.InvalidState(ServerJson.EnumText(run.State), "The run has not ended. Cancel it first.");
                Baseline? baseline = (await _Database.Baselines.EnumerateAsync(TenantScope.For(run.TenantId), new BaselineFilter { RunId = id, MaxResults = 1 }, false, token).ConfigureAwait(false)).Objects.FirstOrDefault();
                throw new ServerException(ErrorCodes.InUse, "The baseline " + (baseline?.Name ?? "of this run") + " uses this run. Delete it or give it another run first.").With("usedBy", baseline?.Id);
            }
            await _Leases.ForgetAsync(id, token).ConfigureAwait(false);
            _Events.Publish("run.deleted", run.TenantId, id, new Dictionary<string, string> { { "id", id } });
            await _Audit.RecordAsync(caller, "runDeleted", "run", id, run.Name, tenantId: run.TenantId, token: token).ConfigureAwait(false);
        }

        /// <summary>Keep the content of a run, or let retention delete it again.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="id">Run.</param>
        /// <param name="pinned">Whether to keep it.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Run.</returns>
        public async Task<Run> PinAsync(Caller caller, string id, bool pinned, CancellationToken token = default)
        {
            Require.NotNull(id, nameof(id));
            Require.NotNull(caller, nameof(caller)).Demand(RoleEnum.TenantAdministrator);
            await ReadAsync(caller, id, token).ConfigureAwait(false);
            await _Database.Runs.SetPinnedAsync(id, pinned, token).ConfigureAwait(false);
            return await ChangedAsync(caller, id, pinned ? "runPinned" : "runUnpinned", "run.updated", token).ConfigureAwait(false);
        }

        /// <summary>Pause a run.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="id">Run.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Run.</returns>
        public async Task<Run> PauseAsync(Caller caller, string id, CancellationToken token = default)
        {
            Require.NotNull(id, nameof(id));
            Require.NotNull(caller, nameof(caller)).Demand(RoleEnum.TenantAdministrator);
            Run run = await ReadAsync(caller, id, token).ConfigureAwait(false);
            if (await _Database.Runs.TransitionAsync(id, RunStates.Waiting, RunStateEnum.Paused, false, token).ConfigureAwait(false) == null)
            {
                if (await _Database.Runs.TransitionAsync(id, new List<RunStateEnum> { RunStateEnum.Running }, RunStateEnum.Pausing, false, token).ConfigureAwait(false) == null) throw Wrong(run, "Only a waiting or running run can be paused.");
                await _Scheduler.SignalAsync(id).ConfigureAwait(false);
            }
            return await ChangedAsync(caller, id, "runPaused", "run.stateChanged", token).ConfigureAwait(false);
        }

        /// <summary>Continue a run.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="id">Run.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Run.</returns>
        public async Task<Run> ResumeAsync(Caller caller, string id, CancellationToken token = default)
        {
            Require.NotNull(id, nameof(id));
            Require.NotNull(caller, nameof(caller)).Demand(RoleEnum.TenantAdministrator);
            Run run = await ReadAsync(caller, id, token).ConfigureAwait(false);
            if (!RunStates.Resumable.Contains(run.State)) throw Wrong(run, "Only a paused, incomplete, failed or cancelled run can be continued.");
            if (run.Resume != null && !run.Resume.Possible) throw Closed(run, run.Resume.Reason!);
            int repeat = run.IncompleteReason == null ? 0 : ServerRunExecutor.TrialsToRepeat(await RunJournalStore.ReadAsync(_Database, run, token).ConfigureAwait(false));
            if (run.State != RunStateEnum.Paused) await _Leases.RestartAsync(run, token).ConfigureAwait(false);
            RunExecutorOption option = await _Router.ChooseAsync(await _Scheduler.WorkAsync(run, token).ConfigureAwait(false), token).ConfigureAwait(false);
            if (await _Database.Runs.TransitionAsync(id, RunStates.Resumable, Start(option), false, token).ConfigureAwait(false) == null) throw Wrong(await ReadAsync(caller, id, token).ConfigureAwait(false), "The run is already on its way.");
            Run ret = await ChangedAsync(caller, id, "runResumed", "run.stateChanged", token, repeat > 0 ? "repeats " + repeat + " errored trials" : null).ConfigureAwait(false);
            ret.TrialsToRepeat = repeat;
            _Scheduler.Wake();
            return ret;
        }

        /// <summary>Stop a run.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="id">Run.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Run.</returns>
        public async Task<Run> CancelAsync(Caller caller, string id, CancellationToken token = default)
        {
            Require.NotNull(id, nameof(id));
            Require.NotNull(caller, nameof(caller)).Demand(RoleEnum.TenantAdministrator);
            Run run = await ReadAsync(caller, id, token).ConfigureAwait(false);
            List<RunStateEnum> idle = new List<RunStateEnum> { RunStateEnum.Queued, RunStateEnum.WaitingForRunner, RunStateEnum.Paused };
            if (await _Database.Runs.TransitionAsync(id, idle, RunStateEnum.Cancelled, false, token).ConfigureAwait(false) == null)
            {
                List<RunStateEnum> busy = new List<RunStateEnum> { RunStateEnum.Running, RunStateEnum.Pausing };
                if (await _Database.Runs.TransitionAsync(id, busy, RunStateEnum.Cancelling, false, token).ConfigureAwait(false) == null) throw Wrong(run, "The run has already ended or is stopping.");
                await _Scheduler.SignalAsync(id).ConfigureAwait(false);
            }
            return await ChangedAsync(caller, id, "runCancelled", "run.stateChanged", token).ConfigureAwait(false);
        }

        internal static RunRequest ReadRequest(Run run)
        {
            return run.RequestDocument!.Value.Deserialize<RunRequest>(ServerJson.Options) ?? throw new InvalidOperationException("The run " + run.Id + " has no request.");
        }

        // Whoever clones a run did not choose its records, so what was deleted since is named, all of it at once.
        private async Task DemandRecordsAsync(Caller caller, RunRequest request, Run parent, CancellationToken token)
        {
            TenantScope scope = TenantScope.For(parent.TenantId);
            List<string[]> gone = new List<string[]>();
            if (request.SubjectId != null && await _Database.Subjects.ReadAsync(scope, request.SubjectId, token).ConfigureAwait(false) == null) gone.Add(new string[] { "subjectId", "subject", request.SubjectId });
            if (!String.IsNullOrWhiteSpace(request.JudgeId) && await _Database.Judges.ReadAsync(scope, request.JudgeId, token).ConfigureAwait(false) == null) gone.Add(new string[] { "judgeId", "judge", request.JudgeId });
            if (!String.IsNullOrWhiteSpace(request.RunnerId) && await _Database.Runners.ReadAsync(scope, request.RunnerId, token).ConfigureAwait(false) == null) gone.Add(new string[] { "runnerId", "runner", request.RunnerId });
            // A run that kept its tests needs no suite any more.
            foreach (string id in parent.TestsStored ? new List<string>() : request.SuiteIds ?? new List<string>()) if (await _Database.Suites.ReadAsync(caller.Scope, id, token).ConfigureAwait(false) == null) gone.Add(new string[] { "suiteIds", "suite", id });
            foreach (string id in request.PackIds ?? new List<string>()) if (await _Database.Packs.ReadAsync(caller.Scope, id, token).ConfigureAwait(false) == null) gone.Add(new string[] { "packIds", "pack", id });
            // A subject that the caller names now is a choice, and not a part of the earlier run.
            gone.RemoveAll(g => g[0] == "subjectId" && g[2] != parent.SubjectId);
            if (gone.Count < 1) return;
            List<string> names = gone.ConvertAll(g => NameIn(parent, g[0], g[2]));
            List<string> sentences = gone.Select((g, i) => "The " + g[1] + " " + names[i] + " of this run was deleted.").ToList();
            ServerException ret = new ServerException(ErrorCodes.ValidationFailed, String.Join(" ", sentences) + " Read the request of the run, choose another and start a new run with it.");
            for (int i = 0; i < gone.Count; i++) ret.Field(gone[i][0], "deleted", sentences[i], "name", names[i]);
            throw ret;
        }

        private static string NameIn(Run run, string field, string id)
        {
            return run.RecordNames.TryGetValue(id, out string? name) ? name : field == "subjectId" && run.SubjectName != null ? run.SubjectName : id;
        }

        private static RunStateEnum Start(RunExecutorOption option)
        {
            return option.Eligible ? RunStateEnum.Queued : RunStateEnum.WaitingForRunner;
        }

        private static ServerException Wrong(Run run, string message)
        {
            return ServerException.InvalidState(ServerJson.EnumText(run.State), message);
        }

        private static ServerException Closed(Run run, RunMessage reason)
        {
            ServerException ret = Wrong(run, reason.Text).With("reason", reason.Code);
            foreach (KeyValuePair<string, string> value in reason.Parameters) ret.With(value.Key, value.Value);
            return ret;
        }

        private static string Cut(string name)
        {
            return name.Length > 256 ? name.Substring(0, 256) : name;
        }

        private string Level(RunDraft draft, bool full)
        {
            List<string> levels = new List<string> { "summary", "standard", "full" };
            ResolvedSettings resolved = RunProfileResolver.Resolve(draft.Profile, draft.Settings, MainStep(draft), null);
            // The evaluator's own default says nothing about this server, so the level of the server counts instead.
            string wanted = resolved.Origins["telemetryLevel"].Rank() < 1 ? _Settings.Runs.TelemetryLevel : resolved.Values.TelemetryLevel ?? _Settings.Runs.TelemetryLevel;
            if (levels.IndexOf(wanted) > levels.IndexOf(_Settings.Runs.TelemetryLevel))
            {
                string field = draft.Settings?.TelemetryLevel != null ? "settings" : draft.Request.ProfileId != null ? "profileId" : "profile";
                throw ServerException.Invalid(field, "outOfRange", "The telemetry level " + wanted + " is above " + _Settings.Runs.TelemetryLevel + ", the highest this server allows.");
            }
            return full && wanted == "full" ? "standard" : wanted;
        }

        // The settings as the run will have them, so that its plan and its configuration agree.
        private static List<ResolvedSetting> Resolve(RunDraft draft, string level)
        {
            List<ResolvedSetting> ret = ProfileService.Resolve(draft.Profile, draft.Settings);
            foreach (ResolvedSetting setting in ret.Where(r => r.Name == "telemetryLevel" && r.Value != level))
            {
                setting.Value = level;
                setting.Origin = SettingOrigins.Server;
                setting.OriginName = null;
            }
            return ret;
        }

        // The step whose settings describe the run: that of the cases, unless the run has only task packs.
        private static RunStepEnum MainStep(RunDraft draft)
        {
            return !PerformanceStep.HasCases(draft.Profile) && draft.Packs.Count > 0 ? RunStepEnum.Packs : RunStepEnum.Behavior;
        }

        private static RunSettings Main(RunDraft draft)
        {
            return RunProfileResolver.Resolve(draft.Profile, draft.Settings, MainStep(draft), null).Values;
        }

        private static RunPlanPacks? Packs(RunDraft draft)
        {
            if (draft.Packs.Count < 1) return null;
            RunPlanPacks ret = new RunPlanPacks();
            for (int i = 0; i < draft.Packs.Count; i++)
            {
                PackOutline outline = draft.Outlines[i];
                List<int> trials = outline.Tasks.Select(t => RunProfileResolver.TaskTrials(draft.Profile, draft.Settings, outline.Id, t)).Where(t => t > 0).ToList();
                ret.Packs.Add(new RunPlanPack { PackId = draft.Packs[i].Id, Name = draft.Packs[i].Name, Tasks = trials.Count, Trials = trials.Sum(t => (long)t) });
            }
            ret.Tasks = ret.Packs.Sum(p => p.Tasks);
            ret.Trials = ret.Packs.Sum(p => p.Trials);
            return ret;
        }

        private static bool JudgesTasks(RunDraft draft)
        {
            return draft.Outlines.Any(o => o.Judged.Any(t => RunProfileResolver.TaskTrials(draft.Profile, draft.Settings, o.Id, t) > 0));
        }

        private async Task<Run> ChangedAsync(Caller caller, string id, string audit, string type, CancellationToken token, string? reason = null)
        {
            Run ret = await ReadAsync(caller, id, token).ConfigureAwait(false);
            _Events.Publish(type, ret.TenantId, id, ret);
            await _Audit.RecordAsync(caller, audit, "run", id, ret.Name, reason, tenantId: ret.TenantId, token: token).ConfigureAwait(false);
            return ret;
        }

        /// <summary>A run belongs to the tenant of its subject, unless the caller works in one tenant.</summary>
        private async Task<Caller> InRunTenantAsync(Caller caller, RunRequest request, CancellationToken token)
        {
            return caller.InTenant(await WriteTenant.OfSubjectAsync(_Database, caller, request.SubjectId, token).ConfigureAwait(false));
        }

        private async Task<Run?> RepeatedAsync(Caller caller, string? key, string hash, CancellationToken token)
        {
            Run? ret = String.IsNullOrEmpty(key) ? null : await _Database.Runs.ReadByIdempotencyKeyAsync(caller.Scope.TenantId!, key, token).ConfigureAwait(false);
            if (ret != null && ret.RequestHash != hash) throw new ServerException(ErrorCodes.IdempotencyMismatch, "The idempotency key was used with another request.").With("runId", ret.Id);
            return ret;
        }

        private async Task<Judge> JudgeAsync(Caller caller, string id, CancellationToken token)
        {
            Judge ret = await _Database.Judges.ReadAsync(TenantScope.For(caller.Scope.TenantId!), id, token).ConfigureAwait(false) ?? throw ServerException.Invalid("judgeId", "notFound", "There is no such judge.");
            return ret.Active ? ret : throw ServerException.Invalid("judgeId", "inactive", "The judge " + ret.Name + " is turned off.", "name", ret.Name);
        }

        private async Task<RunDraft> DraftAsync(Caller caller, RunRequest request, Run? parent, CancellationToken token)
        {
            Require.NotNull(request, nameof(request));
            TenantScope scope = TenantScope.For(caller.Scope.TenantId!);
            string subjectId = Input.Text(request.SubjectId, "subjectId", true)!;
            Subject subject = await _Database.Subjects.ReadAsync(scope, subjectId, token).ConfigureAwait(false) ?? throw ServerException.Invalid("subjectId", "notFound", "There is no such subject.");
            if (!subject.Active) throw ServerException.Invalid("subjectId", "inactive", "The subject " + subject.Name + " is turned off.", "name", subject.Name);
            Judge? judge = String.IsNullOrWhiteSpace(request.JudgeId) ? null : await JudgeAsync(caller, request.JudgeId, token).ConfigureAwait(false);
            Subject? judgeSubject = judge == null ? null : await _Database.Subjects.ReadAsync(scope, judge.SubjectId, token).ConfigureAwait(false);
            string executor = Input.Text(request.Executor, "executor", false) ?? "automatic";
            if (executor != "automatic" && executor != "server" && executor != "runner") throw ServerException.Invalid("executor", "invalid", "`executor` must be automatic, server or runner.");
            string? runnerId = Input.Text(request.RunnerId, "runnerId", false);
            Runner? runner = runnerId == null ? null : await _Database.Runners.ReadAsync(scope, runnerId, token).ConfigureAwait(false) ?? throw ServerException.Invalid("runnerId", "notFound", "There is no such runner.");
            Dictionary<string, string> names = new Dictionary<string, string> { [subject.Id] = subject.Name };
            if (judge != null) names[judge.Id] = judge.Name;
            if (runner != null) names[runner.Id] = runner.Name;
            List<Pack> packs = new List<Pack>();
            foreach (string id in Input.Texts(request.PackIds, new List<string>(), "packIds"))
            {
                Pack pack = await _Catalog.ReadPackAsync(caller, id, token).ConfigureAwait(false);
                if (pack.BuiltIn) throw ServerException.Invalid("packIds", "invalid", "The pack " + pack.Name + " ships with Waffle. Copy it, and run the copy.");
                names[pack.Id] = pack.Name;
                packs.Add(pack.Valid ? pack : throw ServerException.Invalid("packIds", "invalid", "The pack " + pack.Name + " did not pass validation."));
            }
            List<PackOutline> outlines = new List<PackOutline>();
            foreach (Pack pack in packs) outlines.Add(await _Catalog.OutlineAsync(pack, token).ConfigureAwait(false));
            List<string> hashes = outlines.ConvertAll(o => o.Hash);
            RunProfile? profile = await _Profiles.FindAsync(caller, Input.Text(request.ProfileId, "profileId", false), request.Profile, "profile", token).ConfigureAwait(false);
            profile = PerformanceStep.Choose(profile, request.Steps, subject, packs.Count > 0);
            RunSettings? settings = ProfileService.ParseSettings(request.Settings);
            if (settings?.Judge != null) throw ServerException.Invalid("settings", "invalid", "Send the judge of a run as `judgeId`.");
            Dictionary<string, RunJudge> named = await RunJudge.FindAsync(_Database, caller.Scope.TenantId!, profile, token).ConfigureAwait(false);
            string? missing = RunJudge.Names(profile).FirstOrDefault(n => !named.ContainsKey(n));
            if (missing != null) throw ServerException.Invalid(request.ProfileId != null ? "profileId" : "profile", "invalid", "The profile names the judge " + missing + ", which does not exist or is turned off.");
            List<string> selection = Input.Texts(request.Selection, new List<string>(), "selection", 500);
            // An empty list says nothing about what to run, so it is not taken for a default.
            if (request.Selection != null && selection.Count < 1) throw ServerException.Invalid("selection", "required", "`selection` is empty. Name at least one dimension, group or template, or leave the field out to run the profile's selection or `" + DimensionCatalog.DefaultSelection + "`.");
            if (selection.Count < 1) selection = profile?.Selection?.ToList() ?? new List<string>();
            if (selection.Count < 1) selection.Add(DimensionCatalog.DefaultSelection);
            List<string> suiteIds = Input.Texts(request.SuiteIds, new List<string>(), "suiteIds");
            foreach (string id in suiteIds) names[id] = parent != null && parent.TestsStored ? NameIn(parent, "suiteIds", id) : (await _Catalog.ReadSuiteAsync(caller, id, token).ConfigureAwait(false)).Name;
            RunTests tests = parent != null && parent.TestsStored
                ? RunTests.Of(parent, await _Database.TestSets.ReadOfRunAsync(parent.Id, token).ConfigureAwait(false))
                : await RunTests.ReadAsync(_Catalog, caller, suiteIds, parent != null ? FactoryTestsEnum.Original : request.FactoryTests, PerformanceStep.HasCases(profile) ? selection : null, token).ConfigureAwait(false);
            RunWork work = new RunWork(caller.Scope.TenantId!) { Subject = subject, JudgeSubject = named.Values.Select(n => n.Subject).FirstOrDefault(n => n.RunnerOnly) ?? judgeSubject, HasPacks = packs.Count > 0, PackHashes = hashes, HasProfile = profile != null, HasPerformance = PerformanceStep.IsOn(profile) && PerformanceStep.CanMeasure(subject), HasSuites = tests.Sets.Count > 0 || request.SuiteIds?.Count > 0, SuiteNeeds = SuiteNeeds.Of(tests.Sets.SelectMany(s => s.Files.Values)), RunnerBlocker = RunnerOfferBuilder.Blocker(named.Count), Executor = executor, RunnerId = runnerId, RunnerLabels = Input.Texts(request.RunnerLabels, new List<string>(), "runnerLabels") };
            Input.Map(request.Labels, new Dictionary<string, string>(), "labels", 256);
            RunDraft ret = new RunDraft(request, subject, work)
            {
                Judge = judge, JudgeSubject = judgeSubject, Profile = profile, Settings = settings, NamedJudges = named, Selection = selection, Packs = packs, Outlines = outlines, Names = names,
                Tests = tests
            };
            if (MainStep(ret) == RunStepEnum.Packs && !work.HasPerformance && Packs(ret)!.Trials < 1) throw ServerException.Invalid("packIds", "invalid", "The profile turns off every task of these packs, so the run would do nothing.");
            return ret;
        }

        private static string Explain(string problem)
        {
            switch (problem)
            {
                case ReplayProblems.NothingJudged: return "No stored reply of the run has a check for a judge.";
                case ReplayProblems.JudgedLeftOut: return "The run had no judge, so it left out the cases that only a judge can grade. Start a new run with a judge.";
                case ReplayProblems.NoCases: return "The run had no cases, only task packs or measurements, so there is no conversation to judge.";
                case ReplayProblems.ConversationsIncomplete: return "The run kept only some of its conversations. Judging again needs all of them, which a run keeps at the telemetry level `full`.";
                case ReplayProblems.NoReport: return "The run has no report yet.";
                default: return "The run has no stored conversations.";
            }
        }

        // Models are ranked on the same cases, so the selection for rankings has a seed of its own.
        private static bool SaysSeed(RunDraft draft)
        {
            return RunProfileResolver.Resolve(draft.Profile, draft.Settings, RunStepEnum.Behavior, null).Values.Seed != null || (draft.Selection.Count == 1 && draft.Selection[0] == DimensionCatalog.RankingSelection);
        }

        private async Task<EvaluationPlan> PlanAsync(RunDraft draft, int seed, CancellationToken token)
        {
            if (Main(draft).Limits?.MaxCostUsd != null && draft.Subject.InputPricePerMillionTokens == null && draft.Subject.OutputPricePerMillionTokens == null)
            {
                throw ServerException.Invalid("maxCostUsd", "invalid", "A cost limit needs prices. Set inputPricePerMillionTokens and outputPricePerMillionTokens of the subject, or limit the tokens with `maxTokens`.");
            }
            EvaluationRequest request;
            try
            {
                request = EvaluationRequestBuilder.Build(draft.Selection, draft.Profile, draft.Settings, TestSets.Sources(draft.Tests.Sets), draft.Subject);
                // Without a seed in the request, the profile or the selection, plans use this one. A seed given here would override theirs.
                if (!SaysSeed(draft)) request.Seed = seed;
                request.Judge = draft.Judge == null ? null : new PlanJudge(draft.JudgeSubject);
                foreach (KeyValuePair<string, RunJudge> named in draft.NamedJudges) request.Judges[named.Key] = new PlanJudge(named.Value.Subject);
                using ISubject? subject = draft.Subject.Access == SubjectAccessEnum.Api ? SubjectFactory.Create(new SubjectSpec { Access = "api", Provider = draft.Subject.Provider ?? "openai", Endpoint = draft.Subject.Endpoint, Model = draft.Subject.Model ?? "", EnableTools = draft.Subject.EnableTools }, name => null, null).Subject : new PlanSubject(draft.Subject);
                request.Subject = subject;
                return await _Evaluator.PlanAsync(request, token).ConfigureAwait(false);
            }
            catch (WaffleConfigurationException e)
            {
                throw new ServerException(ErrorCodes.SelectionInvalid, e.Message, null, null, e).Field("selection", "invalid", e.Message);
            }
            catch (SuiteValidationException e)
            {
                throw new ServerException(ErrorCodes.ValidationFailed, e.Message, null, null, e).Field("suiteIds", "invalid", e.Message);
            }
        }

        private async Task<List<RunMessage>> WarningsAsync(RunDraft draft, EvaluationPlan plan, CancellationToken token)
        {
            List<RunMessage> ret = new List<RunMessage>();
            if (draft.Subject.Access == SubjectAccessEnum.Harness && PerformanceStep.IsOn(draft.Profile))
            {
                ret.Add(new RunMessage(ReportMessageCodes.StepLeftOut, "The performance step will not run: " + PerformanceStep.HarnessReason + ".") { Parameters = new Dictionary<string, string> { { "step", PerformanceStep.Name }, { "error", PerformanceStep.HarnessReason } } });
            }
            bool judged = PerformanceStep.HasCases(draft.Profile) || JudgesTasks(draft);
            if (draft.Judge == null && (JudgesTasks(draft) || (PerformanceStep.HasCases(draft.Profile) && plan.JudgedChecks > 0))) ret.Add(new RunMessage(RunMessageCodes.NoJudge, "Without a judge, rubric checks are not graded."));
            if (judged && draft.Judge != null && draft.JudgeSubject?.Id == draft.Subject.Id) ret.Add(new RunMessage(RunMessageCodes.SubjectJudgesItself, "The subject judges its own answers."));
            if (draft.Packs.Count > 0)
            {
                string tasks = Packs(draft)!.Tasks.ToString(CultureInfo.InvariantCulture);
                ret.Add(new RunMessage(RunMessageCodes.PackTasksLeftOut, "The estimate leaves out " + tasks + " pack tasks.") { Parameters = new Dictionary<string, string> { { "tasks", tasks } } });
            }
            return await StorageAsync(ret, token).ConfigureAwait(false);
        }

        private async Task<List<RunMessage>> StorageAsync(List<RunMessage> warnings, CancellationToken token)
        {
            if (await _Database.Payloads.StoredBytesAsync(token).ConfigureAwait(false) >= _Settings.Content.LimitBytes) warnings.Add(new RunMessage(RunMessageCodes.ContentStorageFull, "Content storage is full, so this run records telemetry at the level standard."));
            return warnings;
        }

        private static string DefaultName(RunDraft draft)
        {
            string what = PerformanceStep.HasCases(draft.Profile) ? String.Join(", ", draft.Selection) : draft.Packs.Count > 0 ? String.Join(", ", draft.Packs.Select(p => p.Name)) : PerformanceStep.Name;
            return Cut(draft.Subject.Name + " " + what);
        }

        // Why a workload is skipped goes to the messages only, because the workload has the sentence.
        private RunPlanPerformance? Performance(RunDraft draft, List<RunMessage> warnings, List<RunMessage> measuring)
        {
            if (!draft.Work.HasPerformance) return null;
            PerformancePlan plan;
            try
            {
                PerformanceRequest request = PerformanceStep.Request(draft.Settings, _Settings.Runs);
                // A runner has limits of its own, which the server does not know.
                if (draft.Work.NeedsRunner) request.MaxConcurrency = null;
                request.Profile = draft.Profile;
                request.Pricing.InputPerMillionTokens = draft.Subject.InputPricePerMillionTokens;
                request.Pricing.OutputPerMillionTokens = draft.Subject.OutputPricePerMillionTokens;
                using ISubject subject = PlanSubject(draft.Subject);
                request.Subject = subject;
                plan = new PerformanceEvaluator().Plan(request);
            }
            catch (WaffleConfigurationException e)
            {
                throw new ServerException(ErrorCodes.ProfileInvalid, e.Message, null, null, e).Field(draft.Request.ProfileId != null ? "profileId" : "profile", "invalid", e.Message);
            }
            warnings.AddRange(RunMessage.From(plan.Warnings, plan.Warnings.Select(w => w.Text)));
            measuring.AddRange(RunMessage.From(plan.Workloads.Where(w => w.SkipMessage != null).Select(w => w.SkipMessage!), plan.Workloads.Select(w => w.SkipReason)));
            return new RunPlanPerformance
            {
                EstimatedRequests = plan.Requests, EstimatedInputTokens = plan.EstimatedInputTokens, EstimatedOutputTokens = plan.EstimatedOutputTokens, EstimatedCostUsd = plan.EstimatedCostUsd,
                Workloads = plan.Workloads.Select(w => new RunPlanWorkload { Probe = PerformanceRows.Probe(w.Probe), Name = w.Name, Concurrency = w.Concurrency, TargetInputTokens = w.InputTokens, OutputTokens = w.OutputTokens, Requests = w.SkipReason == null ? w.Requests : 0, SkipReason = w.SkipReason }).ToList()
            };
        }

        // Nothing is sent, so it needs no key. A command is only known by its name here.
        private static ISubject PlanSubject(Subject subject)
        {
            SubjectSpec spec = new SubjectSpec { Access = "api", Provider = subject.Provider ?? "openai", Endpoint = subject.Endpoint ?? "http://localhost", Model = subject.Model ?? "unknown", EnableTools = subject.EnableTools };
            return SubjectFactory.Create(spec, name => null, null).Subject ?? throw new WaffleConfigurationException("The subject " + subject.Name + " could not be built.");
        }

        private async Task<RunCreated> CreateAsync(Caller caller, RunRequest request, Run? parent, CancellationToken token)
        {
            Require.NotNull(request, nameof(request));
            Require.NotNull(caller, nameof(caller)).Demand(RoleEnum.TenantAdministrator);
            caller = await InRunTenantAsync(caller, request, token).ConfigureAwait(false);
            string? key = Input.Text(request.IdempotencyKey, "idempotencyKey", false);
            request.IdempotencyKey = null;
            string hash = Tokens.Hash((parent?.Id ?? "") + "|" + ServerJson.Serialize(request));
            Run? first = await RepeatedAsync(caller, key, hash, token).ConfigureAwait(false);
            if (first != null) return new RunCreated(first, true);

            RunDraft draft = await DraftAsync(caller, request, parent, token).ConfigureAwait(false);
            // The run gets the cases that are planned here, so both have one seed.
            EvaluationPlan plan = await PlanAsync(draft, RandomNumberGenerator.GetInt32(1, Int32.MaxValue), token).ConfigureAwait(false);
            // Also here, so that a step which cannot work is refused now and not after the cases.
            Performance(draft, new List<RunMessage>(), new List<RunMessage>());
            RunExecutorOption option = await _Router.ChooseAsync(draft.Work, token).ConfigureAwait(false);
            RunSettings main = Main(draft);
            List<RunMessage> warnings = await WarningsAsync(draft, plan, token).ConfigureAwait(false);
            string? profileId = request.ProfileId ?? parent?.ProfileId;
            // The run keeps the profile as it is now. A later change must not alter a resumed or cloned run.
            if (draft.Profile != null)
            {
                request.Profile = JsonDocument.Parse(RunProfileJson.Serialize(draft.Profile, false)).RootElement.Clone();
                request.ProfileId = null;
            }
            // The profile says it now.
            request.Steps = null;
            // Written out, so that a later change of the default does not alter a clone.
            request.Selection = draft.Selection;
            request.FactoryTests = draft.Tests.FactoryTests;
            string level = Level(draft, warnings.Any(w => w.Code == RunMessageCodes.ContentStorageFull));
            Run run = new Run
            {
                TenantId = caller.Scope.TenantId!,
                Name = Input.Text(request.Name, "name", false) ?? DefaultName(draft),
                Source = RunSourceEnum.Server,
                State = Start(option),
                Executor = draft.Work.Executor,
                RunnerId = draft.Work.RunnerId,
                SubjectId = draft.Subject.Id,
                JudgeId = draft.Judge?.Id,
                ProfileId = profileId,
                ParentRunId = parent?.Id,
                CreatedByUserId = caller.User.Id,
                IdempotencyKey = key,
                RequestHash = hash,
                RequestDocument = ServerJson.ToElement(request),
                Selection = draft.Selection,
                Steps = PerformanceStep.Names(draft.Profile, draft.Packs.Count > 0, PerformanceStep.CanMeasure(draft.Subject)) ?? new List<string>(),
                RecordNames = draft.Names,
                SubjectName = draft.Subject.Name,
                SubjectAccess = ServerJson.EnumText(draft.Subject.Access),
                Provider = draft.Subject.Access == SubjectAccessEnum.Api ? draft.Subject.Provider : null,
                Model = draft.Subject.Model,
                EndpointHost = Uri.TryCreate(draft.Subject.Endpoint, UriKind.Absolute, out Uri? uri) ? uri.Host : null,
                Hardware = draft.Subject.Hardware ?? EndpointHardware.Of(ServerJson.EnumText(draft.Subject.Access), draft.Subject.Provider, uri?.Host),
                Harness = draft.Subject.Harness,
                JudgeModel = draft.JudgeSubject?.Model,
                Seed = plan.Seed,
                Trials = main.Trials ?? 1,
                DimensionCount = plan.Dimensions.Count,
                CaseCount = plan.Cases.Count,
                TrialCount = plan.Trials,
                PackTrials = (int)Math.Min(Packs(draft)?.Trials ?? 0, Int32.MaxValue),
                NotApplicableCount = plan.Cases.Count - plan.ApplicableCases,
                MaxTokens = main.Limits?.MaxTokens,
                MaxCostUsd = main.Limits?.MaxCostUsd,
                MaxRequests = main.Limits?.MaxRequests,
                TelemetryLevel = level,
                CaptureContent = main.CaptureContent ?? true,
                Warnings = warnings.ConvertAll(w => w.Text),
                Messages = warnings,
                SuiteHashes = plan.Suites.GroupBy(i => i.Id).ToDictionary(g => g.Key, g => g.First().Sha256),
                SuitePhrases = ReportStore.PhrasesOf(plan.Suites),
                FactoryTests = draft.Tests.FactoryTests,
                ChangesHash = draft.Tests.ChangesHash,
                ChangedTests = draft.Tests.Changed,
                TestsStored = true,
                Labels = request.Labels ?? new Dictionary<string, string>(),
                QueuedUtc = Require.Now()
            };
            run.ReplayBlockedBy = ReportStore.WithoutReport(run.Steps);
            int position = 0;
            List<RunSetting> settings = Resolve(draft, level).Select(r => new RunSetting { TenantId = run.TenantId, RunId = run.Id, Position = position++, Step = r.Step, Scope = r.Scope, Name = r.Name, Value = r.Name == "seed" && r.Value == null ? run.Seed.Value.ToString(System.Globalization.CultureInfo.InvariantCulture) : r.Value, Origin = r.Name == "seed" && r.Value == null ? SettingOrigins.Drawn : r.Origin, OriginName = r.OriginName, Group = r.Group, Unit = r.Unit, AffectsResults = r.AffectsResults }).ToList();
            return await StoreAsync(caller, run, settings, Standing.Planned(run, plan), draft.Tests.Sets, token).ConfigureAwait(false);
        }

        private async Task<RunCreated> StoreAsync(Caller caller, Run run, List<RunSetting> settings, Standing? planned, IReadOnlyList<TestSet> sets, CancellationToken token)
        {
            WriteBatch batch = new WriteBatch().Add(new List<Run> { run }).Add(settings).Add(run.Labels.Select(l => new RunLabel { TenantId = run.TenantId, RunId = run.Id, Name = l.Key, Value = l.Value }).ToList());
            batch.UseTestSets(run, sets);
            if (planned != null) batch.Add(planned.Changed).Add(planned.Rows.Dimensions).Add(planned.Rows.SubDimensions);
            try
            {
                await _Database.ApplyAsync(batch, token).ConfigureAwait(false);
            }
            catch (ServerException e) when (e.Code == ErrorCodes.Conflict && run.IdempotencyKey != null)
            {
                // The same request arrived twice at the same moment, and the other one was first.
                return new RunCreated(await RepeatedAsync(caller, run.IdempotencyKey, run.RequestHash!, token).ConfigureAwait(false) ?? throw new InvalidOperationException("The first run is missing.", e), true);
            }
            _Events.Publish("run.created", run.TenantId, run.Id, run);
            await _Audit.RecordAsync(caller, "runCreated", "run", run.Id, run.Name, tenantId: run.TenantId, token: token).ConfigureAwait(false);
            _Scheduler.Wake();
            return new RunCreated(run, false);
        }
    }
}
