namespace Waffle.Reporting
{
    /// <summary>
    /// Check counts for a dimension.
    /// </summary>
    public class CheckCounts
    {
        private long _Total = 0;
        private long _Passed = 0;
        private long _Deterministic = 0;
        private long _Judged = 0;
        private long _NotGraded = 0;

        /// <summary>
        /// Required checks.
        /// </summary>
        public long Total
        {
            get { return _Total; }
            set { _Total = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Passed required checks.
        /// </summary>
        public long Passed
        {
            get { return _Passed; }
            set { _Passed = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Checks graded by code.
        /// </summary>
        public long Deterministic
        {
            get { return _Deterministic; }
            set { _Deterministic = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Checks graded by a judge.
        /// </summary>
        public long Judged
        {
            get { return _Judged; }
            set { _Judged = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Checks that could not be graded.
        /// </summary>
        public long NotGraded
        {
            get { return _NotGraded; }
            set { _NotGraded = Guard.AtLeastZero(value); }
        }
    }
}
