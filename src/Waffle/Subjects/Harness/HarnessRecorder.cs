namespace Waffle.Subjects.Harness
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
    using Waffle.Telemetry;

    /// <summary>
    /// Adds the process and its events to the harness record that is open where the episode runs. Does nothing when there is
    /// none or when records go nowhere.
    /// </summary>
    internal sealed class HarnessRecorder
    {
        private readonly TelemetryScope _Scope;
        private readonly HarnessTelemetry? _Record;
        private readonly List<string> _Secrets;
        private readonly object _Lock = new object();
        private long _Index = 0;
        private bool _Closed = false;
        private double? _FirstEventMs = null;

        internal ProcessTrace? Trace { get; }

        internal HarnessRecorder(TelemetryScope scope, IEnumerable<string> secrets)
        {
            ArgumentNullException.ThrowIfNull(scope);
            ArgumentNullException.ThrowIfNull(secrets);
            _Scope = scope;
            _Secrets = secrets.ToList();
            _Record = scope.Stores ? scope.Record as HarnessTelemetry : null;
            if (_Record != null) Trace = new ProcessTrace(Line);
        }

        /// <summary>
        /// The process has been started, and may have ended or failed since.
        /// </summary>
        internal void Started()
        {
            if (_Record == null) return;
            // A canceled episode does not wait for the rest of the output, which would arrive after the record has ended.
            lock (_Lock) _Closed = true;
            _Record.ProcessStartedUtc = Trace!.StartedUtc;
            _Record.ProcessStartMs = Trace.StartMs;
            _Record.FirstEventMs = _FirstEventMs;
            if (_FirstEventMs == null) _Record.SetMissing(TelemetryMissingEnum.NoResponse, "firstEventMs");
        }

        internal void Ended(ProcessRunResult result)
        {
            ArgumentNullException.ThrowIfNull(result);
            if (_Record == null) return;
            _Record.ExitCode = result.ExitCode;
            _Record.Stderr = SecretScrubber.Scrub(result.StandardError, _Secrets);
        }

        private void Line(string line, double offsetMs)
        {
            string? tool;
            string type = HarnessEventReader.Describe(line, out tool);
            HarnessEventTelemetry e = new HarnessEventTelemetry
            {
                Type = type,
                EventOffsetMs = offsetMs,
                ToolName = tool,
                Bytes = Encoding.UTF8.GetByteCount(line),
                Body = SecretScrubber.Scrub(line, _Secrets)
            };
            if (tool == null) e.SetMissing(TelemetryMissingEnum.NotApplicable, "toolName");
            lock (_Lock)
            {
                if (_Closed) return;
                _FirstEventMs ??= offsetMs;
                e.Index = _Index++;
                _Scope.Write(e);
            }
        }
    }
}
