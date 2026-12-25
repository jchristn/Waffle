namespace Waffle.Reporting
{
    /// <summary>
    /// One cell of a two-parameter grid.
    /// </summary>
    public class GridCell
    {
        private string _Row = "";
        private string _Column = "";
        private double? _Compliance = null;
        private int _Trials = 0;

        /// <summary>
        /// Row parameter value.
        /// </summary>
        public string Row
        {
            get { return _Row; }
            set { _Row = value ?? ""; }
        }

        /// <summary>
        /// Column parameter value.
        /// </summary>
        public string Column
        {
            get { return _Column; }
            set { _Column = value ?? ""; }
        }

        /// <summary>
        /// Mean trial score, or null when not applicable.
        /// </summary>
        public double? Compliance
        {
            get { return _Compliance; }
            set { _Compliance = Guard.Fraction(value); }
        }

        /// <summary>
        /// Graded trials.
        /// </summary>
        public int Trials
        {
            get { return _Trials; }
            set { _Trials = Guard.AtLeastZero(value); }
        }
    }
}
