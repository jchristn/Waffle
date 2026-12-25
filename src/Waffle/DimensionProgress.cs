namespace Waffle
{
    /// <summary>
    /// Progress of one dimension.
    /// </summary>
    public class DimensionProgress
    {
        private string _Dimension = "";
        private int _TotalTrials = 0;
        private int _CompletedTrials = 0;
        private int _Errors = 0;
        private double _ScoreSum = 0;
        private int _GradedTrials = 0;
        private double? _Score = null;

        /// <summary>
        /// Dimension id.
        /// </summary>
        public string Dimension
        {
            get { return _Dimension; }
            set { _Dimension = value ?? ""; }
        }

        /// <summary>
        /// Trials planned.
        /// </summary>
        public int TotalTrials
        {
            get { return _TotalTrials; }
            set { _TotalTrials = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Trials finished (graded, errored or not applicable).
        /// </summary>
        public int CompletedTrials
        {
            get { return _CompletedTrials; }
            set { _CompletedTrials = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Errored trials.
        /// </summary>
        public int Errors
        {
            get { return _Errors; }
            set { _Errors = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Sum of graded trial scores. ScoreSum / GradedTrials is the raw trial mean, which is not the dimension score:
        /// the score weighs traps and controls, and sub-dimensions, equally. Show Score instead.
        /// </summary>
        public double ScoreSum
        {
            get { return _ScoreSum; }
            set { _ScoreSum = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Graded trials.
        /// </summary>
        public int GradedTrials
        {
            get { return _GradedTrials; }
            set { _GradedTrials = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// The dimension score so far, computed the way the final report computes it (errored trials count as 0, kind
        /// groups and sub-dimensions weigh equally), or null when nothing is scored yet or the dimension is scored by
        /// calibration metrics, which are computed only at the end.
        /// </summary>
        public double? Score
        {
            get { return _Score; }
            set { _Score = Guard.Fraction(value); }
        }
    }
}
