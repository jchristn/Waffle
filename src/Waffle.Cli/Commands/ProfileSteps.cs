namespace Waffle.Cli.Commands
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Cli.Arguments;
    using Waffle.Cli.Console;
    using Waffle.Configuration;
    using Waffle.Exceptions;
    using Waffle.Packs;
    using Waffle.Performance;
    using Waffle.Reporting;
    using Waffle.Runner.Execution;
    using Waffle.Subjects;
    using Waffle.Workspaces;

    /// <summary>
    /// The performance and packs steps of a run profile, for 'waffle run', 'waffle resume' and the TUI. A step that cannot run
    /// is left out with a reason; it never stops the run. Thread safe (stateless).
    /// </summary>
    public static class ProfileSteps
    {
        /// <summary>
        /// Whether a run profile turns a step on: it has the step, and the step is not disabled.
        /// </summary>
        /// <param name="profile">Profile, or null.</param>
        /// <param name="step">Step.</param>
        /// <returns>True when the step is on.</returns>
        public static bool Enabled(RunProfile? profile, RunStepEnum step)
        {
            CliGuard.Defined(step, nameof(step));
            StepProfile? found = null;
            return profile != null && profile.Steps.TryGetValue(step, out found) && found != null && found.Settings.Enabled != false;
        }

        /// <summary>
        /// Give the request what the steps of its profile need. Prints the commands of the packs before anything runs.
        /// </summary>
        /// <param name="env">Environment. Not null.</param>
        /// <param name="a">Arguments of the run. Not null.</param>
        /// <param name="request">Request with its profile and subject. Not null.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        /// <exception cref="CliUsageException">--pack is given and the profile has no packs step.</exception>
        /// <exception cref="WaffleConfigurationException">A pack or task does not exist, or a pack is invalid.</exception>
        public static async Task PrepareAsync(CliEnvironment env, ParsedArguments a, EvaluationRequest request, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(env);
            ArgumentNullException.ThrowIfNull(a);
            ArgumentNullException.ThrowIfNull(request);
            RunLimits? limits = request.MaxTokensTotal == null && request.MaxCostUsd == null && request.MaxRequests == null && request.LimitsIncludeJudge == null ? null
                : new RunLimits { MaxTokens = request.MaxTokensTotal, MaxCostUsd = request.MaxCostUsd, MaxRequests = request.MaxRequests, IncludeJudge = request.LimitsIncludeJudge };
            if (Enabled(request.Profile, RunStepEnum.Performance)) Performance(request, limits);

            if (!Enabled(request.Profile, RunStepEnum.Packs))
            {
                if (a.Has("--pack")) throw new CliUsageException("--pack needs a run profile that turns the packs step on, such as --run-profile packs. To run packs alone, use 'waffle pack run'.");
                return;
            }
            bool command = request.Subject != null && request.Subject.Info.Access == AccessKindEnum.Command;
            if (!(request.Subject is IEpisodeSubject) && !command)
            {
                request.SkippedSteps[RunStepEnum.Packs] = "it needs an agent that can edit files (--access harness --harness <name>, or --access command)";
                return;
            }
            List<string> names = a.Has("--pack") ? a.GetStrings("--pack") : NamedPacks(request.Profile!);
            if (names.Any(n => String.IsNullOrWhiteSpace(n))) throw new CliUsageException("--pack needs a pack, or pack/task.");
            if (names.Count < 1)
            {
                request.SkippedSteps[RunStepEnum.Packs] = "no pack is named (give --pack <pack>, or name packs in the packs step of the run profile)";
                return;
            }
            PackSelection selection = await PackSelection.LoadAsync(env, a, names, token).ConfigureAwait(false);
            foreach (TaskPack p in selection.Packs) await TaskPackCommand.AnnounceAsync(env, p).ConfigureAwait(false);
            bool allow = a.GetFlag("--allow-commands");
            if (!allow && selection.RunsCommands)
            {
                request.SkippedSteps[RunStepEnum.Packs] = "its packs run commands on this computer, and nobody allowed that (review them with 'waffle pack show <pack>', then pass --allow-commands)";
                return;
            }
            LocalWorkspaceProvider workspaces = TaskPackCommand.Workspaces(env, a);
            // A harness was confirmed before. A command gets a folder to work in only here.
            if (command && !a.GetFlag("--dry-run") && !await HarnessConfirmation.ConfirmAsync(env, a, request.Subject!.Info.Model, workspaces.RootDirectory ?? System.IO.Path.GetTempPath(), "run once per trial of a pack with your account", token, "command").ConfigureAwait(false))
            {
                request.SkippedSteps[RunStepEnum.Packs] = "the command was not allowed to work in the folders of the tasks";
                return;
            }
            request.Packs = new PackStepRequest { Subject = command ? new RunnerCommandAgent(request.Subject!) : null, Packs = selection.Packs, Tasks = selection.Tasks, AllowCommands = allow, Workspaces = workspaces, Limits = limits };
        }

        /// <summary>
        /// Measure with the context window of the run, when one was given or detected. It belongs to the model, not to the cases.
        /// </summary>
        /// <param name="request">Request after PrepareAsync. Not null.</param>
        /// <exception cref="ArgumentNullException">request is null.</exception>
        public static void UseContext(EvaluationRequest request)
        {
            ArgumentNullException.ThrowIfNull(request);
            int? window = request.ExplicitSettings(RunStepEnum.Behavior).MaxContextTokens;
            if (request.Performance == null || window == null) return;
            request.Performance.Settings ??= new RunSettings();
            request.Performance.Settings.MaxContextTokens = window;
        }

        /// <summary>
        /// Give a run of the TUI what the steps of its profile need. Packs do not run there, because the TUI does not show their
        /// commands and ask for permission.
        /// </summary>
        /// <param name="request">Request with its profile and subject. Not null.</param>
        /// <exception cref="ArgumentNullException">request is null.</exception>
        public static void PrepareForTui(EvaluationRequest request)
        {
            ArgumentNullException.ThrowIfNull(request);
            RunLimits? limits = request.MaxCostUsd == null ? null : new RunLimits { MaxCostUsd = request.MaxCostUsd };
            if (Enabled(request.Profile, RunStepEnum.Performance)) Performance(request, limits);
            if (Enabled(request.Profile, RunStepEnum.Packs)) request.SkippedSteps[RunStepEnum.Packs] = "the TUI runs no packs, because they run commands on this computer (use 'waffle run' with --allow-commands)";
        }

        /// <summary>
        /// Whether a cancellation stopped a step after the cases were complete, so that resuming the run is worthwhile.
        /// </summary>
        /// <param name="request">Request of the run. Not null.</param>
        /// <param name="report">Its report. Not null.</param>
        /// <param name="token">Token of the run.</param>
        /// <returns>True when a step still has to run.</returns>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        public static bool Interrupted(EvaluationRequest request, EvaluationReport report, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(request);
            ArgumentNullException.ThrowIfNull(report);
            if (!token.IsCancellationRequested) return false;
            return (request.Performance != null && report.Performance?.Complete != true) || (request.Packs != null && report.Packs?.Complete != true);
        }

        /// <summary>
        /// What each step of the profile would do, for a dry run. Sends nothing and runs nothing.
        /// </summary>
        /// <param name="request">Request after PrepareAsync. Not null.</param>
        /// <returns>Lines, empty when the profile has no such step.</returns>
        /// <exception cref="ArgumentNullException">request is null.</exception>
        /// <exception cref="WaffleConfigurationException">The settings of the performance step are invalid.</exception>
        public static List<string> Describe(EvaluationRequest request)
        {
            ArgumentNullException.ThrowIfNull(request);
            List<string> lines = new List<string>();
            CultureInfo c = CultureInfo.InvariantCulture;
            if (request.Performance != null)
            {
                PerformanceRequest measure = new PerformanceRequest { Subject = request.Subject, Profile = request.Profile, Settings = request.Performance.Settings, Pricing = request.Pricing };
                PerformancePlan plan = new PerformanceEvaluator().Plan(measure);
                lines.Add("Performance step:  " + ProgressPrinter.Count(plan.Workloads.Count(w => w.SkipReason == null), "workload") + ", " + plan.Requests.ToString(c) + " requests before retries"
                    + (plan.EstimatedCostUsd == null ? "" : ", up to " + CliText.Usd(plan.EstimatedCostUsd.Value)));
            }
            if (request.Packs != null)
            {
                int tasks = request.Packs.Tasks.Count > 0 ? request.Packs.Tasks.Distinct(StringComparer.Ordinal).Count() : request.Packs.Packs.Sum(p => p.Manifest.Tasks.Count);
                lines.Add("Packs step:        " + ProgressPrinter.Count(tasks, "task") + " of " + String.Join(", ", request.Packs.Packs.Select(p => CliText.Printable(p.Id))));
            }
            foreach (KeyValuePair<RunStepEnum, string> skipped in request.SkippedSteps.OrderBy(s => s.Key)) lines.Add("Warning:           " + Skipped(skipped.Key, skipped.Value));
            return lines;
        }

        /// <summary>
        /// Text that says a step is left out.
        /// </summary>
        /// <param name="step">Step.</param>
        /// <param name="reason">Reason, as in EvaluationRequest.SkippedSteps. Not null.</param>
        /// <returns>One sentence.</returns>
        /// <exception cref="ArgumentNullException">reason is null.</exception>
        public static string Skipped(RunStepEnum step, string reason)
        {
            ArgumentNullException.ThrowIfNull(reason);
            CliGuard.Defined(step, nameof(step));
            return "The " + RunProfileResolver.StepName(step) + " step of the run profile will not run: " + reason + ".";
        }

        private static void Performance(EvaluationRequest request, RunLimits? limits)
        {
            if (request.Subject is IEpisodeSubject)
            {
                request.SkippedSteps[RunStepEnum.Performance] = "it measures single requests, which a harness does not send";
                return;
            }
            // No seed: repeated prompts could be answered from the cache of the server, for example after a resume.
            // Nothing is judged in this step.
            if (limits != null) limits = new RunLimits { MaxTokens = limits.MaxTokens, MaxCostUsd = limits.MaxCostUsd, MaxRequests = limits.MaxRequests };
            request.Performance = new PerformanceRequest { Settings = limits == null ? null : new RunSettings { Limits = limits } };
        }

        // The packs that the packs step has settings for, also through one of their tasks.
        private static List<string> NamedPacks(RunProfile profile)
        {
            List<string> names = new List<string>();
            Dictionary<string, RunSettings>? named;
            if (profile.Steps[RunStepEnum.Packs].Scopes.TryGetValue(SettingScopeEnum.Pack, out named) && named != null) names.AddRange(named.Keys);
            if (profile.Steps[RunStepEnum.Packs].Scopes.TryGetValue(SettingScopeEnum.Task, out named) && named != null) names.AddRange(named.Keys.Where(k => k.IndexOf('/') > 0).Select(k => k.Substring(0, k.IndexOf('/'))));
            return names.Distinct(StringComparer.Ordinal).OrderBy(n => n, StringComparer.Ordinal).ToList();
        }
    }
}
