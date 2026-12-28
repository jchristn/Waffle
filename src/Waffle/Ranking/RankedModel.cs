namespace Waffle.Ranking
{
    using System;
    using System.Collections.Generic;
    using Waffle.Reporting;

    /// <summary>
    /// A model in a ranking: a range of ranks, or the reasons why it has none.
    /// </summary>
    public class RankedModel
    {
        private string _Model = "";
        private string _RunId = "";
        private double? _Score = null;
        private double? _Low = null;
        private double? _High = null;
        private int? _RankFrom = null;
        private int? _RankTo = null;
        private int _Pool = 0;
        private int _PoolModels = 0;
        private int _Cases = 0;
        private double? _SmallestDifference = null;
        private List<int> _Groups = new List<int>();
        private List<string> _Dimensions = new List<string>();
        private List<string> _NotMeasured = new List<string>();
        private int _CasesTooLong = 0;
        private List<ReportMessage> _Reasons = new List<ReportMessage>();

        /// <summary>
        /// Model, with its harness when it has one.
        /// </summary>
        public string Model
        {
            get { return _Model; }
            set { _Model = value ?? ""; }
        }

        /// <summary>
        /// The run that counts for the model: the newest one that qualifies, otherwise the newest one.
        /// </summary>
        public string RunId
        {
            get { return _RunId; }
            set { _RunId = value ?? ""; }
        }

        /// <summary>
        /// Score, 0 to 1: the mean over the dimensions, on the cases that all models of the pool have. Null without a rank.
        /// </summary>
        public double? Score
        {
            get { return _Score; }
            set { _Score = Guard.Fraction(value); }
        }

        /// <summary>
        /// Lower end of the 95% interval of the score alone. Null without a rank.
        /// </summary>
        public double? Low
        {
            get { return _Low; }
            set { _Low = Guard.Fraction(value); }
        }

        /// <summary>
        /// Upper end of the 95% interval of the score alone. Null without a rank.
        /// </summary>
        public double? High
        {
            get { return _High; }
            set { _High = Guard.Fraction(value); }
        }

        /// <summary>
        /// Best rank the results allow: one more than the models that are certainly better. Minimum 1. Null without a rank.
        /// </summary>
        public int? RankFrom
        {
            get { return _RankFrom; }
            set { _RankFrom = value == null ? null : Math.Max(1, value.Value); }
        }

        /// <summary>
        /// Worst rank the results allow: the models of the pool without those that are certainly worse. Minimum 1. Null without a rank.
        /// </summary>
        public int? RankTo
        {
            get { return _RankTo; }
            set { _RankTo = value == null ? null : Math.Max(1, value.Value); }
        }

        /// <summary>
        /// Groups the model belongs to, numbered from the best. No two models of a group can be told apart. A model between two others
        /// that differ can be in two groups. Empty without a rank.
        /// </summary>
        public List<int> Groups
        {
            get { return _Groups; }
            set { _Groups = value ?? new List<int>(); }
        }

        /// <summary>
        /// Number of the pool, from 1. Models are ranked only among those whose scores cover the same dimensions. 0 without a rank.
        /// </summary>
        public int Pool
        {
            get { return _Pool; }
            set { _Pool = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Models in the pool. Minimum 0.
        /// </summary>
        public int PoolModels
        {
            get { return _PoolModels; }
            set { _PoolModels = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Cases that the score rests on, the same for every model of the pool. Minimum 0.
        /// </summary>
        public int Cases
        {
            get { return _Cases; }
            set { _Cases = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// The smallest difference between two models of the pool that is found with the stated power. Null without a rank.
        /// </summary>
        public double? SmallestDifference
        {
            get { return _SmallestDifference; }
            set { _SmallestDifference = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Dimensions that the score covers, or that were measured when there is no rank.
        /// </summary>
        public List<string> Dimensions
        {
            get { return _Dimensions; }
            set { _Dimensions = value ?? new List<string>(); }
        }

        /// <summary>
        /// Dimensions that count and could not be given to the model, for example because it has no tool calling. They are never scored 0.
        /// </summary>
        public List<string> NotMeasured
        {
            get { return _NotMeasured; }
            set { _NotMeasured = value ?? new List<string>(); }
        }

        /// <summary>
        /// Cases of the dimensions that count that did not fit the context window which the endpoint gives the model. A dimension of
        /// which other models had these cases is in <see cref="NotMeasured"/>. Minimum 0.
        /// </summary>
        public int CasesTooLong
        {
            get { return _CasesTooLong; }
            set { _CasesTooLong = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Why the model has no rank. Codes are in <see cref="RankingReasonCodes"/>. Empty with a rank.
        /// </summary>
        public List<ReportMessage> Reasons
        {
            get { return _Reasons; }
            set { _Reasons = value ?? new List<ReportMessage>(); }
        }
    }
}
