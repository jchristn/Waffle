namespace Waffle.Execution
{
    using System;
    using Waffle.Hosting;
    using Waffle.Subjects;

    /// <summary>
    /// Everything known about one attempt at one request, to the subject or to the judge. RequestGateway and SubjectJudge
    /// fill it in, and TrialMeasurement collects it.
    /// </summary>
    public class AttemptMeasurement
    {
        private RequestPurposeEnum _Purpose = RequestPurposeEnum.Subject;
        private int _Session = 0;
        private int _Turn = 0;
        private int _Round = 0;
        private int _Number = 1;
        private double _RateLimitWaitMs = 0;
        private double _LimiterWaitMs = 0;
        private double _DurationMs = 0;
        private double _RetryDelayMs = 0;
        private long _InputTokens = 0;
        private long _OutputTokens = 0;
        private decimal? _CostUsd = null;
        private SubjectFailureEnum? _Failure = null;

        /// <summary>
        /// Subject or Judge.
        /// </summary>
        public RequestPurposeEnum Purpose
        {
            get { return _Purpose; }
            set { _Purpose = Guard.Defined(value); }
        }

        /// <summary>
        /// Session within the case, from 0. 0 for a judge.
        /// Clamped to 0 or more.
        /// </summary>
        public int Session
        {
            get { return _Session; }
            set { _Session = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Turn within the session, from 0. 0 for a judge.
        /// Clamped to 0 or more.
        /// </summary>
        public int Turn
        {
            get { return _Turn; }
            set { _Turn = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Round of tool calls within the turn, from 0. For a judge, the vote from 0.
        /// Clamped to 0 or more.
        /// </summary>
        public int Round
        {
            get { return _Round; }
            set { _Round = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Attempt at the same request, from 1.
        /// Clamped to 1 or more.
        /// </summary>
        public int Number
        {
            get { return _Number; }
            set { _Number = Math.Max(1, value); }
        }

        /// <summary>
        /// When the attempt was sent, after the waits, in UTC.
        /// </summary>
        public DateTime StartedUtc { get; set; } = DateTime.UtcNow;

        /// <summary>
        /// Time spent waiting for requests-per-minute limits, in milliseconds.
        /// Clamped to 0 or more.
        /// </summary>
        public double RateLimitWaitMs
        {
            get { return _RateLimitWaitMs; }
            set { _RateLimitWaitMs = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Time spent waiting for the shared limiter, in milliseconds.
        /// Clamped to 0 or more.
        /// </summary>
        public double LimiterWaitMs
        {
            get { return _LimiterWaitMs; }
            set { _LimiterWaitMs = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Time from sending to the complete response or failure, in milliseconds.
        /// Clamped to 0 or more.
        /// </summary>
        public double DurationMs
        {
            get { return _DurationMs; }
            set { _DurationMs = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Delay chosen before the next attempt, in milliseconds. 0 when no retry follows.
        /// Clamped to 0 or more.
        /// </summary>
        public double RetryDelayMs
        {
            get { return _RetryDelayMs; }
            set { _RetryDelayMs = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Input tokens. 0 when the attempt failed.
        /// Clamped to 0 or more.
        /// </summary>
        public long InputTokens
        {
            get { return _InputTokens; }
            set { _InputTokens = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Output tokens. 0 when the attempt failed.
        /// Clamped to 0 or more.
        /// </summary>
        public long OutputTokens
        {
            get { return _OutputTokens; }
            set { _OutputTokens = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// True when the subject answered with neither text nor a tool call. Any value is valid.
        /// </summary>
        public bool EmptyAnswer { get; set; } = false;

        /// <summary>
        /// Cost in US dollars of a request to the judge whose prices are known, otherwise null. The cost of the subject comes from
        /// the prices of the run. Default null. Negative values become 0.
        /// </summary>
        public decimal? CostUsd
        {
            get { return _CostUsd; }
            set { _CostUsd = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// True when the token counts were estimated.
        /// </summary>
        public bool TokensEstimated { get; set; } = false;

        /// <summary>
        /// Model name in the response, or null.
        /// </summary>
        public string? ServedModel { get; set; }

        /// <summary>
        /// Why the model stopped, as the provider reported it, or null.
        /// </summary>
        public string? FinishReason { get; set; }

        /// <summary>
        /// Error message without secrets, or null when the attempt succeeded.
        /// </summary>
        public string? Error { get; set; }

        /// <summary>
        /// Kind of failure, or null when the attempt succeeded or was canceled.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">Not a known value.</exception>
        public SubjectFailureEnum? Failure
        {
            get { return _Failure; }
            set { _Failure = value == null ? null : Guard.Defined(value.Value); }
        }

        /// <summary>
        /// True when the run or trial stopped while the attempt was in flight.
        /// </summary>
        public bool Canceled { get; set; } = false;

        /// <summary>
        /// HTTP measurements, or null when the subject takes none.
        /// </summary>
        public SubjectExchange? Exchange { get; set; }
    }
}
