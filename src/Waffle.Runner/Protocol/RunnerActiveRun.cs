namespace Waffle.Runner.Protocol
{
    using System;
    using System.Text.Json.Serialization;

    /// <summary>
    /// A run that the runner holds, finished or not, whose messages are not all acknowledged.
    /// </summary>
    public class RunnerActiveRun : IRunnerValidated
    {
        private string _RunId = "";
        private long _LeaseEpoch = 1;
        private RunnerRunStateEnum _State = RunnerRunStateEnum.Accepted;
        private int _Attempt = 1;
        private long _LastSequence = 0;
        private long _AcknowledgedSequence = 0;
        private int _TotalTrials = 0;
        private int _CompletedTrials = 0;
        private int _Errors = 0;
        private int _ActiveTrials = 0;
        private long _Requests = 0;
        private long _Retries = 0;
        private long _JudgeRequests = 0;
        private long? _JudgeInputTokens = null;
        private long? _JudgeOutputTokens = null;
        private decimal? _JudgeCostUsd = null;
        private long _ChecksTotal = 0;
        private long _ChecksPassed = 0;
        private decimal? _EstimatedCostUsd = null;
        private long _InputTokens = 0;
        private long _OutputTokens = 0;
        private long _Measurements = 0;
        private long _TotalMeasurements = 0;
        private int _PackTrials = 0;
        private int _CompletedPackTrials = 0;
        private int _PassedPackTrials = 0;

        /// <summary>
        /// The run.
        /// Limits: 1 to 64 letters, digits, _, -.
        /// </summary>
        [JsonRequired]
        public string RunId
        {
            get { return _RunId; }
            set { _RunId = RunnerGuard.Id(value); }
        }

        /// <summary>
        /// Lease the message belongs to.
        /// Limits: 1 to 9223372036854775807.
        /// Default 1.
        /// </summary>
        [JsonRequired]
        public long LeaseEpoch
        {
            get { return _LeaseEpoch; }
            set { _LeaseEpoch = RunnerGuard.Range(value, 1, Int64.MaxValue); }
        }

        /// <summary>
        /// State on the runner.
        /// Values: accepted, running, pausing, paused, cancelling, waitingForSecret; default accepted.
        /// </summary>
        public RunnerRunStateEnum State
        {
            get { return _State; }
            set { _State = RunnerGuard.Defined(value); }
        }

        /// <summary>
        /// Whether the run ended and only delivery is left.
        /// Default false.
        /// </summary>
        public bool Finished { get; set; } = false;

        /// <summary>
        /// How many times the runner process started this run.
        /// Limits: 1 to 1000000.
        /// Default 1.
        /// </summary>
        public int Attempt
        {
            get { return _Attempt; }
            set { _Attempt = RunnerGuard.Range(value, 1, 1000000); }
        }

        /// <summary>
        /// Highest sequence number written for this lease.
        /// Limits: 0 or more; a negative value becomes 0.
        /// Default 0.
        /// </summary>
        public long LastSequence
        {
            get { return _LastSequence; }
            set { _LastSequence = RunnerGuard.Count(value); }
        }

        /// <summary>
        /// Highest sequence number the server acknowledged.
        /// Limits: 0 or more; a negative value becomes 0.
        /// Default 0.
        /// </summary>
        public long AcknowledgedSequence
        {
            get { return _AcknowledgedSequence; }
            set { _AcknowledgedSequence = RunnerGuard.Count(value); }
        }

        /// <summary>
        /// Trials planned, or 0 before planning.
        /// Limits: 0 or more; a negative value becomes 0.
        /// Default 0.
        /// </summary>
        public int TotalTrials
        {
            get { return _TotalTrials; }
            set { _TotalTrials = RunnerGuard.Count(value); }
        }

        /// <summary>
        /// Trials finished.
        /// Limits: 0 or more; a negative value becomes 0.
        /// Default 0.
        /// </summary>
        public int CompletedTrials
        {
            get { return _CompletedTrials; }
            set { _CompletedTrials = RunnerGuard.Count(value); }
        }

        /// <summary>
        /// Trials that ended in an error.
        /// Limits: 0 or more; a negative value becomes 0.
        /// Default 0.
        /// </summary>
        public int Errors
        {
            get { return _Errors; }
            set { _Errors = RunnerGuard.Count(value); }
        }

        /// <summary>
        /// Input tokens used in this attempt.
        /// Limits: 0 or more; a negative value becomes 0.
        /// Default 0.
        /// </summary>
        public long InputTokens
        {
            get { return _InputTokens; }
            set { _InputTokens = RunnerGuard.Count(value); }
        }

        /// <summary>
        /// Output tokens used in this attempt.
        /// Limits: 0 or more; a negative value becomes 0.
        /// Default 0.
        /// </summary>
        public long OutputTokens
        {
            get { return _OutputTokens; }
            set { _OutputTokens = RunnerGuard.Count(value); }
        }

        /// <summary>
        /// Performance measurements finished, warm-up included.
        /// Limits: 0 or more; a negative value becomes 0.
        /// Default 0.
        /// </summary>
        public long Measurements
        {
            get { return _Measurements; }
            set { _Measurements = RunnerGuard.Count(value); }
        }

        /// <summary>
        /// Performance measurements planned, or 0 while the performance step has not started.
        /// Limits: 0 or more; a negative value becomes 0.
        /// Default 0.
        /// </summary>
        public long TotalMeasurements
        {
            get { return _TotalMeasurements; }
            set { _TotalMeasurements = RunnerGuard.Count(value); }
        }

        /// <summary>
        /// Trials of task packs planned, or 0 while the packs step has not started.
        /// Limits: 0 or more; a negative value becomes 0.
        /// Default 0.
        /// </summary>
        public int PackTrials
        {
            get { return _PackTrials; }
            set { _PackTrials = RunnerGuard.Count(value); }
        }

        /// <summary>
        /// Trials of task packs finished.
        /// Limits: 0 or more; a negative value becomes 0.
        /// Default 0.
        /// </summary>
        public int CompletedPackTrials
        {
            get { return _CompletedPackTrials; }
            set { _CompletedPackTrials = RunnerGuard.Count(value); }
        }

        /// <summary>
        /// Trials of task packs that passed.
        /// Limits: 0 or more; a negative value becomes 0.
        /// Default 0.
        /// </summary>
        public int PassedPackTrials
        {
            get { return _PassedPackTrials; }
            set { _PassedPackTrials = RunnerGuard.Count(value); }
        }

        /// <summary>
        /// Trials under way. Default 0, clamped to 0 or more.
        /// </summary>
        public int ActiveTrials
        {
            get { return _ActiveTrials; }
            set { _ActiveTrials = RunnerGuard.Count(value); }
        }

        /// <summary>
        /// Requests to the subject, retries included. Default 0, clamped to 0 or more.
        /// </summary>
        public long Requests
        {
            get { return _Requests; }
            set { _Requests = RunnerGuard.Count(value); }
        }

        /// <summary>
        /// Requests that were sent again. Default 0, clamped to 0 or more.
        /// </summary>
        public long Retries
        {
            get { return _Retries; }
            set { _Retries = RunnerGuard.Count(value); }
        }

        /// <summary>
        /// Requests to judges. Default 0, clamped to 0 or more.
        /// </summary>
        public long JudgeRequests
        {
            get { return _JudgeRequests; }
            set { _JudgeRequests = RunnerGuard.Count(value); }
        }

        /// <summary>
        /// Input tokens of the judge so far, or null when none were measured.
        /// Default null, clamped to 0 or more.
        /// </summary>
        public long? JudgeInputTokens
        {
            get { return _JudgeInputTokens; }
            set { _JudgeInputTokens = value == null ? null : RunnerGuard.Count(value.Value); }
        }

        /// <summary>
        /// Output tokens of the judge so far, or null when none were measured.
        /// Default null, clamped to 0 or more.
        /// </summary>
        public long? JudgeOutputTokens
        {
            get { return _JudgeOutputTokens; }
            set { _JudgeOutputTokens = value == null ? null : RunnerGuard.Count(value.Value); }
        }

        /// <summary>
        /// Cost of the judge so far in US dollars, or null when it is not known.
        /// Default null, clamped to 0 or more.
        /// </summary>
        public decimal? JudgeCostUsd
        {
            get { return _JudgeCostUsd; }
            set { _JudgeCostUsd = value < 0 ? 0 : value; }
        }

        /// <summary>
        /// Checks of the finished trials. Default 0, clamped to 0 or more.
        /// </summary>
        public long ChecksTotal
        {
            get { return _ChecksTotal; }
            set { _ChecksTotal = RunnerGuard.Count(value); }
        }

        /// <summary>
        /// Checks of the finished trials that passed. Default 0, clamped to 0 or more.
        /// </summary>
        public long ChecksPassed
        {
            get { return _ChecksPassed; }
            set { _ChecksPassed = RunnerGuard.Count(value); }
        }

        /// <summary>
        /// Cost in US dollars, or null when no prices are known. Default null, a negative value becomes 0.
        /// </summary>
        public decimal? EstimatedCostUsd
        {
            get { return _EstimatedCostUsd; }
            set { _EstimatedCostUsd = value < 0 ? 0 : value; }
        }

        /// <inheritdoc />
        public void Validate()
        {
            RunnerGuard.Required(RunId, "runId");
        }
    }
}
