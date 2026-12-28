namespace Waffle.Server.Core.Responses
{
    using System;

    /// <summary>
    /// Score of a model in one dimension of the leaderboard, from one run.
    /// </summary>
    public class LeaderboardScore
    {
        private string _Dimension = "";
        private double _Score = 0;
        private double? _Low = null;
        private double? _High = null;
        private int _Cases = 0;
        private string _Confidence = "";
        private int _SubDimensions = 0;
        private string _RunId = "";
        private string _RunName = "";
        private DateTime _AtUtc = Require.Now();

        /// <summary>
        /// Dimension id. Null becomes empty. Default empty.
        /// </summary>
        public string Dimension
        {
            get { return _Dimension; }
            set { _Dimension = value ?? ""; }
        }

        /// <summary>
        /// Score. Minimum 0, maximum 1. Default 0.
        /// </summary>
        public double Score
        {
            get { return _Score; }
            set { _Score = Require.Fraction(value); }
        }

        /// <summary>
        /// Lower bound of the 95% interval, or null when it is not known. Minimum 0, maximum 1. Default null.
        /// </summary>
        public double? Low
        {
            get { return _Low; }
            set { _Low = Require.Fraction(value); }
        }

        /// <summary>
        /// Upper bound of the 95% interval, or null when it is not known. Minimum 0, maximum 1. Default null.
        /// </summary>
        public double? High
        {
            get { return _High; }
            set { _High = Require.Fraction(value); }
        }

        /// <summary>
        /// Graded cases. Below zero counts as zero. Default 0.
        /// </summary>
        public int Cases
        {
            get { return _Cases; }
            set { _Cases = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// How sure the score is: <c>high</c>, <c>medium</c>, <c>low</c> or <c>insufficient</c>. Null becomes empty. Default empty.
        /// </summary>
        public string Confidence
        {
            get { return _Confidence; }
            set { _Confidence = value ?? ""; }
        }

        /// <summary>
        /// Sub-dimensions behind the score. Below zero counts as zero. Default 0.
        /// </summary>
        public int SubDimensions
        {
            get { return _SubDimensions; }
            set { _SubDimensions = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Whether the dimension measures what a model is able to do. The others show how it behaves and are never a part of the score. Any value is valid. Default false.
        /// </summary>
        public bool Capability { get; set; }

        /// <summary>
        /// Whether the score covers the same sub-dimensions as those of most models, with the same own suites. Only then can it count. Any value is valid. Default false.
        /// </summary>
        public bool Comparable { get; set; }

        /// <summary>
        /// Whether the dimension counts for the rank that was asked for. An entry without a rank has it too, for the dimensions that would count. Any value is valid. Default false.
        /// </summary>
        public bool Ranked { get; set; }

        /// <summary>
        /// Model of the judge of the run, or null when it had none. Any value is valid. Default null.
        /// </summary>
        public string? JudgeModel { get; set; }

        /// <summary>
        /// Run the score comes from. Null becomes empty. Default empty.
        /// </summary>
        public string RunId
        {
            get { return _RunId; }
            set { _RunId = value ?? ""; }
        }

        /// <summary>
        /// Name of the run. Null becomes empty. Default empty.
        /// </summary>
        public string RunName
        {
            get { return _RunName; }
            set { _RunName = value ?? ""; }
        }

        /// <summary>
        /// Start of the run.
        /// </summary>
        public DateTime AtUtc
        {
            get { return _AtUtc; }
            set { _AtUtc = Require.Utc(value); }
        }
    }
}
