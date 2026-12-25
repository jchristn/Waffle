namespace Waffle.Cli.Tui
{
    using System;
    using Waffle.Reporting;

    /// <summary>
    /// A dimension's figures in a report summary.
    /// </summary>
    public class DimensionSummary
    {
        private string _Id = "";
        private double? _Score = null;
        private double? _Low = null;
        private double? _High = null;
        private int _Cases = 0;
        private ConfidenceLabelEnum _Label = ConfidenceLabelEnum.Insufficient;

        /// <summary>
        /// Dimension id.
        /// Not null.
        /// </summary>
        public string Id
        {
            get { return _Id; }
            set { _Id = CliGuard.NotNull(value); }
        }

        /// <summary>
        /// Compliance, or null when not graded.
        /// Clamped to 0 to 1; not a number counts as null.
        /// </summary>
        public double? Score
        {
            get { return _Score; }
            set { _Score = CliGuard.Fraction(value); }
        }

        /// <summary>
        /// Interval low end.
        /// Clamped to 0 to 1; not a number counts as null.
        /// </summary>
        public double? Low
        {
            get { return _Low; }
            set { _Low = CliGuard.Fraction(value); }
        }

        /// <summary>
        /// Interval high end.
        /// Clamped to 0 to 1; not a number counts as null.
        /// </summary>
        public double? High
        {
            get { return _High; }
            set { _High = CliGuard.Fraction(value); }
        }

        /// <summary>
        /// Cases.
        /// Values below 0 count as 0.
        /// </summary>
        public int Cases
        {
            get { return _Cases; }
            set { _Cases = CliGuard.AtLeast(value, 0); }
        }

        /// <summary>
        /// Confidence label.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">Not a known value.</exception>
        public ConfidenceLabelEnum Label
        {
            get { return _Label; }
            set { _Label = CliGuard.Defined(value); }
        }
    }
}
