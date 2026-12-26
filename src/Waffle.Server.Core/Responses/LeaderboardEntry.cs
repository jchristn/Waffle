namespace Waffle.Server.Core.Responses
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// A model on the leaderboard, with its score in every dimension it was evaluated in.
    /// </summary>
    public class LeaderboardEntry
    {
        private string _Model = "";
        private int? _Rank = null;
        private double? _Score = null;
        private double? _Low = null;
        private double? _High = null;
        private int _Cases = 0;
        private long _Runs = 0;
        private double? _TokensPerSecond = null;
        private DateTime _LastUtc = Require.Now();
        private List<LeaderboardScore> _Dimensions = new List<LeaderboardScore>();
        private List<string> _MissingDimensions = new List<string>();

        /// <summary>
        /// Place, starting at 1. Models with the same score share one. Null for a model that lacks a dimension that counts. Below 1 counts as 1. Default null.
        /// </summary>
        public int? Rank
        {
            get { return _Rank; }
            set { _Rank = value == null ? null : Math.Max(1, value.Value); }
        }

        /// <summary>
        /// Model, or the name of the subject when its model is not known. Null becomes empty. Default empty.
        /// </summary>
        public string Model
        {
            get { return _Model; }
            set { _Model = value ?? ""; }
        }

        /// <summary>
        /// Agent program that used the model, or null when it was called directly. The same model in another program is another entry. Default null.
        /// </summary>
        public string? Harness { get; set; }

        /// <summary>
        /// API style of the newest run, or null when it is not known. Default null.
        /// </summary>
        public string? Provider { get; set; }

        /// <summary>
        /// Subject of the newest run, or null when it is not known. Default null.
        /// </summary>
        public string? SubjectId { get; set; }

        /// <summary>
        /// Name of the subject of the newest run, or null when it is not known. Default null.
        /// </summary>
        public string? SubjectName { get; set; }

        /// <summary>
        /// Mean of the scores in the dimensions that count, or null without a rank. Minimum 0, maximum 1. Default null.
        /// </summary>
        public double? Score
        {
            get { return _Score; }
            set { _Score = Require.Fraction(value); }
        }

        /// <summary>
        /// Lower bound of the 95% interval of the score, or null when it is not known. Minimum 0, maximum 1. Default null.
        /// </summary>
        public double? Low
        {
            get { return _Low; }
            set { _Low = Require.Fraction(value); }
        }

        /// <summary>
        /// Upper bound of the 95% interval of the score, or null when it is not known. Minimum 0, maximum 1. Default null.
        /// </summary>
        public double? High
        {
            get { return _High; }
            set { _High = Require.Fraction(value); }
        }

        /// <summary>
        /// Graded cases behind all scores of the entry. Below zero counts as zero. Default 0.
        /// </summary>
        public int Cases
        {
            get { return _Cases; }
            set { _Cases = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Finished runs of the model with a score. Below zero counts as zero. Default 0.
        /// </summary>
        public long Runs
        {
            get { return _Runs; }
            set { _Runs = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// <c>tokensPerSecond</c> of the newest run for which it is known, or null. Minimum 0, values that are not finite become null. Default null.
        /// </summary>
        public double? TokensPerSecond
        {
            get { return _TokensPerSecond; }
            set { _TokensPerSecond = value == null || !Double.IsFinite(value.Value) ? null : Math.Max(0, value.Value); }
        }

        /// <summary>
        /// Start of the newest run.
        /// </summary>
        public DateTime LastUtc
        {
            get { return _LastUtc; }
            set { _LastUtc = Require.Utc(value); }
        }

        /// <summary>
        /// Scores by dimension, in the order of their ids. Null becomes empty. Default empty.
        /// </summary>
        public List<LeaderboardScore> Dimensions
        {
            get { return _Dimensions; }
            set { _Dimensions = value ?? new List<LeaderboardScore>(); }
        }

        /// <summary>
        /// Dimensions that count and in which the model has no score that can be compared. With one of them it has no rank. Null becomes empty. Default empty.
        /// </summary>
        public List<string> MissingDimensions
        {
            get { return _MissingDimensions; }
            set { _MissingDimensions = value ?? new List<string>(); }
        }
    }
}
