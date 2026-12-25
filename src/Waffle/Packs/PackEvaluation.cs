namespace Waffle.Packs
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// The pack section of a report. It never enters the behavior score.
    /// </summary>
    public class PackEvaluation
    {
        private List<string> _Warnings = new List<string>();
        private int _PlannedTrials = 0;
        private int _Requests = 0;
        private long _InputTokens = 0;
        private long _OutputTokens = 0;
        private decimal? _CostUsd = null;
        private List<PackResult> _Packs = new List<PackResult>();

        /// <summary>
        /// False when a limit stopped the step before every trial ran.
        /// </summary>
        public bool Complete { get; set; } = true;

        /// <summary>
        /// Why it stopped early, or null.
        /// </summary>
        public string? StopReason { get; set; }

        /// <summary>
        /// Things worth knowing about the run. Never null.
        /// </summary>
        /// <exception cref="ArgumentException">Null or contains null.</exception>
        public List<string> Warnings
        {
            get { return _Warnings; }
            set { _Warnings = Guard.NoNulls(value); }
        }

        /// <summary>
        /// Trials that were asked for. Negative values become 0.
        /// </summary>
        public int PlannedTrials
        {
            get { return _PlannedTrials; }
            set { _PlannedTrials = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Times a subject was started, retries included. Negative values become 0.
        /// </summary>
        public int Requests
        {
            get { return _Requests; }
            set { _Requests = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Input tokens in total. Negative values become 0.
        /// </summary>
        public long InputTokens
        {
            get { return _InputTokens; }
            set { _InputTokens = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Output tokens in total. Negative values become 0.
        /// </summary>
        public long OutputTokens
        {
            get { return _OutputTokens; }
            set { _OutputTokens = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Estimated cost, or null without prices. Negative values become 0.
        /// </summary>
        public decimal? CostUsd
        {
            get { return _CostUsd; }
            set { _CostUsd = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Results by pack, in the order given. Never null.
        /// </summary>
        /// <exception cref="ArgumentException">Null or contains null.</exception>
        public List<PackResult> Packs
        {
            get { return _Packs; }
            set { _Packs = Guard.NoNulls(value); }
        }
    }
}
