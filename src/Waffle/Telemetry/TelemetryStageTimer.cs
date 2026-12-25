namespace Waffle.Telemetry
{
    using System;
    using System.Threading;

    /// <summary>
    /// Times one stage of a trial. Thread safe; only the first Dispose counts.
    /// </summary>
    internal sealed class TelemetryStageTimer : IDisposable
    {
        private readonly TelemetryStageEnum _Stage;
        private readonly long _Started;
        private TelemetryScope? _Scope;

        internal TelemetryStageTimer(TelemetryScope scope, TelemetryStageEnum stage)
        {
            ArgumentNullException.ThrowIfNull(scope);
            _Scope = scope;
            _Stage = stage;
            _Started = scope.Now();
            if (stage == TelemetryStageEnum.Queued && scope.Recording) WaffleDiagnostics.ChangeQueue(1);
        }

        public void Dispose()
        {
            TelemetryScope? scope = Interlocked.Exchange(ref _Scope, null);
            if (scope == null) return;
            if (_Stage == TelemetryStageEnum.Queued && scope.Recording) WaffleDiagnostics.ChangeQueue(-1);
            scope.AddStage(_Stage, scope.ElapsedSince(_Started));
        }
    }
}
