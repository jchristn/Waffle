namespace Waffle.Telemetry
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    /// <summary>
    /// Checks that the records of a trace fit together: every parent comes first and is of a fitting kind, sequence numbers
    /// rise, nothing ends twice, and only documented fields are named. Give it the records as they were written, from
    /// TraceReader.ReadRawAsync. Not thread safe.
    /// </summary>
    public sealed class TraceValidator
    {
        private const int _MaxProblems = 100;

        private readonly Dictionary<string, TelemetryRecordKindEnum> _Seen = new Dictionary<string, TelemetryRecordKindEnum>(StringComparer.Ordinal);
        private readonly HashSet<string> _Ended = new HashSet<string>(StringComparer.Ordinal);
        private readonly List<string> _Problems = new List<string>();
        private long _Last = 0;
        private long _Count = 0;

        /// <summary>
        /// Number of problems found, including those beyond the first 100 that Problems lists.
        /// </summary>
        public long ProblemCount { get; private set; }

        /// <summary>
        /// The first 100 problems.
        /// </summary>
        public IReadOnlyList<string> Problems
        {
            get { return _Problems; }
        }

        /// <summary>
        /// Check a record.
        /// </summary>
        /// <param name="r">Record. Not null.</param>
        /// <exception cref="ArgumentNullException">Record is null.</exception>
        public void Add(TelemetryRecord r)
        {
            ArgumentNullException.ThrowIfNull(r);
            _Count++;
            bool running = r.Status == TelemetryStatusEnum.Running;
            if (String.IsNullOrEmpty(r.Id)) Problem("Record " + r.Sequence + " has no id.");
            if (r.Kind == TelemetryRecordKindEnum.Run && running)
            {
                // Each part of a resumed run counts from the start.
                _Last = 0;
                _Ended.Remove(r.Id);
            }
            if (r.Sequence <= _Last) Problem(r.Id + ": sequence " + r.Sequence + " comes after " + _Last + ".");
            _Last = Math.Max(_Last, r.Sequence);
            if (r.SchemaVersion.Split('.')[0] != TelemetryRecord.CurrentSchemaVersion.Split('.')[0]) Problem(r.Id + ": schema version " + r.SchemaVersion + " is not supported.");

            if (r.Kind == TelemetryRecordKindEnum.Run)
            {
                if (r.ParentId != null) Problem(r.Id + ": a run has no parent.");
            }
            else if (r.ParentId == null) Problem(r.Id + ": no parent.");
            else if (!_Seen.ContainsKey(r.ParentId)) Problem(r.Id + ": parent " + r.ParentId + " does not come before it.");
            else if (_Ended.Contains(r.ParentId)) Problem(r.Id + ": parent " + r.ParentId + " had already ended.");

            TelemetryRecordKindEnum earlier;
            if (_Ended.Contains(r.Id)) Problem(r.Id + ": ended twice.");
            else if (running && _Seen.ContainsKey(r.Id) && r.Kind != TelemetryRecordKindEnum.Run) Problem(r.Id + ": began twice.");
            else if (_Seen.TryGetValue(r.Id, out earlier) && earlier != r.Kind) Problem(r.Id + ": was a " + earlier + " and is now a " + r.Kind + ".");
            _Seen[r.Id] = r.Kind;
            if (!running) _Ended.Add(r.Id);
            if (running) return;

            foreach (string f in (r.Missing?.Keys ?? Enumerable.Empty<string>()).Concat(r.Origins?.Keys ?? Enumerable.Empty<string>()).Concat(r.Content?.Keys ?? Enumerable.Empty<string>()))
                if (TelemetryCatalog.Find(r.Kind, f) == null) Problem(r.Id + ": names the unknown field " + f + ".");
            foreach (TelemetryField f in TelemetryCatalog.Fields(r.Kind))
            {
                bool has = TelemetryAccess.Get(r, f.Name) != null;
                bool explained = r.Missing != null && r.Missing.ContainsKey(f.Name);
                if (!has && !explained) Problem(r.Id + ": " + f.Name + " has neither a value nor a reason.");
                if (has && explained) Problem(r.Id + ": " + f.Name + " has a value and a reason for having none.");
            }
        }

        /// <summary>
        /// Check what can only be known at the end.
        /// </summary>
        /// <param name="requireEnd">Whether everything must have ended, which is so unless the run was killed.</param>
        public void Finish(bool requireEnd)
        {
            if (_Count == 0) Problem("The trace has no records.");
            else if (!_Seen.ContainsValue(TelemetryRecordKindEnum.Run)) Problem("The trace has no run record.");
            if (!requireEnd) return;
            foreach (string id in _Seen.Keys.Where(k => !_Ended.Contains(k)).ToList()) Problem(id + ": did not end.");
        }

        private void Problem(string text)
        {
            ProblemCount++;
            if (_Problems.Count < _MaxProblems) _Problems.Add(text);
        }
    }
}
