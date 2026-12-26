namespace Waffle.Runner.Execution
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Configuration;
    using Waffle.Packs;
    using Waffle.Runner.Protocol;

    /// <summary>
    /// Counts the trials of the packs step and reports each change. Thread safe.
    /// </summary>
    internal sealed class RunnerPackCounter
    {
        private readonly object _Lock = new object();
        private readonly Action<RunnerPackCount>? _Changed;
        private readonly int _Planned;
        private int _Completed = 0;
        private int _Passed = 0;

        internal RunnerPackCounter(int planned, IEnumerable<TaskResult> finished, Action<RunnerPackCount>? changed)
        {
            RunnerGuard.NotNull(finished, nameof(finished));
            _Planned = RunnerGuard.Count(planned);
            _Changed = changed;
            foreach (TaskResult done in finished) Count(done);
            Report();
        }

        /// <summary>
        /// Trials that the step runs with these settings.
        /// </summary>
        internal static int Plan(IEnumerable<TaskPack> packs, RunProfile? profile, RunSettings settings)
        {
            RunnerGuard.NotNull(packs, nameof(packs));
            RunnerGuard.NotNull(settings, nameof(settings));
            return packs.Sum(p => p.Manifest.Tasks.Sum(t => RunProfileResolver.TaskTrials(profile, settings, p.Id, t.Id)));
        }

        internal void Add(TaskResult result)
        {
            RunnerGuard.NotNull(result, nameof(result));
            lock (_Lock)
            {
                Count(result);
                Report();
            }
        }

        private void Count(TaskResult result)
        {
            // A limit left it without a verdict, so it runs again.
            if (result.BudgetReached) return;
            _Completed++;
            if (result.Outcome == TaskOutcomeEnum.Passed) _Passed++;
        }

        private void Report()
        {
            _Changed?.Invoke(new RunnerPackCount(_Planned, Math.Min(_Completed, _Planned), Math.Min(_Passed, _Planned)));
        }
    }
}
