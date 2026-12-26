namespace Waffle.Server.Core.Results
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Packs;
    using Waffle.Server.Core.Models;
    using TaskResult = Waffle.Server.Core.Models.TaskResult;

    /// <summary>
    /// Turns the results of task packs into rows.
    /// </summary>
    public static class PackRows
    {
        /// <summary>
        /// Start of the case key and of the dimension of every task of a pack.
        /// </summary>
        public const string CasePrefix = "pack:";

        /// <summary>
        /// Whether a trial belongs to a task of a pack.
        /// </summary>
        /// <param name="trial">Trial.</param>
        /// <returns>True when it does.</returns>
        public static bool IsTask(Trial trial)
        {
            return Require.NotNull(trial, nameof(trial)).CaseKey.StartsWith(CasePrefix, StringComparison.Ordinal);
        }

        /// <summary>
        /// One row for each trial of a task.
        /// </summary>
        /// <param name="run">Run. Explanations are left out when it keeps no content.</param>
        /// <param name="packs">Results.</param>
        /// <param name="ids">Stored packs by content hash, or null when they are not known.</param>
        /// <param name="trials">Ids of the stored trials of the run, or null when none are stored. A result names its trial only when it is one of them.</param>
        /// <returns>Rows.</returns>
        public static List<TaskResult> From(Run run, PackEvaluation packs, IReadOnlyDictionary<string, string>? ids = null, IReadOnlySet<string>? trials = null)
        {
            Require.NotNull(run, nameof(run));
            Require.NotNull(packs, nameof(packs));
            List<TaskResult> ret = new List<TaskResult>();
            foreach (PackResult pack in packs.Packs)
            {
                // Packs count trials from 0, the server from 1.
                foreach (Waffle.Packs.TaskResult trial in pack.Tasks.SelectMany(t => t.Trials))
                {
                    int number = Math.Min(trial.Trial, Int32.MaxValue - 1) + 1;
                    string trialId = ResultIds.Trial(run.Id, CasePrefix + pack.Id + "/" + trial.Task, number);
                    ret.Add(new TaskResult
                    {
                        TenantId = run.TenantId, RunId = run.Id, PackId = ids?.GetValueOrDefault(pack.ContentHash), PackName = Name(pack.Name.Length > 0 ? pack.Name : pack.Id), PackHash = String.IsNullOrWhiteSpace(pack.ContentHash) ? null : Cut(pack.ContentHash, 128), Task = Name(trial.Task), TrialNumber = number, TrialId = trials != null && trials.Contains(trialId) ? trialId : null,
                        Outcome = ServerJson.EnumText(trial.Outcome), Score = trial.Score, Reason = run.CaptureContent && trial.Reason.Length > 0 ? Cut(trial.Reason, 2000) : null, DurationMs = trial.SubjectMs + trial.GradingMs,
                        Mutants = TaskMutant.From(trial.Mutants, run.CaptureContent)
                    });
                }
            }
            return ret;
        }

        /// <summary>
        /// Count the trials of the packs of a run.
        /// </summary>
        /// <param name="run">Run that gets the counts.</param>
        /// <param name="packs">Results.</param>
        internal static void Count(Run run, PackEvaluation packs)
        {
            Require.NotNull(run, nameof(run));
            Require.NotNull(packs, nameof(packs));
            List<Waffle.Packs.TaskResult> done = packs.Packs.SelectMany(p => p.Tasks).SelectMany(t => t.Trials).ToList();
            // A run that stopped early may not know what it planned.
            run.PackTrials = Math.Max(packs.PlannedTrials > 0 ? packs.PlannedTrials : run.PackTrials, done.Count);
            // A trial that a limit left without a verdict runs again.
            run.CompletedPackTrials = done.Count(t => !t.BudgetReached);
            run.PassedPackTrials = done.Count(t => t.Outcome == TaskOutcomeEnum.Passed);
        }

        /// <summary>
        /// Add what the packs of a run used. The judge has one part for cases and tasks together.
        /// </summary>
        /// <param name="run">Run whose judge part holds only that of the cases.</param>
        /// <param name="packs">Results.</param>
        internal static void AddUsage(Run run, PackEvaluation packs)
        {
            Require.NotNull(run, nameof(run));
            Require.NotNull(packs, nameof(packs));
            run.PackRequests = packs.Requests;
            run.PackInputTokens = packs.InputTokens;
            run.PackOutputTokens = packs.OutputTokens;
            run.PackCostUsd = packs.CostUsd;
            run.TokensEstimated = run.TokensEstimated || packs.TokensEstimated || packs.JudgeTokensEstimated;
            if (packs.JudgeRequests < 1) return;
            decimal? cost = null;
            bool known = RunTotals.Add(ref cost, run.JudgeCostUsd, run.JudgeRequests > 0) && RunTotals.Add(ref cost, packs.JudgeCostUsd, true);
            run.JudgeCostUsd = known ? cost : null;
            run.JudgeRequests = RunTotals.Sum(run.JudgeRequests, packs.JudgeRequests);
            if (packs.JudgeInputTokens != null) run.JudgeInputTokens = RunTotals.Sum(run.JudgeInputTokens ?? 0, packs.JudgeInputTokens.Value);
            if (packs.JudgeOutputTokens != null) run.JudgeOutputTokens = RunTotals.Sum(run.JudgeOutputTokens ?? 0, packs.JudgeOutputTokens.Value);
        }

        private static string Name(string text)
        {
            return String.IsNullOrWhiteSpace(text) ? "unknown" : Cut(text, 256);
        }

        private static string Cut(string text, int max)
        {
            return text.Length > max ? text.Substring(0, max) : text;
        }
    }
}
