namespace Waffle.Ranking
{
    using System;
    using System.Collections.Generic;
    using Waffle.Catalog;

    /// <summary>
    /// What may be ranked, and how certain a difference has to be. The defaults are the protocol in docs/VALIDITY.md.
    /// </summary>
    public class RankingOptions
    {
        private List<string> _Dimensions = DimensionCatalog.GetPreset(DimensionCatalog.RankingSelection)!;
        private double _Alpha = 0.05;
        private double _Power = 0.8;
        private int _Resamples = 4000;
        private int _MinTrials = 3;
        private int _MinCasesPerDimension = 40;
        private double _MaxErrorRate = 0.02;
        private double _MaxTruncatedRate = 0.02;
        private int _OutputAllowanceTokens = 32768;

        /// <summary>
        /// Dimensions that make up the score. Default: those of the preset <c>ranking</c>. Not null, without null, not empty.
        /// </summary>
        public List<string> Dimensions
        {
            get { return _Dimensions; }
            set
            {
                List<string> given = Guard.NoNulls(value);
                if (given.Count < 1) throw new ArgumentException("Dimensions must not be empty.", nameof(Dimensions));
                _Dimensions = given;
            }
        }

        /// <summary>
        /// The chance that two models that are equally good are told apart, over all pairs together. Default 0.05.
        /// Minimum 0.000001, maximum 0.5.
        /// </summary>
        public double Alpha
        {
            get { return _Alpha; }
            set { _Alpha = Guard.Range(value, 0.000001, 0.5); }
        }

        /// <summary>
        /// The chance of finding a difference of the size that is stated as the smallest one. Default 0.8. Minimum 0.5, maximum 0.999.
        /// </summary>
        public double Power
        {
            get { return _Power; }
            set { _Power = Guard.Range(value, 0.5, 0.999); }
        }

        /// <summary>
        /// Resamples of the bootstrap. Default 4000. Minimum 100, maximum 100000.
        /// </summary>
        public int Resamples
        {
            get { return _Resamples; }
            set { _Resamples = Guard.Range(value, 100, 100000)!.Value; }
        }

        /// <summary>
        /// Seed of the bootstrap. Any value is valid. Default 1234.
        /// </summary>
        public long Seed { get; set; } = 1234;

        /// <summary>
        /// Trials of each case that a run needs. Default 3. Minimum 1, maximum 50.
        /// </summary>
        public int MinTrials
        {
            get { return _MinTrials; }
            set { _MinTrials = Guard.Range(value, 1, 50)!.Value; }
        }

        /// <summary>
        /// Graded cases that each dimension needs. Default 40. Minimum 1, maximum 5000.
        /// </summary>
        public int MinCasesPerDimension
        {
            get { return _MinCasesPerDimension; }
            set { _MinCasesPerDimension = Guard.Range(value, 1, 5000)!.Value; }
        }

        /// <summary>
        /// Largest share of trials that may end with an error. Default 0.02: an error scores 0, so more of them could move a score as far
        /// as the differences that are looked for. Minimum 0, maximum 1.
        /// </summary>
        public double MaxErrorRate
        {
            get { return _MaxErrorRate; }
            set { _MaxErrorRate = Guard.Range(value, 0, 1); }
        }

        /// <summary>
        /// Largest share of trials with a reply that was cut off at a token limit, in a run whose limit is below the output allowance.
        /// Default 0.02. Minimum 0, maximum 1.
        /// </summary>
        public double MaxTruncatedRate
        {
            get { return _MaxTruncatedRate; }
            set { _MaxTruncatedRate = Guard.Range(value, 0, 1); }
        }

        /// <summary>
        /// Tokens for one reply, thinking included, from which a reply that was cut off counts as the model's own failure instead of
        /// making the run unfit. Default 32768. Minimum 1; less becomes 1.
        /// </summary>
        public int OutputAllowanceTokens
        {
            get { return _OutputAllowanceTokens; }
            set { _OutputAllowanceTokens = Math.Max(1, value); }
        }

        /// <summary>
        /// Whether suite versions with known faults may count. Default false. For tests of the ranking itself.
        /// </summary>
        public bool AllowKnownFaults { get; set; } = false;
    }
}
