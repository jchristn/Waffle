namespace Waffle.Ranking
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// How a template, or one of its cases, did over several models.
    /// </summary>
    public class TestQualityRow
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
        /// Case id, or null for the template as a whole.
        /// </summary>
        public string? CaseId { get; set; } = null;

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
        /// Models with a score for it. Minimum 0.
        /// </summary>
        public int Models
        {
            get { return _Models; }
            set { _Models = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Cases it stands for: 1 for a case. Minimum 0.
        /// </summary>
        public int Cases
        {
            get { return _Cases; }
            set { _Cases = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Share of models that passed a case in every trial, 0 to 1. For a template the mean over its cases.
        /// </summary>
        public double SolveRate
        {
            get { return _SolveRate; }
            set { _SolveRate = Guard.Fraction(value); }
        }

        /// <summary>
        /// Mean score over the models, 0 to 1.
        /// </summary>
        public double MeanScore
        {
            get { return _MeanScore; }
            set { _MeanScore = Guard.Fraction(value); }
        }

        /// <summary>
        /// Correlation over the models between the score in this test and the mean score in all others, -1 to 1. Null when every model
        /// scored the same.
        /// </summary>
        public double? Discrimination
        {
            get { return _Discrimination; }
            set { _Discrimination = value == null || Double.IsNaN(value.Value) ? null : Math.Clamp(value.Value, -1, 1); }
        }

        /// <summary>
        /// Flags, from <see cref="TestFlags"/>.
        /// </summary>
        public List<string> Flags
        {
            get { return _Flags; }
            set { _Flags = value ?? new List<string>(); }
        }

        /// <summary>
        /// Whether a person should look at the template: nobody solves it, or it discriminates negatively. Always false for a case.
        /// </summary>
        public bool Review { get; set; } = false;
    }
}
