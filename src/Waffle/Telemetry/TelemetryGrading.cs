namespace Waffle.Telemetry
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using Waffle.Cases;
    using Waffle.Graders;

    /// <summary>
    /// The checks of one grader call. Results are only recorded here, never read back by the grader. Not thread safe, except
    /// that votes may begin on several threads.
    /// </summary>
    public sealed class TelemetryGrading : IDisposable
    {
        private static readonly AsyncLocal<TelemetryGrading?> _Ambient = new AsyncLocal<TelemetryGrading?>();

        private readonly TelemetryScope _Scope;
        private readonly TelemetryGrading? _Outer;
        private readonly GraderSpec _Spec;
        private readonly List<TelemetryScope<CheckTelemetry>> _Checks = new List<TelemetryScope<CheckTelemetry>>();
        private readonly long _Started;
        private bool _Done = false;

        internal static TelemetryGrading? Current
        {
            get { return _Ambient.Value; }
        }

        internal TelemetryGrading(TelemetryScope scope, GraderSpec spec)
        {
            ArgumentNullException.ThrowIfNull(scope);
            ArgumentNullException.ThrowIfNull(spec);
            _Scope = scope;
            _Spec = spec;
            _Started = scope.Now();
            _Outer = _Ambient.Value;
            if (!scope.Recording) return;
            foreach (CheckSpec c in spec.Checks) _Checks.Add(scope.Begin(CheckMapper.Begin(c, spec)));
            TelemetryScope.MakeCurrent(scope);
            _Ambient.Value = this;
        }

        /// <summary>
        /// Record the results.
        /// </summary>
        /// <param name="results">Results. Not null. Results for checks that are not in the grader's list are recorded too.</param>
        /// <param name="gradedText">Text that was graded, used to find where the evidence is, or null.</param>
        /// <exception cref="ArgumentNullException">Results is null.</exception>
        public void Complete(IReadOnlyList<CheckResult> results, string? gradedText = null)
        {
            Guard.NoNulls(results, nameof(results));
            if (_Done || !_Scope.Recording) return;
            _Done = true;
            double ms = _Scope.ElapsedSince(_Started);
            WaffleDiagnostics.GraderEnded(_Spec.Type, ms);
            // Some graders report parts of a check under names of their own instead of the check itself, as the report does.
            bool renamed = results.Count > 0 && !results.Any(r => _Checks.Any(c => String.Equals(c.Record.CheckId, r.Id, StringComparison.Ordinal)));
            foreach (CheckResult r in results)
            {
                TelemetryScope<CheckTelemetry>? scope = _Checks.FirstOrDefault(c => String.Equals(c.Record.CheckId, r.Id, StringComparison.Ordinal) && c.Record.Outcome == null);
                if (scope == null)
                {
                    scope = _Scope.Begin(CheckMapper.Begin(new CheckSpec { Id = r.Id, Required = r.Required, Group = r.Group }, _Spec));
                    TelemetryScope.MakeCurrent(_Scope);
                    _Checks.Add(scope);
                }
                CheckMapper.Completed(scope.Record, r, gradedText);
                scope.Record.ChecksInCall = results.Count;
                scope.Record.DurationMs = ms;
                scope.End(r.Status == CheckStatusEnum.Passed ? TelemetryStatusEnum.Ok : r.Status == CheckStatusEnum.Failed ? TelemetryStatusEnum.Failed : TelemetryStatusEnum.NotGraded);
            }
            foreach (TelemetryScope<CheckTelemetry> c in _Checks.Where(c => c.Record.Outcome == null))
            {
                bool split = results.Any(r => r.Id != null && r.Id.StartsWith(c.Record.CheckId + ".", StringComparison.Ordinal));
                if ((renamed || split) && c.Discard()) continue;
                c.Record.Outcome = CheckStatusEnum.NotGraded;
                c.Record.SetMissing(TelemetryMissingEnum.NotApplicable, "judged", "observed", "evidence", "matchedPositions");
                c.Record.ChecksInCall = results.Count;
                c.End(TelemetryStatusEnum.NotGraded);
            }
            Leave();
        }

        /// <summary>
        /// End the call. Checks without a result are recorded as canceled.
        /// </summary>
        public void Dispose()
        {
            if (_Done) return;
            _Done = true;
            foreach (TelemetryScope<CheckTelemetry> c in _Checks) c.Dispose();
            Leave();
        }

        internal TelemetryScope? Find(string? rubric, string? checkId)
        {
            TelemetryScope? named = checkId == null ? null : _Checks.FirstOrDefault(c => String.Equals(c.Record.CheckId, checkId, StringComparison.Ordinal) && c.Record.Outcome == null);
            if (named != null) return named;
            // A judge knows the criterion, not the check.
            return rubric == null ? null : _Checks.FirstOrDefault(c => String.Equals(c.Record.Expected, rubric, StringComparison.Ordinal));
        }

        private void Leave()
        {
            if (ReferenceEquals(_Ambient.Value, this)) _Ambient.Value = _Outer;
            if (_Scope.Recording) TelemetryScope.MakeCurrent(_Scope);
        }
    }
}
