namespace Waffle.Server.Core.Responses
{
    /// <summary>
    /// Results of a model in a part of its tests: a dimension, a sub-dimension or one test.
    /// </summary>
    public class ModelProfilePart
    {
        private string _Id = "";
        private string _Dimension = "";
        private double? _Score = null;
        private int _Trials = 0;
        private int _Solved = 0;
        private double? _MedianAnswerMs = null;
        private double? _MeanOutputTokens = null;

        /// <summary>
        /// Id of the dimension, sub-dimension or test. Null becomes empty. Default empty.
        /// </summary>
        public string Id
        {
            get { return _Id; }
            set { _Id = value ?? ""; }
        }

        /// <summary>
        /// Dimension it belongs to. Null becomes empty. Default empty.
        /// </summary>
        public string Dimension
        {
            get { return _Dimension; }
            set { _Dimension = value ?? ""; }
        }

        /// <summary>
        /// Score, or null when nothing was graded. Minimum 0, maximum 1. Default null.
        /// </summary>
        public double? Score
        {
            get { return _Score; }
            set { _Score = Require.Fraction(value); }
        }

        /// <summary>
        /// Graded trials. Below zero counts as zero. Default 0.
        /// </summary>
        public int Trials
        {
            get { return _Trials; }
            set { _Trials = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Graded trials with the full score. Below zero counts as zero. Default 0.
        /// </summary>
        public int Solved
        {
            get { return _Solved; }
            set { _Solved = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Median time the model took for a trial, or null when it is not known. Minimum 0. Default null.
        /// </summary>
        public double? MedianAnswerMs
        {
            get { return _MedianAnswerMs; }
            set { _MedianAnswerMs = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Mean output tokens of a trial, or null when none were reported. Minimum 0. Default null.
        /// </summary>
        public double? MeanOutputTokens
        {
            get { return _MeanOutputTokens; }
            set { _MeanOutputTokens = Require.AtLeastZero(value); }
        }
    }
}
