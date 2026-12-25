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
        /// One row for each trial of a task.
        /// </summary>
        /// <param name="run">Run. Explanations are left out when it keeps no content.</param>
        /// <param name="packs">Results.</param>
        /// <param name="ids">Stored packs by content hash, or null when they are not known.</param>
        /// <returns>Rows.</returns>
        public static List<TaskResult> From(Run run, PackEvaluation packs, IReadOnlyDictionary<string, string>? ids = null)
        {
            Require.NotNull(run, nameof(run));
            Require.NotNull(packs, nameof(packs));
            List<TaskResult> ret = new List<TaskResult>();
            foreach (PackResult pack in packs.Packs)
            {
                // Packs count trials from 0, the server from 1.
                foreach (Waffle.Packs.TaskResult trial in pack.Tasks.SelectMany(t => t.Trials))
                {
                    ret.Add(new TaskResult
                    {
                        TenantId = run.TenantId, RunId = run.Id, PackId = ids?.GetValueOrDefault(pack.ContentHash), PackName = Name(pack.Name.Length > 0 ? pack.Name : pack.Id), PackHash = String.IsNullOrWhiteSpace(pack.ContentHash) ? null : Cut(pack.ContentHash, 128), Task = Name(trial.Task), TrialNumber = Math.Min(trial.Trial, Int32.MaxValue - 1) + 1,
                        Outcome = ServerJson.EnumText(trial.Outcome), Score = trial.Score, Reason = run.CaptureContent && trial.Reason.Length > 0 ? Cut(trial.Reason, 2000) : null, DurationMs = trial.SubjectMs + trial.GradingMs,
                        Mutants = TaskMutant.From(trial.Mutants, run.CaptureContent)
                    });
                }
            }
            return ret;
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
