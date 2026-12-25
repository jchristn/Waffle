namespace Waffle.Packs
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using Waffle.Configuration;
    using Waffle.Execution;

    /// <summary>
    /// One task of a run with its settings and the limits that apply to it.
    /// </summary>
    internal sealed class PackRunUnit
    {
        internal TaskPack Pack { get; }

        internal PackTask Task { get; }

        internal RunSettings Settings { get; }

        internal Dictionary<string, string> Described { get; }

        internal int TimeoutSeconds { get; }

        /// <summary>
        /// Places that a trial takes, narrowest first, so waiting for a narrow one does not hold up unrelated trials.
        /// </summary>
        internal List<SemaphoreSlim> Slots { get; } = new List<SemaphoreSlim>();

        internal List<RateLimiter> Rates { get; } = new List<RateLimiter>();

        internal TaskResult?[] Results { get; }

        internal PackRunUnit(TaskPack pack, PackTask task, ResolvedSettings resolved, int defaultTimeoutSeconds)
        {
            ArgumentNullException.ThrowIfNull(pack);
            ArgumentNullException.ThrowIfNull(task);
            ArgumentNullException.ThrowIfNull(resolved);
            Pack = pack;
            Task = task;
            Settings = resolved.Values;
            Results = new TaskResult?[resolved.Values.Trials ?? 1];
            Described = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (RunSettingDescriptor d in RunSettingCatalog.All)
            {
                if (!RunProfileResolver.Uses(d, RunStepEnum.Packs) || d.Get(Settings) == null) continue;
                Described[d.Name] = resolved.Describe(d.Name).Substring(d.Name.Length + 3);
            }
            if (Settings.TrialTimeoutSeconds != null) TimeoutSeconds = Settings.TrialTimeoutSeconds.Value;
            else
            {
                TimeoutSeconds = task.TimeoutSeconds ?? defaultTimeoutSeconds;
                Described["trialTimeoutSeconds"] = TimeoutSeconds + (task.TimeoutSeconds != null ? " (pack manifest)" : " (default)");
            }
        }
    }
}
