namespace Waffle.Server.Core.Runs
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Server.Core.Errors;
    using Waffle.Server.Core.Responses;
    using Waffle.Server.Core.Runners;
    using Waffle.Server.Core.Settings;

    /// <summary>
    /// Chooses who does a run.
    /// </summary>
    public sealed class ExecutorRouter
    {
        /// <summary>
        /// Reason of a runner that could do the work once it connects. Such a run waits instead of being refused.
        /// </summary>
        public const string OfflineReason = "offline";

        private readonly RunsSettings _Settings;
        private readonly IReadOnlyList<IRunExecutor> _Executors;

        /// <summary>
        /// Whether the server itself can run evaluations now.
        /// </summary>
        public bool ServerAvailable
        {
            get { return _Settings.ServerExecutor && _Executors.Any(e => e.Kind == "server"); }
        }

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="settings">Settings, read at every choice.</param>
        /// <param name="executors">Executors, in the order they are preferred.</param>
        public ExecutorRouter(RunsSettings settings, IReadOnlyList<IRunExecutor> executors)
        {
            _Settings = Require.NotNull(settings, nameof(settings));
            _Executors = Require.NotNull(executors, nameof(executors));
        }

        /// <summary>
        /// List who could do some work.
        /// </summary>
        /// <param name="work">Work.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Options, at most 100.</returns>
        public async Task<List<RunExecutorOption>> OptionsAsync(RunWork work, CancellationToken token = default)
        {
            Require.NotNull(work, nameof(work));
            List<RunExecutorOption> ret = new List<RunExecutorOption>();
            string? refusal = !_Settings.ServerExecutor ? "serverExecutorOff" : work.NeedsRunner ? "runnerRequired" : !_Executors.Any(e => e.Kind == "server") ? "serverExecutorMissing" : null;
            if (refusal != null) ret.Add(new RunExecutorOption { Executor = "server", Name = "Server", Reason = refusal });
            foreach (IRunExecutor executor in _Executors)
            {
                if (executor.Kind == "server" && refusal != null) continue;
                if (executor.Kind == "runner" && work.Executor == "server") continue;
                foreach (RunExecutorOption option in await executor.OptionsAsync(work, token).ConfigureAwait(false))
                {
                    if (work.RunnerId == null || option.RunnerId == work.RunnerId) ret.Add(option);
                }
            }
            return ret.Take(100).ToList();
        }

        /// <summary>
        /// Choose the first option that can start now, or else one that can start when its runner connects.
        /// </summary>
        /// <param name="work">Work.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Option.</returns>
        /// <exception cref="ServerException"><c>noExecutor</c> with the reason.</exception>
        public async Task<RunExecutorOption> ChooseAsync(RunWork work, CancellationToken token = default)
        {
            Require.NotNull(work, nameof(work));
            List<RunExecutorOption> options = await OptionsAsync(work, token).ConfigureAwait(false);
            RunExecutorOption? ret = options.FirstOrDefault(o => o.Eligible) ?? options.FirstOrDefault(o => o.Reason == RunnerRunExecutor.AtCapacityReason) ?? options.FirstOrDefault(o => o.Reason == OfflineReason);
            if (ret != null) return ret;
            RunExecutorOption? runner = options.LastOrDefault(o => o.Executor == "runner");
            string reason = runner?.Reason ?? (work.NeedsRunner ? "noRunner" : options.FirstOrDefault()?.Reason) ?? "noRunner";
            string? remedy = runner?.Remedy;
            ServerException none = new ServerException(ErrorCodes.NoExecutor, "Nothing can do this run now (" + reason + ")." + (remedy == null ? "" : " To allow it, run this on the computer of the runner: " + remedy)).With("reason", reason);
            throw remedy == null ? none : none.With("runner", runner!.Name).With("remedy", remedy);
        }

        /// <summary>
        /// Find the executor behind an option.
        /// </summary>
        /// <param name="option">Option.</param>
        /// <returns>Executor.</returns>
        public IRunExecutor Find(RunExecutorOption option)
        {
            Require.NotNull(option, nameof(option));
            return _Executors.First(e => e.Kind == option.Executor);
        }
    }
}
