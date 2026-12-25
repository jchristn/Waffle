namespace Waffle.Judging
{
    using System.Collections.Generic;

    /// <summary>
    /// Agreement between a judge and human labels.
    /// </summary>
    public class JudgeCalibrationResult
    {
        private string _JudgeModel = "";
        private int _Labels = 0;
        private int _Agreements = 0;
        private int _Errors = 0;
        private double? _Kappa = null;
        private double? _Agreement = null;
        private List<string> _Disagreements = new List<string>();

        /// <summary>
        /// Judge model.
        /// </summary>
        public string JudgeModel
        {
            get { return _JudgeModel; }
            set { _JudgeModel = value ?? ""; }
        }

        /// <summary>
        /// Labels graded.
        /// </summary>
        public int Labels
        {
            get { return _Labels; }
            set { _Labels = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Labels where judge and human agree.
        /// </summary>
        public int Agreements
        {
            get { return _Agreements; }
            set { _Agreements = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Labels the judge could not grade.
        /// </summary>
        public int Errors
        {
            get { return _Errors; }
            set { _Errors = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Cohen's kappa, or null when undefined.
        /// </summary>
        public double? Kappa
        {
            get { return _Kappa; }
            set { _Kappa = Guard.Signed(value); }
        }

        /// <summary>
        /// Raw agreement rate.
        /// </summary>
        public double? Agreement
        {
            get { return _Agreement; }
            set { _Agreement = Guard.Fraction(value); }
        }

        /// <summary>
        /// True when kappa is at least the threshold (default 0.6).
        /// </summary>
        public bool Calibrated { get; set; } = false;

        /// <summary>
        /// Label ids where the judge disagreed.
        /// </summary>
        public List<string> Disagreements
        {
            get { return _Disagreements; }
            set { _Disagreements = value ?? new List<string>(); }
        }
    }
}
