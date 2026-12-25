namespace Waffle.Execution
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using Waffle.Journaling;
    using Waffle.Graders;

    /// <summary>
    /// What every trial of a run shares. Thread safe.
    /// </summary>
    internal sealed class TrialContext
    {
        private int _Waiting = 0;

        internal EvaluationRequest Request { get; }

        internal RunConfiguration Configuration { get; }

        internal RunThrottle Throttle { get; }

        internal RequestGateway Gateway { get; }

        internal PhraseBook Phrases { get; }

        internal RunState State { get; }

        internal JournalRecorder Recorder { get; }

        internal List<string> Warnings { get; }

        internal IProgress<EvaluationProgress>? Progress { get; }

        internal string RunId { get; }

        internal RunRecorder Telemetry { get; }

        internal int Waiting
        {
            get { return Volatile.Read(ref _Waiting); }
        }

        internal TrialContext(EvaluationRequest request, RunConfiguration configuration, RunThrottle throttle, RequestGateway gateway, PhraseBook phrases, RunState state, JournalRecorder recorder,
            List<string> warnings, IProgress<EvaluationProgress>? progress, string runId, RunRecorder telemetry)
        {
            Request = Guard.NotNull(request, nameof(request));
            Configuration = Guard.NotNull(configuration, nameof(configuration));
            Throttle = Guard.NotNull(throttle, nameof(throttle));
            Gateway = Guard.NotNull(gateway, nameof(gateway));
            Phrases = Guard.NotNull(phrases, nameof(phrases));
            State = Guard.NotNull(state, nameof(state));
            Recorder = Guard.NotNull(recorder, nameof(recorder));
            Warnings = Guard.NotNull(warnings, nameof(warnings));
            Progress = progress;
            RunId = Guard.NotNull(runId, nameof(runId));
            Telemetry = Guard.NotNull(telemetry, nameof(telemetry));
        }

        internal void Queued(int trials)
        {
            Interlocked.Add(ref _Waiting, Guard.AtLeastZero(trials));
        }

        internal void Dequeued()
        {
            Interlocked.Decrement(ref _Waiting);
        }
    }
}
