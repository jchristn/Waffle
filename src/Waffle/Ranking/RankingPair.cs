namespace Waffle.Ranking
{
    /// <summary>
    /// Two models compared on the same cases.
    /// </summary>
    public class RankingPair
    {
        private string _First = "";
        private string _Second = "";
        private double _Difference = 0;
        private double _Error = 0;
        private double _PValue = 1;
        private double _AdjustedPValue = 1;

        /// <summary>
        /// Model with the higher score.
        /// </summary>
        public string First
        {
            get { return _First; }
            set { _First = value ?? ""; }
        }

        /// <summary>
        /// Model with the lower score.
        /// </summary>
        public string Second
        {
            get { return _Second; }
            set { _Second = value ?? ""; }
        }

        /// <summary>
        /// Score of the first minus that of the second.
        /// </summary>
        public double Difference
        {
            get { return _Difference; }
            set { _Difference = System.Double.IsFinite(value) ? value : 0; }
        }

        /// <summary>
        /// Standard error of the difference. Minimum 0.
        /// </summary>
        public double Error
        {
            get { return _Error; }
            set { _Error = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// P-value of this pair alone, 0 to 1.
        /// </summary>
        public double PValue
        {
            get { return _PValue; }
            set { _PValue = Guard.Fraction(value); }
        }

        /// <summary>
        /// P-value after the correction for all pairs of the pool, 0 to 1.
        /// </summary>
        public double AdjustedPValue
        {
            get { return _AdjustedPValue; }
            set { _AdjustedPValue = Guard.Fraction(value); }
        }

        /// <summary>
        /// Whether the two models can be told apart.
        /// </summary>
        public bool Separable { get; set; } = false;
    }
}
