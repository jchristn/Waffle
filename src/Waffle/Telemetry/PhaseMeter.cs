namespace Waffle.Telemetry
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics;
    using System.Linq;

    /// <summary>
    /// Adds up what happens during one phase of a run. Thread safe.
    /// </summary>
    internal sealed class PhaseMeter
    {
        private readonly object _Lock = new object();
        private readonly SortedSet<string> _Limits = new SortedSet<string>(StringComparer.Ordinal);
        private double _QueuedMs = 0;
        private double _ActiveMs = 0;
        private int _Active = 0;
        private long _Since = 0;
        private long _Completed = 0;
        private long _Failed = 0;
        private long _Skipped = 0;

        internal void Waited(double milliseconds)
        {
            lock (_Lock) _QueuedMs += Guard.AtLeastZero(milliseconds);
        }

        /// <summary>
        /// A piece of work starts. The phase is active while at least one is under way.
        /// </summary>
        internal void Enter()
        {
            lock (_Lock)
                if (++_Active == 1) _Since = Stopwatch.GetTimestamp();
        }

        internal void Leave()
        {
            lock (_Lock)
                if (_Active > 0 && --_Active == 0) _ActiveMs += Stopwatch.GetElapsedTime(_Since).TotalMilliseconds;
        }

        internal void Done(TelemetryStatusEnum status)
        {
            Guard.Defined(status, nameof(status));
            lock (_Lock)
            {
                if (status == TelemetryStatusEnum.Ok || status == TelemetryStatusEnum.Failed) _Completed++;
                else if (status == TelemetryStatusEnum.Error || status == TelemetryStatusEnum.TimedOut) _Failed++;
                else _Skipped++;
            }
        }

        /// <summary>
        /// Note a limit that was reached.
        /// </summary>
        /// <returns>True the first time.</returns>
        internal bool Limit(string name)
        {
            Guard.NotBlank(name, nameof(name));
            lock (_Lock) return _Limits.Add(name);
        }

        internal void Fill(PhaseTelemetry phase)
        {
            ArgumentNullException.ThrowIfNull(phase);
            lock (_Lock)
            {
                phase.QueuedMs = _QueuedMs;
                phase.ActiveMs = _ActiveMs + (_Active > 0 ? Stopwatch.GetElapsedTime(_Since).TotalMilliseconds : 0);
                phase.ItemsCompleted = _Completed;
                phase.ItemsFailed = _Failed;
                phase.ItemsSkipped = _Skipped;
                if (_Limits.Count > 0) phase.LimitsReached = _Limits.ToList();
                else phase.SetMissing(TelemetryMissingEnum.NotApplicable, "limitsReached");
            }
        }
    }
}
