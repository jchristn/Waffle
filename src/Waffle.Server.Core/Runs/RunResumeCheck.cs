namespace Waffle.Server.Core.Runs
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Server.Core.Database;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Models;
    using Waffle.Server.Core.Runners;

    /// <summary>
    /// Says what continuing a run would do, before anybody asks for it. A run stays where its first trials ran: on the server, or on the
    /// one runner that has them. Anybody else would have to pay for them again. Thread safe.
    /// </summary>
    public sealed class RunResumeCheck
    {
        private readonly IDatabase _Database;
        private readonly RunnerHub _Hub;

        /// <summary>
        /// Create.
        /// </summary>
        /// <param name="database">Database.</param>
        /// <param name="hub">Connected runners.</param>
        public RunResumeCheck(IDatabase database, RunnerHub hub)
        {
            _Database = Require.NotNull(database, nameof(database));
            _Hub = Require.NotNull(hub, nameof(hub));
        }

        /// <summary>
        /// Whether some part of a run was done, so that it belongs to whoever did it.
        /// </summary>
        /// <param name="run">Run.</param>
        /// <returns>True when it was.</returns>
        internal static bool HasWork(Run run)
        {
            Require.NotNull(run, nameof(run));
            return run.StartedUtc != null && (run.CompletedTrials > 0 || run.CompletedPackTrials > 0 || run.Requests > 0 || run.MeasurementRequests > 0 || run.PackRequests > 0 || run.JudgeRequests > 0);
        }

        /// <summary>
        /// Add the answer to the runs of a page that have stopped. Other runs get none.
        /// </summary>
        /// <param name="runs">Runs. They are changed.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public async Task AddAsync(IReadOnlyCollection<Run> runs, CancellationToken token = default)
        {
            Require.NotNull(runs, nameof(runs));
            Dictionary<string, Runner?> known = new Dictionary<string, Runner?>(StringComparer.Ordinal);
            foreach (Run run in runs.Where(r => RunStates.Resumable.Contains(r.State)))
            {
                if (run.RunnerId != null && !known.ContainsKey(run.RunnerId)) known[run.RunnerId] = await _Database.Runners.ReadAsync(TenantScope.For(run.TenantId), run.RunnerId, token).ConfigureAwait(false);
                run.Resume = Check(run, run.RunnerId == null ? null : known[run.RunnerId]);
            }
        }

        private static RunResume Closed(RunMessage reason)
        {
            return new RunResume { Possible = false, Reason = reason };
        }

        private RunResume Check(Run run, Runner? runner)
        {
            if (run.Source == RunSourceEnum.Import) return Closed(new RunMessage(RunMessageCodes.ResumeImported, "An imported run cannot be continued."));
            if (run.ContentExpiredUtc != null) return Closed(new RunMessage(RunMessageCodes.ResumeContentExpired, "Retention deleted the journal of this run, so continuing would repeat all of it. Start a new run instead."));
            RunResume ret = new RunResume();
            if (run.RunnerId == null) return ret;
            if (runner == null) return Closed(new RunMessage(RunMessageCodes.ResumeRunnerDeleted, "The runner that has the finished trials of this run was deleted. Start a new run instead."));
            Dictionary<string, string> names = new Dictionary<string, string> { { "runner", runner.Name } };
            if (runner.State == RunnerStateEnum.Revoked)
            {
                ret = Closed(new RunMessage(RunMessageCodes.ResumeRunnerRevoked, "The runner " + runner.Name + ", which has the finished trials of this run, was revoked. Start a new run instead."));
                ret.Reason!.Parameters = names;
                return ret;
            }
            if (!HasWork(run)) return ret;
            RunnerSession? session = _Hub.Find(runner.Id);
            if (session == null) ret.Reason = new RunMessage(RunMessageCodes.ResumeRunnerAway, "The runner " + runner.Name + " is not connected. The run continues when it is, or starts over if the runner no longer has the finished trials.") { Parameters = names };
            else if (!session.Holds(run.Id))
            {
                ret.StartsOver = true;
                ret.Reason = new RunMessage(RunMessageCodes.ResumeTrialsLost, "The runner " + runner.Name + " no longer has the finished trials of this run, so the run would start over. What it used so far stays counted.") { Parameters = names };
            }
            return ret;
        }
    }
}
