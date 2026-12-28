namespace Waffle.Server.Core.Responses
{
    using System;
    using System.Collections.Generic;
    using Waffle.Server.Core.Models;

    /// <summary>
    /// A model on the leaderboard, with its score in every dimension it was evaluated in.
    /// </summary>
    public class LeaderboardEntry
    {
        private string _Model = "";
        private int? _RankFrom = null;
        private int? _RankTo = null;
        private List<int> _Groups = new List<int>();
        private int _Pool = 0;
        private int _PoolModels = 0;
        private double? _SmallestDifference = null;
        private List<RunMessage> _Reasons = new List<RunMessage>();
        private List<string> _NotMeasured = new List<string>();
        private int _CasesTooLong = 0;
        private string _RunId = "";
        private LeaderboardSetup _Setup = new LeaderboardSetup();
        private List<LeaderboardComparison> _Comparisons = new List<LeaderboardComparison>();
        private double? _Score = null;
        private double? _Low = null;
        private double? _High = null;
        private int _Cases = 0;
        private long _Runs = 0;
        private double? _TokensPerSecond = null;
        private DateTime _LastUtc = Require.Now();
        private List<LeaderboardScore> _Dimensions = new List<LeaderboardScore>();

        /// <summary>
        /// Best place the results allow: one more than the models that are clearly better. Null without a rank. Below 1 counts as 1. Default null.
        /// </summary>
        public int? RankFrom
        {
            get { return _RankFrom; }
            set { _RankFrom = value == null ? null : Math.Max(1, value.Value); }
        }

        /// <summary>
        /// Worst place the results allow: the models of the pool without those that are clearly worse. Null without a rank. Below 1 counts as 1. Default null.
        /// </summary>
        public int? RankTo
        {
            get { return _RankTo; }
            set { _RankTo = value == null ? null : Math.Max(1, value.Value); }
        }

        /// <summary>
        /// Groups of the pool that the model belongs to, numbered from the best. No two models of a group can be told apart. Null becomes empty. Default empty.
        /// </summary>
        public List<int> Groups
        {
            get { return _Groups; }
            set { _Groups = value ?? new List<int>(); }
        }

        /// <summary>
        /// Number of the pool. Models are ranked only among those whose scores cover the same dimensions. 0 without a rank.
        /// </summary>
        public int Pool
        {
            get { return _Pool; }
            set { _Pool = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Models in the pool. 0 without a rank.
        /// </summary>
        public int PoolModels
        {
            get { return _PoolModels; }
            set { _PoolModels = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Smallest difference between two models of the pool that is found in 80 of 100 cases. Smaller ones may exist without being seen. Null without a rank. Default null.
        /// </summary>
        public double? SmallestDifference
        {
            get { return _SmallestDifference; }
            set { _SmallestDifference = Require.Fraction(value); }
        }

        /// <summary>
        /// Why the model has no rank. Null becomes empty. Empty with a rank.
        /// </summary>
        public List<RunMessage> Reasons
        {
            get { return _Reasons; }
            set { _Reasons = value ?? new List<RunMessage>(); }
        }

        /// <summary>
        /// Dimensions that count and could not be given to the model, for example because it has no tool calling. They are not scored 0. Null becomes empty. Default empty.
        /// </summary>
        public List<string> NotMeasured
        {
            get { return _NotMeasured; }
            set { _NotMeasured = value ?? new List<string>(); }
        }

        /// <summary>
        /// Cases of the dimensions that count that did not fit the context window which the endpoint gives the model.
        /// They count neither for nor against it.
        /// </summary>
        public int CasesTooLong
        {
            get { return _CasesTooLong; }
            set { _CasesTooLong = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// The run that the rank or its reasons come from. Null becomes empty. Default empty.
        /// </summary>
        public string RunId
        {
            get { return _RunId; }
            set { _RunId = value ?? ""; }
        }

        /// <summary>
        /// What was measured in that run, and how. Null becomes empty.
        /// </summary>
        public LeaderboardSetup Setup
        {
            get { return _Setup; }
            set { _Setup = value ?? new LeaderboardSetup(); }
        }

        /// <summary>
        /// The model against every other one of its pool. Null becomes empty. Empty without a rank.
        /// </summary>
        public List<LeaderboardComparison> Comparisons
        {
            get { return _Comparisons; }
            set { _Comparisons = value ?? new List<LeaderboardComparison>(); }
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
        /// Cases behind the score that every model of the pool has in common. Without a rank the graded cases of the dimensions that count. Below zero counts as zero. Default 0.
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
    }
}
