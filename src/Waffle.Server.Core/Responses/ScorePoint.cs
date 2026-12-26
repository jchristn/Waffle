namespace Waffle.Server.Core.Responses
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// Score of a dimension in one run.
    /// </summary>
    public class ScorePoint
    {
        private string _RunId = "";
        private string _RunName = "";
        private string _Dimension = "";
        private double? _Score = null;
        private double? _Low = null;
        private double? _High = null;
        private int _Cases = 0;
        private List<string> _Selection = new List<string>();
        private string _SelectionHash = "";
        private int _SubDimensions = 0;
        private DateTime _AtUtc = Require.Now();

        /// <summary>
        /// Run.
        /// </summary>
        public string RunId
        {
            get { return _RunId; }
            set { _RunId = value ?? ""; }
        }

        /// <summary>
        /// Run name.
        /// </summary>
        public string RunName
        {
            get { return _RunName; }
            set { _RunName = value ?? ""; }
        }

        /// <summary>
        /// Subject.
        /// </summary>
        public string? SubjectId { get; set; }

        /// <summary>
        /// Model.
        /// </summary>
        public string? Model { get; set; }

        /// <summary>
        /// Dimension id, or <c>overall</c>.
        /// </summary>
        public string Dimension
        {
            get { return _Dimension; }
            set { _Dimension = value ?? ""; }
        }

        /// <summary>
        /// Score.
        /// </summary>
        public double? Score
        {
            get { return _Score; }
            set { _Score = Require.Fraction(value); }
        }

        /// <summary>
        /// Lower bound.
        /// </summary>
        public double? Low
        {
            get { return _Low; }
            set { _Low = Require.Fraction(value); }
        }

        /// <summary>
        /// Upper bound.
        /// </summary>
        public double? High
        {
            get { return _High; }
            set { _High = Require.Fraction(value); }
        }

        /// <summary>
        /// Graded cases.
        /// </summary>
        public int Cases
        {
            get { return _Cases; }
            set { _Cases = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// What the run was asked to measure, such as <c>quick</c>. Null becomes empty. Default empty, which means unknown.
        /// </summary>
        public List<string> Selection
        {
            get { return _Selection; }
            set { _Selection = value ?? new List<string>(); }
        }

        /// <summary>
        /// Hash of the sub-dimensions behind the score. Only scores with the same value cover the same behaviors, so only those
        /// belong in one line. Null becomes empty. Default empty.
        /// </summary>
        public string SelectionHash
        {
            get { return _SelectionHash; }
            set { _SelectionHash = value ?? ""; }
        }

        /// <summary>
        /// Sub-dimensions behind the score, the number that <c>selectionHash</c> covers. Below zero counts as zero. Default 0.
        /// </summary>
        public int SubDimensions
        {
            get { return _SubDimensions; }
            set { _SubDimensions = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Whether the run had a judge. Without one, the behaviors that only a judge can grade have no score. Any value is valid. Default false.
        /// </summary>
        public bool Judged { get; set; }

        /// <summary>
        /// Whether every planned trial of the run ran. Any value is valid. Default false.
        /// </summary>
        public bool Complete { get; set; }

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
