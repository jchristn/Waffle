namespace Waffle.Telemetry
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics;
    using System.Threading;
    using Waffle.Cases;
    using Waffle.Exceptions;
    using Waffle.Reporting;
    using Waffle.Subjects;

    /// <summary>
    /// Work in progress: a record that is being filled in, and the place in the tree where records made during the work go.
    /// A scope becomes Current when it begins and gives that place back when it ends, so code further down needs no
    /// parameter to record something. No member throws because telemetry fails, and none waits for storage. Children may
    /// begin and end on several threads at once; one thread at a time may change Record.
    /// </summary>
    public class TelemetryScope : IDisposable
    {
        private static readonly AsyncLocal<TelemetryScope?> _Ambient = new AsyncLocal<TelemetryScope?>();
        private static readonly TelemetryPolicy _NoPolicy = new TelemetryPolicy(TelemetryLevelEnum.Standard, null, TranscriptRetentionEnum.Failed);
        private static readonly TelemetryScope _Detached = new TelemetryScope(null, null, new EventTelemetry());

        private readonly object _Lock = new object();
        private readonly TelemetryRecorder? _Recorder;
        private readonly TelemetryScope? _Parent;
        private readonly TelemetryRecord _Record;
        private readonly TelemetryTotals _Totals = new TelemetryTotals();
        private readonly long _Started;
        private Dictionary<string, int>? _Names = null;
        private List<TelemetryItem>? _Held = null;
        private Activity? _Activity = null;
        private int _EndAfter = 0;
        private int _EndedChildren = 0;
        private bool _Opened = false;
        private bool _Ended = false;

        /// <summary>
        /// The innermost scope of this flow of execution that has not ended. Outside a recorded run it is a scope that records nothing, never
        /// null.
        /// </summary>
        public static TelemetryScope Current
        {
            get
            {
                // The flow that began a scope still has it after another flow has ended it.
                TelemetryScope? scope = _Ambient.Value;
                while (scope != null && Volatile.Read(ref scope._Ended)) scope = scope._Parent;
                return scope ?? _Detached;
            }
        }

        /// <summary>
        /// Whether this scope belongs to a recorder. When false, everything done with it has no effect.
        /// </summary>
        public bool Recording
        {
            get { return _Recorder != null; }
        }

        /// <summary>
        /// Whether subjects should be asked for bodies here (SubjectRequest.CaptureContent).
        /// </summary>
        public bool WantsBodies
        {
            get { return _Recorder != null && _Recorder.HasSink && Policy.WantsBodies; }
        }

        /// <summary>
        /// The record. Fill it in before the scope ends; later changes are not recorded.
        /// </summary>
        public TelemetryRecord Record
        {
            get { return _Record; }
        }

        /// <summary>
        /// The scope this one began in, or null.
        /// </summary>
        public TelemetryScope? Parent
        {
            get { return _Parent; }
        }

        /// <summary>
        /// Whether records made here go to a sink. Work that only serves records can be skipped when they do not.
        /// </summary>
        internal bool Stores
        {
            get { return _Recorder != null && _Recorder.HasSink; }
        }

        internal bool Emits { get; }

        internal TelemetryPolicy Policy { get; }

        internal TelemetryTotals Totals
        {
            get { return _Totals; }
        }

        internal Activity? Activity
        {
            get { return _Activity; }
        }

        internal TelemetryScope(TelemetryRecorder? recorder, TelemetryScope? parent, TelemetryRecord record, TelemetryPolicy? policy = null)
        {
            ArgumentNullException.ThrowIfNull(record);
            Policy = policy ?? parent?.Policy ?? recorder?.RunPolicy ?? _NoPolicy;
            _Recorder = recorder;
            _Parent = parent;
            _Record = record;
            if (recorder == null) return;
            _Started = recorder.Timestamp();
            Emits = recorder.HasSink && TelemetryCatalog.Kind(record.Kind).Level <= Policy.Level;
        }

        /// <summary>
        /// Begin work inside this scope and make it Current.
        /// </summary>
        /// <typeparam name="T">Kind of record.</typeparam>
        /// <param name="record">Record with what is known so far. Not null.</param>
        /// <returns>Scope. End it, or dispose it.</returns>
        /// <exception cref="ArgumentNullException">Record is null.</exception>
        public TelemetryScope<T> Begin<T>(T record) where T : TelemetryRecord
        {
            return Begin(record, null);
        }

        /// <summary>
        /// Begin work that is recorded in its own way, as everything below it is.
        /// </summary>
        internal TelemetryScope<T> Begin<T>(T record, TelemetryPolicy? policy) where T : TelemetryRecord
        {
            ArgumentNullException.ThrowIfNull(record);
            TelemetryScope<T> ret = new TelemetryScope<T>(_Recorder, this, record, policy);
            if (_Recorder == null) return ret;
            _Recorder.Open(ret, this);
            _Ambient.Value = ret;
            return ret;
        }

        /// <summary>
        /// Record finished work. The scope that is Current does not change. A duration set on the record is kept, and the
        /// start is set that long ago; without one the record has no duration.
        /// </summary>
        /// <param name="record">Record with its final status. Not null. Running becomes Ok.</param>
        /// <exception cref="ArgumentNullException">Record is null.</exception>
        public void Write(TelemetryRecord record)
        {
            ArgumentNullException.ThrowIfNull(record);
            if (_Recorder == null) return;
            TelemetryScope scope = new TelemetryScope(_Recorder, this, record);
            TelemetryStatusEnum status = record.Status == TelemetryStatusEnum.Running ? TelemetryStatusEnum.Ok : record.Status;
            _Recorder.Open(scope, this);
            scope.Finish(status, false);
        }

        /// <summary>
        /// Record an event.
        /// </summary>
        /// <param name="type">What happened.</param>
        /// <param name="message">Description, or null.</param>
        /// <param name="limit">Name of the limit that was reached, or null.</param>
        /// <param name="delayMs">Wait that followed in milliseconds, or null.</param>
        /// <param name="attributes">Further details by name, or null.</param>
        /// <exception cref="ArgumentOutOfRangeException">Unknown type.</exception>
        public void Event(TelemetryEventEnum type, string? message, string? limit = null, double? delayMs = null, Dictionary<string, string>? attributes = null)
        {
            Guard.Defined(type, nameof(type));
            if (attributes != null) Guard.NoNullValues(attributes, nameof(attributes));
            if (_Recorder == null) return;
            EventTelemetry e = new EventTelemetry { EventType = type, Message = message, Limit = limit, DelayMs = Guard.AtLeastZero(delayMs), Attributes = attributes };
            if (message == null) e.SetMissing(TelemetryMissingEnum.NotApplicable, "message");
            if (limit == null) e.SetMissing(TelemetryMissingEnum.NotApplicable, "limit");
            if (delayMs == null) e.SetMissing(TelemetryMissingEnum.NotApplicable, "delayMs");
            if (attributes == null) e.SetMissing(TelemetryMissingEnum.NotApplicable, "attributes");
            if (type == TelemetryEventEnum.Error) e.Status = TelemetryStatusEnum.Error;
            Write(e);
        }

        /// <summary>
        /// Time a stage of the trial this scope belongs to. Model, Tool and Workspace time is added up from the records of
        /// that work, so only the other stages need this.
        /// </summary>
        /// <param name="stage">Stage.</param>
        /// <returns>Dispose it when the stage ends.</returns>
        /// <exception cref="ArgumentOutOfRangeException">Unknown stage.</exception>
        public IDisposable Stage(TelemetryStageEnum stage)
        {
            Guard.Defined(stage, nameof(stage));
            return new TelemetryStageTimer(this, stage);
        }

        /// <summary>
        /// Add time to a stage of the trial this scope belongs to.
        /// </summary>
        /// <param name="stage">Stage.</param>
        /// <param name="milliseconds">Milliseconds. Values below zero count as zero.</param>
        /// <exception cref="ArgumentOutOfRangeException">Unknown stage.</exception>
        public void AddStage(TelemetryStageEnum stage, double milliseconds)
        {
            Guard.Defined(stage, nameof(stage));
            TelemetryScope? trial = Nearest(TelemetryRecordKindEnum.Trial);
            if (_Recorder == null || trial == null) return;
            lock (trial._Lock) trial._Totals.AddStage(stage, Guard.AtLeastZero(milliseconds));
        }

        /// <summary>
        /// Begin grading with one grader: opens a record for each of its checks, so that judge votes find the check they
        /// belong to.
        /// </summary>
        /// <param name="spec">Grader and its checks. Not null.</param>
        /// <returns>Call Complete with the results, then dispose it.</returns>
        /// <exception cref="ArgumentNullException">Spec is null.</exception>
        public TelemetryGrading BeginGrading(GraderSpec spec)
        {
            ArgumentNullException.ThrowIfNull(spec);
            return new TelemetryGrading(this, spec);
        }

        /// <summary>
        /// Begin a judge vote under the check that is being graded with the vote's rubric, or under this scope when there is
        /// none, and make it Current.
        /// </summary>
        /// <param name="vote">Vote with its rubric. Not null.</param>
        /// <returns>Scope.</returns>
        /// <exception cref="ArgumentNullException">Vote is null.</exception>
        public TelemetryScope<JudgeVoteTelemetry> BeginVote(JudgeVoteTelemetry vote)
        {
            return BeginVote(vote, null, null);
        }

        internal TelemetryScope<JudgeVoteTelemetry> BeginVote(JudgeVoteTelemetry vote, string? checkId, TelemetryPolicy? policy)
        {
            ArgumentNullException.ThrowIfNull(vote);
            TelemetryScope? check = _Recorder == null ? null : TelemetryGrading.Current?.Find(vote.Rubric, checkId);
            return (check ?? this).Begin(vote, policy);
        }

        /// <summary>
        /// End the scope by itself, with status Ok, once this many direct children have ended. Used for cases, whose trials
        /// run at the same time.
        /// </summary>
        /// <param name="children">Children. Minimum 1.</param>
        /// <exception cref="ArgumentOutOfRangeException">Children is below 1.</exception>
        public void EndAfter(int children)
        {
            Guard.Range(children, 1, Int32.MaxValue, nameof(children));
            bool now;
            lock (_Lock)
            {
                _EndAfter = children;
                now = _EndedChildren >= children;
            }
            if (now) End(TelemetryStatusEnum.Ok);
        }

        /// <summary>
        /// End the work. Only the first call counts.
        /// </summary>
        /// <param name="status">How it ended. Default Ok. Running becomes Ok.</param>
        /// <exception cref="ArgumentOutOfRangeException">Unknown status.</exception>
        public void End(TelemetryStatusEnum status = TelemetryStatusEnum.Ok)
        {
            Guard.Defined(status, nameof(status));
            Finish(status == TelemetryStatusEnum.Running ? TelemetryStatusEnum.Ok : status, true);
        }

        /// <summary>
        /// End the work with an exception: canceled, timed out or error. Fills in the record's error message when it has one.
        /// </summary>
        /// <param name="exception">Exception. Not null.</param>
        /// <exception cref="ArgumentNullException">Exception is null.</exception>
        public void Fail(Exception exception)
        {
            ArgumentNullException.ThrowIfNull(exception);
            if (_Recorder == null) return;
            SubjectException? subject = exception as SubjectException;
            if (_Record is AttemptTelemetry attempt && subject != null && attempt.ErrorClass == null) RequestMapper.Failed(attempt, subject);
            else if (_Record is TrialTelemetry trial) trial.Error ??= exception.Message;
            else if (_Record is AttemptTelemetry other) other.Error ??= exception.Message;
            else if (_Record is HarnessTelemetry harness) harness.Error ??= exception.Message;
            else if (_Record is JudgeVoteTelemetry vote) vote.Error ??= exception.Message;
            End(StatusOf(exception));
        }

        /// <summary>
        /// The status that describes an exception.
        /// </summary>
        /// <param name="exception">Exception. Not null.</param>
        /// <returns>Canceled, TimedOut or Error.</returns>
        /// <exception cref="ArgumentNullException">Exception is null.</exception>
        public static TelemetryStatusEnum StatusOf(Exception exception)
        {
            ArgumentNullException.ThrowIfNull(exception);
            if (exception is OperationCanceledException) return TelemetryStatusEnum.Canceled;
            if (exception is TimeoutException) return TelemetryStatusEnum.TimedOut;
            SubjectFailureEnum? failure = (exception as SubjectException)?.Failure;
            return failure == SubjectFailureEnum.Timeout || failure == SubjectFailureEnum.FirstOutputTimeout || failure == SubjectFailureEnum.IdleTimeout ? TelemetryStatusEnum.TimedOut : TelemetryStatusEnum.Error;
        }

        /// <summary>
        /// End the scope with status Canceled when it has not ended, which happens when an exception passes through it.
        /// </summary>
        public void Dispose()
        {
            Dispose(true);
            GC.SuppressFinalize(this);
        }

        /// <summary>
        /// End the scope.
        /// </summary>
        /// <param name="disposing">True when called from Dispose.</param>
        protected virtual void Dispose(bool disposing)
        {
            if (disposing) Finish(TelemetryStatusEnum.Canceled, true);
        }

        internal bool Keeps(TelemetryRecordKindEnum kind)
        {
            return Stores && TelemetryCatalog.Kind(kind).Level <= Policy.Level;
        }

        internal TelemetryScope? Nearest(TelemetryRecordKindEnum kind)
        {
            for (TelemetryScope? s = this; s != null; s = s._Parent)
                if (s._Record.Kind == kind) return s;
            return null;
        }

        /// <summary>
        /// A name for a child that no other child of this scope has.
        /// </summary>
        internal string UniqueName(string name, bool number)
        {
            lock (_Lock)
            {
                _Names ??= new Dictionary<string, int>(StringComparer.Ordinal);
                int used;
                _Names.TryGetValue(name, out used);
                _Names[name] = used + 1;
                if (number) return name + (used + 1);
                return used == 0 ? name : name + "~" + (used + 1);
            }
        }

        internal long Now()
        {
            return _Recorder == null ? 0 : _Recorder.Timestamp();
        }

        internal double ElapsedSince(long timestamp)
        {
            return _Recorder == null ? 0 : _Recorder.ElapsedSince(timestamp);
        }

        /// <summary>
        /// Keep the request body once: on the request, with attempts that sent the same one referring to it.
        /// </summary>
        internal void ShareBody(AttemptTelemetry attempt)
        {
            lock (_Lock)
            {
                RequestTelemetry? request = _Record as RequestTelemetry;
                if (request == null || attempt.RequestBody == null) return;
                request.RequestBody ??= attempt.RequestBody;
                if (!String.Equals(request.RequestBody, attempt.RequestBody, StringComparison.Ordinal)) return;
                attempt.RequestBody = null;
                attempt.SetMissing(TelemetryMissingEnum.OnRequest, "requestBody");
            }
        }

        internal void SetActivity(Activity? activity)
        {
            _Activity = activity;
        }

        internal static void MakeCurrent(TelemetryScope? scope)
        {
            _Ambient.Value = scope;
        }

        /// <summary>
        /// Write this scope and those above it with status Running, unless that was done, so that a child never comes before
        /// its parent.
        /// </summary>
        internal void EnsureOpened()
        {
            if (_Recorder == null) return;
            if (!Emits)
            {
                _Parent?.EnsureOpened();
                return;
            }
            lock (_Lock)
            {
                if (_Opened || _Ended) return;
                _Parent?.EnsureOpened();
                _Opened = true;
                _Recorder.WriteOpening(_Record, Policy);
            }
        }

        /// <summary>
        /// Keep a record until the outcome of the trial or check is known.
        /// </summary>
        /// <returns>False when it has ended.</returns>
        internal bool Hold(TelemetryRecord record, TelemetryPolicy policy)
        {
            lock (_Lock)
            {
                if (_Ended) return false;
                _Held ??= new List<TelemetryItem>();
                _Held.Add(new TelemetryItem(record, policy, false, 0));
                return true;
            }
        }

        /// <summary>
        /// Keep a record whose content depends on how this trial ends. Records after it wait too, because they may be its
        /// parents.
        /// </summary>
        /// <returns>False when nothing is waiting and the record has no such content.</returns>
        internal bool Holds(TelemetryRecord record, TelemetryPolicy policy)
        {
            lock (_Lock)
            {
                if (_Ended || (_Held == null && (!policy.DependsOnTrial || TelemetryAccess.ContentSize(record) == 0))) return false;
                _Held ??= new List<TelemetryItem>();
                _Held.Add(new TelemetryItem(record, policy, false, 0));
                return true;
            }
        }

        internal void AddTotals(TelemetryRecord record, bool judge)
        {
            lock (_Lock) _Totals.Add(record, judge);
        }

        internal long CountCall(string key)
        {
            lock (_Lock) return _Totals.CountCall(key);
        }

        private void Finish(TelemetryStatusEnum status, bool ambient)
        {
            if (_Recorder == null) return;
            List<TelemetryItem>? held;
            lock (_Lock)
            {
                if (_Ended) return;
                _Record.Status = status;
                if (ambient) _Record.DurationMs ??= _Recorder.ElapsedSince(_Started);
                _Recorder.Complete(this);
                _Ended = true;
                held = _Held;
                _Held = null;
            }
            _Recorder.Close(this, held);
            if (ambient && ReferenceEquals(_Ambient.Value, this)) _Ambient.Value = _Parent;
            _Parent?.ChildEnded(this);
        }

        /// <summary>
        /// End without a record. Not possible once something was recorded below this scope.
        /// </summary>
        /// <returns>False when the scope has ended or been written already.</returns>
        internal bool Discard()
        {
            lock (_Lock)
            {
                if (_Ended || _Opened) return false;
                _Ended = true;
                _Held = null;
            }
            _Activity?.Dispose();
            if (ReferenceEquals(_Ambient.Value, this)) _Ambient.Value = _Parent;
            return true;
        }

        private void ChildEnded(TelemetryScope child)
        {
            if (child._Record.Kind == TelemetryRecordKindEnum.Event) return;
            bool now;
            lock (_Lock)
            {
                _EndedChildren++;
                now = !_Ended && _EndAfter > 0 && _EndedChildren == _EndAfter;
            }
            if (now) End(TelemetryStatusEnum.Ok);
        }
    }
}
