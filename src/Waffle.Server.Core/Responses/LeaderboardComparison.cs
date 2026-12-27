namespace Waffle.Server.Core.Responses
{
    /// <summary>
    /// A model compared with another one of its pool, on the same cases.
    /// </summary>
    public class LeaderboardComparison
    {
        private string _Model = "";
        private double _Difference = 0;
        private double _StandardError = 0;
        private double _PValue = 1;

        /// <summary>
        /// The other model.
        /// </summary>
        public string Model
        {
            get { return _Model; }
            set { _Model = value ?? ""; }
        }

        /// <summary>
        /// Agent program of the other model. Null for a model behind an endpoint.
        /// </summary>
        public string? Harness { get; set; }

        /// <summary>
        /// Score of the entry minus that of the other model, -1 to 1.
        /// </summary>
        public double Difference
        {
            get { return _Difference; }
            set { _Difference = System.Double.IsFinite(value) ? System.Math.Clamp(value, -1, 1) : 0; }
        }

        /// <summary>
        /// Standard error of the difference, from resamples of whole templates.
        /// </summary>
        public double StandardError
        {
            get { return _StandardError; }
            set { _StandardError = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// P-value of the difference after the correction for all pairs of the pool.
        /// </summary>
        public double PValue
        {
            get { return _PValue; }
            set { _PValue = Require.Fraction(value); }
        }

        /// <summary>
        /// Whether the two models can be told apart.
        /// </summary>
        public bool Separable { get; set; }
    }
}
