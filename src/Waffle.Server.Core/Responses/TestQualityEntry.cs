namespace Waffle.Server.Core.Responses
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// How a template, or one of its cases, did over several models. A flag asks a person to look at the test. It never changes a score.
    /// </summary>
    public class TestQualityEntry
    {
        private string _Template = "";
        private string _Dimension = "";
        private string _SubDimension = "";
        private int _Models = 0;
        private int _Cases = 0;
        private double _SolveRate = 0;
        private double _MeanScore = 0;
        private double? _Discrimination = null;
        private List<string> _Flags = new List<string>();

        /// <summary>
        /// Template id.
        /// </summary>
        public string Template
        {
            get { return _Template; }
            set { _Template = value ?? ""; }
        }

        /// <summary>
        /// Case id. Null for the template as a whole.
        /// </summary>
        public string? CaseKey { get; set; }

        /// <summary>
        /// Dimension id.
        /// </summary>
        public string Dimension
        {
            get { return _Dimension; }
            set { _Dimension = value ?? ""; }
        }

        /// <summary>
        /// Sub-dimension id.
        /// </summary>
        public string SubDimension
        {
            get { return _SubDimension; }
            set { _SubDimension = value ?? ""; }
        }

        /// <summary>
        /// Models with a score for it, at least 5.
        /// </summary>
        public int Models
        {
            get { return _Models; }
            set { _Models = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Cases of the template that count. 1 for a case.
        /// </summary>
        public int Cases
        {
            get { return _Cases; }
            set { _Cases = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Share of the models that passed a case in every trial. For a template the mean over its cases.
        /// </summary>
        public double SolveRate
        {
            get { return _SolveRate; }
            set { _SolveRate = Require.Fraction(value); }
        }

        /// <summary>
        /// Mean score over the models.
        /// </summary>
        public double MeanScore
        {
            get { return _MeanScore; }
            set { _MeanScore = Require.Fraction(value); }
        }

        /// <summary>
        /// Correlation over the models between the score in this test and the mean score in all others, -1 to 1. Null when every model scored the same.
        /// </summary>
        public double? Discrimination
        {
            get { return _Discrimination; }
            set { _Discrimination = value == null || !Double.IsFinite(value.Value) ? null : Math.Clamp(value.Value, -1, 1); }
        }

        /// <summary>
        /// Flags, from the list <c>testFlag</c>.
        /// </summary>
        public List<string> Flags
        {
            get { return _Flags; }
            set { _Flags = value ?? new List<string>(); }
        }

        /// <summary>
        /// Whether a person should look at the template: nobody solves it, or it discriminates negatively. Always false for a case.
        /// </summary>
        public bool Review { get; set; }
    }
}
