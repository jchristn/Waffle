namespace Waffle.Execution
{
    using System;
    using System.Collections.Generic;
    using System.Threading.Tasks;

    /// <summary>
    /// Request, retry and token counts for one trial. Not thread safe; one per trial.
    /// </summary>
    public class TrialCounters
    {
        private int _Requests = 0;
        private int _Retries = 0;
        private long _InputTokens = 0;
        private long _OutputTokens = 0;

        /// <summary>
        /// Requests sent.
        /// </summary>
        public int Requests
        {
            get { return _Requests; }
            set { _Requests = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Retries after transient errors.
        /// </summary>
        public int Retries
        {
            get { return _Retries; }
            set { _Retries = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Input tokens (reported or estimated).
        /// </summary>
        public long InputTokens
        {
            get { return _InputTokens; }
            set { _InputTokens = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Output tokens (reported or estimated).
        /// </summary>
        public long OutputTokens
        {
            get { return _OutputTokens; }
            set { _OutputTokens = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// True when some counts were estimated at four characters per token.
        /// </summary>
        public bool Estimated { get; set; } = false;

        /// <summary>
        /// Attempts of the trial in the order they ended. Not null.
        /// </summary>
        public List<AttemptMeasurement> Attempts { get; } = new List<AttemptMeasurement>();

        internal int Session { get; private set; } = 0;

        internal int Turn { get; private set; } = 0;

        internal int Round { get; private set; } = 0;

        internal TrialClock? Clock { get; set; }

        internal Func<AttemptMeasurement, Task>? AttemptEnded { get; set; }

        internal Action<TrialEvent>? Retrying { get; set; }

        internal void At(int session, int turn, int round)
        {
            Session = Guard.AtLeastZero(session);
            Turn = Guard.AtLeastZero(turn);
            Round = Guard.AtLeastZero(round);
        }

        internal async Task RecordAsync(AttemptMeasurement attempt)
        {
            ArgumentNullException.ThrowIfNull(attempt);
            Attempts.Add(attempt);
            if (AttemptEnded != null) await AttemptEnded(attempt).ConfigureAwait(false);
        }
    }
}
